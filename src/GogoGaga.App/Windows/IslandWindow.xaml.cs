using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GogoGaga.Animations;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Models;
using GogoGaga.FileTransfer.Services;
using GogoGaga.Mascot.Engine;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Interop;

namespace GogoGaga.App;

public partial class IslandWindow : Window
{
    private readonly ISettingsService _settings;
    private readonly IActivityBus _activityBus;
    private readonly INotificationService _notifications;
    private readonly MascotEngineController _mascotController;
    private readonly MascotStudioViewModel _mascotVm;
    private readonly WeatherViewModel _weatherVm;
    private readonly MusicPlayerViewModel _musicVm;
    private readonly TimerProductivityViewModel _timerVm;
    private readonly CaptureAndSystemViewModel _systemVm;
    private readonly NotesViewModel _notesVm;
    private readonly FileShelfViewModel _fileShelfVm;
    private readonly GogoDropServer _dropServer;

    private readonly DispatcherTimer _mascotFrameTimer;
    private readonly DispatcherTimer _hudRefreshTimer;
    private readonly DispatcherTimer _collapseDelayTimer;
    private readonly DispatcherTimer _notifBannerTimer;
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private double _lastFrameSeconds;

    private bool _isExpanded;
    private bool _isQuickNoteFocused;
    private bool _hasUnreadNotification;
    private bool _isTempNotificationActive;
    private bool _lastEyesOnlyState;
    private string _tempNotificationText = string.Empty;

    public IslandWindow(
        ISettingsService settings,
        IActivityBus activityBus,
        INotificationService notifications,
        MascotEngineController mascotController,
        MascotStudioViewModel mascotVm,
        WeatherViewModel weatherVm,
        MusicPlayerViewModel musicVm,
        TimerProductivityViewModel timerVm,
        CaptureAndSystemViewModel systemVm,
        NotesViewModel notesVm,
        FileShelfViewModel fileShelfVm,
        GogoDropServer dropServer)
    {
        InitializeComponent();
        _settings = settings;
        _activityBus = activityBus;
        _notifications = notifications;
        _mascotController = mascotController;
        _mascotVm = mascotVm;
        _weatherVm = weatherVm;
        _musicVm = musicVm;
        _timerVm = timerVm;
        _systemVm = systemVm;
        _notesVm = notesVm;
        _fileShelfVm = fileShelfVm;
        _dropServer = dropServer;

        CompactMascot.Controller = _mascotController;
        ExpandedMascot.Controller = _mascotController;

        _settings.ProfileChanged += (_, p) => Dispatcher.Invoke(() => ApplyProfileLayout(p, animate: false));
        _mascotVm.ActivePresetVisualChanged += (_, _) => Dispatcher.Invoke(SyncMascotPresets);
        _activityBus.ActivityPublished += (_, ev) => Dispatcher.InvokeAsync(() =>
        {
            ExpandedActivityText.Text = $"{ev.Source}: {ev.Summary}";
        });
        _notifBannerTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(4.2)
        };
        _notifBannerTimer.Tick += (_, _) =>
        {
            _notifBannerTimer.Stop();
            _isTempNotificationActive = false;
            RefreshHud();
        };

        _notifications.NotificationAdded += (_, rec) => Dispatcher.InvokeAsync(() =>
        {
            _hasUnreadNotification = true;
            NotificationDot.Visibility = Visibility.Visible;
            _tempNotificationText = rec.Title;
            _isTempNotificationActive = true;
            _notifBannerTimer.Stop();
            _notifBannerTimer.Start();
            RefreshHud();
        });

        _mascotFrameTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(22) // ~45 fps lightweight smooth gaze
        };
        _mascotFrameTimer.Tick += OnMascotTick;

        _hudRefreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _hudRefreshTimer.Tick += (_, _) => RefreshHud();

        _collapseDelayTimer = new DispatcherTimer();
        _collapseDelayTimer.Tick += (_, _) =>
        {
            _collapseDelayTimer.Stop();
            if (_settings.Current.AutoCollapse && !_isQuickNoteFocused && !IsMouseOver)
            {
                SetExpanded(false);
            }
        };

        Loaded += (_, _) =>
        {
            SyncMascotPresets();
            ApplyProfileLayout(_settings.Current, animate: false);
            RefreshHud();
            _mascotFrameTimer.Start();
            _hudRefreshTimer.Start();
        };
    }

    public void ToggleExpandFromHotkey()
    {
        SetExpanded(!_isExpanded);
    }

    private void SyncMascotPresets()
    {
        CompactMascot.EyePreset = _mascotVm.ActiveEyePreset;
        CompactMascot.MascotPreset = _mascotVm.ActiveMascotPreset;
        ExpandedMascot.EyePreset = _mascotVm.ActiveEyePreset;
        ExpandedMascot.MascotPreset = _mascotVm.ActiveMascotPreset;
        _mascotController.SetBaseExpression(_mascotVm.ActiveMascotPreset.DefaultExpression);
    }

    private bool HasActiveLiveActivity()
        => _musicVm.IsPlaying
        || _timerVm.IsRunning
        || _dropServer.IsRunning
        || _systemVm.IsRecording
        || _isTempNotificationActive;

    private bool IsEyesOnlyCollapsedMode()
        => !_isExpanded && _settings.Current.EyesEnabled && !HasActiveLiveActivity();

    private void ApplyProfileLayout(CustomizationProfile p, bool animate)
    {
        Topmost = p.AlwaysOnTop;
        IslandShell.CornerRadius = new CornerRadius(_isExpanded ? Math.Min(28, p.IslandCornerRadius + 4) : p.IslandCornerRadius);

        bool eyesOnly = IsEyesOnlyCollapsedMode();
        double compactW = eyesOnly ? 148 : p.IslandCompactWidth;
        double targetW = (_isExpanded ? p.IslandExpandedWidth : compactW) + 28;
        double targetH = (_isExpanded ? p.IslandExpandedHeight : p.IslandCompactHeight) + 28;

        var monitors = DesktopWindowHelper.GetMonitors();
        var mon = monitors.ElementAtOrDefault(p.MonitorIndex) ?? monitors.FirstOrDefault();
        double monLeft = mon?.WorkAreaDip.Left ?? 0;
        double monTop = mon?.WorkAreaDip.Top ?? 0;
        double monWidth = mon?.WorkAreaDip.Width ?? SystemParameters.PrimaryScreenWidth;

        double targetLeft = monLeft + (monWidth - targetW) * 0.5 + p.IslandOffsetX;
        double targetTop = monTop + p.IslandOffsetY;

        if (animate)
        {
            AnimationHelpers.AnimateProperty(this, WidthProperty, targetW, 240);
            AnimationHelpers.AnimateProperty(this, HeightProperty, targetH, 240);
            AnimationHelpers.AnimateProperty(this, LeftProperty, targetLeft, 240);
            AnimationHelpers.AnimateProperty(this, TopProperty, targetTop, 240);
        }
        else
        {
            BeginAnimation(WidthProperty, null);
            BeginAnimation(HeightProperty, null);
            BeginAnimation(LeftProperty, null);
            BeginAnimation(TopProperty, null);
            Width = targetW;
            Height = targetH;
            Left = targetLeft;
            Top = targetTop;
        }

        ApplyCompactWidgetVisibility(p);
    }

    private void ApplyCompactWidgetVisibility(CustomizationProfile p)
    {
        bool eyesOn = p.EyesEnabled;
        bool eyesOnly = IsEyesOnlyCollapsedMode();

        ExpandedMascot.Visibility = eyesOn ? Visibility.Visible : Visibility.Collapsed;
        CompactMascot.Visibility = eyesOn ? Visibility.Visible : Visibility.Collapsed;

        if (eyesOnly)
        {
            // Eyes-only collapsed notch: center eyes cleanly and hide labels/controls
            Grid.SetColumn(CompactMascot, 1);
            CompactMascot.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
            CompactCenterPanel.Visibility = Visibility.Collapsed;
            NotificationDot.Visibility = Visibility.Collapsed;
            return;
        }

        Grid.SetColumn(CompactMascot, 0);
        CompactMascot.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        CompactCenterPanel.Visibility = Visibility.Visible;

        var set = p.CompactWidgetsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!eyesOn)
        {
            CompactTimeText.Visibility = set.Contains("Time") ? Visibility.Visible : Visibility.Collapsed;
            CompactWeatherPill.Visibility = set.Contains("Weather") ? Visibility.Visible : Visibility.Collapsed;
            CompactSystemText.Visibility = set.Contains("System") ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            // Live activity temporarily replacing eyes-only collapsed state
            CompactTimeText.Visibility = Visibility.Collapsed;
            CompactWeatherPill.Visibility = Visibility.Collapsed;
            CompactSystemText.Visibility = Visibility.Collapsed;
        }

        NotificationDot.Visibility = _hasUnreadNotification ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetExpanded(bool expand)
    {
        if (_isExpanded == expand) return;
        _isExpanded = expand;
        CompactView.Visibility = expand ? Visibility.Collapsed : Visibility.Visible;
        ExpandedView.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;

        if (expand && _hasUnreadNotification)
        {
            _hasUnreadNotification = false;
            NotificationDot.Visibility = Visibility.Collapsed;
        }

        ApplyProfileLayout(_settings.Current, animate: true);
    }

    private void OnMascotTick(object? sender, EventArgs e)
    {
        if (!_settings.Current.EyesEnabled) return;

        double now = _frameClock.Elapsed.TotalSeconds;
        double dt = now - _lastFrameSeconds;
        _lastFrameSeconds = now;
        if (dt <= 0) dt = 0.016;

        var cursor = DesktopWindowHelper.GetCursorScreenPosition();
        var activeControl = _isExpanded ? ExpandedMascot : CompactMascot;
        var (leftCenter, rightCenter) = activeControl.GetEyeCentersScreen();

        _mascotController.Step(
            dt,
            _mascotVm.ActiveEyePreset,
            leftCenter.X, leftCenter.Y,
            rightCenter.X, rightCenter.Y,
            cursor.X, cursor.Y);

        activeControl.InvalidateAnimationFrame();
    }

    private void RefreshHud()
    {
        var p = _settings.Current;
        var timeFmt = p.Use24HourClock ? "HH:mm" : "h:mm tt";
        CompactTimeText.Text = DateTime.Now.ToString(timeFmt);
        ExpandedDateText.Text = DateTime.Now.ToString($"dddd, MMM dd • {timeFmt}");

        CompactWeatherText.Text = _weatherVm.TemperatureDisplay;
        ExpandedWeatherHeadline.Text = $"{_weatherVm.CurrentWeather?.LocationName ?? p.WeatherLocation} • {_weatherVm.TemperatureDisplay}";
        ExpandedSystemText.Text = $"CPU {_systemVm.CpuPercent:0}% • RAM {_systemVm.RamPercent:0}%";
        CompactSystemText.Text = $"CPU {_systemVm.CpuPercent:0}%";

        var set = p.CompactWidgetsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Music
        ExpandedMusicTitle.Text = _musicVm.TrackTitle;
        ExpandedMusicArtist.Text = _musicVm.TrackArtist;
        ExpandedPlayBtn.Content = _musicVm.IsPlaying ? "⏸" : "▶";
        CompactMusicText.Text = _musicVm.IsPlaying ? $"♫ {_musicVm.TrackTitle}" : "♫ Paused";
        CompactMusicPill.Visibility = set.Contains("Music") && _musicVm.IsPlaying ? Visibility.Visible : Visibility.Collapsed;

        // Timer
        ExpandedTimerHeadline.Text = _timerVm.DisplayTime;
        CompactTimerText.Text = _timerVm.DisplayTime;
        CompactTimerPill.Visibility = set.Contains("Timer") && _timerVm.IsRunning ? Visibility.Visible : Visibility.Collapsed;

        // Drop
        ExpandedDropHeadline.Text = _dropServer.IsRunning ? "Drop: Active" : "Drop: Off";
        CompactTransferPill.Visibility = set.Contains("Transfer") && _dropServer.IsRunning ? Visibility.Visible : Visibility.Collapsed;

        // Recording
        if (_systemVm.IsRecording)
        {
            CompactRecText.Text = _systemVm.IsRecordingPaused ? "PAUSED" : $"REC {_systemVm.RecordingElapsedText}";
            CompactRecPill.Visibility = Visibility.Visible;
        }
        else
        {
            CompactRecPill.Visibility = Visibility.Collapsed;
        }

        // Temporary Notification Banner
        if (_isTempNotificationActive && !string.IsNullOrWhiteSpace(_tempNotificationText))
        {
            CompactNotifText.Text = _tempNotificationText;
            CompactNotifPill.Visibility = Visibility.Visible;
        }
        else
        {
            CompactNotifPill.Visibility = Visibility.Collapsed;
        }

        // Automatically morph between eyes-only notch and live-activity compact bar
        bool eyesOnly = IsEyesOnlyCollapsedMode();
        if (eyesOnly != _lastEyesOnlyState)
        {
            _lastEyesOnlyState = eyesOnly;
            ApplyProfileLayout(p, animate: true);
        }
        else
        {
            ApplyCompactWidgetVisibility(p);
        }
    }

    private void OnIslandMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _collapseDelayTimer.Stop();
        if (_settings.Current.ExpandOnHover && !_isExpanded)
        {
            SetExpanded(true);
        }
    }

    private void OnIslandMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_settings.Current.AutoCollapse && _isExpanded && !_isQuickNoteFocused)
        {
            _collapseDelayTimer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(_settings.Current.AutoCollapseDelayMs, 250, 8000));
            _collapseDelayTimer.Start();
        }
    }

    private void OnShellMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.OriginalSource is FrameworkElement fe && fe is not System.Windows.Controls.TextBox)
        {
            SetExpanded(!_isExpanded);
        }
    }

    private void OnTogglePinClick(object sender, RoutedEventArgs e)
    {
        var prof = _settings.Current.Clone();
        prof.AutoCollapse = !prof.AutoCollapse;
        _ = _settings.SaveAsync(prof);
    }

    private void OnOpenDashboardClick(object sender, RoutedEventArgs e)
        => ((App)System.Windows.Application.Current).OpenDashboardTab("Overview");

    private void OnQuickToolClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string tab)
            ((App)System.Windows.Application.Current).OpenDashboardTab(tab);
    }

    private void OnMusicPrevClick(object sender, RoutedEventArgs e) => _musicVm.Previous();
    private void OnMusicPlayPauseClick(object sender, RoutedEventArgs e) => _musicVm.PlayPause();
    private void OnMusicNextClick(object sender, RoutedEventArgs e) => _musicVm.Next();

    private void OnQuickNoteGotFocus(object sender, RoutedEventArgs e) => _isQuickNoteFocused = true;
    private void OnQuickNoteLostFocus(object sender, RoutedEventArgs e) => _isQuickNoteFocused = false;

    private async void OnSaveQuickNoteClick(object sender, RoutedEventArgs e)
    {
        _notesVm.QuickNoteInput = QuickNoteBox.Text;
        await _notesVm.SaveQuickNoteAsync();
        QuickNoteBox.Text = string.Empty;
    }

    private void OnDragOver(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
            e.Effects = System.Windows.DragDropEffects.Copy;
        else
            e.Effects = System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            if (e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files)
            {
                await _fileShelfVm.AddFilesAsync(files);
            }
        }
    }
}
