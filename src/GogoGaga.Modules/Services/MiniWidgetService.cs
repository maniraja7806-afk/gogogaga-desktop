using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Data.Seed;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.Modules.Services;

public sealed record MiniWidgetLiveTile(
    MiniWidgetType WidgetType,
    string Title,
    string PrimaryValue,
    string SecondaryValue,
    string SizeMode,
    string TargetRoute);

public sealed class MiniWidgetService
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly SystemMonitorDashboardViewModel _sysMon;
    private readonly WeatherViewModel _weather;
    private readonly MusicPlayerViewModel _music;
    private readonly TimerProductivityViewModel _timer;
    private readonly CalendarViewModel _calendar;
    private readonly NotesViewModel _notes;
    private readonly ClipboardViewModel _clipboard;
    private readonly WorldClockViewModel _worldClock;

    public event EventHandler? WidgetsUpdated;

    public MiniWidgetService(
        IStorageRepository repository,
        ISettingsService settings,
        SystemMonitorDashboardViewModel sysMon,
        WeatherViewModel weather,
        MusicPlayerViewModel music,
        TimerProductivityViewModel timer,
        CalendarViewModel calendar,
        NotesViewModel notes,
        ClipboardViewModel clipboard,
        WorldClockViewModel worldClock)
    {
        _repository = repository;
        _settings = settings;
        _sysMon = sysMon;
        _weather = weather;
        _music = music;
        _timer = timer;
        _calendar = calendar;
        _notes = notes;
        _clipboard = clipboard;
        _worldClock = worldClock;
    }

    public async Task<IReadOnlyList<MiniWidgetConfig>> GetConfigsAsync()
        => (await _repository.GetMiniWidgetsAsync()).OrderBy(w => w.SortOrder).ToList();

    public async Task SaveConfigsAsync(IReadOnlyList<MiniWidgetConfig> configs)
    {
        for (int i = 0; i < configs.Count; i++)
            configs[i].SortOrder = i + 1;

        await _repository.SaveMiniWidgetsAsync(configs);
        WidgetsUpdated?.Invoke(this, EventArgs.Empty);
    }

    public async Task RestoreDefaultsAsync()
    {
        var defaults = BuiltInDefaults.GetDefaultMiniWidgets().ToList();
        await SaveConfigsAsync(defaults);
    }

    public IReadOnlyList<MiniWidgetLiveTile> BuildLiveTiles(IEnumerable<MiniWidgetConfig> configs)
    {
        var list = new List<MiniWidgetLiveTile>();
        foreach (var cfg in configs.Where(c => c.IsEnabled).OrderBy(c => c.SortOrder))
        {
            list.Add(EvaluateTile(cfg));
        }
        return list;
    }

    private MiniWidgetLiveTile EvaluateTile(MiniWidgetConfig cfg)
    {
        var fmt = _settings.Current.Use24HourClock ? "HH:mm:ss" : "h:mm:ss tt";
        return cfg.WidgetType switch
        {
            MiniWidgetType.DigitalClock => new(cfg.WidgetType, cfg.Title, DateTime.Now.ToString(fmt), DateTime.Now.ToString("ddd, MMM dd"), cfg.SizeMode, "Overview"),
            MiniWidgetType.WorldClock => EvaluateWorldClock(cfg),
            MiniWidgetType.CpuMonitor => new(cfg.WidgetType, cfg.Title, $"{_sysMon.CpuPercent:0.0}%", _sysMon.CpuModel, cfg.SizeMode, "System Monitor"),
            MiniWidgetType.MemoryMonitor => new(cfg.WidgetType, cfg.Title, $"{_sysMon.RamPercent:0.0}%", $"{_sysMon.RamUsedGb:0.0}/{_sysMon.RamTotalGb:0.0} GB", cfg.SizeMode, "System Monitor"),
            MiniWidgetType.DiskMonitor => new(cfg.WidgetType, cfg.Title, $"{_sysMon.SelectedDrivePercent:0}%", _sysMon.SelectedDriveCapacityText, cfg.SizeMode, "System Monitor"),
            MiniWidgetType.WifiMonitor => new(cfg.WidgetType, cfg.Title, _sysMon.WifiStatus, _sysMon.WifiSsid, cfg.SizeMode, "System Monitor"),
            MiniWidgetType.Battery => new(cfg.WidgetType, cfg.Title, _sysMon.HasBattery ? $"{_sysMon.BatteryPercent}%" : "AC Power", _sysMon.BatterySummary, cfg.SizeMode, "Battery Saver"),
            MiniWidgetType.Volume => new(cfg.WidgetType, cfg.Title, _sysMon.IsOutputMuted ? "Muted" : $"{_sysMon.MasterVolumePercent}%", _sysMon.OutputDeviceName, cfg.SizeMode, "System Monitor"),
            MiniWidgetType.Calendar => new(cfg.WidgetType, cfg.Title, $"{_calendar.SelectedDayEvents.Count} Today", DateTime.Today.ToString("MMM dd"), cfg.SizeMode, "Calendar"),
            MiniWidgetType.FocusTimer => new(cfg.WidgetType, cfg.Title, _timer.DisplayTime, _timer.SessionLabel, cfg.SizeMode, "Focus Radar"),
            MiniWidgetType.Stopwatch => new(cfg.WidgetType, cfg.Title, _timer.ActiveMode == "Stopwatch" ? _timer.DisplayTime : "Ready", "Stopwatch", cfg.SizeMode, "Calculator & Timer"),
            MiniWidgetType.Weather => new(cfg.WidgetType, cfg.Title, _weather.TemperatureDisplay, _weather.CurrentWeather?.LocationName ?? _settings.Current.WeatherLocation, cfg.SizeMode, "Weather & Converter"),
            MiniWidgetType.MusicPlayer => new(cfg.WidgetType, cfg.Title, _music.TrackTitle, _music.IsPlaying ? _music.TrackArtist : "Paused", cfg.SizeMode, "Music Player"),
            MiniWidgetType.QuickNotes => new(cfg.WidgetType, cfg.Title, $"{_notes.Notes.Count} Notes", _notes.Notes.FirstOrDefault()?.Title ?? "Empty", cfg.SizeMode, "Notes"),
            MiniWidgetType.Clipboard => new(cfg.WidgetType, cfg.Title, $"{_clipboard.Entries.Count} Saved", _clipboard.Entries.FirstOrDefault()?.PreviewText ?? "Empty", cfg.SizeMode, "Clipboard"),
            MiniWidgetType.NetworkSpeed => new(cfg.WidgetType, cfg.Title, $"↓{_sysMon.NetworkDownKbps:0} KB/s", $"↑{_sysMon.NetworkUpKbps:0} KB/s", cfg.SizeMode, "System Monitor"),
            MiniWidgetType.SystemUptime => new(cfg.WidgetType, cfg.Title, string.IsNullOrWhiteSpace(_sysMon.UptimeText) ? "Active" : _sysMon.UptimeText, "Windows Session", cfg.SizeMode, "System Monitor"),
            MiniWidgetType.UpcomingReminders => new(cfg.WidgetType, cfg.Title, _calendar.UpcomingEvents.FirstOrDefault()?.Title ?? "Clear", _calendar.UpcomingEvents.FirstOrDefault()?.StartTimeLocal.ToString("g") ?? "No upcoming reminders", cfg.SizeMode, "Calendar"),
            _ => new(cfg.WidgetType, cfg.Title, "--", "", cfg.SizeMode, "Overview")
        };
    }

    private MiniWidgetLiveTile EvaluateWorldClock(MiniWidgetConfig cfg)
    {
        var row = _worldClock.Clocks.FirstOrDefault();
        return row != null
            ? new(cfg.WidgetType, cfg.Title, row.TimeText, row.City, cfg.SizeMode, "Files, Apps & Extras")
            : new(cfg.WidgetType, cfg.Title, DateTime.UtcNow.ToString("HH:mm"), "UTC", cfg.SizeMode, "Files, Apps & Extras");
    }
}

public sealed partial class MiniWidgetsViewModel : ObservableObject
{
    private readonly MiniWidgetService _service;
    private readonly ISettingsService _settings;

    public ObservableCollection<MiniWidgetConfig> Widgets { get; } = new();
    public ObservableCollection<MiniWidgetLiveTile> LivePreviewTiles { get; } = new();
    public IReadOnlyList<string> SizeModes { get; } = ["Compact", "Expanded"];
    public IReadOnlyList<NotchRestingLayout> CollapsedLayouts { get; } =
        [NotchRestingLayout.EyesOnly, NotchRestingLayout.Centered, NotchRestingLayout.Corners, NotchRestingLayout.ClockOnly, NotchRestingLayout.Custom];

    [ObservableProperty] private MiniWidgetConfig? _selectedWidget;
    [ObservableProperty] private NotchRestingLayout _collapsedLayout = NotchRestingLayout.EyesOnly;
    [ObservableProperty] private string _accentColorHex = "#6366F1";
    [ObservableProperty] private int _updateIntervalMs = 2000;
    [ObservableProperty] private string _statusMessage = "Configure up to 18 live widgets for the expanded floating island.";

    public MiniWidgetsViewModel(MiniWidgetService service, ISettingsService settings)
    {
        _service = service;
        _settings = settings;
    }

    public async Task LoadAsync()
    {
        CollapsedLayout = _settings.Current.RestingLayout;
        AccentColorHex = _settings.Current.AccentColorHex;
        UpdateIntervalMs = _settings.Current.SystemMonitorIntervalMs;

        Widgets.Clear();
        foreach (var w in await _service.GetConfigsAsync())
            Widgets.Add(w);

        SelectedWidget ??= Widgets.FirstOrDefault();
        RefreshPreviewTiles();
    }

    public void RefreshPreviewTiles()
    {
        LivePreviewTiles.Clear();
        foreach (var t in _service.BuildLiveTiles(Widgets))
            LivePreviewTiles.Add(t);
    }

    [RelayCommand]
    public void MoveUp(MiniWidgetConfig? item)
    {
        var target = item ?? SelectedWidget;
        if (target == null) return;
        int idx = Widgets.IndexOf(target);
        if (idx > 0)
        {
            Widgets.Move(idx, idx - 1);
            SelectedWidget = target;
            RefreshPreviewTiles();
        }
    }

    [RelayCommand]
    public void MoveDown(MiniWidgetConfig? item)
    {
        var target = item ?? SelectedWidget;
        if (target == null) return;
        int idx = Widgets.IndexOf(target);
        if (idx >= 0 && idx < Widgets.Count - 1)
        {
            Widgets.Move(idx, idx + 1);
            SelectedWidget = target;
            RefreshPreviewTiles();
        }
    }

    [RelayCommand]
    public async Task SaveLayoutAsync()
    {
        await _service.SaveConfigsAsync(Widgets.ToList());

        var p = _settings.Current.Clone();
        p.RestingLayout = CollapsedLayout;
        if (!string.IsNullOrWhiteSpace(AccentColorHex) && AccentColorHex.StartsWith('#'))
            p.AccentColorHex = AccentColorHex.Trim();
        p.SystemMonitorIntervalMs = Math.Clamp(UpdateIntervalMs, 500, 10000);
        await _settings.SaveAsync(p);

        RefreshPreviewTiles();
        StatusMessage = $"Saved {LivePreviewTiles.Count} active widget(s) & island layout.";
    }

    [RelayCommand]
    public async Task RestoreDefaultsAsync()
    {
        await _service.RestoreDefaultsAsync();
        await LoadAsync();
        StatusMessage = "Restored default Mini Widget Studio layout.";
    }
}
