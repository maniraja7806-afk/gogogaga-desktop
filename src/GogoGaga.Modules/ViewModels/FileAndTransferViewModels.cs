using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Core.Utilities;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.FileTransfer.Services;
using GogoGaga.Modules.Services;
using GogoGaga.Windows.Interop;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.ViewModels;

public sealed class FileShelfEntryViewModel
{
    public FileShelfItem Model { get; init; } = new();
    public string FormattedSize => DeveloperToolsEngine.FormatBytes(Model.FileSizeBytes);
    public ImageSource? Icon { get; init; }
    public bool IsExpired => Model.ExpiresAtUtc.HasValue && Model.ExpiresAtUtc.Value <= DateTime.UtcNow;
    public bool IsExpiringSoon => Model.ExpiresAtUtc.HasValue && !IsExpired && (Model.ExpiresAtUtc.Value - DateTime.UtcNow).TotalHours <= 2.0;
    public string ExpirationBadge
    {
        get
        {
            if (Model.ExpirationPolicy == FileExpirationPolicy.Never || !Model.ExpiresAtUtc.HasValue)
                return "Persistent";
            var rem = Model.ExpiresAtUtc.Value - DateTime.UtcNow;
            if (rem <= TimeSpan.Zero) return "Expired";
            return rem.TotalHours >= 24 ? $"Exp {rem.TotalDays:F1}d" : $"Exp {Math.Max(1, (int)rem.TotalMinutes)}m";
        }
    }
}

public sealed partial class FileShelfViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private readonly IActivityBus _activityBus;
    private readonly GogoDropServer? _dropServer;
    private List<FileShelfEntryViewModel> _allItems = new();

    public ObservableCollection<FileShelfEntryViewModel> Items { get; } = new();
    public ObservableCollection<string> Collections { get; } = new(["All", "General", "Work", "Media", "Temp"]);
    public ObservableCollection<string> AssignableCollections { get; } = new(["General", "Work", "Media", "Temp"]);
    public IReadOnlyList<FileExpirationPolicy> ExpirationPolicies { get; } = Enum.GetValues<FileExpirationPolicy>();

    [ObservableProperty] private FileShelfEntryViewModel? _selectedItem;
    [ObservableProperty] private string _previewText = string.Empty;
    [ObservableProperty] private ImageSource? _previewImage;
    [ObservableProperty] private string _statusMessage = "Drag & drop files here or onto the floating island to park them.";
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _selectedCollectionFilter = "All";
    [ObservableProperty] private string _targetCollection = "General";
    [ObservableProperty] private string _newCollectionName = string.Empty;
    [ObservableProperty] private FileExpirationPolicy _selectedExpirationPolicy = FileExpirationPolicy.Never;
    [ObservableProperty] private int _customExpirationHours = 12;
    [ObservableProperty] private int _expiringSoonCount;
    [ObservableProperty] private int _expiredCount;

    public event EventHandler? OpenDropRequested;

    public FileShelfViewModel(IStorageRepository repository, IActivityBus activityBus, GogoDropServer? dropServer = null)
    {
        _repository = repository;
        _activityBus = activityBus;
        _dropServer = dropServer;
    }

    partial void OnSelectedItemChanged(FileShelfEntryViewModel? value)
    {
        LoadPreview(value);
        if (value != null)
        {
            TargetCollection = string.IsNullOrWhiteSpace(value.Model.CollectionName) ? "General" : value.Model.CollectionName;
            SelectedExpirationPolicy = value.Model.ExpirationPolicy;
        }
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();
    partial void OnSelectedCollectionFilterChanged(string value) => ApplyFilter();

    public async Task LoadAsync()
    {
        var items = await _repository.GetFileShelfItemsAsync();
        _allItems.Clear();

        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.CollectionName))
            {
                if (!Collections.Contains(item.CollectionName)) Collections.Add(item.CollectionName);
                if (!AssignableCollections.Contains(item.CollectionName)) AssignableCollections.Add(item.CollectionName);
            }

            _allItems.Add(new FileShelfEntryViewModel
            {
                Model = item,
                Icon = DesktopWindowHelper.ExtractFileIcon(item.FilePath)
            });
        }

        ExpiringSoonCount = _allItems.Count(i => i.IsExpiringSoon);
        ExpiredCount = _allItems.Count(i => i.IsExpired);
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        Items.Clear();
        var q = SearchQuery?.Trim() ?? string.Empty;
        foreach (var entry in _allItems)
        {
            if (SelectedCollectionFilter != "All" &&
                !string.Equals(entry.Model.CollectionName, SelectedCollectionFilter, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!string.IsNullOrEmpty(q) &&
                !entry.Model.FileName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !entry.Model.CollectionName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !entry.Model.Extension.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;

            Items.Add(entry);
        }
    }

    public async Task AddFilesAsync(IEnumerable<string> paths)
    {
        int added = 0;
        var col = string.IsNullOrWhiteSpace(TargetCollection) ? "General" : TargetCollection.Trim();
        var expUtc = ComputeExpirationUtc(SelectedExpirationPolicy, CustomExpirationHours);

        foreach (var p in paths)
        {
            if (!File.Exists(p)) continue;
            var fi = new FileInfo(p);
            var model = new FileShelfItem
            {
                FilePath = fi.FullName,
                FileName = fi.Name,
                Extension = fi.Extension.ToLowerInvariant(),
                FileSizeBytes = fi.Length,
                IsMissing = false,
                AddedAtUtc = DateTime.UtcNow,
                CollectionName = col,
                ExpirationPolicy = SelectedExpirationPolicy,
                ExpiresAtUtc = expUtc
            };
            await _repository.UpsertFileShelfItemAsync(model);
            await _repository.UpdateFileShelfMetadataAsync(model.Id, col, SelectedExpirationPolicy, expUtc);
            added++;
        }

        if (added > 0)
        {
            _activityBus.Publish(new AppActivityEvent("File Shelf", $"Parked {added} file(s) in {col}", MascotExpression.Happy, 1800));
            StatusMessage = $"Parked {added} file(s) into '{col}'. Original files stay untouched on disk.";
            await LoadAsync();
        }
    }

    [RelayCommand]
    public void CreateCollection()
    {
        var name = NewCollectionName?.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;
        if (!Collections.Contains(name)) Collections.Add(name);
        if (!AssignableCollections.Contains(name)) AssignableCollections.Add(name);
        TargetCollection = name;
        SelectedCollectionFilter = "All";
        NewCollectionName = string.Empty;
        StatusMessage = $"Collection '{name}' ready.";
    }

    [RelayCommand]
    public async Task ApplyMetadataToSelectedAsync()
    {
        if (SelectedItem == null) return;
        var col = string.IsNullOrWhiteSpace(TargetCollection) ? "General" : TargetCollection.Trim();
        var expUtc = ComputeExpirationUtc(SelectedExpirationPolicy, CustomExpirationHours);
        SelectedItem.Model.CollectionName = col;
        SelectedItem.Model.ExpirationPolicy = SelectedExpirationPolicy;
        SelectedItem.Model.ExpiresAtUtc = expUtc;
        await _repository.UpdateFileShelfMetadataAsync(SelectedItem.Model.Id, col, SelectedExpirationPolicy, expUtc);
        StatusMessage = $"Updated '{SelectedItem.Model.FileName}' -> {col} ({SelectedExpirationPolicy}).";
        await LoadAsync();
    }

    [RelayCommand]
    public async Task RemoveExpiredEntriesAsync()
    {
        var expired = _allItems.Where(i => i.IsExpired).ToList();
        foreach (var e in expired)
            await _repository.DeleteFileShelfItemAsync(e.Model.Id);
        StatusMessage = expired.Count > 0
            ? $"Removed {expired.Count} expired shelf entry/entries (original disk files untouched)."
            : "No expired shelf entries found.";
        await LoadAsync();
    }

    [RelayCommand]
    public async Task RestoreCheckSelectedAsync()
    {
        if (SelectedItem == null) return;
        if (File.Exists(SelectedItem.Model.FilePath))
        {
            StatusMessage = $"Original file verified at: {SelectedItem.Model.FilePath}";
            OpenContainingFolder(SelectedItem);
        }
        else
        {
            SelectedItem.Model.IsMissing = true;
            await _repository.UpsertFileShelfItemAsync(SelectedItem.Model);
            StatusMessage = $"Warning: Original file no longer exists at {SelectedItem.Model.FilePath}";
            await LoadAsync();
        }
    }

    [RelayCommand]
    public async Task SendSelectedToPhoneAsync()
    {
        if (SelectedItem == null || SelectedItem.Model.IsMissing || !File.Exists(SelectedItem.Model.FilePath))
        {
            StatusMessage = "Select an existing file first to share via GogoGaga Drop.";
            return;
        }
        if (_dropServer == null)
        {
            StatusMessage = "GogoGaga Drop service is unavailable.";
            return;
        }

        _dropServer.AddSharedFile(SelectedItem.Model.FilePath);
        if (!_dropServer.IsRunning)
            await _dropServer.StartSessionAsync(30);

        StatusMessage = $"Shared '{SelectedItem.Model.FileName}' via GogoGaga Drop ({_dropServer.ShareUrl})";
        _activityBus.Publish(new AppActivityEvent("Drop", $"Sharing {SelectedItem.Model.FileName}", MascotExpression.Excited, 2200));
        OpenDropRequested?.Invoke(this, EventArgs.Empty);
    }

    public static DateTime? ComputeExpirationUtc(FileExpirationPolicy policy, int customHours = 12) => policy switch
    {
        FileExpirationPolicy.OneHour => DateTime.UtcNow.AddHours(1),
        FileExpirationPolicy.SixHours => DateTime.UtcNow.AddHours(6),
        FileExpirationPolicy.TwentyFourHours => DateTime.UtcNow.AddHours(24),
        FileExpirationPolicy.SevenDays => DateTime.UtcNow.AddDays(7),
        FileExpirationPolicy.Custom => DateTime.UtcNow.AddHours(Math.Clamp(customHours, 1, 720)),
        _ => null
    };

    [RelayCommand]
    public async Task RemoveItemAsync(FileShelfEntryViewModel? vm)
    {
        var target = vm ?? SelectedItem;
        if (target == null) return;
        await _repository.DeleteFileShelfItemAsync(target.Model.Id);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task ClearAllAsync()
    {
        await _repository.ClearFileShelfAsync();
        PreviewImage = null;
        PreviewText = string.Empty;
        StatusMessage = "Cleared shelf entries (original files on disk were not deleted).";
        await LoadAsync();
    }

    [RelayCommand]
    public void OpenContainingFolder(FileShelfEntryViewModel? vm)
    {
        var target = vm ?? SelectedItem;
        if (target == null || target.Model.IsMissing) return;
        System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{target.Model.FilePath}\"");
    }

    public async Task CopyOrMoveSelectedToFolderAsync(string destinationFolder, bool move)
    {
        if (SelectedItem == null || SelectedItem.Model.IsMissing || !Directory.Exists(destinationFolder)) return;
        var src = SelectedItem.Model.FilePath;
        var dest = Path.Combine(destinationFolder, SelectedItem.Model.FileName);
        if (string.Equals(src, dest, StringComparison.OrdinalIgnoreCase)) return;

        if (move)
        {
            File.Move(src, dest, overwrite: false);
            await _repository.DeleteFileShelfItemAsync(SelectedItem.Model.Id);
            await AddFilesAsync([dest]);
            StatusMessage = $"Moved to {destinationFolder}";
        }
        else
        {
            File.Copy(src, dest, overwrite: false);
            StatusMessage = $"Copied to {destinationFolder}";
        }
    }

    private void LoadPreview(FileShelfEntryViewModel? vm)
    {
        PreviewImage = null;
        PreviewText = string.Empty;
        if (vm == null) return;

        if (vm.Model.IsMissing || !File.Exists(vm.Model.FilePath))
        {
            PreviewText = "Warning: Source file is missing or was moved.";
            return;
        }

        var ext = vm.Model.Extension.ToLowerInvariant();
        if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp")
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.DecodePixelWidth = 360;
                bi.UriSource = new Uri(vm.Model.FilePath);
                bi.EndInit();
                bi.Freeze();
                PreviewImage = bi;
            }
            catch { }
        }
        else if (ext is ".txt" or ".md" or ".json" or ".xml" or ".csv" or ".cs" or ".log" or ".yaml" or ".yml")
        {
            try
            {
                var content = File.ReadAllText(vm.Model.FilePath);
                PreviewText = content.Length > 2500 ? content[..2500] + "\n..." : content;
            }
            catch { }
        }
        else
        {
            PreviewText = $"{vm.Model.FileName}\nCollection: {vm.Model.CollectionName}\nExpiration: {vm.ExpirationBadge}\nSize: {vm.FormattedSize}\nPath: {vm.Model.FilePath}";
        }
    }
}

public sealed partial class DropViewModel : ObservableObject
{
    private readonly GogoDropServer _server;
    private readonly IStorageRepository _repository;

    public ObservableCollection<SharedDropFile> SharedFiles { get; } = new();
    public ObservableCollection<ActiveTransferProgress> ActiveTransfers { get; } = new();
    public ObservableCollection<TransferRecord> History { get; } = new();

    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private string _shareUrl = string.Empty;
    [ObservableProperty] private ImageSource? _qrCodeImage;
    [ObservableProperty] private int _sessionMinutes = 30;
    [ObservableProperty] private int _maxFileSizeMb = 500;
    [ObservableProperty] private string _statusText = "Server stopped. Start a session to generate a QR code.";

    public DropViewModel(GogoDropServer server, IStorageRepository repository)
    {
        _server = server;
        _repository = repository;
        _server.StateChanged += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(RefreshFromServerAsync);
        _server.TransferUpdated += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(RefreshFromServerAsync);
    }

    public async Task LoadAsync()
    {
        await RefreshFromServerAsync();
    }

    [RelayCommand]
    public async Task StartStopSessionAsync()
    {
        if (_server.IsRunning)
        {
            await _server.StopSessionAsync();
            StatusText = "Sharing stopped immediately.";
        }
        else
        {
            _server.MaxFileSizeBytes = Math.Clamp(MaxFileSizeMb, 1, 2048) * 1024L * 1024L;
            await _server.StartSessionAsync(SessionMinutes);
            StatusText = $"Active until {_server.ExpiresAtUtc?.ToLocalTime():HH:mm}";
        }
        await RefreshFromServerAsync();
    }

    public void AddSharedFiles(IEnumerable<string> paths)
    {
        foreach (var p in paths) _server.AddSharedFile(p);
    }

    [RelayCommand]
    public void RemoveSharedFile(SharedDropFile? f)
    {
        if (f != null) _server.RemoveSharedFile(f.Id);
    }

    [RelayCommand]
    public void CancelTransfer(ActiveTransferProgress? t)
    {
        if (t != null) _server.CancelTransfer(t.Id);
    }

    [RelayCommand]
    public void RetryFailedTransfer(ActiveTransferProgress? t)
    {
        if (t == null) return;
        if (t.Direction == TransferDirection.Download && File.Exists(t.LocalPath))
        {
            _server.AddSharedFile(t.LocalPath);
            StatusText = $"Re-queued '{t.FileName}' for mobile download.";
        }
        else
        {
            StatusText = $"Ready to retry '{t.FileName}' from mobile browser.";
        }
    }

    [RelayCommand]
    public void OpenInboxFolder()
    {
        Directory.CreateDirectory(_server.InboxDirectory);
        WindowsControlService.LaunchItem(_server.InboxDirectory);
    }

    private async Task RefreshFromServerAsync()
    {
        IsRunning = _server.IsRunning;
        ShareUrl = _server.ShareUrl;
        QrCodeImage = _server.IsRunning ? QrCodeUtility.BytesToBitmapImage(_server.GetSessionQrCodePng()) : null;

        SharedFiles.Clear();
        foreach (var f in _server.SharedFiles) SharedFiles.Add(f);

        ActiveTransfers.Clear();
        foreach (var t in _server.ActiveTransfers) ActiveTransfers.Add(t);

        var hist = await _repository.GetTransferHistoryAsync(40);
        History.Clear();
        foreach (var h in hist) History.Add(h);
    }
}

public sealed partial class FileUtilitiesViewModel : ObservableObject
{
    public ObservableCollection<FileShelfItem> SearchResults { get; } = new();
    public ObservableCollection<FileShelfItem> RecentFiles { get; } = new();

    [ObservableProperty] private string _searchDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    [ObservableProperty] private string _searchPattern = "*";
    [ObservableProperty] private string _selectedFilePath = string.Empty;
    [ObservableProperty] private string _fileInfoSummary = string.Empty;
    [ObservableProperty] private string _expectedHash = string.Empty;
    [ObservableProperty] private string _computedHash = string.Empty;
    [ObservableProperty] private string _hashVerificationStatus = string.Empty;
    [ObservableProperty] private string _selectedAlgorithm = "SHA256";

    public IReadOnlyList<string> HashAlgorithms { get; } = ["MD5", "SHA1", "SHA256", "SHA512"];

    [RelayCommand]
    public async Task SearchFilesAsync()
    {
        SearchResults.Clear();
        if (!Directory.Exists(SearchDirectory)) return;

        var query = string.IsNullOrWhiteSpace(SearchPattern) ? "*" : SearchPattern.Trim();
        var found = await Task.Run(() =>
        {
            var list = new List<FileShelfItem>();
            try
            {
                foreach (var file in Directory.EnumerateFiles(SearchDirectory, query.Contains('*') ? query : $"*{query}*",
                    new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true }))
                {
                    var fi = new FileInfo(file);
                    list.Add(new FileShelfItem
                    {
                        FilePath = fi.FullName,
                        FileName = fi.Name,
                        Extension = fi.Extension,
                        FileSizeBytes = fi.Length
                    });
                    if (list.Count >= 120) break;
                }
            }
            catch { }
            return list;
        });

        foreach (var item in found) SearchResults.Add(item);
    }

    [RelayCommand]
    public void LoadRecentWindowsFiles()
    {
        RecentFiles.Clear();
        var recentDir = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
        if (!Directory.Exists(recentDir)) return;

        foreach (var lnk in Directory.EnumerateFiles(recentDir, "*.lnk")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Take(35))
        {
            var fi = new FileInfo(lnk);
            RecentFiles.Add(new FileShelfItem
            {
                FilePath = fi.FullName,
                FileName = Path.GetFileNameWithoutExtension(fi.Name),
                Extension = fi.Extension,
                FileSizeBytes = fi.Length,
                AddedAtUtc = fi.LastWriteTimeUtc
            });
        }
    }

    [RelayCommand]
    public async Task InspectAndHashFileAsync()
    {
        if (!File.Exists(SelectedFilePath))
        {
            FileInfoSummary = Directory.Exists(SelectedFilePath)
                ? await ComputeFolderSummaryAsync(SelectedFilePath)
                : "Select a valid file or folder.";
            return;
        }

        var fi = new FileInfo(SelectedFilePath);
        FileInfoSummary = $"Name: {fi.Name}\nExtension: {fi.Extension} ({DescribeExtension(fi.Extension)})\n" +
                          $"Size: {DeveloperToolsEngine.FormatBytes(fi.Length)} ({fi.Length:N0} bytes)\n" +
                          $"Modified: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}";

        ComputedHash = await DeveloperToolsEngine.ComputeFileHashAsync(fi.FullName, SelectedAlgorithm);
        if (!string.IsNullOrWhiteSpace(ExpectedHash))
        {
            bool match = string.Equals(ComputedHash, ExpectedHash.Trim(), StringComparison.OrdinalIgnoreCase);
            HashVerificationStatus = match ? "MATCH: Checksum verified." : "MISMATCH: Checksums differ!";
        }
        else
        {
            HashVerificationStatus = $"{SelectedAlgorithm} hash computed.";
        }
    }

    private static Task<string> ComputeFolderSummaryAsync(string folder) => Task.Run(() =>
    {
        long total = 0;
        int count = 0;
        foreach (var f in Directory.EnumerateFiles(folder, "*", new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true }))
        {
            try { total += new FileInfo(f).Length; count++; } catch { }
        }
        return $"Folder: {folder}\nFiles: {count:N0}\nTotal Size: {DeveloperToolsEngine.FormatBytes(total)}";
    });

    [RelayCommand]
    public void CopySelectedPath()
    {
        if (!string.IsNullOrWhiteSpace(SelectedFilePath))
            System.Windows.Clipboard.SetText(SelectedFilePath);
    }

    [RelayCommand]
    public void OpenContainingFolder()
    {
        if (File.Exists(SelectedFilePath))
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{SelectedFilePath}\"");
        else if (Directory.Exists(SelectedFilePath))
            WindowsControlService.LaunchItem(SelectedFilePath);
    }

    private static string DescribeExtension(string ext) => ext.ToLowerInvariant() switch
    {
        ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" => "Image Document",
        ".mp3" or ".wav" or ".flac" or ".m4a" => "Audio File",
        ".mp4" or ".mkv" or ".avi" or ".webm" => "Video File",
        ".pdf" => "Portable Document Format",
        ".zip" or ".7z" or ".rar" => "Compressed Archive",
        ".cs" or ".py" or ".js" or ".ts" or ".json" => "Source / Data File",
        ".exe" or ".msi" => "Windows Executable / Installer",
        _ => "Standard File"
    };
}
