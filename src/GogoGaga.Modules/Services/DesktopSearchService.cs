using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Core.Utilities;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.Services;

public sealed class DesktopSearchResultItem
{
    public string Title { get; init; } = string.Empty;
    public string FullPathOrUri { get; init; } = string.Empty;
    public string Category { get; init; } = "File"; // Documents, PDF, Image, Video, Folder, Note, Bookmark, App
    public long SizeBytes { get; init; }
    public DateTime ModifiedUtc { get; init; }
    public string FormattedSize => Category is "Folder" or "Note" or "Bookmark" or "App" ? Category : DeveloperToolsEngine.FormatBytes(SizeBytes);
}

public sealed class DesktopSearchService
{
    private readonly IStorageRepository _repository;
    private IReadOnlyList<GogoGaga.Domain.Models.AppShortcutItem>? _appsCache;

    public DesktopSearchService(IStorageRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<string>> GetExcludedFoldersAsync()
        => _repository.GetSearchExcludedFoldersAsync();

    public Task AddExcludedFolderAsync(string path)
        => _repository.AddSearchExcludedFolderAsync(path);

    public Task RemoveExcludedFolderAsync(string path)
        => _repository.RemoveSearchExcludedFolderAsync(path);

    public async Task<IReadOnlyList<DesktopSearchResultItem>> SearchAsync(
        string query,
        string typeFilter = "All",
        string dateFilter = "Any",
        string? folderScope = null,
        string sortBy = "Modified",
        CancellationToken ct = default)
    {
        var q = query?.Trim() ?? string.Empty;
        var excluded = await _repository.GetSearchExcludedFoldersAsync();
        var results = new List<DesktopSearchResultItem>();

        var cutoff = dateFilter switch
        {
            "Today" => DateTime.UtcNow.Date,
            "This Week" => DateTime.UtcNow.AddDays(-7),
            "This Month" => DateTime.UtcNow.AddDays(-30),
            _ => DateTime.MinValue
        };

        bool wantFiles = typeFilter is "All" or "Documents" or "PDF" or "Images" or "Videos" or "Folders";

        if (wantFiles)
        {
            var roots = string.IsNullOrWhiteSpace(folderScope) || !Directory.Exists(folderScope)
                ? new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                    Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                }
                : new[] { folderScope };

            await Task.Run(() =>
            {
                foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (ct.IsCancellationRequested || string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    if (IsPathExcluded(root, excluded)) continue;

                    ScanDirectorySafe(root, q, typeFilter, cutoff, excluded, depth: 0, maxDepth: 2, results, ct);
                }
            }, ct);
        }

        if (typeFilter is "All" or "Notes")
        {
            var notes = await _repository.GetNotesAsync();
            foreach (var n in notes)
            {
                if (!string.IsNullOrEmpty(q) &&
                    !n.Title.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !n.Content.Contains(q, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (n.UpdatedAtUtc < cutoff) continue;
                results.Add(new DesktopSearchResultItem
                {
                    Title = n.Title,
                    FullPathOrUri = $"note://{n.Id}",
                    Category = "Note",
                    ModifiedUtc = n.UpdatedAtUtc
                });
            }
        }

        if (typeFilter is "All" or "Bookmarks")
        {
            var bookmarks = await _repository.GetBookmarksAsync();
            foreach (var b in bookmarks)
            {
                if (!string.IsNullOrEmpty(q) &&
                    !b.Title.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !b.Url.Contains(q, StringComparison.OrdinalIgnoreCase))
                    continue;
                results.Add(new DesktopSearchResultItem
                {
                    Title = b.Title,
                    FullPathOrUri = b.Url,
                    Category = "Bookmark",
                    ModifiedUtc = b.CreatedAtUtc
                });
            }
        }

        if (typeFilter is "All" or "Apps")
        {
            _appsCache ??= await Task.Run(WindowsControlService.ScanInstalledStartMenuApps, ct);
            var customApps = await _repository.GetAppShortcutsAsync();
            foreach (var a in customApps.Concat(_appsCache))
            {
                if (!string.IsNullOrEmpty(q) && !a.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                    continue;
                results.Add(new DesktopSearchResultItem
                {
                    Title = a.Name,
                    FullPathOrUri = a.ExecutablePath,
                    Category = "App",
                    ModifiedUtc = DateTime.UtcNow
                });
            }
        }

        return (sortBy switch
        {
            "Name" => results.OrderBy(r => r.Title, StringComparer.OrdinalIgnoreCase),
            "Size" => results.OrderByDescending(r => r.SizeBytes),
            _ => results.OrderByDescending(r => r.ModifiedUtc)
        }).Take(250).ToList();
    }

    private static void ScanDirectorySafe(
        string dir,
        string q,
        string typeFilter,
        DateTime cutoff,
        IReadOnlyList<string> excluded,
        int depth,
        int maxDepth,
        List<DesktopSearchResultItem> results,
        CancellationToken ct)
    {
        if (ct.IsCancellationRequested || results.Count >= 350 || IsPathExcluded(dir, excluded)) return;

        try
        {
            if (typeFilter is "All" or "Folders")
            {
                foreach (var sub in Directory.EnumerateDirectories(dir))
                {
                    if (ct.IsCancellationRequested || results.Count >= 350) break;
                    if (IsPathExcluded(sub, excluded)) continue;

                    var dInfo = new DirectoryInfo(sub);
                    if ((string.IsNullOrEmpty(q) || dInfo.Name.Contains(q, StringComparison.OrdinalIgnoreCase)) && dInfo.LastWriteTimeUtc >= cutoff)
                    {
                        results.Add(new DesktopSearchResultItem
                        {
                            Title = dInfo.Name,
                            FullPathOrUri = dInfo.FullName,
                            Category = "Folder",
                            ModifiedUtc = dInfo.LastWriteTimeUtc
                        });
                    }
                    if (depth < maxDepth)
                        ScanDirectorySafe(sub, q, typeFilter, cutoff, excluded, depth + 1, maxDepth, results, ct);
                }
            }

            if (typeFilter != "Folders")
            {
                foreach (var file in Directory.EnumerateFiles(dir))
                {
                    if (ct.IsCancellationRequested || results.Count >= 350) break;
                    var fi = new FileInfo(file);
                    if (fi.LastWriteTimeUtc < cutoff) continue;
                    if (!string.IsNullOrEmpty(q) && !fi.Name.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;

                    var cat = ClassifyFile(fi.Extension);
                    bool match = typeFilter switch
                    {
                        "All" => true,
                        "Documents" => cat is "Documents" or "PDF",
                        "PDF" => cat == "PDF",
                        "Images" => cat == "Image",
                        "Videos" => cat == "Video",
                        _ => true
                    };
                    if (!match) continue;

                    results.Add(new DesktopSearchResultItem
                    {
                        Title = fi.Name,
                        FullPathOrUri = fi.FullName,
                        Category = cat,
                        SizeBytes = fi.Length,
                        ModifiedUtc = fi.LastWriteTimeUtc
                    });
                }
            }
        }
        catch { }
    }

    public static bool IsPathExcluded(string path, IReadOnlyList<string> excluded)
        => excluded.Any(e => !string.IsNullOrWhiteSpace(e) &&
            path.TrimEnd('\\').StartsWith(e.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));

    private static string ClassifyFile(string ext) => ext.ToLowerInvariant() switch
    {
        ".pdf" => "PDF",
        ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp" or ".svg" => "Image",
        ".mp4" or ".mkv" or ".mov" or ".avi" or ".webm" or ".wmv" => "Video",
        ".doc" or ".docx" or ".txt" or ".md" or ".xlsx" or ".csv" or ".pptx" or ".rtf" => "Documents",
        _ => "File"
    };
}

public sealed partial class DesktopSearchViewModel : ObservableObject
{
    private readonly DesktopSearchService _service;
    private CancellationTokenSource? _cts;

    public ObservableCollection<DesktopSearchResultItem> Results { get; } = new();
    public ObservableCollection<string> ExcludedFolders { get; } = new();

    public IReadOnlyList<string> TypeFilters { get; } = ["All", "Documents", "PDF", "Images", "Videos", "Folders", "Notes", "Bookmarks", "Apps"];
    public IReadOnlyList<string> DateFilters { get; } = ["Any", "Today", "This Week", "This Month"];
    public IReadOnlyList<string> SortOptions { get; } = ["Modified", "Name", "Size"];

    [ObservableProperty] private string _query = string.Empty;
    [ObservableProperty] private string _selectedTypeFilter = "All";
    [ObservableProperty] private string _selectedDateFilter = "Any";
    [ObservableProperty] private string _selectedSortBy = "Modified";
    [ObservableProperty] private string _folderScope = string.Empty;
    [ObservableProperty] private DesktopSearchResultItem? _selectedResult;
    [ObservableProperty] private string _previewText = string.Empty;
    [ObservableProperty] private ImageSource? _previewImage;
    [ObservableProperty] private string _statusText = "Search Documents, PDFs, Images, Videos, Downloads, Notes, Bookmarks & Apps.";

    public DesktopSearchViewModel(DesktopSearchService service)
    {
        _service = service;
    }

    partial void OnQueryChanged(string value) => _ = SearchAsync();
    partial void OnSelectedTypeFilterChanged(string value) => _ = SearchAsync();
    partial void OnSelectedDateFilterChanged(string value) => _ = SearchAsync();
    partial void OnSelectedSortByChanged(string value) => _ = SearchAsync();
    partial void OnFolderScopeChanged(string value) => _ = SearchAsync();
    partial void OnSelectedResultChanged(DesktopSearchResultItem? value) => LoadPreview(value);

    public async Task LoadAsync()
    {
        ExcludedFolders.Clear();
        foreach (var ex in await _service.GetExcludedFoldersAsync())
            ExcludedFolders.Add(ex);
        await SearchAsync();
    }

    [RelayCommand]
    public async Task SearchAsync()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        try
        {
            var items = await _service.SearchAsync(Query, SelectedTypeFilter, SelectedDateFilter, FolderScope, SelectedSortBy, ct);
            if (ct.IsCancellationRequested) return;
            Results.Clear();
            foreach (var r in items) Results.Add(r);
            StatusText = $"Found {Results.Count} result(s). Excluded folders: {ExcludedFolders.Count}.";
        }
        catch (OperationCanceledException) { }
    }

    [RelayCommand]
    public void OpenSelected(DesktopSearchResultItem? item)
    {
        var target = item ?? SelectedResult;
        if (target == null) return;
        if (target.Category == "Note")
        {
            StatusText = $"Note preview loaded: {target.Title}";
            return;
        }
        WindowsControlService.LaunchItem(target.FullPathOrUri);
    }

    [RelayCommand]
    public void OpenContainingFolder(DesktopSearchResultItem? item)
    {
        var target = item ?? SelectedResult;
        if (target == null || target.Category is "Note" or "Bookmark") return;
        if (File.Exists(target.FullPathOrUri))
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{target.FullPathOrUri}\"");
        else if (Directory.Exists(target.FullPathOrUri))
            System.Diagnostics.Process.Start("explorer.exe", $"\"{target.FullPathOrUri}\"");
    }

    [RelayCommand]
    public void CopyPath(DesktopSearchResultItem? item)
    {
        var target = item ?? SelectedResult;
        if (target == null) return;
        try
        {
            System.Windows.Clipboard.SetText(target.FullPathOrUri);
            StatusText = $"Copied path: {target.FullPathOrUri}";
        }
        catch { }
    }

    public async Task AddExclusionAsync(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        await _service.AddExcludedFolderAsync(folder);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task RemoveExclusionAsync(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        await _service.RemoveExcludedFolderAsync(folder);
        await LoadAsync();
    }

    private void LoadPreview(DesktopSearchResultItem? item)
    {
        PreviewImage = null;
        PreviewText = string.Empty;
        if (item == null) return;

        if (item.Category == "Image" && File.Exists(item.FullPathOrUri))
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.DecodePixelWidth = 340;
                bi.UriSource = new Uri(item.FullPathOrUri);
                bi.EndInit();
                bi.Freeze();
                PreviewImage = bi;
            }
            catch { }
        }
        else if (item.Category == "Documents" && File.Exists(item.FullPathOrUri))
        {
            var ext = Path.GetExtension(item.FullPathOrUri).ToLowerInvariant();
            if (ext is ".txt" or ".md" or ".csv" or ".json" or ".log")
            {
                try
                {
                    var text = File.ReadAllText(item.FullPathOrUri);
                    PreviewText = text.Length > 2000 ? text[..2000] + "\n..." : text;
                }
                catch { }
            }
        }

        if (string.IsNullOrEmpty(PreviewText))
            PreviewText = $"{item.Title}\nCategory: {item.Category}\nSize: {item.FormattedSize}\nLocation: {item.FullPathOrUri}\nModified: {item.ModifiedUtc.ToLocalTime():g}";
    }
}
