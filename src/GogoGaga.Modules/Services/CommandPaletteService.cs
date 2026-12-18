using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Configuration;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Core.Utilities;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.Services;

public enum CommandItemKind
{
    Command,
    Calculator,
    Application,
    Feature,
    WindowsSetting,
    Note,
    Bookmark,
    FileOrFolder
}

public sealed class CommandPaletteItem
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public string Icon { get; init; } = "⌘";
    public CommandItemKind Kind { get; init; }
    public string ExecuteKey { get; init; } = string.Empty;
    public string Payload { get; init; } = string.Empty;
    public bool IsFavorite { get; set; }
    public int Score { get; set; }
}

internal sealed class PalettePrefsData
{
    public List<string> RecentKeys { get; set; } = new();
    public List<string> FavoriteKeys { get; set; } = new();
}

public sealed class CommandPaletteService
{
    private readonly IStorageRepository _repository;
    private readonly IActivityBus _activityBus;
    private readonly INotificationService _notifications;
    private readonly WindowsAudioService _audio;
    private readonly SystemMonitorService _sysMon;
    private readonly string _prefsPath;

    private IReadOnlyList<AppShortcutItem>? _cachedStartApps;
    private PalettePrefsData _prefs = new();

    public Action<string>? NavigateFeature { get; set; }
    public Action<int>? StartQuickTimerMinutes { get; set; }

    private static readonly (string Name, string Route, string Keywords)[] BuiltInFeatures =
    [
        ("Overview", "Overview", "home dashboard summary"),
        ("Notch Studio", "Notch Studio", "island shape visibility edge light"),
        ("Mascot Studio", "Mascot Studio", "eyes companion animation preset"),
        ("Mini Widgets", "Mini Widgets", "widgets island layout"),
        ("Focus Radar", "Focus Radar", "pomodoro productivity focus app usage"),
        ("System Monitor", "System Monitor", "cpu memory ram disk wifi battery top process"),
        ("Notifications Center", "Notifications", "alerts dnd history notifications"),
        ("Clipboard Manager", "Clipboard", "copy paste clipboard history"),
        ("Notes & Checklists", "Notes", "notes todo checklist"),
        ("Links & Search", "Links & Search", "bookmarks web search"),
        ("File Shelf", "File Shelf", "park drop files shelf"),
        ("GogoGaga Drop", "GogoGaga Drop", "qr phone wifi transfer share"),
        ("Music Player", "Music Player", "audio mp3 song playlist"),
        ("Weather & Converter", "Weather & Converter", "forecast temperature currency unit"),
        ("Calculator & Timer", "Calculator & Timer", "math timer stopwatch"),
        ("Calendar & Reminders", "Calendar", "events dates schedule"),
        ("Capture & System", "Capture & System", "screenshot screen record settings"),
        ("Developer Utilities", "Developer Utilities", "json base64 uuid hash qr"),
        ("Files, Apps & Extras", "Files, Apps & Extras", "apps launcher world clock tts"),
        ("Settings & Studio", "Settings", "theme accent hotkey settings")
    ];

    private static readonly (string Title, string Page, string Subtitle)[] WinSettingsPages =
    [
        ("Windows Wi-Fi Settings", "wifi", "ms-settings:network-wifi"),
        ("Windows Bluetooth Settings", "bluetooth", "ms-settings:bluetooth"),
        ("Windows Display Settings", "display", "ms-settings:display"),
        ("Windows Sound Settings", "sound", "ms-settings:sound"),
        ("Windows Battery Settings", "battery", "ms-settings:batterysaver"),
        ("Windows Storage Settings", "storage", "ms-settings:storagesense"),
        ("Windows Personalization", "personalization", "ms-settings:personalization"),
        ("Windows Installed Apps", "apps", "ms-settings:appsfeatures")
    ];

    public CommandPaletteService(
        IStorageRepository repository,
        IActivityBus activityBus,
        INotificationService notifications,
        WindowsAudioService audio,
        SystemMonitorService sysMon)
    {
        _repository = repository;
        _activityBus = activityBus;
        _notifications = notifications;
        _audio = audio;
        _sysMon = sysMon;
        _prefsPath = Path.Combine(AppPaths.DataRoot, "palette-prefs.json");
        LoadPrefs();
    }

    public IReadOnlyList<string> FavoriteKeys => _prefs.FavoriteKeys;
    public IReadOnlyList<string> RecentKeys => _prefs.RecentKeys;

    public async Task<IReadOnlyList<CommandPaletteItem>> SearchAsync(string query, CancellationToken ct = default)
    {
        var q = query?.Trim() ?? string.Empty;
        var results = new List<CommandPaletteItem>();

        if (string.IsNullOrEmpty(q))
        {
            return BuildDefaultSuggestions();
        }

        // 1. Live math evaluation
        if (LooksLikeMath(q))
        {
            var eval = ScientificCalculatorEngine.Evaluate(q);
            if (eval.Success)
            {
                results.Add(new CommandPaletteItem
                {
                    Title = $"= {eval.Display}",
                    Subtitle = $"Copy calculation result ({q})",
                    Icon = "∑",
                    Kind = CommandItemKind.Calculator,
                    ExecuteKey = $"calc:{eval.Display}",
                    Payload = eval.Display,
                    Score = 200
                });
            }
        }

        // 2. Smart natural commands
        AddSmartCommandMatches(q, results);

        // 3. Built-in GogoGaga features
        foreach (var (name, route, kw) in BuiltInFeatures)
        {
            if (name.Contains(q, StringComparison.OrdinalIgnoreCase) || kw.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(new CommandPaletteItem
                {
                    Title = $"Open {name}",
                    Subtitle = "GogoGaga Module",
                    Icon = "◈",
                    Kind = CommandItemKind.Feature,
                    ExecuteKey = $"feature:{route}",
                    Payload = route,
                    Score = name.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 140 : 100
                });
            }
        }

        // 4. Windows Settings
        foreach (var (title, page, sub) in WinSettingsPages)
        {
            if (title.Contains(q, StringComparison.OrdinalIgnoreCase) || page.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(new CommandPaletteItem
                {
                    Title = title,
                    Subtitle = sub,
                    Icon = "⚙",
                    Kind = CommandItemKind.WindowsSetting,
                    ExecuteKey = $"winset:{page}",
                    Payload = page,
                    Score = 95
                });
            }
        }

        // 5. Installed apps & custom shortcuts
        _cachedStartApps ??= await Task.Run(WindowsControlService.ScanInstalledStartMenuApps, ct);
        var shortcuts = await _repository.GetAppShortcutsAsync();
        foreach (var app in shortcuts.Concat(_cachedStartApps))
        {
            if (app.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(new CommandPaletteItem
                {
                    Title = app.Name,
                    Subtitle = "Launch Application",
                    Icon = "▶",
                    Kind = CommandItemKind.Application,
                    ExecuteKey = $"app:{app.ExecutablePath}",
                    Payload = app.ExecutablePath,
                    Score = app.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 150 : 110
                });
            }
        }

        // 6. Notes
        var notes = (await _repository.GetNotesAsync())
            .Where(n => n.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        n.Content.Contains(q, StringComparison.OrdinalIgnoreCase));
        foreach (var n in notes.Take(5))
        {
            results.Add(new CommandPaletteItem
            {
                Title = n.Title,
                Subtitle = "Note • Open in Notes Manager",
                Icon = "✎",
                Kind = CommandItemKind.Note,
                ExecuteKey = $"noteview:{n.Id}",
                Payload = n.Id,
                Score = 90
            });
        }

        // 7. Bookmarks
        var bookmarks = (await _repository.GetBookmarksAsync())
            .Where(b => b.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        b.Url.Contains(q, StringComparison.OrdinalIgnoreCase));
        foreach (var b in bookmarks.Take(5))
        {
            results.Add(new CommandPaletteItem
            {
                Title = b.Title,
                Subtitle = b.Url,
                Icon = "⌘",
                Kind = CommandItemKind.Bookmark,
                ExecuteKey = $"url:{b.Url}",
                Payload = b.Url,
                Score = 92
            });
        }

        // 8. Local user files/folders (Downloads, Documents, Desktop), respecting exclusions
        var cleanQ = q.StartsWith("search ", StringComparison.OrdinalIgnoreCase) ? q[7..].Trim() : q;
        if (cleanQ.Length >= 2)
        {
            var excluded = await _repository.GetSearchExcludedFoldersAsync();
            var files = await Task.Run(() => FindMatchingLocalEntries(cleanQ, excluded, 8, ct), ct);
            results.AddRange(files);
        }

        foreach (var item in results)
        {
            item.IsFavorite = _prefs.FavoriteKeys.Contains(item.ExecuteKey);
            if (item.IsFavorite) item.Score += 35;
        }

        return results
            .GroupBy(r => r.ExecuteKey, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.Score).First())
            .OrderByDescending(r => r.Score)
            .Take(18)
            .ToList();
    }

    private IReadOnlyList<CommandPaletteItem> BuildDefaultSuggestions()
    {
        var defaults = new List<CommandPaletteItem>
        {
            new() { Title = "cpu status", Subtitle = "Inspect live CPU & top processes", Icon = "▤", Kind = CommandItemKind.Command, ExecuteKey = "cmd:cpu", Payload = "cpu", Score = 120 },
            new() { Title = "battery status", Subtitle = "Check battery level & power mode", Icon = "⚡", Kind = CommandItemKind.Command, ExecuteKey = "cmd:battery", Payload = "battery", Score = 115 },
            new() { Title = "open downloads", Subtitle = "Open Windows Downloads folder", Icon = "📁", Kind = CommandItemKind.Command, ExecuteKey = "cmd:downloads", Payload = "downloads", Score = 110 },
            new() { Title = "timer 25 minutes", Subtitle = "Start a 25-minute countdown timer", Icon = "⏱", Kind = CommandItemKind.Command, ExecuteKey = "cmd:timer:25", Payload = "25", Score = 105 },
            new() { Title = "Open System Monitor", Subtitle = "Live 60s CPU/RAM/Disk/Wi-Fi graphs", Icon = "▤", Kind = CommandItemKind.Feature, ExecuteKey = "feature:System Monitor", Payload = "System Monitor", Score = 95 },
            new() { Title = "Open Mascot Studio", Subtitle = "Customize 14 animated eyes & expressions", Icon = "◉", Kind = CommandItemKind.Feature, ExecuteKey = "feature:Mascot Studio", Payload = "Mascot Studio", Score = 90 }
        };

        foreach (var d in defaults)
            d.IsFavorite = _prefs.FavoriteKeys.Contains(d.ExecuteKey);

        return defaults.OrderByDescending(d => d.IsFavorite).ThenByDescending(d => d.Score).ToList();
    }

    private static void AddSmartCommandMatches(string q, List<CommandPaletteItem> results)
    {
        var lower = q.ToLowerInvariant();

        if (lower.StartsWith("open ") && q.Length > 5)
        {
            var target = q[5..].Trim();
            if (target.Equals("downloads", StringComparison.OrdinalIgnoreCase))
            {
                results.Add(new CommandPaletteItem
                {
                    Title = "Open Downloads Folder",
                    Subtitle = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\Downloads",
                    Icon = "📁",
                    Kind = CommandItemKind.Command,
                    ExecuteKey = "cmd:downloads",
                    Payload = "downloads",
                    Score = 185
                });
            }
            else if (target.Equals("calculator", StringComparison.OrdinalIgnoreCase))
            {
                results.Add(new CommandPaletteItem
                {
                    Title = "Open Windows Calculator",
                    Subtitle = "Launch calc.exe",
                    Icon = "∑",
                    Kind = CommandItemKind.Application,
                    ExecuteKey = "app:calc.exe",
                    Payload = "calc.exe",
                    Score = 185
                });
            }
        }

        if (lower.StartsWith("note ") && q.Length > 5)
        {
            var text = q[5..].Trim();
            results.Add(new CommandPaletteItem
            {
                Title = $"Quick Note: \"{text}\"",
                Subtitle = "Create and save a new note immediately",
                Icon = "✎",
                Kind = CommandItemKind.Command,
                ExecuteKey = $"cmd:note:{text}",
                Payload = text,
                Score = 190
            });
        }

        if (lower.StartsWith("timer "))
        {
            var digits = new string(lower.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var mins) && mins > 0 && mins <= 240)
            {
                results.Add(new CommandPaletteItem
                {
                    Title = $"Start {mins}-minute Timer",
                    Subtitle = "Starts countdown timer & opens island activity",
                    Icon = "⏱",
                    Kind = CommandItemKind.Command,
                    ExecuteKey = $"cmd:timer:{mins}",
                    Payload = mins.ToString(),
                    Score = 195
                });
            }
        }

        if (lower.StartsWith("volume "))
        {
            var digits = new string(lower.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var vol))
            {
                var clamped = Math.Clamp(vol, 0, 100);
                results.Add(new CommandPaletteItem
                {
                    Title = $"Set Master Volume to {clamped}%",
                    Subtitle = "Adjusts real Windows output audio level",
                    Icon = "🔊",
                    Kind = CommandItemKind.Command,
                    ExecuteKey = $"cmd:volume:{clamped}",
                    Payload = clamped.ToString(),
                    Score = 195
                });
            }
        }

        if (lower.StartsWith("search github ") && q.Length > 14)
        {
            var term = q[14..].Trim();
            results.Add(new CommandPaletteItem
            {
                Title = $"Search GitHub for \"{term}\"",
                Subtitle = "Opens GitHub search in default browser",
                Icon = "⌘",
                Kind = CommandItemKind.Command,
                ExecuteKey = $"cmd:github:{term}",
                Payload = term,
                Score = 188
            });
        }
        else if (lower.StartsWith("search ") && q.Length > 7)
        {
            var term = q[7..].Trim();
            results.Add(new CommandPaletteItem
            {
                Title = $"Web Search: \"{term}\"",
                Subtitle = "Search on Google in default browser",
                Icon = "🌐",
                Kind = CommandItemKind.Command,
                ExecuteKey = $"cmd:google:{term}",
                Payload = term,
                Score = 160
            });
        }

        if ("cpu status".Contains(lower, StringComparison.OrdinalIgnoreCase) || lower == "cpu")
        {
            results.Add(new CommandPaletteItem
            {
                Title = "Check Live CPU Status",
                Subtitle = "Reads live CPU percentage and updates island",
                Icon = "▤",
                Kind = CommandItemKind.Command,
                ExecuteKey = "cmd:cpu",
                Payload = "cpu",
                Score = 180
            });
        }

        if ("battery status".Contains(lower, StringComparison.OrdinalIgnoreCase) || lower == "battery")
        {
            results.Add(new CommandPaletteItem
            {
                Title = "Check Battery Status",
                Subtitle = "Reads current battery percentage & charging status",
                Icon = "⚡",
                Kind = CommandItemKind.Command,
                ExecuteKey = "cmd:battery",
                Payload = "battery",
                Score = 180
            });
        }
    }

    public async Task<string> ExecuteAsync(CommandPaletteItem item)
    {
        RecordRecent(item.ExecuteKey);
        _activityBus.Publish(new AppActivityEvent("Command Palette", item.Title, MascotExpression.Thinking, 1200));

        switch (item.Kind)
        {
            case CommandItemKind.Calculator:
                System.Windows.Clipboard.SetText(item.Payload);
                return $"Copied {item.Payload} to clipboard";

            case CommandItemKind.Feature:
                NavigateFeature?.Invoke(item.Payload);
                return $"Opened {item.Payload}";

            case CommandItemKind.Note:
                NavigateFeature?.Invoke("Notes");
                return "Opened Notes Manager";

            case CommandItemKind.WindowsSetting:
                WindowsControlService.OpenWindowsSettings(item.Payload);
                return $"Opened Windows {item.Payload} settings";

            case CommandItemKind.Application:
                WindowsControlService.LaunchItem(item.Payload);
                return $"Launched {item.Title}";

            case CommandItemKind.Bookmark:
                WindowsControlService.LaunchItem(item.Payload);
                return $"Opened {item.Payload}";

            case CommandItemKind.FileOrFolder:
                WindowsControlService.LaunchItem(item.Payload);
                return $"Opened {Path.GetFileName(item.Payload)}";

            case CommandItemKind.Command:
                return await ExecuteBuiltInCommandAsync(item);

            default:
                return "Done";
        }
    }

    private async Task<string> ExecuteBuiltInCommandAsync(CommandPaletteItem item)
    {
        if (item.ExecuteKey == "cmd:downloads")
        {
            var dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (Directory.Exists(dl)) WindowsControlService.LaunchItem(dl);
            return "Opened Downloads";
        }

        if (item.ExecuteKey.StartsWith("cmd:note:", StringComparison.Ordinal))
        {
            await _repository.UpsertNoteAsync(new NoteItem
            {
                Title = item.Payload.Length > 36 ? item.Payload[..36] + "..." : item.Payload,
                Content = item.Payload,
                Category = "Quick Palette",
                UpdatedAtUtc = DateTime.UtcNow
            });
            await _notifications.PushAsync("Note Saved", item.Payload, NotificationCategory.Task);
            return "Saved quick note";
        }

        if (item.ExecuteKey.StartsWith("cmd:timer:", StringComparison.Ordinal) && int.TryParse(item.Payload, out var mins))
        {
            StartQuickTimerMinutes?.Invoke(mins);
            NavigateFeature?.Invoke("Calculator & Timer");
            return $"Started {mins}m timer";
        }

        if (item.ExecuteKey.StartsWith("cmd:volume:", StringComparison.Ordinal) && int.TryParse(item.Payload, out var vol))
        {
            _audio.SetMasterVolume(vol);
            _activityBus.Publish(new AppActivityEvent("Audio", $"Volume {vol}%", MascotExpression.MusicListening, 1800));
            return $"Volume set to {vol}%";
        }

        if (item.ExecuteKey.StartsWith("cmd:github:", StringComparison.Ordinal))
        {
            WindowsControlService.LaunchItem("https://github.com/search?q=" + Uri.EscapeDataString(item.Payload));
            return "Opened GitHub search";
        }

        if (item.ExecuteKey.StartsWith("cmd:google:", StringComparison.Ordinal))
        {
            WindowsControlService.LaunchItem("https://www.google.com/search?q=" + Uri.EscapeDataString(item.Payload));
            return "Opened web search";
        }

        if (item.ExecuteKey == "cmd:cpu")
        {
            var snap = _sysMon.CaptureSnapshot();
            var msg = $"CPU: {snap.CpuPercent:F1}% | RAM: {snap.RamPercent:F1}% ({snap.RamUsedGb:F1}/{snap.RamTotalGb:F1} GB)";
            await _notifications.PushAsync("CPU & Memory Status", msg, NotificationCategory.Performance);
            return msg;
        }

        if (item.ExecuteKey == "cmd:battery")
        {
            var snap = _sysMon.CaptureSnapshot();
            var msg = snap.HasBattery
                ? $"Battery: {snap.BatteryPercent}% ({snap.BatteryStatusText})"
                : "No battery detected (Desktop AC Power)";
            await _notifications.PushAsync("Battery Status", msg, NotificationCategory.Battery);
            return msg;
        }

        return "Executed";
    }

    public void ToggleFavorite(CommandPaletteItem item)
    {
        if (_prefs.FavoriteKeys.Contains(item.ExecuteKey))
            _prefs.FavoriteKeys.Remove(item.ExecuteKey);
        else
            _prefs.FavoriteKeys.Add(item.ExecuteKey);
        item.IsFavorite = _prefs.FavoriteKeys.Contains(item.ExecuteKey);
        SavePrefs();
    }

    private void RecordRecent(string executeKey)
    {
        _prefs.RecentKeys.Remove(executeKey);
        _prefs.RecentKeys.Insert(0, executeKey);
        if (_prefs.RecentKeys.Count > 15) _prefs.RecentKeys.RemoveRange(15, _prefs.RecentKeys.Count - 15);
        SavePrefs();
    }

    private static List<CommandPaletteItem> FindMatchingLocalEntries(
        string query,
        IReadOnlyList<string> excludedFolders,
        int maxCount,
        CancellationToken ct)
    {
        var list = new List<CommandPaletteItem>();
        var roots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };

        foreach (var root in roots)
        {
            if (ct.IsCancellationRequested) break;
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            if (IsExcluded(root, excludedFolders)) continue;

            try
            {
                foreach (var dir in Directory.EnumerateDirectories(root))
                {
                    if (ct.IsCancellationRequested || list.Count >= maxCount) break;
                    if (IsExcluded(dir, excludedFolders)) continue;
                    var name = Path.GetFileName(dir);
                    if (name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        list.Add(new CommandPaletteItem
                        {
                            Title = name,
                            Subtitle = dir,
                            Icon = "📁",
                            Kind = CommandItemKind.FileOrFolder,
                            ExecuteKey = $"path:{dir}",
                            Payload = dir,
                            Score = 88
                        });
                    }
                }

                foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.TopDirectoryOnly))
                {
                    if (ct.IsCancellationRequested || list.Count >= maxCount) break;
                    var name = Path.GetFileName(file);
                    if (name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        list.Add(new CommandPaletteItem
                        {
                            Title = name,
                            Subtitle = file,
                            Icon = "📄",
                            Kind = CommandItemKind.FileOrFolder,
                            ExecuteKey = $"path:{file}",
                            Payload = file,
                            Score = 86
                        });
                    }
                }
            }
            catch { }
        }

        return list;
    }

    private static bool IsExcluded(string path, IReadOnlyList<string> excluded)
        => excluded.Any(e => path.StartsWith(e, StringComparison.OrdinalIgnoreCase));

    private static bool LooksLikeMath(string q)
        => q.Any(char.IsDigit) && (q.Contains('+') || q.Contains('-') || q.Contains('*') || q.Contains('/') || q.Contains('^') || q.Contains('('));

    private void LoadPrefs()
    {
        try
        {
            if (File.Exists(_prefsPath))
            {
                var loaded = JsonSerializer.Deserialize<PalettePrefsData>(File.ReadAllText(_prefsPath));
                if (loaded != null) _prefs = loaded;
            }
        }
        catch { }
    }

    private void SavePrefs()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_prefsPath)!);
            File.WriteAllText(_prefsPath, JsonSerializer.Serialize(_prefs));
        }
        catch { }
    }
}

public sealed partial class CommandPaletteViewModel : ObservableObject
{
    private readonly CommandPaletteService _service;
    private CancellationTokenSource? _searchCts;

    public ObservableCollection<CommandPaletteItem> Results { get; } = new();

    [ObservableProperty] private string _query = string.Empty;
    [ObservableProperty] private CommandPaletteItem? _selectedItem;
    [ObservableProperty] private string _statusFeedback = "Type a command, app, note, file, or math expression (Ctrl+Space)";

    public event EventHandler? RequestClose;

    public CommandPaletteViewModel(CommandPaletteService service)
    {
        _service = service;
    }

    partial void OnQueryChanged(string value) => _ = RefreshResultsAsync();

    public async Task RefreshResultsAsync()
    {
        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        var ct = _searchCts.Token;

        try
        {
            var list = await _service.SearchAsync(Query, ct);
            if (ct.IsCancellationRequested) return;
            Results.Clear();
            foreach (var r in list) Results.Add(r);
            SelectedItem = Results.FirstOrDefault();
        }
        catch (OperationCanceledException) { }
    }

    [RelayCommand]
    public async Task ExecuteSelectedAsync()
    {
        var item = SelectedItem ?? Results.FirstOrDefault();
        if (item == null) return;
        StatusFeedback = await _service.ExecuteAsync(item);
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public async Task ToggleFavoriteAsync(CommandPaletteItem? item)
    {
        if (item == null) return;
        _service.ToggleFavorite(item);
        await RefreshResultsAsync();
    }
}
