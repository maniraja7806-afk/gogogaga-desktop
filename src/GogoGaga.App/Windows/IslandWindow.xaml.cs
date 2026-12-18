using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GogoGaga.Animations;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.FileTransfer.Services;
using GogoGaga.Mascot.Engine;
using GogoGaga.Modules.Services;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Interop;

namespace GogoGaga.App;

public partial class IslandWindow : Window
{
    private readonly ISettingsService _settings;
    private readonly IActivityBus _activityBus;
    private readonly INotificationService _notifications;
    private readonly MascotEngineController _mascotController;
    private readonly MascotReactionService _mascotReactions;
    private readonly MascotStudioViewModel _mascotVm;
    private readonly WeatherViewModel _weatherVm;
    private readonly MusicPlayerViewModel _musicVm;
    private readonly TimerProductivityViewModel _timerVm;
    private readonly CaptureAndSystemViewModel _systemVm;
    private readonly SystemMonitorDashboardViewModel _sysMonitorVm;
    private readonly NotesViewModel _notesVm;
    private readonly FileShelfViewModel _fileShelfVm;
    private readonly GogoDropServer _dropServer;
    private readonly DesktopActivityIntegrationService _integrations;
    private readonly GestureRecognitionService _gestures;
    private readonly PerformanceOptimizationService _optimizer;
    private readonly MiniWidgetService _miniWidgets;
    private readonly MiniWidgetsViewModel _miniWidgetsVm;
    private readonly IslandPositioningService _positioning;

    private readonly DispatcherTimer _hudRefreshTimer;
    private readonly DispatcherTimer _collapseDelayTimer;
    private readonly DispatcherTimer _hoverOpenTimer;
    private readonly DispatcherTimer _notifBannerTimer;
    private readonly DispatcherTimer _holdActionTimer;
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private double _lastFrameSeconds;
    private double _lastCursorSampleSeconds;
    private System.Windows.Point _cachedCursorPos;
    private bool _renderingAttached;

    private bool _isExpanded;
    private bool _isQuickNoteFocused;
    private bool _hasUnreadNotification;
    private bool _isTempNotificationActive;
    private bool _lastCompactVisualState;
    private bool _smartHidden;
    private bool _edgeRevealActive;
    private int _activeFollowMonitorIndex;
    private string _tempNotificationText = string.Empty;

    // Zero-jump Horizontal Drag-to-Position State
    private bool _isMousePressedOnShell;
    private bool _isDraggingPosition;
    private double _dragStartCursorX;
    private double _dragStartVisibleLeftDip;
    private double _dragCurrentPercent = 50.0;
    private double _dragCurrentVisibleLeftDip;
    private MonitorDescriptor? _dragMonitor;

    public IslandWindow(
        ISettingsService settings,
        IActivityBus activityBus,
        INotificationService notifications,
        MascotEngineController mascotController,
        MascotReactionService mascotReactions,
        MascotStudioViewModel mascotVm,
        WeatherViewModel weatherVm,
        MusicPlayerViewModel musicVm,
        TimerProductivityViewModel timerVm,
        CaptureAndSystemViewModel systemVm,
        SystemMonitorDashboardViewModel sysMonitorVm,
        NotesViewModel notesVm,
        FileShelfViewModel fileShelfVm,
        GogoDropServer dropServer,
        DesktopActivityIntegrationService integrations,
        GestureRecognitionService gestures,
        PerformanceOptimizationService optimizer,
        MiniWidgetService miniWidgets,
        MiniWidgetsViewModel miniWidgetsVm,
        IslandPositioningService positioning)
    {
        InitializeComponent();
        _settings = settings;
        _activityBus = activityBus;
        _notifications = notifications;
        _mascotController = mascotController;
        _mascotReactions = mascotReactions;
        _mascotVm = mascotVm;
        _weatherVm = weatherVm;
        _musicVm = musicVm;
        _timerVm = timerVm;
        _systemVm = systemVm;
        _sysMonitorVm = sysMonitorVm;
        _notesVm = notesVm;
        _fileShelfVm = fileShelfVm;
        _dropServer = dropServer;
        _integrations = integrations;
        _gestures = gestures;
        _optimizer = optimizer;
        _miniWidgets = miniWidgets;
        _miniWidgetsVm = miniWidgetsVm;
        _positioning = positioning;

        _holdActionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
        _holdActionTimer.Tick += (_, _) =>
        {
            _holdActionTimer.Stop();
            if (_settings.Current.GestureHoldQuickActionsEnabled)
            {
                _gestures.Report("Hold Quick Actions", "Summoned Command Palette");
                ((App)System.Windows.Application.Current).OpenCommandPalette();
            }
        };

        CompactMascot.Controller = _mascotController;
        ExpandedMascot.Controller = _mascotController;

        _notifBannerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.2) };
        _notifBannerTimer.Tick += (_, _) =>
        {
            _notifBannerTimer.Stop();
            _isTempNotificationActive = false;
            RefreshHud();
        };

        _hoverOpenTimer = new DispatcherTimer();
        _hoverOpenTimer.Tick += (_, _) =>
        {
            _hoverOpenTimer.Stop();
            if (IsMouseOver && !_isExpanded && _settings.Current.OpenTrigger == NotchOpenTrigger.Hover)
            {
                SetExpanded(true);
            }
        };

        _settings.ProfileChanged += (_, p) => Dispatcher.Invoke(() => ApplyProfileLayout(p, animate: false));
        _positioning.PositionPersistenceRequested += (_, _) => Dispatcher.Invoke(PersistCurrentPlacementImmediately);
        _positioning.DisplayOrPowerRestored += (_, _) => Dispatcher.Invoke(() => ApplyProfileLayout(_settings.Current, animate: false));
        _mascotVm.ActivePresetVisualChanged += (_, _) => Dispatcher.Invoke(SyncMascotPresets);
        _activityBus.ActivityPublished += (_, ev) => Dispatcher.InvokeAsync(() =>
        {
            ExpandedActivityText.Text = $"{ev.Source}: {ev.Summary}";
        });
        _notifications.NotificationAdded += (_, rec) => Dispatcher.InvokeAsync(() =>
        {
            _hasUnreadNotification = true;
            NotificationDot.Visibility = Visibility.Visible;
            ShowTemporaryBanner(rec.Title);
        });
        _sysMonitorVm.LiveSystemAlert += (_, alertText) => Dispatcher.InvokeAsync(() =>
        {
            ShowTemporaryBanner(alertText);
        });

        _optimizer.OptimizationUpdated += (_, _) => Dispatcher.InvokeAsync(() =>
        {
            _sysMonitorVm.SetSamplingIntervalMs(_optimizer.EffectiveMonitorIntervalMs);
        });

        _hudRefreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _hudRefreshTimer.Tick += (_, _) => RefreshHud();

        _collapseDelayTimer = new DispatcherTimer();
        _collapseDelayTimer.Tick += (_, _) =>
        {
            _collapseDelayTimer.Stop();
            if (_settings.Current.AutoCollapse && !_isQuickNoteFocused && !IsMouseOver && !_isDraggingPosition)
            {
                SetExpanded(false);
            }
        };

        Loaded += (_, _) =>
        {
            SyncMascotPresets();
            ApplyProfileLayout(_settings.Current, animate: false, allowShowWindow: false);
            RefreshHud();
            AttachRenderingLoop();
            _hudRefreshTimer.Start();
        };
        Unloaded += (_, _) => DetachRenderingLoop();
        Closing += (_, _) =>
        {
            PersistCurrentPlacementImmediately();
            DetachRenderingLoop();
        };
    }

    public void ApplyInitialStartupPlacement()
    {
        SyncMascotPresets();
        ApplyProfileLayout(_settings.Current, animate: false, allowShowWindow: false);
    }

    private void AttachRenderingLoop()
    {
        if (_renderingAttached) return;
        CompositionTarget.Rendering += OnCompositionRendering;
        _renderingAttached = true;
    }

    private void DetachRenderingLoop()
    {
        if (!_renderingAttached) return;
        CompositionTarget.Rendering -= OnCompositionRendering;
        _renderingAttached = false;
    }

    private void PersistCurrentPlacementImmediately()
    {
        try
        {
            var monitors = DesktopWindowHelper.GetMonitors();
            var mon = _dragMonitor ?? monitors.FirstOrDefault();
            if (mon == null) return;
            double visibleW = Math.Max(40, Width - 28);
            double visLeft = Left + 14;
            double pct = IslandPositioningService.ComputePercentFromVisibleLeft(visLeft, mon.BoundsDip.Left, mon.BoundsDip.Width, visibleW);
            _ = _positioning.SaveHorizontalPositionAsync(mon, mon.Index, pct, visLeft, _settings.Current.IslandOffsetY);
        }
        catch { }
    }

    public void ToggleExpandFromHotkey()
    {
        if (!IsVisible) Show();
        SetExpanded(!_isExpanded);
    }

    private void ShowTemporaryBanner(string text)
    {
        _tempNotificationText = text;
        _isTempNotificationActive = true;
        _notifBannerTimer.Stop();
        _notifBannerTimer.Start();
        RefreshHud();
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
    {
        var p = _settings.Current;
        return (p.IntegrationMusicEnabled && _musicVm.IsPlaying)
            || (p.IntegrationTimerEnabled && _timerVm.IsRunning)
            || (p.IntegrationFileTransferEnabled && _dropServer.IsRunning)
            || (p.IntegrationScreenCaptureEnabled && _systemVm.IsRecording)
            || (p.IntegrationNotificationsEnabled && _isTempNotificationActive);
    }

    private bool IsEyesOnlyCollapsedMode(CustomizationProfile p)
        => !_isExpanded
        && p.EyesEnabled
        && p.RestingLayout == NotchRestingLayout.EyesOnly
        && !HasActiveLiveActivity()
        && p.VisibilityMode != NotchVisibilityMode.Minimal;

    private int ResolveTargetMonitorIndex(CustomizationProfile p, IReadOnlyList<MonitorDescriptor> monitors)
    {
        if (monitors.Count == 0) return 0;
        return p.DisplayMode switch
        {
            DisplaySelectionMode.Secondary => monitors.Count > 1 ? 1 : 0,
            DisplaySelectionMode.FollowActive or DisplaySelectionMode.All => _activeFollowMonitorIndex < monitors.Count ? _activeFollowMonitorIndex : 0,
            _ => Math.Clamp(p.MonitorIndex, 0, monitors.Count - 1)
        };
    }

    private void ApplyProfileLayout(CustomizationProfile p, bool animate, bool allowShowWindow = true)
    {
        if (_isDraggingPosition) return;

        // Master ShowNotch / Hidden visibility check (overridden temporarily by Top-Edge Reveal gesture)
        if ((!p.ShowNotch || p.VisibilityMode == NotchVisibilityMode.Hidden || (_smartHidden && !_isExpanded)) && !_edgeRevealActive)
        {
            if (IsVisible) Hide();
            return;
        }

        if (allowShowWindow && !IsVisible) Show();
        Topmost = p.AlwaysOnTop;

        bool isMinimalCollapsed = !_isExpanded && p.VisibilityMode == NotchVisibilityMode.Minimal && !HasActiveLiveActivity();
        bool eyesOnly = IsEyesOnlyCollapsedMode(p);
        double scale = Math.Clamp(p.NotchScale, 0.7, 1.4);

        double compactW = isMinimalCollapsed
            ? 110
            : eyesOnly
                ? Math.Round(134 * scale)
                : Math.Round(p.IslandCompactWidth * scale);

        double compactH = isMinimalCollapsed
            ? 12
            : p.NotchStyle == NotchVisualStyle.Line
                ? Math.Clamp(p.IslandCompactHeight, 10, 20)
                : Math.Round(p.IslandCompactHeight * scale);

        double crVal = isMinimalCollapsed ? 6 : p.IslandCornerRadius;
        CornerRadius shellRadius = _isExpanded
            ? new CornerRadius(Math.Min(28, crVal + 4))
            : p.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line
                ? new CornerRadius(0, 0, crVal, crVal)
                : new CornerRadius(crVal);

        IslandShell.CornerRadius = shellRadius;
        EdgeLightOverlay.CornerRadiusValue = shellRadius;

        // Compact black pill for eyes-only notch matching reference image 3
        IslandShell.SetResourceReference(Border.BackgroundProperty,
            eyesOnly || p.NotchStyle == NotchVisualStyle.Notch ? "NotchBlackPillBrush" : "IslandBgBrush");

        double visibleW = _isExpanded ? p.IslandExpandedWidth : compactW;
        double targetW = visibleW + 28;
        double targetH = (_isExpanded ? p.IslandExpandedHeight : compactH) + 28;

        var monitors = DesktopWindowHelper.GetMonitors();
        var placement = _positioning.ResolvePlacement(p, monitors, visibleW, _activeFollowMonitorIndex, 14.0);
        double targetLeft = placement.WindowLeftDip;
        double targetTop = placement.WindowTopDip;

        if (animate)
        {
            AnimationHelpers.AnimateProperty(this, WidthProperty, targetW, 220);
            AnimationHelpers.AnimateProperty(this, HeightProperty, targetH, 220);
            AnimationHelpers.AnimateProperty(this, LeftProperty, targetLeft, 220);
            AnimationHelpers.AnimateProperty(this, TopProperty, targetTop, 220);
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

        MinimalBarView.Visibility = isMinimalCollapsed ? Visibility.Visible : Visibility.Collapsed;
        CompactView.Visibility = !_isExpanded && !isMinimalCollapsed ? Visibility.Visible : Visibility.Collapsed;
        ExpandedView.Visibility = _isExpanded ? Visibility.Visible : Visibility.Collapsed;

        ApplyCompactWidgetVisibility(p, eyesOnly);
    }

    private void ApplyCompactWidgetVisibility(CustomizationProfile p, bool eyesOnly)
    {
        bool eyesOn = p.EyesEnabled && p.NotchStyle != NotchVisualStyle.Line;
        ExpandedMascot.Visibility = p.EyesEnabled ? Visibility.Visible : Visibility.Collapsed;
        CompactMascot.Visibility = eyesOn ? Visibility.Visible : Visibility.Collapsed;

        if (eyesOnly)
        {
            Grid.SetColumn(CompactLeftGroup, 1);
            CompactLeftGroup.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
            CompactLeftTimeText.Visibility = Visibility.Collapsed;
            CompactCenterPanel.Visibility = Visibility.Collapsed;
            CompactRightGroup.Visibility = Visibility.Collapsed;
            return;
        }

        Grid.SetColumn(CompactLeftGroup, 0);
        CompactLeftGroup.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        CompactCenterPanel.Visibility = Visibility.Visible;
        CompactRightGroup.Visibility = Visibility.Visible;

        bool hasLive = HasActiveLiveActivity();
        if (hasLive)
        {
            CompactLeftTimeText.Visibility = Visibility.Collapsed;
            CompactTimeText.Visibility = Visibility.Collapsed;
            CompactWeatherPill.Visibility = Visibility.Collapsed;
            CompactRightBatteryText.Visibility = Visibility.Collapsed;
            NotificationDot.Visibility = _hasUnreadNotification ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        // Resting layouts when no live activity is interrupting
        switch (p.RestingLayout)
        {
            case NotchRestingLayout.Corners:
                CompactLeftTimeText.Visibility = Visibility.Visible;
                CompactTimeText.Visibility = Visibility.Collapsed;
                CompactWeatherPill.Visibility = Visibility.Collapsed;
                CompactRightBatteryText.Visibility = _sysMonitorVm.HasBattery ? Visibility.Visible : Visibility.Collapsed;
                CompactSystemPill.Visibility = Visibility.Collapsed;
                break;

            case NotchRestingLayout.Centered:
                CompactLeftTimeText.Visibility = Visibility.Collapsed;
                CompactTimeText.Visibility = Visibility.Visible;
                CompactWeatherPill.Visibility = Visibility.Collapsed;
                CompactRightBatteryText.Visibility = _sysMonitorVm.HasBattery ? Visibility.Visible : Visibility.Collapsed;
                CompactSystemPill.Visibility = Visibility.Collapsed;
                break;

            case NotchRestingLayout.ClockOnly:
                CompactLeftTimeText.Visibility = Visibility.Collapsed;
                CompactMascot.Visibility = Visibility.Collapsed;
                CompactTimeText.Visibility = Visibility.Visible;
                CompactWeatherPill.Visibility = Visibility.Collapsed;
                CompactRightBatteryText.Visibility = Visibility.Collapsed;
                CompactSystemPill.Visibility = Visibility.Collapsed;
                break;

            default: // Custom or EyesOnly fallback when EyesEnabled=false
                var set = p.CompactWidgetsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                CompactLeftTimeText.Visibility = Visibility.Collapsed;
                CompactTimeText.Visibility = set.Contains("Time") ? Visibility.Visible : Visibility.Collapsed;
                CompactWeatherPill.Visibility = set.Contains("Weather") ? Visibility.Visible : Visibility.Collapsed;
                CompactRightBatteryText.Visibility = p.IslandMonitorLayout == IslandMonitorLayout.BatteryVolume ? Visibility.Visible : Visibility.Collapsed;
                break;
        }

        NotificationDot.Visibility = _hasUnreadNotification ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetExpanded(bool expand)
    {
        if (_isExpanded == expand) return;
        _isExpanded = expand;

        if (expand && _hasUnreadNotification)
        {
            _hasUnreadNotification = false;
            NotificationDot.Visibility = Visibility.Collapsed;
        }

        ApplyProfileLayout(_settings.Current, animate: true);
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        var p = _settings.Current;
        if (!IsVisible) return;

        double now = _frameClock.Elapsed.TotalSeconds;
        double minFrameInterval = 1.0 / Math.Max(15, _optimizer.EffectiveMascotFps);
        double dt = now - _lastFrameSeconds;
        if (dt < minFrameInterval) return;
        _lastFrameSeconds = now;
        if (dt <= 0 || dt > 0.1) dt = 0.016;

        // Edge Light rendering (paused automatically when Battery Saver pauses decorative effects)
        bool triggerActive = !_optimizer.AreDecorativeEffectsPaused && (p.EdgeLightTrigger == EdgeLightTrigger.Always
            || _isExpanded || IsMouseOver || HasActiveLiveActivity());

        EdgeLightOverlay.IsLightEnabled = p.EdgeLightEnabled && triggerActive;
        if (EdgeLightOverlay.IsLightEnabled)
        {
            double speed = p.EdgeLightSpeed switch
            {
                EdgeLightSpeed.Slow => 0.22,
                EdgeLightSpeed.Fast => 0.85,
                _ => 0.48
            };
            EdgeLightOverlay.EffectMode = p.EdgeLightEffect;
            EdgeLightOverlay.LightColorHex = p.EdgeLightColorHex;
            EdgeLightOverlay.Intensity = p.EdgeLightIntensity;
            EdgeLightOverlay.Phase = (now * speed) % 1.0;
        }

        if (!p.EyesEnabled) return;

        double pollSec = Math.Clamp(p.CursorPollIntervalMs, 12, 60) / 1000.0;
        if (now - _lastCursorSampleSeconds >= pollSec)
        {
            _cachedCursorPos = DesktopWindowHelper.GetCursorScreenPosition();
            _lastCursorSampleSeconds = now;
        }
        var cursor = _cachedCursorPos;

        var activeControl = _isExpanded ? ExpandedMascot : CompactMascot;
        var (leftCenter, rightCenter) = activeControl.GetEyeCentersScreen();

        _mascotController.ActiveProfile = p;
        _mascotController.Step(
            dt,
            _mascotVm.ActiveEyePreset,
            leftCenter.X, leftCenter.Y,
            rightCenter.X, rightCenter.Y,
            cursor.X, cursor.Y,
            p);

        _mascotReactions.EvaluateCursorApproach(_mascotController.State.CursorProximity);
        activeControl.InvalidateAnimationFrame();
    }

    private void RefreshHud()
    {
        var p = _settings.Current;

        // Top-center screen edge reveal gesture check
        if (p.GestureTopEdgeRevealEnabled)
        {
            var cursor = DesktopWindowHelper.GetCursorScreenPosition();
            var screens = System.Windows.Forms.Screen.AllScreens;
            int idx = ResolveTargetMonitorIndex(p, DesktopWindowHelper.GetMonitors());
            if (idx < screens.Length)
            {
                var bounds = screens[idx].Bounds;
                double center = bounds.Left + bounds.Width * 0.5;
                bool inTopHotspot = cursor.Y <= bounds.Top + 6 && Math.Abs(cursor.X - center) <= 130;
                if (inTopHotspot && !_edgeRevealActive)
                {
                    _edgeRevealActive = true;
                    _gestures.Report("Top-Center Reveal", "Revealed island at top hotspot");
                    ApplyProfileLayout(p, animate: true);
                }
                else if (!inTopHotspot && !IsMouseOver && !_isExpanded && _edgeRevealActive)
                {
                    _edgeRevealActive = false;
                    ApplyProfileLayout(p, animate: true);
                }
            }
        }
        else if (_edgeRevealActive)
        {
            _edgeRevealActive = false;
            ApplyProfileLayout(p, animate: false);
        }

        // Smart visibility check (maximized/fullscreen window on target monitor)
        if (p.VisibilityMode == NotchVisibilityMode.Smart && p.ShowNotch)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var monitors = DesktopWindowHelper.GetMonitors();
            int monIdx = ResolveTargetMonitorIndex(p, monitors);
            bool maxed = DesktopWindowHelper.IsForegroundWindowMaximizedOrFullscreen(monIdx, hwnd);
            if (maxed != _smartHidden)
            {
                _smartHidden = maxed;
                ApplyProfileLayout(p, animate: false);
            }
        }
        else if (_smartHidden)
        {
            _smartHidden = false;
            ApplyProfileLayout(p, animate: false);
        }

        // Multi-display FollowActive tracking
        if (p.DisplayMode is DisplaySelectionMode.FollowActive or DisplaySelectionMode.All)
        {
            var cursor = DesktopWindowHelper.GetCursorScreenPosition();
            var screens = System.Windows.Forms.Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                if (screens[i].Bounds.Contains((int)cursor.X, (int)cursor.Y) && i != _activeFollowMonitorIndex)
                {
                    _activeFollowMonitorIndex = i;
                    ApplyProfileLayout(p, animate: true);
                    break;
                }
            }
        }

        var timeFmt = p.Use24HourClock ? "HH:mm" : "h:mm tt";
        string timeText = DateTime.Now.ToString(timeFmt);
        CompactTimeText.Text = timeText;
        CompactLeftTimeText.Text = timeText;
        ExpandedDateText.Text = DateTime.Now.ToString($"dddd, MMM dd • {timeFmt}");

        CompactRightBatteryText.Text = _sysMonitorVm.HasBattery
            ? $"{_sysMonitorVm.BatteryPercent}%"
            : $"Vol {_sysMonitorVm.MasterVolumePercent}%";

        CompactWeatherText.Text = _weatherVm.TemperatureDisplay;
        ExpandedWeatherHeadline.Text = $"{_weatherVm.CurrentWeather?.LocationName ?? p.WeatherLocation} • {_weatherVm.TemperatureDisplay}";

        string sysCompact = BuildIslandMonitorText(p);
        CompactSystemText.Text = sysCompact;
        CompactSystemPill.Visibility = !string.IsNullOrEmpty(sysCompact)
            && (p.RestingLayout == NotchRestingLayout.Custom || p.IslandMonitorLayout == IslandMonitorLayout.FullPreview)
            && !HasActiveLiveActivity()
            ? Visibility.Visible
            : Visibility.Collapsed;

        ExpandedSystemText.Text = $"CPU {_sysMonitorVm.CpuPercent:0}% • RAM {_sysMonitorVm.RamPercent:0}% • Vol {_sysMonitorVm.MasterVolumePercent}%";

        var set = p.CompactWidgetsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        ExpandedMusicTitle.Text = _musicVm.TrackTitle;
        ExpandedMusicArtist.Text = _musicVm.TrackArtist;
        ExpandedMusicArt.Source = _musicVm.AlbumArt;
        ExpandedMusicArtBorder.Visibility = _musicVm.AlbumArt != null ? Visibility.Visible : Visibility.Collapsed;
        ExpandedPlayBtn.Content = _musicVm.IsPlaying ? "⏸" : "▶";
        CompactMusicText.Text = _musicVm.IsPlaying ? $"♫ {_musicVm.TrackTitle}" : "♫ Paused";
        CompactMusicPill.Visibility = p.IntegrationMusicEnabled && set.Contains("Music") && _musicVm.IsPlaying ? Visibility.Visible : Visibility.Collapsed;

        ExpandedTimerHeadline.Text = _timerVm.DisplayTime;
        ExpandedTimerToggleBtn.Content = _timerVm.IsRunning ? "⏸" : "▶";
        CompactTimerText.Text = _timerVm.DisplayTime;
        CompactTimerPill.Visibility = p.IntegrationTimerEnabled && set.Contains("Timer") && _timerVm.IsRunning ? Visibility.Visible : Visibility.Collapsed;

        string dropSummary = _integrations.GetActiveTransfersSummary();
        ExpandedDropHeadline.Text = dropSummary;
        bool hasTransferInProgress = _dropServer.ActiveTransfers.Any(t => t.Status == TransferStatus.InProgress);
        ExpandedDropCancelBtn.Visibility = hasTransferInProgress ? Visibility.Visible : Visibility.Collapsed;
        CompactTransferText.Text = dropSummary;
        CompactTransferPill.Visibility = p.IntegrationFileTransferEnabled && set.Contains("Transfer") && _dropServer.IsRunning ? Visibility.Visible : Visibility.Collapsed;

        if (p.IntegrationScreenCaptureEnabled && _systemVm.IsRecording)
        {
            CompactRecText.Text = _systemVm.IsRecordingPaused ? "PAUSED" : $"REC {_systemVm.RecordingElapsedText}";
            CompactRecPill.Visibility = Visibility.Visible;
        }
        else
        {
            CompactRecPill.Visibility = Visibility.Collapsed;
        }

        if (p.IntegrationNotificationsEnabled && _isTempNotificationActive && !string.IsNullOrWhiteSpace(_tempNotificationText))
        {
            CompactNotifText.Text = _tempNotificationText;
            CompactNotifPill.Visibility = Visibility.Visible;
        }
        else
        {
            CompactNotifPill.Visibility = Visibility.Collapsed;
        }

        if (_isExpanded)
        {
            var tiles = _miniWidgets.BuildLiveTiles(_miniWidgetsVm.Widgets).Take(5).ToList();
            ExpandedMiniWidgetsList.ItemsSource = tiles;
            ExpandedMiniWidgetsList.Visibility = tiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        bool eyesOnly = IsEyesOnlyCollapsedMode(p);
        bool liveNow = HasActiveLiveActivity();
        bool stateKey = eyesOnly || liveNow;
        if (stateKey != _lastCompactVisualState)
        {
            _lastCompactVisualState = stateKey;
            ApplyProfileLayout(p, animate: true);
        }
        else
        {
            ApplyCompactWidgetVisibility(p, eyesOnly);
        }
    }

    private string BuildIslandMonitorText(CustomizationProfile p) => p.IslandMonitorLayout switch
    {
        IslandMonitorLayout.None => string.Empty,
        IslandMonitorLayout.CpuRam => $"CPU {_sysMonitorVm.CpuPercent:0}% • RAM {_sysMonitorVm.RamPercent:0}%",
        IslandMonitorLayout.CpuRamDisk => $"CPU {_sysMonitorVm.CpuPercent:0}% • RAM {_sysMonitorVm.RamPercent:0}% • D {_sysMonitorVm.SelectedDrivePercent:0}%",
        IslandMonitorLayout.CpuRamWifi => $"CPU {_sysMonitorVm.CpuPercent:0}% • RAM {_sysMonitorVm.RamPercent:0}% • ↓{_sysMonitorVm.NetworkDownKbps:0}K",
        IslandMonitorLayout.BatteryVolume => _sysMonitorVm.HasBattery
            ? $"Bat {_sysMonitorVm.BatteryPercent}% • Vol {_sysMonitorVm.MasterVolumePercent}%"
            : $"Vol {_sysMonitorVm.MasterVolumePercent}%",
        IslandMonitorLayout.FullPreview => $"CPU {_sysMonitorVm.CpuPercent:0}% • RAM {_sysMonitorVm.RamPercent:0}% • Vol {_sysMonitorVm.MasterVolumePercent}%",
        IslandMonitorLayout.Custom => $"CPU {_sysMonitorVm.CpuPercent:0}% • RAM {_sysMonitorVm.RamPercent:0}%",
        _ => string.Empty
    };

    private void OnIslandMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _collapseDelayTimer.Stop();
        var p = _settings.Current;
        if (p.OpenTrigger == NotchOpenTrigger.Hover && p.ExpandOnHover && !_isExpanded)
        {
            _hoverOpenTimer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(p.HoverDelayMs, 0, 1000));
            _hoverOpenTimer.Start();
        }
    }

    private void OnIslandMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _hoverOpenTimer.Stop();
        _holdActionTimer.Stop();
        if (_settings.Current.GestureMoveAwayCollapseEnabled && _settings.Current.AutoCollapse && _isExpanded && !_isQuickNoteFocused)
        {
            _collapseDelayTimer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(_settings.Current.AutoCollapseDelayMs, 250, 8000));
            _collapseDelayTimer.Start();
        }
    }

    private void OnShellMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.OriginalSource is DependencyObject d && IsInteractiveControl(d)) return;

        _isMousePressedOnShell = true;
        _isDraggingPosition = false;
        _dragStartCursorX = DesktopWindowHelper.GetCursorScreenPosition().X;
        _dragStartVisibleLeftDip = Left + 14.0;
        var monitors = DesktopWindowHelper.GetMonitors();
        var p = _settings.Current;
        var placement = _positioning.ResolvePlacement(p, monitors, Math.Max(40, Width - 28), _activeFollowMonitorIndex, 14.0);
        _dragMonitor = placement.Monitor;

        if (p.GestureHoldQuickActionsEnabled)
            _holdActionTimer.Start();

        bool requiresDoubleClick = p.GestureDoubleClickExpandEnabled;
        if (e.ClickCount >= 2 || (!requiresDoubleClick && !p.DragToPositionEnabled))
        {
            _holdActionTimer.Stop();
            SetExpanded(!_isExpanded);
            _gestures.Report(e.ClickCount >= 2 ? "Double-Click Expand" : "Click Expand", _isExpanded ? "Expanded" : "Collapsed");
        }
    }

    private void OnShellMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isMousePressedOnShell || e.LeftButton != MouseButtonState.Pressed) return;

        var p = _settings.Current;
        var curScreen = DesktopWindowHelper.GetCursorScreenPosition();
        double deltaPx = curScreen.X - _dragStartCursorX;
        double dpi = _dragMonitor?.DpiScale > 0 ? _dragMonitor.DpiScale : 1.0;
        double deltaDip = deltaPx / dpi;

        if (!_isDraggingPosition)
        {
            if (Math.Abs(deltaDip) < SystemParameters.MinimumHorizontalDragDistance)
                return;

            if (!p.DragToPositionEnabled || p.IsPositionLocked)
            {
                if (p.IsPositionLocked)
                    ShowTemporaryBanner("🔒 Position Locked");
                return;
            }

            _isDraggingPosition = true;
            _holdActionTimer.Stop();
            _hoverOpenTimer.Stop();
            BeginAnimation(LeftProperty, null);
            IslandShell.CaptureMouse();
            DragPositionBadge.Visibility = Visibility.Visible;
        }

        double visibleW = Math.Max(40, Width - 28);
        double monLeft = _dragMonitor?.BoundsDip.Left ?? 0;
        double monWidth = _dragMonitor?.BoundsDip.Width ?? SystemParameters.PrimaryScreenWidth;

        double proposedVisibleLeft = _dragStartVisibleLeftDip + deltaDip;
        var snap = IslandPositioningService.EvaluateSnap(
            proposedVisibleLeft,
            monLeft,
            monWidth,
            visibleW,
            p.SnapToPositionEnabled,
            p.SnapStrength,
            p.SnapThresholdPx);

        _dragCurrentVisibleLeftDip = snap.VisibleLeftDip;
        _dragCurrentPercent = snap.HorizontalPercent;
        Left = _dragCurrentVisibleLeftDip - 14.0;

        DragPositionBadgeText.Text = snap.SnapTargetLabel != null
            ? $"🧲 Snap: {snap.SnapTargetLabel}"
            : $"↔ {snap.HorizontalPercent:0.0}% ({_dragCurrentVisibleLeftDip:0} px)";
    }

    private async void OnShellMouseUp(object sender, MouseButtonEventArgs e)
    {
        _holdActionTimer.Stop();
        _isMousePressedOnShell = false;

        if (_isDraggingPosition)
        {
            _isDraggingPosition = false;
            if (IslandShell.IsMouseCaptured) IslandShell.ReleaseMouseCapture();
            DragPositionBadge.Visibility = Visibility.Collapsed;

            var mon = _dragMonitor ?? DesktopWindowHelper.GetMonitors().FirstOrDefault();
            if (mon != null)
            {
                await _positioning.SaveHorizontalPositionAsync(
                    mon, mon.Index, _dragCurrentPercent, _dragCurrentVisibleLeftDip, _settings.Current.IslandOffsetY);
                _gestures.Report("Horizontal Drag", $"Placed at {_dragCurrentPercent:0.0}% ({_dragCurrentVisibleLeftDip:0} px)");
            }
            return;
        }

        // Single-click toggle when DoubleClickExpand is off
        if (!_settings.Current.GestureDoubleClickExpandEnabled &&
            e.OriginalSource is DependencyObject d && !IsInteractiveControl(d))
        {
            SetExpanded(!_isExpanded);
            _gestures.Report("Click Expand", _isExpanded ? "Expanded" : "Collapsed");
        }
    }

    private void OnIslandMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_settings.Current.GestureVolumeScrollEnabled) return;
        int newVol = _gestures.AdjustVolumeByScroll(e.Delta);
        ShowTemporaryBanner($"Volume {newVol}%");
        e.Handled = true;
    }

    private void OnTimerPauseResumeClick(object sender, RoutedEventArgs e) => _timerVm.StartPause();
    private void OnTimerStopClick(object sender, RoutedEventArgs e) => _timerVm.Reset();
    private void OnDropCancelClick(object sender, RoutedEventArgs e) => _integrations.CancelAllActiveTransfers();

    private static bool IsInteractiveControl(DependencyObject d)
    {
        while (d != null)
        {
            if (d is System.Windows.Controls.TextBox or System.Windows.Controls.Button)
                return true;
            d = VisualTreeHelper.GetParent(d);
        }
        return false;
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
        e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)
            ? System.Windows.DragDropEffects.Copy
            : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) &&
            e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files)
        {
            await _fileShelfVm.AddFilesAsync(files);
            _gestures.Report("File Drop on Island", $"Parked {files.Length} file(s)");
            if (_settings.Current.GestureDragFileOpenShelfEnabled)
                ((App)System.Windows.Application.Current).OpenDashboardTab("File Shelf");
        }
    }
}
