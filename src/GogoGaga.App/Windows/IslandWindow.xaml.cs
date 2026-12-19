using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
using GogoGaga.Mascot.Rendering;
using GogoGaga.Modules.Services;
using GogoGaga.Modules.ViewModels;
using GogoGaga.UI.Controls;
using GogoGaga.Windows.Interop;

namespace GogoGaga.App;

public partial class IslandWindow : Window
{
    public static readonly DependencyProperty AnimatedCornerRadiusProperty =
        DependencyProperty.Register(nameof(AnimatedCornerRadius), typeof(double), typeof(IslandWindow),
            new PropertyMetadata(24.0, OnAnimatedCornerRadiusChanged));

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
    private readonly ClipboardViewModel _clipboardVm;
    private readonly FocusRadarViewModel _focusRadarVm;
    private readonly FileShelfViewModel _fileShelfVm;
    private readonly GogoDropServer _dropServer;
    private readonly DesktopActivityIntegrationService _integrations;
    private readonly GestureRecognitionService _gestures;
    private readonly PerformanceOptimizationService _optimizer;
    private readonly MiniWidgetService _miniWidgets;
    private readonly MiniWidgetsViewModel _miniWidgetsVm;
    private readonly IslandPositioningService _positioning;

    private readonly FloatingIslandInteractionController _interaction = new();
    private readonly FloatingIslandAnimationController _animation = new();

    private readonly DispatcherTimer _hudRefreshTimer;
    private readonly DispatcherTimer _collapseDelayTimer;
    private readonly DispatcherTimer _hoverOpenTimer;
    private readonly DispatcherTimer _notifBannerTimer;
    private readonly DispatcherTimer _holdActionTimer;
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private double _lastFrameSeconds;
    private double _lastCursorSampleSeconds;
    private double _edgeLightPhase;
    private System.Windows.Point _cachedCursorPos;
    private bool _renderingAttached;

    private bool _isExpanded;
    private bool _isPinned;
    private bool _isContextMenuOpen;
    private bool _isQuickNoteFocused;
    private bool _hasUnreadNotification;
    private bool _isTempNotificationActive;
    private NotificationCategory _lastNotifCategory = NotificationCategory.System;
    private bool _holdActionTriggered;
    private bool _lastCompactVisualState;
    private ClipboardEntry? _latestClipboardEntry;
    private bool _smartHidden;
    private bool _edgeRevealActive;
    private int _activeFollowMonitorIndex;
    private string _tempNotificationText = string.Empty;

    // Zero-jump Horizontal Drag-to-Position State
    private double _dragStartCursorX;
    private double _dragStartVisibleLeftDip;
    private double _dragCurrentPercent = 50.0;
    private double _dragCurrentVisibleLeftDip;
    private MonitorDescriptor? _dragMonitor;

    public double AnimatedCornerRadius
    {
        get => (double)GetValue(AnimatedCornerRadiusProperty);
        set => SetValue(AnimatedCornerRadiusProperty, value);
    }

    private static void OnAnimatedCornerRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is IslandWindow win && e.NewValue is double val)
        {
            win.ApplyShellCornerRadius(Math.Max(2.0, val));
        }
    }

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
        ClipboardViewModel clipboardVm,
        FocusRadarViewModel focusRadarVm,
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
        _clipboardVm = clipboardVm;
        _focusRadarVm = focusRadarVm;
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
            if (_interaction.IsPressed && !_interaction.IsDragging && _settings.Current.GestureHoldQuickActionsEnabled)
            {
                _holdActionTriggered = true;
                _interaction.CancelPress();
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
            var p = _settings.Current;
            if ((IsMouseOver || IsCursorInsideIslandShell()) &&
                FloatingIslandInteractionController.ShouldExpandOnHover(_isExpanded, p.ExpandOnHover, p.OpenTrigger, _interaction.IsDragging))
            {
                SetExpanded(true);
            }
        };

        _settings.ProfileChanged += (_, p) => Dispatcher.Invoke(() =>
        {
            ApplyProfileLayout(p, animate: false);
            RefreshHud();
            SyncEdgeLightImmediate(p);
        });
        _positioning.PositionPersistenceRequested += (_, _) => Dispatcher.Invoke(PersistCurrentPlacementImmediately);
        _positioning.DisplayOrPowerRestored += (_, _) => Dispatcher.Invoke(() => ApplyProfileLayout(_settings.Current, animate: false));
        _mascotVm.ActivePresetVisualChanged += (_, _) => Dispatcher.Invoke(SyncMascotPresets);
        _activityBus.ActivityPublished += (_, ev) => Dispatcher.InvokeAsync(() =>
        {
            ExpandedActivityText.Text = $"{ev.Source}: {ev.Summary}";
            ExpandedActivityChip.Visibility = string.IsNullOrWhiteSpace(ev.Summary) ? Visibility.Collapsed : Visibility.Visible;
        });

        QuickNoteBox.TextChanged += (_, _) =>
        {
            QuickNotePlaceholder.Visibility = string.IsNullOrEmpty(QuickNoteBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        };
        _notifications.NotificationAdded += (_, rec) => Dispatcher.InvokeAsync(() =>
        {
            _hasUnreadNotification = true;
            _lastNotifCategory = rec.Category;
            NotificationDot.Visibility = Visibility.Visible;
            string banner = rec.Category == NotificationCategory.Clipboard && !string.IsNullOrWhiteSpace(rec.Message)
                ? $"{rec.Title}: {rec.Message}"
                : rec.Title;
            ShowTemporaryBanner(banner);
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

        _collapseDelayTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(FloatingIslandAnimationController.HoverExitGraceMs)
        };
        _collapseDelayTimer.Tick += (_, _) =>
        {
            _collapseDelayTimer.Stop();
            var p = _settings.Current;
            if (!IsCursorInsideIslandShell() &&
                FloatingIslandInteractionController.ShouldCollapseOnPointerExit(
                    _isExpanded,
                    _isPinned,
                    p.AutoCollapse,
                    p.GestureMoveAwayCollapseEnabled,
                    _isQuickNoteFocused,
                    _interaction.IsDragging,
                    _isContextMenuOpen))
            {
                SetExpanded(false);
            }
        };

        Loaded += (_, _) =>
        {
            SyncMascotPresets();
            ApplyProfileLayout(_settings.Current, animate: false, allowShowWindow: false);
            RefreshHud();
            SyncPinButtonVisual();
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

    private void ApplyShellCornerRadius(double radius)
    {
        var p = _settings.Current;
        CornerRadius shellRadius = p.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line
            ? new CornerRadius(0, 0, Math.Min(32, radius), Math.Min(32, radius))
            : new CornerRadius(Math.Min(32, radius));

        IslandShell.CornerRadius = shellRadius;
        EdgeLightOverlay.CornerRadiusValue = shellRadius;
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
        _notifBannerTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(_settings.Current.NotificationToastDurationSeconds, 2, 15));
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
        if (_interaction.IsDragging) return;

        // Master ShowNotch / Hidden visibility check (overridden temporarily by Top-Edge Reveal gesture)
        if ((!p.ShowNotch || p.VisibilityMode == NotchVisibilityMode.Hidden || (_smartHidden && !_isExpanded)) && !_edgeRevealActive)
        {
            if (IsVisible) Hide();
            return;
        }

        if (allowShowWindow && !IsVisible) Show();
        Topmost = p.AlwaysOnTop;

        bool isMinimalCollapsed = !_isExpanded && p.VisibilityMode == NotchVisibilityMode.Minimal && !HasActiveLiveActivity();
        bool isVerticalMascot = !_isExpanded && !isMinimalCollapsed && p.CompactNotchMode == CompactNotchMode.VerticalMascot && p.NotchStyle != NotchVisualStyle.Line;
        bool eyesOnly = IsEyesOnlyCollapsedMode(p);
        double scale = Math.Clamp(p.NotchScale, 0.7, 1.4);
        bool notchFlush = p.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line;
        double shadowTopMargin = notchFlush ? 0.0 : 14.0;
        RootShadowGrid.Margin = new Thickness(14, shadowTopMargin, 14, 14);

        var earVis = p.NotchStyle == NotchVisualStyle.Notch && !isMinimalCollapsed && (!isVerticalMascot || p.IslandOffsetY <= 2)
            ? Visibility.Visible
            : Visibility.Collapsed;
        NotchLeftEar.Visibility = earVis;
        NotchRightEar.Visibility = earVis;
        IslandShell.BorderThickness = notchFlush ? new Thickness(1, 0, 1, 1) : new Thickness(1.0);
        IslandShell.Opacity = Math.Clamp(p.IslandTransparency, 0.35, 1.0);

        double compactW;
        double compactH;
        if (isMinimalCollapsed)
        {
            compactW = 110;
            compactH = 12;
        }
        else if (p.NotchStyle == NotchVisualStyle.Line)
        {
            compactW = Math.Round(Math.Clamp(p.IslandCompactWidth, 180, 560) * scale);
            compactH = Math.Clamp(p.IslandCompactHeight, 10, 20);
        }
        else if (isVerticalMascot)
        {
            compactW = Math.Round(Math.Clamp(p.VerticalNotchWidth, 110, 220) * scale);
            compactH = Math.Round(Math.Clamp(p.VerticalNotchHeight, 180, 420) * scale);
        }
        else if (p.CompactNotchMode == CompactNotchMode.HorizontalStatus)
        {
            compactW = Math.Round(Math.Clamp(p.IslandCompactWidth, 210, 520) * scale);
            compactH = Math.Round(Math.Clamp(p.IslandCompactHeight, 32, 42) * scale);
        }
        else
        {
            double widthRatio = Math.Clamp(p.IslandCompactWidth / 390.0, 0.65, 1.6);
            compactW = eyesOnly
                ? Math.Round((p.NotchStyle == NotchVisualStyle.Notch ? 186 : 134) * widthRatio * scale)
                : Math.Round(p.IslandCompactWidth * scale);
            compactH = eyesOnly && p.NotchStyle == NotchVisualStyle.Notch
                ? Math.Round(Math.Clamp(p.IslandCompactHeight - 12, 32, 64) * scale)
                : Math.Round(p.IslandCompactHeight * scale);
        }

        double maxRadiusForHeight = (_isExpanded ? p.IslandExpandedHeight : compactH) * 0.5;
        double desiredCorner = isVerticalMascot ? p.VerticalNotchCornerRadius : p.IslandCornerRadius;
        double crVal = isMinimalCollapsed ? 6 : Math.Min(desiredCorner, maxRadiusForHeight);
        double targetCornerRadius = _isExpanded ? Math.Min(26, p.IslandCornerRadius) : crVal;

        if (!_isExpanded && isVerticalMascot)
        {
            IslandShell.SetResourceReference(Border.BackgroundProperty, "NotchBlackPillBrush");
            IslandShell.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x22, 0x29, 0x38));
        }
        else if (p.NotchStyle == NotchVisualStyle.Notch)
        {
            IslandShell.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x07, 0x09, 0x0E));
            IslandShell.BorderBrush = new SolidColorBrush(_isExpanded
                ? System.Windows.Media.Color.FromRgb(0x29, 0x34, 0x47)
                : System.Windows.Media.Color.FromRgb(0x07, 0x09, 0x0E));
        }
        else if (eyesOnly)
        {
            IslandShell.SetResourceReference(Border.BackgroundProperty, "NotchBlackPillBrush");
            IslandShell.SetResourceReference(Border.BorderBrushProperty, "GlassBorderBrush");
        }
        else
        {
            IslandShell.SetResourceReference(Border.BackgroundProperty, "IslandBgBrush");
            IslandShell.SetResourceReference(Border.BorderBrushProperty, "GlassBorderBrush");
        }

        if (isVerticalMascot)
        {
            CompactMascot.Width = Math.Clamp(compactW - 28, 72, 148);
            CompactMascot.Height = Math.Clamp(compactH * 0.24, 52, 92);
            CompactMascot.ScaleMultiplier = Math.Clamp(compactW / 146.0, 0.72, 1.25);
        }
        else
        {
            CompactMascot.Width = Math.Clamp(compactH * 1.45, 34, 64);
            CompactMascot.Height = Math.Clamp(compactH - 10, 18, 36);
            CompactMascot.ScaleMultiplier = Math.Clamp(CompactMascot.Height / 48.0, 0.30, 0.65);
        }

        double visibleW = _isExpanded ? p.IslandExpandedWidth : compactW;
        double targetW = visibleW + 28;
        double targetH = (_isExpanded ? p.IslandExpandedHeight : compactH) + shadowTopMargin + 14.0;

        var monitors = DesktopWindowHelper.GetMonitors();
        var placement = _positioning.ResolvePlacement(p, monitors, visibleW, _activeFollowMonitorIndex, 14.0, shadowTopMargin);
        double targetLeft = placement.WindowLeftDip;
        double targetTop = placement.WindowTopDip;

        if (animate)
        {
            _animation.AnimateTransition(
                this,
                AnimatedCornerRadiusProperty,
                targetW,
                targetH,
                targetLeft,
                targetTop,
                targetCornerRadius,
                CompactView,
                ExpandedView,
                MinimalBarView,
                _isExpanded,
                isMinimalCollapsed,
                reducedMotion: p.ReducedMotion);
        }
        else
        {
            // Keep smooth transition intact if currently mid-animation unless layout explicitly snaps
            if (_animation.State is IslandTransitionState.Expanding or IslandTransitionState.Collapsing)
                return;

            _animation.SnapToState(
                this,
                AnimatedCornerRadiusProperty,
                targetW,
                targetH,
                targetLeft,
                targetTop,
                targetCornerRadius,
                CompactView,
                ExpandedView,
                MinimalBarView,
                _isExpanded,
                isMinimalCollapsed);
        }

        ApplyCompactWidgetVisibility(p, eyesOnly, isVerticalMascot);
        SyncPinButtonVisual();

        // If AutoCollapse was turned off while expanded, stop pending collapse; if turned on and pointer already outside, schedule collapse
        if (_isExpanded)
        {
            if (!p.AutoCollapse || _isPinned)
            {
                _collapseDelayTimer.Stop();
            }
            else if (!IsCursorInsideIslandShell() &&
                     FloatingIslandInteractionController.ShouldCollapseOnPointerExit(
                         _isExpanded, _isPinned, p.AutoCollapse, p.GestureMoveAwayCollapseEnabled,
                         _isQuickNoteFocused, _interaction.IsDragging, _isContextMenuOpen))
            {
                if (!_collapseDelayTimer.IsEnabled)
                    _collapseDelayTimer.Start();
            }
        }
    }

    private void ApplyCompactWidgetVisibility(CustomizationProfile p, bool eyesOnly, bool isVerticalMascot)
    {
        var set = p.CompactWidgetsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool mascotAllowed = set.Contains("Mascot") || p.RestingLayout != NotchRestingLayout.Custom || isVerticalMascot;
        bool eyesOn = p.EyesEnabled && mascotAllowed && p.NotchStyle != NotchVisualStyle.Line;
        ExpandedMascot.Visibility = p.EyesEnabled ? Visibility.Visible : Visibility.Collapsed;
        CompactMascot.Visibility = eyesOn ? Visibility.Visible : Visibility.Collapsed;

        // Primary Compact Mascot Notch (Image 4): pure portrait eyes only; optional discreet footer only during live event
        if (isVerticalMascot)
        {
            Grid.SetColumn(CompactLeftGroup, 0);
            Grid.SetColumnSpan(CompactLeftGroup, 3);
            CompactLeftGroup.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
            CompactLeftGroup.VerticalAlignment = System.Windows.VerticalAlignment.Center;
            CompactLeftTimeText.Visibility = Visibility.Collapsed;
            CompactCenterPanel.Visibility = Visibility.Collapsed;
            CompactRightGroup.Visibility = Visibility.Collapsed;
            VerticalIdleDot.Visibility = eyesOn ? Visibility.Collapsed : Visibility.Visible;

            if (HasActiveLiveActivity())
            {
                string liveText = _isTempNotificationActive && !string.IsNullOrWhiteSpace(_tempNotificationText)
                    ? _tempNotificationText
                    : p.IntegrationScreenCaptureEnabled && _systemVm.IsRecording
                        ? (_systemVm.IsRecordingPaused ? "PAUSED" : $"REC {_systemVm.RecordingElapsedText}")
                        : p.IntegrationTimerEnabled && _timerVm.IsRunning
                            ? _timerVm.DisplayTime
                            : p.IntegrationMusicEnabled && _musicVm.IsPlaying
                                ? $"♫ {_musicVm.TrackTitle}"
                                : "Drop Active";
                VerticalLiveFooterText.Text = liveText;
                VerticalLiveFooterPill.Visibility = Visibility.Visible;
            }
            else
            {
                VerticalLiveFooterPill.Visibility = Visibility.Collapsed;
            }
            return;
        }

        VerticalIdleDot.Visibility = Visibility.Collapsed;
        VerticalLiveFooterPill.Visibility = Visibility.Collapsed;
        Grid.SetColumnSpan(CompactLeftGroup, 1);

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

        // Slim Horizontal Status Notch (Image 5): minimal time + battery + at most 1-2 essential indicators
        if (p.CompactNotchMode == CompactNotchMode.HorizontalStatus && p.RestingLayout is NotchRestingLayout.EyesOnly or NotchRestingLayout.Corners or NotchRestingLayout.Centered)
        {
            CompactLeftTimeText.Visibility = Visibility.Visible;
            CompactTimeText.Visibility = Visibility.Collapsed;
            CompactWeatherPill.Visibility = Visibility.Collapsed;
            CompactSystemPill.Visibility = Visibility.Collapsed;
            CompactRightBatteryText.Visibility = _sysMonitorVm.HasBattery ? Visibility.Visible : Visibility.Collapsed;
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

            default:
                CompactLeftTimeText.Visibility = Visibility.Collapsed;
                CompactTimeText.Visibility = set.Contains("Time") ? Visibility.Visible : Visibility.Collapsed;
                CompactWeatherPill.Visibility = set.Contains("Weather") ? Visibility.Visible : Visibility.Collapsed;
                CompactSystemPill.Visibility = (set.Contains("System") || set.Contains("CPU")) ? Visibility.Visible : Visibility.Collapsed;
                CompactRightBatteryText.Visibility = p.IslandMonitorLayout == IslandMonitorLayout.BatteryVolume ? Visibility.Visible : Visibility.Collapsed;
                break;
        }

        NotificationDot.Visibility = _hasUnreadNotification ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetExpanded(bool expand)
    {
        if (_isExpanded == expand) return;
        _isExpanded = expand;
        _collapseDelayTimer.Stop();

        if (expand && _hasUnreadNotification)
        {
            _hasUnreadNotification = false;
            NotificationDot.Visibility = Visibility.Collapsed;
        }

        if (expand) RefreshHud();
        ApplyProfileLayout(_settings.Current, animate: true);
    }

    private void SyncEdgeLightImmediate(CustomizationProfile p)
    {
        bool triggerActive = EdgeLightAnimationService.IsTriggerActive(
            p.EdgeLightTrigger,
            IsMouseOver || IsCursorInsideIslandShell(),
            _isExpanded || _interaction.IsDragging || _isQuickNoteFocused,
            HasActiveLiveActivity(),
            _optimizer.AreDecorativeEffectsPaused);

        EdgeLightOverlay.IsLightEnabled = p.EdgeLightEnabled && triggerActive;
        EdgeLightOverlay.EffectMode = p.EdgeLightEffect;
        EdgeLightOverlay.LightColorHex = p.EdgeLightColorHex;
        EdgeLightOverlay.Intensity = p.EdgeLightIntensity;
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

        // Reliable hover-boundary & collapse reversal check
        if (_isExpanded || _animation.State == IslandTransitionState.Collapsing)
        {
            bool inside = IsCursorInsideIslandShell();
            if (inside)
            {
                _collapseDelayTimer.Stop();
                if (_animation.State == IslandTransitionState.Collapsing && !_isExpanded)
                {
                    // Reverse collapse smoothly on pointer re-entry
                    SetExpanded(true);
                }
            }
            else if (_isExpanded &&
                     !_collapseDelayTimer.IsEnabled &&
                     FloatingIslandInteractionController.ShouldCollapseOnPointerExit(
                         _isExpanded, _isPinned, p.AutoCollapse, p.GestureMoveAwayCollapseEnabled,
                         _isQuickNoteFocused, _interaction.IsDragging, _isContextMenuOpen))
            {
                _collapseDelayTimer.Start();
            }
        }

        // Edge Light rendering (paused automatically when Battery Saver pauses decorative effects)
        bool triggerActive = EdgeLightAnimationService.IsTriggerActive(
            p.EdgeLightTrigger,
            IsMouseOver || IsCursorInsideIslandShell(),
            _isExpanded || _interaction.IsDragging || _isQuickNoteFocused,
            HasActiveLiveActivity(),
            _optimizer.AreDecorativeEffectsPaused);

        EdgeLightOverlay.IsLightEnabled = p.EdgeLightEnabled && triggerActive;
        if (EdgeLightOverlay.IsLightEnabled)
        {
            EdgeLightOverlay.EffectMode = p.EdgeLightEffect;
            EdgeLightOverlay.LightColorHex = p.EdgeLightColorHex;
            EdgeLightOverlay.Intensity = p.EdgeLightIntensity;
            if (EdgeLightAnimationService.IsAnimatedEffect(p.EdgeLightEffect))
            {
                _edgeLightPhase = EdgeLightAnimationService.StepPhase(_edgeLightPhase, dt, p.EdgeLightEffect, p.EdgeLightSpeed);
                EdgeLightOverlay.Phase = _edgeLightPhase;
            }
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

    private bool IsCursorInsideIslandShell()
    {
        try
        {
            if (!IsVisible || PresentationSource.FromVisual(IslandShell) == null)
                return false;

            double w = IslandShell.ActualWidth;
            double h = IslandShell.ActualHeight;
            if (w <= 1 || h <= 1) return false;

            var topLeft = IslandShell.PointToScreen(new System.Windows.Point(0, 0));
            var bottomRight = IslandShell.PointToScreen(new System.Windows.Point(w, h));
            var cursor = DesktopWindowHelper.GetCursorScreenPosition();

            const double tolerancePx = 6.0;
            return cursor.X >= topLeft.X - tolerancePx &&
                   cursor.X <= bottomRight.X + tolerancePx &&
                   cursor.Y >= topLeft.Y - tolerancePx &&
                   cursor.Y <= bottomRight.Y + tolerancePx;
        }
        catch
        {
            return IsMouseOver;
        }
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
        ExpandedDateText.Text = $"{DateTime.Now:dddd, d MMM} • {timeText}";

        string batteryOrVol = _sysMonitorVm.HasBattery
            ? $"{_sysMonitorVm.BatteryPercent}%"
            : $"Vol {_sysMonitorVm.MasterVolumePercent}%";
        CompactRightBatteryText.Text = batteryOrVol;
        ExpandedBatteryText.Text = batteryOrVol;
        ExpandedBatteryBadge.Visibility = _sysMonitorVm.HasBattery ? Visibility.Visible : Visibility.Collapsed;

        CompactWeatherText.Text = _weatherVm.TemperatureDisplay;

        var set = p.CompactWidgetsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool isCustomLayout = p.RestingLayout == NotchRestingLayout.Custom;
        bool showCpuWidget = set.Contains("System") || set.Contains("CPU");

        string sysCompact = BuildIslandMonitorText(p);
        CompactSystemText.Text = string.IsNullOrEmpty(sysCompact)
            ? $"CPU {_sysMonitorVm.CpuPercent:0}%"
            : sysCompact;
        CompactSystemPill.Visibility = !string.IsNullOrEmpty(CompactSystemText.Text)
            && ((isCustomLayout && showCpuWidget) || p.IslandMonitorLayout == IslandMonitorLayout.FullPreview)
            && !HasActiveLiveActivity()
            && p.RestingLayout != NotchRestingLayout.EyesOnly
            && p.CompactNotchMode != CompactNotchMode.VerticalMascot
            ? Visibility.Visible
            : Visibility.Collapsed;

        ExpandedSystemText.Text =
            $"CPU {_sysMonitorVm.CpuPercent:0}%  •  RAM {_sysMonitorVm.RamPercent:0}%  •  Disk {_sysMonitorVm.SelectedDrivePercent:0}%  •  Net {_sysMonitorVm.NetworkDownKbps:0} KB/s  •  Vol {_sysMonitorVm.MasterVolumePercent}%";

        ExpandedMusicTitle.Text = _musicVm.TrackTitle;
        ExpandedMusicArtist.Text = string.IsNullOrWhiteSpace(_musicVm.AlbumTitle)
            ? _musicVm.TrackArtist
            : $"{_musicVm.TrackArtist} • {_musicVm.AlbumTitle}";
        ExpandedMusicSourceApp.Text = _musicVm.SourceAppName;
        ExpandedMusicArt.Source = _musicVm.AlbumArt;
        ExpandedMusicArtBorder.Visibility = _musicVm.AlbumArt != null ? Visibility.Visible : Visibility.Collapsed;
        ExpandedPlayBtn.Content = _musicVm.IsPlaying ? "⏸" : "▶";
        ExpandedPlayBtn.IsEnabled = _musicVm.CanPlayPause;
        ExpandedMusicPrevBtn.IsEnabled = _musicVm.CanPrevious;
        ExpandedMusicNextBtn.IsEnabled = _musicVm.CanNext;
        ExpandedMusicSeekSlider.IsEnabled = _musicVm.CanSeek;
        ExpandedMusicSeekSlider.Maximum = Math.Max(1, _musicVm.DurationSeconds);
        if (!ExpandedMusicSeekSlider.IsMouseCaptureWithin)
            ExpandedMusicSeekSlider.Value = Math.Clamp(_musicVm.PositionSeconds, 0, Math.Max(1, _musicVm.DurationSeconds));
        ExpandedMusicElapsedText.Text = _musicVm.ElapsedText;
        ExpandedMusicDurationText.Text = _musicVm.DurationText;

        ExpandedMusicCard.Visibility = (_musicVm.IsPlaying || _musicVm.IsExternalSessionActive || p.ShowMusicWidgetWhenIdle)
            ? Visibility.Visible
            : Visibility.Collapsed;
        CompactMusicText.Text = _musicVm.IsPlaying ? $"♫ {_musicVm.TrackTitle}" : "♫ Music";
        CompactMusicPill.Visibility = p.IntegrationMusicEnabled && set.Contains("Music") && (_musicVm.IsPlaying || isCustomLayout)
            ? Visibility.Visible
            : Visibility.Collapsed;

        ExpandedTimerHeadline.Text = _timerVm.DisplayTime;
        ExpandedTimerStatus.Text = _timerVm.IsRunning
            ? (_timerVm.IsBreakPhase ? "Break" : "Focusing")
            : "Ready";
        ExpandedTimerToggleBtn.Content = _timerVm.IsRunning ? "⏸" : "▶";
        ExpandedActiveTimerBlock.Visibility = _timerVm.IsRunning ? Visibility.Visible : Visibility.Collapsed;
        ExpandedIdleFocusBtn.Content = _timerVm.IsRunning ? "⏸ Pause" : "▶ Focus";
        CompactTimerText.Text = _timerVm.DisplayTime;
        CompactTimerPill.Visibility = p.IntegrationTimerEnabled && set.Contains("Timer") && (_timerVm.IsRunning || isCustomLayout)
            ? Visibility.Visible
            : Visibility.Collapsed;

        string dropSummary = _integrations.GetActiveTransfersSummary();
        ExpandedDropHeadline.Text = _dropServer.IsRunning ? dropSummary : string.Empty;
        bool hasTransferInProgress = _dropServer.ActiveTransfers.Any(t => t.Status == TransferStatus.InProgress);
        ExpandedDropCancelBtn.Visibility = hasTransferInProgress ? Visibility.Visible : Visibility.Collapsed;
        ExpandedActiveDropBlock.Visibility = (_dropServer.IsRunning || hasTransferInProgress) ? Visibility.Visible : Visibility.Collapsed;
        CompactTransferText.Text = _dropServer.IsRunning ? dropSummary : "Drop";
        CompactTransferPill.Visibility = p.IntegrationFileTransferEnabled && set.Contains("Transfer") && (_dropServer.IsRunning || isCustomLayout)
            ? Visibility.Visible
            : Visibility.Collapsed;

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

        if (_isExpanded || _animation.State == IslandTransitionState.Expanding)
        {
            RefreshExpandedCommandCentre(p, hasTransferInProgress);
        }

        bool isVerticalMascot = !_isExpanded && p.CompactNotchMode == CompactNotchMode.VerticalMascot && p.NotchStyle != NotchVisualStyle.Line;
        bool eyesOnly = IsEyesOnlyCollapsedMode(p);
        bool liveNow = HasActiveLiveActivity();
        bool stateKey = eyesOnly || liveNow;
        if (stateKey != _lastCompactVisualState && _animation.State is IslandTransitionState.Collapsed or IslandTransitionState.Expanded)
        {
            _lastCompactVisualState = stateKey;
            ApplyProfileLayout(p, animate: true);
        }
        else
        {
            ApplyCompactWidgetVisibility(p, eyesOnly, isVerticalMascot);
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

        if (_animation.State == IslandTransitionState.Collapsing && !_isExpanded)
        {
            SetExpanded(true);
            return;
        }

        if (FloatingIslandInteractionController.ShouldExpandOnHover(_isExpanded, p.ExpandOnHover, p.OpenTrigger, _interaction.IsDragging))
        {
            _hoverOpenTimer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(p.HoverDelayMs, 0, 1000));
            _hoverOpenTimer.Start();
        }
    }

    private void OnIslandMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _hoverOpenTimer.Stop();
        _holdActionTimer.Stop();

        var p = _settings.Current;
        if (FloatingIslandInteractionController.ShouldCollapseOnPointerExit(
                _isExpanded, _isPinned, p.AutoCollapse, p.GestureMoveAwayCollapseEnabled,
                _isQuickNoteFocused, _interaction.IsDragging, _isContextMenuOpen))
        {
            _collapseDelayTimer.Interval = TimeSpan.FromMilliseconds(FloatingIslandAnimationController.HoverExitGraceMs);
            _collapseDelayTimer.Start();
        }
    }

    private void OnShellMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;

        var src = e.OriginalSource as DependencyObject;
        bool hitInteractive = src != null && IsInteractiveControl(src);
        bool hitExpandedMascot = _isExpanded && src != null && IsInsideExpandedMascot(src);

        if (hitInteractive)
        {
            _interaction.CancelPress();
            return;
        }

        var cursor = DesktopWindowHelper.GetCursorScreenPosition();
        _holdActionTriggered = false;
        _interaction.BeginPress(cursor.X, cursor.Y, hitInteractive, hitExpandedMascot);

        _dragStartCursorX = cursor.X;
        _dragStartVisibleLeftDip = Left + 14.0;
        var monitors = DesktopWindowHelper.GetMonitors();
        var p = _settings.Current;
        double shadowTopMargin = p.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line ? 0.0 : 14.0;
        var placement = _positioning.ResolvePlacement(p, monitors, Math.Max(40, Width - 28), _activeFollowMonitorIndex, 14.0, shadowTopMargin);
        _dragMonitor = placement.Monitor;

        if (p.GestureHoldQuickActionsEnabled && !hitExpandedMascot)
            _holdActionTimer.Start();
    }

    private void OnShellMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_interaction.IsPressed || e.LeftButton != MouseButtonState.Pressed) return;

        var p = _settings.Current;
        var curScreen = DesktopWindowHelper.GetCursorScreenPosition();
        double dpi = _dragMonitor?.DpiScale > 0 ? _dragMonitor.DpiScale : 1.0;

        var moveOutcome = _interaction.HandleMove(
            curScreen.X,
            curScreen.Y,
            dpi,
            SystemParameters.MinimumHorizontalDragDistance,
            SystemParameters.MinimumVerticalDragDistance,
            p.DragToPositionEnabled,
            p.IsPositionLocked);

        if (moveOutcome == ShellMoveOutcome.LockedWarning)
        {
            ShowTemporaryBanner("🔒 Position Locked");
            return;
        }

        if (moveOutcome == ShellMoveOutcome.None)
            return;

        if (moveOutcome == ShellMoveOutcome.StartDrag)
        {
            _holdActionTimer.Stop();
            _hoverOpenTimer.Stop();
            _collapseDelayTimer.Stop();
            BeginAnimation(LeftProperty, null);
            IslandShell.CaptureMouse();
            DragPositionBadge.Visibility = Visibility.Visible;
        }

        double deltaDip = (curScreen.X - _dragStartCursorX) / dpi;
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
        if (e.ChangedButton != MouseButton.Left) return;

        _holdActionTimer.Stop();
        var src = e.OriginalSource as DependencyObject;
        bool hitInteractive = src != null && IsInteractiveControl(src);
        bool hitExpandedMascot = _isExpanded && src != null && IsInsideExpandedMascot(src);

        var outcome = _interaction.EndPress(
            e.ClickCount,
            _settings.Current.GestureDoubleClickExpandEnabled,
            _holdActionTriggered,
            hitInteractive,
            hitExpandedMascot,
            Environment.TickCount64);

        if (IslandShell.IsMouseCaptured)
            IslandShell.ReleaseMouseCapture();

        if (outcome == ShellReleaseOutcome.CommitDrag)
        {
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

        if (outcome == ShellReleaseOutcome.ToggleExpand)
        {
            SetExpanded(!_isExpanded);
            string kind = _settings.Current.GestureDoubleClickExpandEnabled ? "Double-Click Expand" : "Single-Click Expand";
            _gestures.Report(kind, _isExpanded ? "Expanded" : "Collapsed");
        }
    }

    private void OnShellLostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _holdActionTimer.Stop();
        if (_interaction.IsDragging)
            DragPositionBadge.Visibility = Visibility.Collapsed;
        _interaction.CancelPress();
    }

    private void OnIslandContextMenuOpened(object sender, RoutedEventArgs e)
    {
        _isContextMenuOpen = true;
        _collapseDelayTimer.Stop();
        CtxExpandCollapseItem.Header = _isExpanded ? "Collapse Island" : "Expand Island";
        CtxPinItem.IsChecked = _isPinned;
        CtxSwitchNotchModeItem.Header = _settings.Current.CompactNotchMode == CompactNotchMode.VerticalMascot
            ? "Switch to Slim Status Notch"
            : "Switch to Vertical Mascot Notch";
        CtxToggleEyesItem.IsChecked = _settings.Current.EyesEnabled;
        CtxToggleEdgeLightItem.IsChecked = _settings.Current.EdgeLightEnabled;
    }

    private void OnCtxToggleCompactModeClick(object sender, RoutedEventArgs e)
    {
        var prof = _settings.Current.Clone();
        prof.CompactNotchMode = prof.CompactNotchMode == CompactNotchMode.VerticalMascot
            ? CompactNotchMode.HorizontalStatus
            : CompactNotchMode.VerticalMascot;
        _ = _settings.SaveAsync(prof);
    }

    private void OnIslandContextMenuClosed(object sender, RoutedEventArgs e)
    {
        _isContextMenuOpen = false;
        var p = _settings.Current;
        if (_isExpanded && !IsCursorInsideIslandShell() &&
            FloatingIslandInteractionController.ShouldCollapseOnPointerExit(
                _isExpanded, _isPinned, p.AutoCollapse, p.GestureMoveAwayCollapseEnabled,
                _isQuickNoteFocused, _interaction.IsDragging, _isContextMenuOpen))
        {
            _collapseDelayTimer.Start();
        }
    }

    private void OnCtxToggleExpandClick(object sender, RoutedEventArgs e)
        => SetExpanded(!_isExpanded);

    private void OnCtxToggleEyesClick(object sender, RoutedEventArgs e)
    {
        var prof = _settings.Current.Clone();
        prof.EyesEnabled = !prof.EyesEnabled;
        _ = _settings.SaveAsync(prof);
    }

    private void OnCtxToggleEdgeLightClick(object sender, RoutedEventArgs e)
    {
        var prof = _settings.Current.Clone();
        prof.EdgeLightEnabled = !prof.EdgeLightEnabled;
        _ = _settings.SaveAsync(prof);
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
            if (d is System.Windows.Controls.Primitives.TextBoxBase
                or System.Windows.Controls.Primitives.ButtonBase
                or Selector
                or Slider
                or System.Windows.Controls.Primitives.ScrollBar
                or Thumb
                or MenuBase)
                return true;
            d = VisualTreeHelper.GetParent(d);
        }
        return false;
    }

    private bool IsInsideExpandedMascot(DependencyObject d)
    {
        while (d != null)
        {
            if (ReferenceEquals(d, ExpandedMascot))
                return true;
            d = VisualTreeHelper.GetParent(d);
        }
        return false;
    }

    private void OnTogglePinClick(object sender, RoutedEventArgs e)
    {
        _isPinned = !_isPinned;
        if (_isPinned)
        {
            _collapseDelayTimer.Stop();
            if (!_isExpanded) SetExpanded(true);
        }
        SyncPinButtonVisual();
    }

    private void RefreshExpandedCommandCentre(CustomizationProfile p, bool hasTransferInProgress)
    {
        // Focus & Screen Time summary
        ExpandedScreenTimeTotal.Text = string.IsNullOrWhiteSpace(_focusRadarVm.TotalUsageText)
            ? "0m today"
            : $"{_focusRadarVm.TotalUsageText} today";

        var topApp = _focusRadarVm.DailyApps.FirstOrDefault();
        ExpandedScreenTimeTopApp.Text = topApp != null
            ? $"{topApp.AppName} • {topApp.DurationDisplay}"
            : !string.IsNullOrWhiteSpace(_focusRadarVm.CurrentActiveApp)
                ? $"Active: {_focusRadarVm.CurrentActiveApp}"
                : "Ready for focus";

        // Compact Weather
        double? curTemp = _weatherVm.CurrentWeather?.TemperatureC;
        string tempPart = curTemp.HasValue
            ? $"{Math.Round(curTemp.Value):0}°"
            : _weatherVm.TemperatureDisplay.Replace("C", string.Empty).Replace("F", string.Empty);
        string cond = _weatherVm.CurrentWeather?.ConditionLabel ?? "Weather";
        string city = _weatherVm.CurrentWeather?.LocationName ?? p.WeatherLocation;
        ExpandedWeatherHeadline.Text = $"{tempPart} • {cond} ({city})";
        var todayDaily = _weatherVm.CurrentWeather?.Daily.FirstOrDefault();
        ExpandedWeatherRange.Text = todayDaily != null
            ? $"H {Math.Round(todayDaily.MaxTempC):0}°  L {Math.Round(todayDaily.MinTempC):0}°"
            : $"Wind {(_weatherVm.CurrentWeather?.WindSpeedKmh ?? 0):0} km/h";
        ExpandedWeatherGlyph.Text = ResolveWeatherGlyph(cond, DateTime.Now.Hour);

        // Single Latest Clipboard Item (hidden when empty to keep view minimal)
        _latestClipboardEntry = _clipboardVm.Entries.FirstOrDefault();
        if (_latestClipboardEntry == null)
        {
            ExpandedLatestClipRow.Visibility = Visibility.Collapsed;
            ExpandedLatestClipText.Text = string.Empty;
        }
        else
        {
            string preview = string.IsNullOrWhiteSpace(_latestClipboardEntry.PreviewText)
                ? _latestClipboardEntry.Content
                : _latestClipboardEntry.PreviewText;
            ExpandedLatestClipText.Text = preview.Replace('\r', ' ').Replace('\n', ' ').Trim();
            ExpandedLatestClipRow.Visibility = Visibility.Visible;
        }

        // Latest Note header snippet
        var latestNote = _notesVm.Notes.FirstOrDefault();
        if (latestNote == null)
        {
            ExpandedLatestNoteText.Text = string.Empty;
        }
        else
        {
            string title = !string.IsNullOrWhiteSpace(latestNote.Title) && !string.Equals(latestNote.Title, "Untitled Note", StringComparison.OrdinalIgnoreCase)
                ? latestNote.Title
                : latestNote.Content;
            ExpandedLatestNoteText.Text = string.IsNullOrWhiteSpace(title) ? string.Empty : title.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        // Contextual Active Events Strip (hidden when idle)
        string recBanner = p.IntegrationScreenCaptureEnabled && _systemVm.IsRecording
            ? (_systemVm.IsRecordingPaused ? "Recording Paused" : $"Recording {_systemVm.RecordingElapsedText}")
            : (_isTempNotificationActive ? _tempNotificationText : string.Empty);
        ExpandedLiveAlertText.Text = recBanner;

        bool showLiveStrip = _timerVm.IsRunning
            || hasTransferInProgress
            || _dropServer.IsRunning
            || !string.IsNullOrEmpty(recBanner);
        ExpandedLiveStrip.Visibility = showLiveStrip ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCopyLatestClipClick(object sender, RoutedEventArgs e)
    {
        if (_latestClipboardEntry != null)
            _ = _clipboardVm.CopyEntryAsync(_latestClipboardEntry);
    }

    private static string ResolveWeatherGlyph(string condition, int localHour)
    {
        string lower = condition.ToLowerInvariant();
        if (lower.Contains("thunder") || lower.Contains("storm")) return "⛈";
        if (lower.Contains("rain") || lower.Contains("drizzle") || lower.Contains("shower")) return "🌧";
        if (lower.Contains("snow")) return "❄";
        if (lower.Contains("cloud") || lower.Contains("overcast") || lower.Contains("fog")) return "☁";
        return localHour is >= 19 or < 6 ? "🌙" : "☀";
    }

    private static string FormatRelativeTime(DateTime utcTime)
    {
        var diff = DateTime.UtcNow - utcTime;
        if (diff.TotalSeconds < 90) return "now";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h";
        return $"{(int)diff.TotalDays}d";
    }

    private void SyncPinButtonVisual()
    {
        if (PinButton == null) return;
        PinButton.Background = _isPinned
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x20, 0x29, 0x38))
            : System.Windows.Media.Brushes.Transparent;
        PinButton.Foreground = _isPinned
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x85, 0x85, 0xFF))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xA4, 0xAF, 0xC0));
    }

    private void OnCloseExpandedClick(object sender, RoutedEventArgs e)
    {
        _isPinned = false;
        SyncPinButtonVisual();
        SetExpanded(false);
    }

    private void OnOpenDashboardClick(object sender, RoutedEventArgs e)
        => ((App)System.Windows.Application.Current).OpenDashboardTab("Overview");

    private void OnOpenCommandPaletteClick(object sender, RoutedEventArgs e)
        => ((App)System.Windows.Application.Current).OpenCommandPalette();

    private void OnQuickToolClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string tab)
            ((App)System.Windows.Application.Current).OpenDashboardTab(tab);
    }

    private void OnMusicPrevClick(object sender, RoutedEventArgs e) => _musicVm.Previous();
    private void OnMusicPlayPauseClick(object sender, RoutedEventArgs e) => _musicVm.PlayPause();
    private void OnMusicNextClick(object sender, RoutedEventArgs e) => _musicVm.Next();
    private void OnMusicSeekMouseUp(object sender, MouseButtonEventArgs e) => _musicVm.SeekToSeconds(ExpandedMusicSeekSlider.Value);

    private void OnNotifPillClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var app = (App)System.Windows.Application.Current;
        if (_lastNotifCategory == NotificationCategory.Clipboard)
            app.OpenClipboardEntryHighlight();
        else if (_lastNotifCategory == NotificationCategory.Music)
            SetExpanded(true);
        else
            app.OpenDashboardTab("Notifications");
    }

    private void OnQuickNoteGotFocus(object sender, RoutedEventArgs e) => _isQuickNoteFocused = true;
    private void OnQuickNoteLostFocus(object sender, RoutedEventArgs e) => _isQuickNoteFocused = false;

    private async void OnQuickNoteKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await SaveQuickNoteFromIslandAsync();
    }

    private async void OnSaveQuickNoteClick(object sender, RoutedEventArgs e)
        => await SaveQuickNoteFromIslandAsync();

    private async Task SaveQuickNoteFromIslandAsync()
    {
        if (string.IsNullOrWhiteSpace(QuickNoteBox.Text)) return;
        _notesVm.QuickNoteInput = QuickNoteBox.Text;
        await _notesVm.SaveQuickNoteAsync();
        QuickNoteBox.Text = string.Empty;
        RefreshHud();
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
