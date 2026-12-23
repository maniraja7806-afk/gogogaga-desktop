using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Core.Utilities;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.ViewModels;

public sealed partial class ClipboardViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly ClipboardMonitorService _monitor;

    private List<ClipboardEntry> _all = new();
    public ObservableCollection<ClipboardEntry> Entries { get; } = new();

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _selectedCategory = "All";
    [ObservableProperty] private bool _monitoringEnabled = true;
    [ObservableProperty] private bool _excludeSensitive = true;
    [ObservableProperty] private ClipboardEntry? _selectedEntry;
    [ObservableProperty] private string _clipboardStatusMessage = string.Empty;

    public IReadOnlyList<string> Categories { get; } = ["All", "Text", "Rich Text", "Links", "Snippet", "Images", "Files"];

    public ClipboardViewModel(IStorageRepository repository, ISettingsService settings, ClipboardMonitorService monitor)
    {
        _repository = repository;
        _settings = settings;
        _monitor = monitor;
        _monitor.EntryCaptured += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(LoadAsync);
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();
    partial void OnSelectedCategoryChanged(string value) => ApplyFilter();

    public async Task LoadAsync()
    {
        MonitoringEnabled = _settings.Current.ClipboardMonitoringEnabled;
        ExcludeSensitive = _settings.Current.ExcludeSensitiveClipboard;
        _all = (await _repository.GetClipboardEntriesAsync(_settings.Current.ClipboardHistoryLimit)).ToList();
        ApplyFilter();
    }

    public async Task HighlightLatestAsync()
    {
        SelectedCategory = "All";
        SearchQuery = string.Empty;
        await LoadAsync();
        if (!string.IsNullOrEmpty(_monitor.LastCapturedEntryId))
            SelectedEntry = Entries.FirstOrDefault(e => e.Id == _monitor.LastCapturedEntryId) ?? Entries.FirstOrDefault();
        else
            SelectedEntry = Entries.FirstOrDefault();
    }

    private void ApplyFilter()
    {
        Entries.Clear();
        var filtered = _all.Where(e =>
            (SelectedCategory == "All" || string.Equals(e.Category, SelectedCategory, StringComparison.OrdinalIgnoreCase)) &&
            (string.IsNullOrWhiteSpace(SearchQuery) ||
             e.PreviewText.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ||
             e.Content.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase)));

        foreach (var item in filtered) Entries.Add(item);
    }

    [RelayCommand]
    public async Task CopyEntryAsync(ClipboardEntry? entry)
    {
        if (entry == null) return;
        _monitor.SuppressNextCapture();
        if (entry.EntryType == ClipboardEntryType.Image && !string.IsNullOrEmpty(entry.ImagePath) && File.Exists(entry.ImagePath))
        {
            var img = new System.Windows.Media.Imaging.BitmapImage(new Uri(entry.ImagePath));
            System.Windows.Clipboard.SetImage(img);
        }
        else if (entry.EntryType == ClipboardEntryType.Files)
        {
            var sc = new System.Collections.Specialized.StringCollection();
            foreach (var path in entry.Content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (File.Exists(path) || Directory.Exists(path))
                    sc.Add(path);
            }
            if (sc.Count > 0)
                System.Windows.Clipboard.SetFileDropList(sc);
            else
                System.Windows.Clipboard.SetText(entry.Content);
        }
        else
        {
            System.Windows.Clipboard.SetText(entry.Content);
        }
        ClipboardStatusMessage = "Copied to clipboard.";
        await Task.CompletedTask;
    }

    [RelayCommand]
    public void OpenContainingFolder(ClipboardEntry? entry)
    {
        if (entry == null) return;
        string? target = entry.EntryType == ClipboardEntryType.Image
            ? entry.ImagePath
            : entry.Content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();

        if (string.IsNullOrWhiteSpace(target)) return;
        try
        {
            if (File.Exists(target))
                System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{target}\"");
            else if (Directory.Exists(target))
                System.Diagnostics.Process.Start("explorer.exe", $"\"{target}\"");
        }
        catch { }
    }

    [RelayCommand]
    public async Task TogglePinAsync(ClipboardEntry? entry)
    {
        if (entry == null) return;
        entry.IsPinned = !entry.IsPinned;
        await _repository.UpsertClipboardEntryAsync(entry);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task DeleteEntryAsync(ClipboardEntry? entry)
    {
        if (entry == null) return;
        await _repository.DeleteClipboardEntryAsync(entry.Id);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task ClearUnpinnedAsync()
    {
        await _repository.ClearClipboardAsync(keepPinned: true);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task SavePrivacyOptionsAsync()
    {
        var prof = _settings.Current.Clone();
        prof.ClipboardMonitoringEnabled = MonitoringEnabled;
        prof.ExcludeSensitiveClipboard = ExcludeSensitive;
        await _settings.SaveAsync(prof);
    }
}

public sealed partial class NotesViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private readonly IActivityBus _activityBus;
    private List<NoteItem> _all = new();
    private CancellationTokenSource? _autosaveCts;

    public ObservableCollection<NoteItem> Notes { get; } = new();
    public ObservableCollection<ChecklistRow> ChecklistRows { get; } = new();

    [ObservableProperty] private NoteItem? _selectedNote;
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _quickNoteInput = string.Empty;
    [ObservableProperty] private string _newChecklistText = string.Empty;
    [ObservableProperty] private string _autosaveStatus = "Saved";

    public IReadOnlyList<string> NoteColors { get; } =
    [
        "#1E293B", "#312E81", "#1E3A8A", "#064E3B", "#78350F", "#701A75", "#7F1D1D"
    ];

    public NotesViewModel(IStorageRepository repository, IActivityBus activityBus)
    {
        _repository = repository;
        _activityBus = activityBus;
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    partial void OnSelectedNoteChanged(NoteItem? value)
    {
        ChecklistRows.Clear();
        if (value == null) return;
        try
        {
            var rows = JsonSerializer.Deserialize<List<ChecklistRow>>(value.ChecklistJson) ?? [];
            foreach (var r in rows) ChecklistRows.Add(r);
        }
        catch { }
    }

    public async Task LoadAsync()
    {
        _all = (await _repository.GetNotesAsync()).ToList();
        ApplyFilter();
        if (SelectedNote == null && Notes.Count > 0)
            SelectedNote = Notes[0];
    }

    private void ApplyFilter()
    {
        var currentId = SelectedNote?.Id;
        Notes.Clear();
        foreach (var n in _all.Where(n =>
            string.IsNullOrWhiteSpace(SearchQuery) ||
            n.Title.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ||
            n.Content.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ||
            n.Category.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase)))
        {
            Notes.Add(n);
        }
        if (currentId != null)
            SelectedNote = Notes.FirstOrDefault(n => n.Id == currentId) ?? Notes.FirstOrDefault();
    }

    [RelayCommand]
    public async Task CreateNoteAsync()
    {
        var n = new NoteItem { Title = "New Note", Category = "General", ColorHex = "#1E293B" };
        await _repository.UpsertNoteAsync(n);
        await LoadAsync();
        SelectedNote = Notes.FirstOrDefault(x => x.Id == n.Id);
    }

    [RelayCommand]
    public async Task SaveQuickNoteAsync()
    {
        if (string.IsNullOrWhiteSpace(QuickNoteInput)) return;
        var text = QuickNoteInput.Trim();
        var n = new NoteItem
        {
            Title = text.Length > 36 ? text[..36] + "..." : text,
            Content = text,
            Category = "Quick Note",
            ColorHex = "#312E81"
        };
        await _repository.UpsertNoteAsync(n);
        QuickNoteInput = string.Empty;
        _activityBus.Publish(new AppActivityEvent("Notes", "Quick note saved", MascotExpression.Happy, 1800));
        await LoadAsync();
    }

    public void NotifyContentEdited()
    {
        if (SelectedNote == null) return;
        AutosaveStatus = "Saving...";
        _autosaveCts?.Cancel();
        _autosaveCts = new CancellationTokenSource();
        var token = _autosaveCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(380, token);
                await SaveSelectedNoteAsync();
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    [RelayCommand]
    public async Task SaveSelectedNoteAsync()
    {
        if (SelectedNote == null) return;
        SelectedNote.ChecklistJson = JsonSerializer.Serialize(ChecklistRows.ToList());
        SelectedNote.UpdatedAtUtc = DateTime.UtcNow;
        await _repository.UpsertNoteAsync(SelectedNote);
        AutosaveStatus = $"Saved {DateTime.Now:HH:mm:ss}";
    }

    [RelayCommand]
    public async Task AddChecklistRowAsync()
    {
        if (SelectedNote == null || string.IsNullOrWhiteSpace(NewChecklistText)) return;
        SelectedNote.IsChecklist = true;
        ChecklistRows.Add(new ChecklistRow { Text = NewChecklistText.Trim(), IsChecked = false });
        NewChecklistText = string.Empty;
        await SaveSelectedNoteAsync();
    }

    [RelayCommand]
    public async Task RemoveChecklistRowAsync(ChecklistRow? row)
    {
        if (row == null) return;
        ChecklistRows.Remove(row);
        await SaveSelectedNoteAsync();
    }

    [RelayCommand]
    public async Task TogglePinAsync(NoteItem? note)
    {
        if (note == null) return;
        note.IsPinned = !note.IsPinned;
        await _repository.UpsertNoteAsync(note);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task SetNoteColorAsync(string colorHex)
    {
        if (SelectedNote == null) return;
        SelectedNote.ColorHex = colorHex;
        await SaveSelectedNoteAsync();
        await LoadAsync();
    }

    [RelayCommand]
    public async Task DeleteNoteAsync(NoteItem? note)
    {
        var target = note ?? SelectedNote;
        if (target == null) return;
        await _repository.DeleteNoteAsync(target.Id);
        SelectedNote = null;
        await LoadAsync();
    }
}

public sealed partial class LinksSearchViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private List<BookmarkItem> _allBookmarks = new();

    public ObservableCollection<BookmarkItem> Bookmarks { get; } = new();
    public ObservableCollection<SearchEngineItem> SearchEngines { get; } = new();

    [ObservableProperty] private string _bookmarkSearch = string.Empty;
    [ObservableProperty] private string _newTitle = string.Empty;
    [ObservableProperty] private string _newUrl = string.Empty;
    [ObservableProperty] private string _newFolder = "General";
    [ObservableProperty] private string _webQuery = string.Empty;
    [ObservableProperty] private SearchEngineItem? _selectedEngine;
    [ObservableProperty] private string _customEngineName = string.Empty;
    [ObservableProperty] private string _customEngineUrlTemplate = string.Empty;

    public LinksSearchViewModel(IStorageRepository repository) => _repository = repository;

    partial void OnBookmarkSearchChanged(string value) => FilterBookmarks();

    public async Task LoadAsync()
    {
        _allBookmarks = (await _repository.GetBookmarksAsync()).ToList();
        FilterBookmarks();

        var engines = await _repository.GetSearchEnginesAsync();
        SearchEngines.Clear();
        foreach (var e in engines) SearchEngines.Add(e);
        SelectedEngine ??= SearchEngines.FirstOrDefault();
    }

    private void FilterBookmarks()
    {
        Bookmarks.Clear();
        foreach (var b in _allBookmarks.Where(b =>
            string.IsNullOrWhiteSpace(BookmarkSearch) ||
            b.Title.Contains(BookmarkSearch, StringComparison.OrdinalIgnoreCase) ||
            b.Url.Contains(BookmarkSearch, StringComparison.OrdinalIgnoreCase) ||
            b.Folder.Contains(BookmarkSearch, StringComparison.OrdinalIgnoreCase)))
        {
            Bookmarks.Add(b);
        }
    }

    [RelayCommand]
    public async Task AddBookmarkAsync()
    {
        if (string.IsNullOrWhiteSpace(NewTitle) || string.IsNullOrWhiteSpace(NewUrl)) return;
        var url = NewUrl.Trim();
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "https://" + url;

        await _repository.UpsertBookmarkAsync(new BookmarkItem
        {
            Title = NewTitle.Trim(),
            Url = url,
            Folder = string.IsNullOrWhiteSpace(NewFolder) ? "General" : NewFolder.Trim()
        });
        NewTitle = string.Empty;
        NewUrl = string.Empty;
        await LoadAsync();
    }

    [RelayCommand]
    public void OpenBookmark(BookmarkItem? item)
    {
        if (item == null) return;
        WindowsControlService.LaunchItem(item.Url);
    }

    [RelayCommand]
    public async Task DeleteBookmarkAsync(BookmarkItem? item)
    {
        if (item == null) return;
        await _repository.DeleteBookmarkAsync(item.Id);
        await LoadAsync();
    }

    [RelayCommand]
    public void ExecuteWebSearch()
    {
        if (string.IsNullOrWhiteSpace(WebQuery) || SelectedEngine == null) return;
        var url = SelectedEngine.UrlTemplate.Replace("{query}", Uri.EscapeDataString(WebQuery.Trim()));
        WindowsControlService.LaunchItem(url);
    }

    [RelayCommand]
    public async Task AddCustomSearchEngineAsync()
    {
        if (string.IsNullOrWhiteSpace(CustomEngineName) || string.IsNullOrWhiteSpace(CustomEngineUrlTemplate)) return;
        var tpl = CustomEngineUrlTemplate.Trim();
        if (!tpl.Contains("{query}")) tpl += "{query}";
        await _repository.UpsertSearchEngineAsync(new SearchEngineItem
        {
            Name = CustomEngineName.Trim(),
            UrlTemplate = tpl,
            Keyword = CustomEngineName.Trim().ToLowerInvariant()[..Math.Min(3, CustomEngineName.Trim().Length)],
            IsBuiltIn = false
        });
        CustomEngineName = string.Empty;
        CustomEngineUrlTemplate = string.Empty;
        await LoadAsync();
    }
}

public sealed partial class CalculatorViewModel : ObservableObject
{
    private readonly IActivityBus _activityBus;

    public ObservableCollection<string> History { get; } = new();

    [ObservableProperty] private string _expression = string.Empty;
    [ObservableProperty] private string _displayResult = "0";
    [ObservableProperty] private bool _isScientificMode = true;
    [ObservableProperty] private bool _useDegrees = true;
    [ObservableProperty] private string _errorText = string.Empty;

    public CalculatorViewModel(IActivityBus activityBus) => _activityBus = activityBus;

    [RelayCommand]
    public void AppendToken(string token)
    {
        ErrorText = string.Empty;
        Expression += token;
    }

    [RelayCommand]
    public void Backspace()
    {
        if (!string.IsNullOrEmpty(Expression))
            Expression = Expression[..^1];
    }

    [RelayCommand]
    public void Clear()
    {
        Expression = string.Empty;
        DisplayResult = "0";
        ErrorText = string.Empty;
    }

    [RelayCommand]
    public void Evaluate()
    {
        _activityBus.Publish(new AppActivityEvent("Calculator", "Calculating", MascotExpression.Thinking, 900));
        var (ok, _, display, err) = ScientificCalculatorEngine.Evaluate(Expression, UseDegrees);
        if (ok)
        {
            DisplayResult = display;
            ErrorText = string.Empty;
            History.Insert(0, $"{Expression} = {display}");
            if (History.Count > 50) History.RemoveAt(History.Count - 1);
        }
        else
        {
            ErrorText = err ?? "Invalid expression";
        }
    }

    [RelayCommand]
    public void CopyResult()
    {
        if (!string.IsNullOrEmpty(DisplayResult))
            System.Windows.Clipboard.SetText(DisplayResult);
    }

    [RelayCommand]
    public void ClearHistory() => History.Clear();
}

public sealed partial class TimerProductivityViewModel : ObservableObject, IDisposable
{
    private readonly IStorageRepository _repository;
    private readonly INotificationService _notifications;
    private readonly IActivityBus _activityBus;
    private readonly ISettingsService? _settings;
    private readonly System.Timers.Timer _tickTimer;

    private TimeSpan _countdownRemaining = TimeSpan.FromMinutes(25);
    private TimeSpan _stopwatchElapsed = TimeSpan.Zero;
    private DateTime _lastTickUtc;

    public ObservableCollection<string> Laps { get; } = new();
    public ObservableCollection<TimerSessionRecord> Sessions { get; } = new();

    [ObservableProperty] private string _activeMode = "Pomodoro"; // Countdown, Stopwatch, Pomodoro
    [ObservableProperty] private string _displayTime = "25:00";
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private int _countdownMinutes = 10;
    [ObservableProperty] private int _focusMinutes = 25;
    [ObservableProperty] private int _breakMinutes = 5;
    [ObservableProperty] private bool _isBreakPhase;
    [ObservableProperty] private string _sessionLabel = "Focus Session";

    public TimerProductivityViewModel(
        IStorageRepository repository,
        INotificationService notifications,
        IActivityBus activityBus,
        ISettingsService? settings = null)
    {
        _repository = repository;
        _notifications = notifications;
        _activityBus = activityBus;
        _settings = settings;

        _tickTimer = new System.Timers.Timer(250);
        _tickTimer.Elapsed += (_, _) => OnTick();
    }

    public async Task LoadAsync()
    {
        var list = await _repository.GetTimerSessionsAsync(30);
        Sessions.Clear();
        foreach (var s in list) Sessions.Add(s);
        Reset();
    }

    [RelayCommand]
    public void SelectMode(string mode)
    {
        ActiveMode = mode;
        IsRunning = false;
        _tickTimer.Stop();
        Reset();
    }

    [RelayCommand]
    public void StartPause()
    {
        if (IsRunning)
        {
            IsRunning = false;
            _tickTimer.Stop();
        }
        else
        {
            _lastTickUtc = DateTime.UtcNow;
            IsRunning = true;
            _tickTimer.Start();
            _activityBus.Publish(new AppActivityEvent("Timer", $"Started {ActiveMode}", MascotExpression.Focused, 1800));
        }
    }

    [RelayCommand]
    public void Reset()
    {
        IsRunning = false;
        _tickTimer.Stop();
        IsBreakPhase = false;

        if (ActiveMode == "Stopwatch")
        {
            _stopwatchElapsed = TimeSpan.Zero;
            Laps.Clear();
            DisplayTime = "00:00.0";
        }
        else if (ActiveMode == "Countdown")
        {
            _countdownRemaining = TimeSpan.FromMinutes(Math.Clamp(CountdownMinutes, 1, 240));
            DisplayTime = FormatMinSec(_countdownRemaining);
        }
        else
        {
            _countdownRemaining = TimeSpan.FromMinutes(Math.Clamp(FocusMinutes, 1, 180));
            SessionLabel = "Focus Session";
            DisplayTime = FormatMinSec(_countdownRemaining);
        }
    }

    [RelayCommand]
    public void RecordLap()
    {
        if (ActiveMode == "Stopwatch")
            Laps.Insert(0, $"Lap {Laps.Count + 1}: {DisplayTime}");
    }

    private void OnTick()
    {
        var now = DateTime.UtcNow;
        var delta = now - _lastTickUtc;
        _lastTickUtc = now;

        System.Windows.Application.Current?.Dispatcher.InvokeAsync(async () =>
        {
            if (ActiveMode == "Stopwatch")
            {
                _stopwatchElapsed += delta;
                DisplayTime = $"{(int)_stopwatchElapsed.TotalMinutes:00}:{_stopwatchElapsed.Seconds:00}.{_stopwatchElapsed.Milliseconds / 100}";
            }
            else
            {
                _countdownRemaining -= delta;
                if (_countdownRemaining <= TimeSpan.Zero)
                {
                    _countdownRemaining = TimeSpan.Zero;
                    DisplayTime = "00:00";
                    await HandleTimerCompletedAsync();
                }
                else
                {
                    DisplayTime = FormatMinSec(_countdownRemaining);
                }
            }
        });
    }

    private async Task HandleTimerCompletedAsync()
    {
        IsRunning = false;
        _tickTimer.Stop();
        if (_settings?.Current.NotificationSoundEnabled ?? true)
        {
            System.Media.SystemSounds.Exclamation.Play();
        }

        var durationSecs = ActiveMode == "Countdown"
            ? CountdownMinutes * 60
            : (IsBreakPhase ? BreakMinutes : FocusMinutes) * 60;

        var rec = new TimerSessionRecord
        {
            Mode = ActiveMode,
            Label = SessionLabel,
            DurationSeconds = durationSecs,
            Completed = true,
            CompletedAtUtc = DateTime.UtcNow
        };
        await _repository.AddTimerSessionAsync(rec);
        Sessions.Insert(0, rec);

        if (ActiveMode == "Pomodoro" && !IsBreakPhase)
        {
            await _notifications.PushAsync("Focus Complete", $"Great work! Time for a {BreakMinutes}-minute break.", NotificationCategory.Timer);
            IsBreakPhase = true;
            SessionLabel = "Break Time";
            _countdownRemaining = TimeSpan.FromMinutes(Math.Clamp(BreakMinutes, 1, 60));
            DisplayTime = FormatMinSec(_countdownRemaining);
        }
        else
        {
            await _notifications.PushAsync($"{ActiveMode} Complete", $"{SessionLabel} has finished.", NotificationCategory.Timer);
            IsBreakPhase = false;
            SessionLabel = "Focus Session";
        }

        _activityBus.Publish(new AppActivityEvent("Timer", "Completed", MascotExpression.Happy, 3000));
    }

    private static string FormatMinSec(TimeSpan ts)
        => ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}"
            : $"{(int)ts.TotalMinutes:00}:{ts.Seconds:00}";

    public void Dispose() => _tickTimer.Dispose();
}

public sealed partial class CalendarViewModel : ObservableObject, IDisposable
{
    private readonly IStorageRepository _repository;
    private readonly INotificationService _notifications;
    private readonly System.Timers.Timer _reminderCheckTimer;
    private List<CalendarEventItem> _allEvents = new();

    public ObservableCollection<CalendarEventItem> SelectedDayEvents { get; } = new();
    public ObservableCollection<CalendarEventItem> UpcomingEvents { get; } = new();

    [ObservableProperty] private DateTime _selectedDate = DateTime.Today;
    [ObservableProperty] private string _newTitle = string.Empty;
    [ObservableProperty] private string _newDescription = string.Empty;
    [ObservableProperty] private string _newTimeText = "09:00";
    [ObservableProperty] private ReminderRecurrence _newRecurrence = ReminderRecurrence.None;
    [ObservableProperty] private int _reminderMinutesBefore = 10;

    public IReadOnlyList<ReminderRecurrence> Recurrences { get; } = Enum.GetValues<ReminderRecurrence>();

    public CalendarViewModel(IStorageRepository repository, INotificationService notifications)
    {
        _repository = repository;
        _notifications = notifications;
        _reminderCheckTimer = new System.Timers.Timer(30_000);
        _reminderCheckTimer.Elapsed += async (_, _) => await CheckDueRemindersAsync();
        _reminderCheckTimer.Start();
    }

    partial void OnSelectedDateChanged(DateTime value) => RefreshDayViews();

    public async Task LoadAsync()
    {
        _allEvents = (await _repository.GetCalendarEventsAsync()).ToList();
        RefreshDayViews();
    }

    private void RefreshDayViews()
    {
        SelectedDayEvents.Clear();
        UpcomingEvents.Clear();

        foreach (var ev in _allEvents.Where(e => OccursOnDate(e, SelectedDate)))
            SelectedDayEvents.Add(ev);

        foreach (var ev in _allEvents.Where(e => e.StartTimeLocal >= DateTime.Now.AddHours(-1)).Take(15))
            UpcomingEvents.Add(ev);
    }

    private static bool OccursOnDate(CalendarEventItem ev, DateTime date)
    {
        if (ev.StartTimeLocal.Date == date.Date) return true;
        if (date.Date < ev.StartTimeLocal.Date) return false;
        return ev.Recurrence switch
        {
            ReminderRecurrence.Daily => true,
            ReminderRecurrence.Weekly => ev.StartTimeLocal.DayOfWeek == date.DayOfWeek,
            ReminderRecurrence.Monthly => ev.StartTimeLocal.Day == date.Day,
            _ => false
        };
    }

    [RelayCommand]
    public async Task AddEventAsync()
    {
        if (string.IsNullOrWhiteSpace(NewTitle)) return;
        TimeSpan.TryParse(NewTimeText, out var time);
        var start = SelectedDate.Date + time;

        var ev = new CalendarEventItem
        {
            Title = NewTitle.Trim(),
            Description = NewDescription.Trim(),
            StartTimeLocal = start,
            EndTimeLocal = start.AddHours(1),
            Recurrence = NewRecurrence,
            ReminderMinutesBefore = Math.Clamp(ReminderMinutesBefore, 0, 1440)
        };
        await _repository.UpsertCalendarEventAsync(ev);
        NewTitle = string.Empty;
        NewDescription = string.Empty;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task DeleteEventAsync(CalendarEventItem? ev)
    {
        if (ev == null) return;
        await _repository.DeleteCalendarEventAsync(ev.Id);
        await LoadAsync();
    }

    private async Task CheckDueRemindersAsync()
    {
        var now = DateTime.Now;
        foreach (var ev in _allEvents.Where(e => !e.ReminderFired))
        {
            var triggerAt = ev.StartTimeLocal.AddMinutes(-ev.ReminderMinutesBefore);
            if (now >= triggerAt && now <= ev.StartTimeLocal.AddMinutes(5))
            {
                ev.ReminderFired = true;
                await _repository.UpsertCalendarEventAsync(ev);
                await _notifications.PushAsync("Upcoming Event", $"{ev.Title} at {ev.StartTimeLocal:HH:mm}", NotificationCategory.Reminder);
            }
        }
    }

    public void Dispose() => _reminderCheckTimer.Dispose();
}
