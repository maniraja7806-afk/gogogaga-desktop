using System.Windows;
using System.Windows.Threading;
using GogoGaga.Core.Interfaces;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class OverviewView : System.Windows.Controls.UserControl
{
    public sealed record QuickAccessItem(string Route, string Label, string Icon);

    private static readonly Dictionary<string, (string Label, string Icon)> RouteCatalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["System Monitor"] = ("System Monitor", "▤"),
        ["Clipboard"] = ("Clipboard", "❏"),
        ["File Shelf"] = ("File Shelf", "▥"),
        ["GogoGaga Drop"] = ("GogoGaga Drop", "⇅"),
        ["Notes"] = ("Notes", "✎"),
        ["Calendar"] = ("Calendar", "▦"),
        ["Music Player"] = ("Music Player", "♫"),
        ["Settings"] = ("Settings", "⚙"),
        ["Mascot Studio"] = ("Mascot Studio", "◉"),
        ["Notch Studio"] = ("Notch Studio", "▭"),
        ["Focus Radar"] = ("Focus Radar", "◎"),
        ["Weather & Converter"] = ("Weather", "☀"),
        ["Calculator & Timer"] = ("Timer", "⏱"),
        ["Links & Search"] = ("Links", "🌐")
    };

    private readonly INotificationService _notifications;
    private readonly IStorageRepository _repository;
    private readonly SystemMonitorDashboardViewModel? _sysMonitor;
    private readonly MusicPlayerViewModel? _music;
    private readonly TimerProductivityViewModel? _timer;
    private readonly FocusRadarViewModel? _focus;
    private readonly ISettingsService? _settings;
    private readonly DispatcherTimer _clockTimer;

    public OverviewView(INotificationService notifications, IStorageRepository repository)
        : this(notifications, repository, null, null, null, null, null)
    {
    }

    public OverviewView(
        INotificationService notifications,
        IStorageRepository repository,
        SystemMonitorDashboardViewModel? sysMonitor,
        MusicPlayerViewModel? music,
        TimerProductivityViewModel? timer,
        FocusRadarViewModel? focus,
        ISettingsService? settings)
    {
        InitializeComponent();
        _notifications = notifications;
        _repository = repository;
        _sysMonitor = sysMonitor;
        _music = music;
        _timer = timer;
        _focus = focus;
        _settings = settings;

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => UpdateLiveSummary();

        Loaded += async (_, _) =>
        {
            UpdateLiveSummary();
            _clockTimer.Start();
            await RefreshAsync();
        };
        Unloaded += (_, _) => _clockTimer.Stop();
    }

    public async Task RefreshAsync()
    {
        await _notifications.MarkAllReadAsync();
        var notifs = await _notifications.GetHistoryAsync(20);
        NotificationsList.ItemsSource = notifs;
        NotificationsEmptyText.Visibility = notifs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ActivitiesList.ItemsSource = await _repository.GetRecentActivitiesAsync(20);
        UpdateLiveSummary();
    }

    private void UpdateLiveSummary()
    {
        var now = DateTime.Now;
        GreetingText.Text = now.Hour switch
        {
            < 12 => "Good morning",
            < 17 => "Good afternoon",
            _ => "Good evening"
        };
        bool use24h = _settings?.Current.Use24HourClock ?? false;
        DateTimeStatusText.Text = $"{now:dddd, d MMM} • {now.ToString(use24h ? "HH:mm" : "h:mm tt")}";

        if (_sysMonitor != null)
        {
            OverviewCpuText.Text = $"{_sysMonitor.CpuPercent:0}%";
            OverviewCpuBar.Value = Math.Clamp(_sysMonitor.CpuPercent, 0, 100);
            OverviewRamText.Text = $"{_sysMonitor.RamPercent:0}%";
            OverviewRamBar.Value = Math.Clamp(_sysMonitor.RamPercent, 0, 100);
            OverviewDiskText.Text = $"{_sysMonitor.SelectedDrivePercent:0}%";
            OverviewDiskBar.Value = Math.Clamp(_sysMonitor.SelectedDrivePercent, 0, 100);
            OverviewNetText.Text = $"{_sysMonitor.NetworkDownKbps:0} KB/s";
            OverviewNetStateText.Text = string.IsNullOrWhiteSpace(_sysMonitor.WifiSsid) ? _sysMonitor.WifiStatus : _sysMonitor.WifiSsid;
            OverviewBatteryText.Text = _sysMonitor.HasBattery ? $"{_sysMonitor.BatteryPercent}%" : "AC";
            OverviewBatteryStateText.Text = _sysMonitor.HasBattery ? _sysMonitor.BatterySummary : "Desktop Power";
        }

        if (_music is { IsPlaying: true })
        {
            ContextMusicLabel.Text = string.IsNullOrWhiteSpace(_music.TrackArtist)
                ? _music.TrackTitle
                : $"{_music.TrackTitle} — {_music.TrackArtist}";
            ContextMusicBox.Visibility = Visibility.Visible;
        }
        else
        {
            ContextMusicBox.Visibility = Visibility.Collapsed;
        }

        if (_timer is { IsRunning: true })
        {
            ContextTimerLabel.Text = $"{_timer.DisplayTime} ({(_timer.IsBreakPhase ? "Break" : "Focusing")})";
            ContextTimerBox.Visibility = Visibility.Visible;
        }
        else
        {
            ContextTimerBox.Visibility = Visibility.Collapsed;
        }

        var summaryParts = new List<string>();
        if (_timer is { IsRunning: true }) summaryParts.Add($"Timer {_timer.DisplayTime}");
        if (_music is { IsPlaying: true }) summaryParts.Add($"Playing {_music.TrackTitle}");
        if (_focus != null && !string.IsNullOrWhiteSpace(_focus.CurrentActiveApp)) summaryParts.Add($"Active: {_focus.CurrentActiveApp}");
        ActiveSummaryText.Text = summaryParts.Count > 0 ? string.Join("  •  ", summaryParts) : "Companion ready";

        string csv = _settings?.Current.QuickAccessRoutesCsv
            ?? "System Monitor,Clipboard,File Shelf,GogoGaga Drop,Notes,Calendar,Music Player,Settings";
        var items = new List<QuickAccessItem>();
        foreach (var route in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).Take(8))
        {
            if (RouteCatalog.TryGetValue(route, out var meta))
                items.Add(new QuickAccessItem(route, meta.Label, meta.Icon));
        }
        if (items.Count == 0)
        {
            items.Add(new QuickAccessItem("System Monitor", "System Monitor", "▤"));
            items.Add(new QuickAccessItem("Settings", "Settings", "⚙"));
        }
        QuickAccessItemsControl.ItemsSource = items;
    }

    private void OnLaunchTab(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string tab)
            ((App)System.Windows.Application.Current).OpenDashboardTab(tab);
    }

    private void OnOpenCommandPaletteClick(object sender, RoutedEventArgs e)
        => ((App)System.Windows.Application.Current).OpenCommandPalette();

    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async void OnClearNotificationsClick(object sender, RoutedEventArgs e)
    {
        await _notifications.ClearAsync();
        await RefreshAsync();
    }
}
