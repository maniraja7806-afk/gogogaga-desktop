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
using GogoGaga.Core.Notifications;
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
    private readonly SmartNotchNotificationQueue _notificationQueue = new();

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

    private string _activeExpandedRoute = "Home";
    private string? _navDragRoute;
    private System.Windows.Point _navDragStartPoint;
    private bool _confirmingClipClear;
    private bool _inlineComboInitializing;
    private readonly Dictionary<string, double> _inPlaceScrollOffsets = new(StringComparer.OrdinalIgnoreCase);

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
                _gestures.Report("Hold Quick Actions", "Expanded Floating Island");
                SetExpanded(true);
            }
        };

        CompactMascot.Controller = _mascotController;
        ExpandedMascot.Controller = _mascotController;

        _animation.TransitionCompleted += (_, isExpandedNow) =>
        {
            ExpandedView.Width = double.NaN;
            ExpandedView.Height = double.NaN;
            if (!isExpandedNow)
            {
                var p = _settings.Current;
                bool isMin = p.VisibilityMode == NotchVisibilityMode.Minimal && !HasActiveLiveActivity();
                bool eyes = IsEyesOnlyCollapsedMode(p);
                double cw = isMin ? 110 : (p.NotchStyle == NotchVisualStyle.Line ? CustomizationProfile.FixedCompactWidth : (eyes ? CustomizationProfile.EyeModeCompactWidth : CustomizationProfile.FixedCompactWidth));
                double ch = isMin ? 12 : (p.NotchStyle == NotchVisualStyle.Line ? 14 : (eyes ? CustomizationProfile.EyeModeCompactHeight : CustomizationProfile.FixedCompactHeight));
                double shadowTop = p.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line ? 0.0 : 12.0;
                var monitors = DesktopWindowHelper.GetMonitors();
                var placement = _positioning.ResolvePlacement(p, monitors, cw, _activeFollowMonitorIndex, 14.0, shadowTop);
                UnlockWindowBounds();
                Width = cw + 28.0;
                Height = ch + shadowTop + 14.0;
                Left = placement.WindowLeftDip;
                Top = placement.WindowTopDip;
                _lastSettledCompactWindowW = Width;
                _lastSettledCompactWindowH = Height;
                LockCompactBounds();
            }
        };

        _notificationQueue.NotificationActivated += (_, args) => OnQueueNotificationActivated(args.Item, args.ReplacedPrevious);
        _notificationQueue.RestoreEyesRequested += (_, _) => OnQueueRestoreEyesRequested();

        _notifBannerTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        _notifBannerTimer.Tick += (_, _) => _notificationQueue.Tick();

        _hoverOpenTimer = new DispatcherTimer();
        _hoverOpenTimer.Tick += (_, _) =>
        {
            _hoverOpenTimer.Stop();
            var p = _settings.Current;
            bool transitioning = _animation.State is IslandTransitionState.Expanding or IslandTransitionState.Collapsing;
            if ((IsMouseOver || IsCursorInsideIslandShell()) &&
                _interaction.CanExpandOnHover(_isExpanded, transitioning, p.ExpandOnHover, p.OpenTrigger, Environment.TickCount64))
            {
                SetExpanded(true);
            }
        };

        _settings.ProfileChanged += (_, p) => Dispatcher.Invoke(() =>
        {
            ApplyProfileLayout(p, animate: false);
            RefreshHud();
            SyncEdgeLightImmediate(p);
            RebuildCustomNavDock();
        });
        _positioning.PositionPersistenceRequested += (_, _) => Dispatcher.Invoke(PersistCurrentPlacementImmediately);
        _positioning.DisplayOrPowerRestored += (_, _) => Dispatcher.Invoke(() =>
        {
            _interaction.CancelPress();
            _hoverOpenTimer?.Stop();
            _collapseDelayTimer?.Stop();
            ApplyProfileLayout(_settings.Current, animate: false);
            RefreshHud();
        });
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
            NotificationDot.Visibility = IsExclusiveEyeOnlyLayout(_settings.Current)
                ? Visibility.Collapsed
                : Visibility.Visible;
            string banner = rec.Category == NotificationCategory.Clipboard && !string.IsNullOrWhiteSpace(rec.Message)
                ? $"{rec.Title}: {rec.Message}"
                : rec.Title;
            ShowTemporaryBanner(banner, rec.Category);
        });
        _sysMonitorVm.LiveSystemAlert += (_, alertText) => Dispatcher.InvokeAsync(() =>
        {
            ShowTemporaryBanner(alertText, NotificationCategory.Performance);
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
            RebuildCustomNavDock();
            NavigateInPlace("Home", animate: false);
            ApplyProfileLayout(_settings.Current, animate: false, allowShowWindow: false);
            RefreshHud();
            SyncPinButtonVisual();
            AttachRenderingLoop();
            _hudRefreshTimer.Start();
        };
        Unloaded += (_, _) => DetachRenderingLoop();
        Closing += (_, _) =>
        {
            _notifBannerTimer.Stop();
            _hudRefreshTimer.Stop();
            _collapseDelayTimer.Stop();
            _hoverOpenTimer.Stop();
            _holdActionTimer.Stop();
            _notificationQueue.Clear();
            PersistCurrentPlacementImmediately();
            DetachRenderingLoop();
        };
    }

    public void ApplyInitialStartupPlacement()
    {
        SyncMascotPresets();
        ApplyProfileLayout(_settings.Current, animate: false, allowShowWindow: false);
    }

    private double _currentShellRadius = 19.0;

    private void ApplyShellCornerRadius(double radius)
    {
        double clamped = Math.Clamp(radius, 4.0, 32.0);
        _currentShellRadius = clamped;
        bool flushTop = _settings.Current.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line;
        var shellRadius = flushTop
            ? new CornerRadius(0, 0, clamped, clamped)
            : new CornerRadius(clamped);

        IslandShell.CornerRadius = shellRadius;
        EdgeLightOverlay.CornerRadiusValue = shellRadius;
        UpdateIslandShellClip();
    }

    private void OnIslandShellSizeChanged(object sender, SizeChangedEventArgs e)
        => UpdateIslandShellClip();

    private void UpdateIslandShellClip()
    {
        double w = IslandShell.ActualWidth;
        double h = IslandShell.ActualHeight;
        if (w <= 2 || h <= 2) return;
        double r = Math.Min(_currentShellRadius, Math.Min(w, h) * 0.5);
        bool flushTop = _settings.Current.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line;
        var cr = flushTop ? new CornerRadius(0, 0, r, r) : new CornerRadius(r);
        var clipGeo = NotchEdgeLightControl.BuildRoundedRectPath(new Rect(0, 0, w, h), cr, isFilled: true);
        clipGeo.Freeze();
        IslandShell.Clip = clipGeo;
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

    private void ShowTemporaryBanner(string text, NotificationCategory category = NotificationCategory.System)
    {
        var p = _settings.Current;
        if (!p.IntegrationNotificationsEnabled && category != NotificationCategory.System && category != NotificationCategory.Performance)
        {
            return;
        }

        double durationSec = GetConfiguredNotificationDurationSeconds(p);
        _notificationQueue.Enqueue(text, category, durationSec);
        if (!_notifBannerTimer.IsEnabled)
        {
            _notifBannerTimer.Start();
        }
    }

    private static double GetConfiguredNotificationDurationSeconds(CustomizationProfile p)
    {
        if (p.NotificationDurationSeconds >= 0.5)
        {
            return Math.Clamp(p.NotificationDurationSeconds, 0.5, 15.0);
        }

        return Math.Clamp(p.NotificationToastDurationSeconds > 0 ? p.NotificationToastDurationSeconds : 2.0, 0.5, 15.0);
    }

    private void OnQueueNotificationActivated(NotchNotificationItem item, bool replacedPrevious)
    {
        _tempNotificationText = item.Text;
        _lastNotifCategory = item.Category;
        _isTempNotificationActive = true;

        CompactQueueNotifText.Text = item.Text;
        NotifCategoryDot.Fill = ResolveNotificationAccentBrush(item.Category);

        if (!_isExpanded && _settings.Current.VisibilityMode != NotchVisibilityMode.Minimal)
        {
            if (IsExclusiveEyeOnlyLayout(_settings.Current))
            {
                ApplyProfileLayout(_settings.Current, animate: true);
            }
            AnimateCompactNotificationEnter(replacedPrevious);
        }

        RefreshHud();
    }

    private void OnQueueRestoreEyesRequested()
    {
        _notifBannerTimer.Stop();
        _isTempNotificationActive = false;
        _tempNotificationText = string.Empty;

        if (!_isExpanded && _settings.Current.VisibilityMode != NotchVisibilityMode.Minimal)
        {
            AnimateCompactNotificationExitToEyes();
            if (IsExclusiveEyeOnlyLayout(_settings.Current))
            {
                ApplyProfileLayout(_settings.Current, animate: true);
            }
        }
        else
        {
            ResetMascotAndNotificationOverlayImmediate();
        }

        RefreshHud();
    }

    private void AnimateCompactNotificationEnter(bool replacedPrevious)
    {
        bool reduced = _settings.Current.ReducedMotion;
        int outMs = reduced ? 1 : 150;
        int inMs = reduced ? 1 : 210;

        CompactTempNotifHost.Visibility = Visibility.Visible;

        if (!replacedPrevious)
        {
            // Smoothly dim & tuck the eyes / compact widgets out of the way
            AnimationHelpers.AnimateProperty(CompactMascot, OpacityProperty, 0.0, outMs);
            AnimationHelpers.AnimateProperty(CompactMascotScale, ScaleTransform.ScaleXProperty, 0.88, outMs);
            AnimationHelpers.AnimateProperty(CompactMascotScale, ScaleTransform.ScaleYProperty, 0.88, outMs);
            AnimationHelpers.AnimateProperty(CompactMascotTranslate, TranslateTransform.YProperty, -4.0, outMs);

            if (!IsExclusiveEyeOnlyLayout(_settings.Current))
            {
                AnimationHelpers.AnimateProperty(CompactCenterPanel, OpacityProperty, 0.0, outMs);
                AnimationHelpers.AnimateProperty(CompactRightGroup, OpacityProperty, 0.0, outMs);
            }

            NotifHostTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            NotifHostTranslate.Y = reduced ? 0.0 : 8.0;
            NotifHostScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            NotifHostScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            NotifHostScale.ScaleX = reduced ? 1.0 : 0.94;
            NotifHostScale.ScaleY = reduced ? 1.0 : 0.94;
            CompactTempNotifHost.BeginAnimation(OpacityProperty, null);
            CompactTempNotifHost.Opacity = reduced ? 1.0 : 0.0;
        }
        else
        {
            // Smooth queued notification swap without flickering eyes back in between
            NotifHostTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            NotifHostTranslate.Y = reduced ? 0.0 : 6.0;
            CompactTempNotifHost.BeginAnimation(OpacityProperty, null);
            CompactTempNotifHost.Opacity = reduced ? 1.0 : 0.35;
        }

        AnimationHelpers.AnimateProperty(CompactTempNotifHost, OpacityProperty, 1.0, inMs);
        AnimationHelpers.AnimateProperty(NotifHostTranslate, TranslateTransform.YProperty, 0.0, inMs);
        AnimationHelpers.AnimateProperty(NotifHostScale, ScaleTransform.ScaleXProperty, 1.0, inMs);
        AnimationHelpers.AnimateProperty(NotifHostScale, ScaleTransform.ScaleYProperty, 1.0, inMs);
    }

    private void AnimateCompactNotificationExitToEyes()
    {
        bool reduced = _settings.Current.ReducedMotion;
        int outMs = reduced ? 1 : 170;
        int inMs = reduced ? 1 : 220;

        var fadeOut = new System.Windows.Media.Animation.DoubleAnimation(0.0, TimeSpan.FromMilliseconds(outMs))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase
            {
                EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut
            }
        };
        fadeOut.Completed += (_, _) =>
        {
            if (!_isTempNotificationActive)
            {
                CompactTempNotifHost.Visibility = Visibility.Collapsed;
            }
        };
        CompactTempNotifHost.BeginAnimation(OpacityProperty, fadeOut);
        AnimationHelpers.AnimateProperty(NotifHostTranslate, TranslateTransform.YProperty, -6.0, outMs);
        AnimationHelpers.AnimateProperty(NotifHostScale, ScaleTransform.ScaleXProperty, 0.94, outMs);
        AnimationHelpers.AnimateProperty(NotifHostScale, ScaleTransform.ScaleYProperty, 0.94, outMs);

        AnimationHelpers.AnimateProperty(CompactMascot, OpacityProperty, 1.0, inMs);
        AnimationHelpers.AnimateProperty(CompactMascotScale, ScaleTransform.ScaleXProperty, 1.0, inMs);
        AnimationHelpers.AnimateProperty(CompactMascotScale, ScaleTransform.ScaleYProperty, 1.0, inMs);
        AnimationHelpers.AnimateProperty(CompactMascotTranslate, TranslateTransform.YProperty, 0.0, inMs);

        if (!IsExclusiveEyeOnlyLayout(_settings.Current))
        {
            AnimationHelpers.AnimateProperty(CompactCenterPanel, OpacityProperty, 1.0, inMs);
            AnimationHelpers.AnimateProperty(CompactRightGroup, OpacityProperty, 1.0, inMs);
        }
    }

    private void ResetMascotAndNotificationOverlayImmediate()
    {
        CompactTempNotifHost.BeginAnimation(OpacityProperty, null);
        CompactTempNotifHost.Opacity = 0.0;
        CompactTempNotifHost.Visibility = Visibility.Collapsed;

        CompactMascot.BeginAnimation(OpacityProperty, null);
        CompactMascot.Opacity = 1.0;
        CompactMascotScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        CompactMascotScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        CompactMascotScale.ScaleX = 1.0;
        CompactMascotScale.ScaleY = 1.0;
        CompactMascotTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        CompactMascotTranslate.Y = 0.0;

        CompactCenterPanel.BeginAnimation(OpacityProperty, null);
        CompactCenterPanel.Opacity = 1.0;
        CompactRightGroup.BeginAnimation(OpacityProperty, null);
        CompactRightGroup.Opacity = 1.0;
    }

    private static SolidColorBrush ResolveNotificationAccentBrush(NotificationCategory category) => category switch
    {
        NotificationCategory.Music => new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x34, 0xD3, 0x99)),
        NotificationCategory.Clipboard => new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x38, 0xBD, 0xF8)),
        NotificationCategory.FileTransfer or NotificationCategory.Download => new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xA8, 0x55, 0xF7)),
        NotificationCategory.Performance or NotificationCategory.Battery => new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xF5, 0x9E, 0x0B)),
        _ => new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x85, 0x85, 0xFF))
    };

    private void SyncMascotPresets()
    {
        var appearance = _mascotVm.EyeAppearance.LiveConfig ?? _settings.Current.MascotAppearance;
        CompactMascot.EyePreset = _mascotVm.ActiveEyePreset;
        CompactMascot.MascotPreset = _mascotVm.ActiveMascotPreset;
        CompactMascot.Appearance = appearance;
        CompactMascot.InvalidateAnimationFrame();

        ExpandedMascot.EyePreset = _mascotVm.ActiveEyePreset;
        ExpandedMascot.MascotPreset = _mascotVm.ActiveMascotPreset;
        ExpandedMascot.Appearance = appearance;
        ExpandedMascot.InvalidateAnimationFrame();
        _mascotController.SetBaseExpression(_mascotVm.ActiveMascotPreset.DefaultExpression);
    }

    private bool HasActiveLiveActivity()
    {
        var p = _settings.Current;
        if (IsExclusiveEyeOnlyLayout(p))
        {
            return p.IntegrationNotificationsEnabled && _isTempNotificationActive;
        }

        return (p.IntegrationMusicEnabled && _musicVm.IsPlaying)
            || (p.IntegrationTimerEnabled && _timerVm.IsRunning)
            || (p.IntegrationFileTransferEnabled && _dropServer.IsRunning)
            || (p.IntegrationScreenCaptureEnabled && _systemVm.IsRecording)
            || (p.IntegrationNotificationsEnabled && _isTempNotificationActive);
    }

    private static bool IsExclusiveEyeOnlyLayout(CustomizationProfile p)
        => p.EyeOnlyMode
        && p.EyesEnabled
        && p.NotchStyle != NotchVisualStyle.Line;

    private bool IsEyesOnlyCollapsedMode(CustomizationProfile p)
        => !_isExpanded
        && p.EyesEnabled
        && p.NotchStyle != NotchVisualStyle.Line
        && p.VisibilityMode != NotchVisibilityMode.Minimal
        && (p.EyeOnlyMode || (p.RestingLayout == NotchRestingLayout.EyesOnly && !HasActiveLiveActivity()));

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

    private double _lastSettledCompactWindowW = CustomizationProfile.FixedCompactWidth + 28.0;
    private double _lastSettledCompactWindowH = CustomizationProfile.FixedCompactHeight + 14.0;

    private void UnlockWindowBounds()
    {
        MinWidth = 0;
        MinHeight = 0;
        MaxWidth = double.PositiveInfinity;
        MaxHeight = double.PositiveInfinity;
    }

    private void LockCompactBounds()
    {
        if (_isExpanded) return;
        MinWidth = _lastSettledCompactWindowW;
        MaxWidth = _lastSettledCompactWindowW;
        MinHeight = _lastSettledCompactWindowH;
        MaxHeight = _lastSettledCompactWindowH;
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
        bool eyesOnly = IsEyesOnlyCollapsedMode(p);
        bool notchFlush = p.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line;
        double shadowTopMargin = notchFlush ? 0.0 : 12.0;
        RootShadowGrid.Margin = new Thickness(14, shadowTopMargin, 14, 14);

        IslandShell.BorderThickness = new Thickness(1.0);
        IslandShell.Opacity = Math.Clamp(p.IslandTransparency, 0.35, 1.0);

        // Compact dimensions: tight fitted black pill in Eye Mode; full balanced pill in Status Mode / Notifs
        double compactW;
        double compactH;
        if (isMinimalCollapsed)
        {
            compactW = 110;
            compactH = 12;
        }
        else if (p.NotchStyle == NotchVisualStyle.Line)
        {
            compactW = CustomizationProfile.FixedCompactWidth;
            compactH = 14;
        }
        else if (eyesOnly && !_isTempNotificationActive && !HasActiveLiveActivity())
        {
            compactW = CustomizationProfile.EyeModeCompactWidth;
            compactH = CustomizationProfile.EyeModeCompactHeight;
        }
        else
        {
            compactW = CustomizationProfile.FixedCompactWidth;
            compactH = CustomizationProfile.FixedCompactHeight;
        }

        double maxRadiusForHeight = (_isExpanded ? p.IslandExpandedHeight : compactH) * 0.5;
        double targetCornerRadius = _isExpanded
            ? Math.Min(26, p.IslandCornerRadius)
            : (isMinimalCollapsed ? 6 : Math.Min(19.0, maxRadiusForHeight));

        if (p.NotchStyle == NotchVisualStyle.Notch)
        {
            IslandShell.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x07, 0x09, 0x0E));
            IslandShell.BorderBrush = new SolidColorBrush(_isExpanded
                ? System.Windows.Media.Color.FromRgb(0x29, 0x34, 0x47)
                : System.Windows.Media.Color.FromRgb(0x1F, 0x29, 0x3B));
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

        bool hasCompactPillBesideEyes = !eyesOnly || HasActiveLiveActivity();
        CompactMascot.Width = hasCompactPillBesideEyes ? 52 : 60;
        CompactMascot.Height = hasCompactPillBesideEyes ? 28 : 30;
        CompactMascot.ScaleMultiplier = 1.0;
        CompactMascot.Appearance = p.MascotAppearance;
        ExpandedMascot.Appearance = p.MascotAppearance;

        double visibleW = _isExpanded ? p.IslandExpandedWidth : compactW;
        double visibleH = _isExpanded ? p.IslandExpandedHeight : compactH;
        double targetW = visibleW + 28;
        double targetH = visibleH + shadowTopMargin + 14.0;
        if (!_isExpanded)
        {
            _lastSettledCompactWindowW = targetW;
            _lastSettledCompactWindowH = targetH;
        }

        var monitors = DesktopWindowHelper.GetMonitors();
        var placement = _positioning.ResolvePlacement(p, monitors, visibleW, _activeFollowMonitorIndex, 14.0, shadowTopMargin);
        double targetLeft = placement.WindowLeftDip;
        double targetTop = placement.WindowTopDip;

        bool sizeDiffers = _isExpanded || Math.Abs(Width - targetW) > 1.0 || Math.Abs(Height - targetH) > 1.0 ||
                           _animation.State is IslandTransitionState.Expanding or IslandTransitionState.Collapsing;
        bool shouldAnimateMorph = animate && !p.ReducedMotion && sizeDiffers;
        UnlockWindowBounds();

        if (shouldAnimateMorph)
        {
            // Keep ExpandedView inner layout fixed to target expanded size so cards never re-wrap/stretch during morph
            ExpandedView.Width = Math.Max(200, p.IslandExpandedWidth - 32);
            ExpandedView.Height = Math.Max(180, p.IslandExpandedHeight - 20);

            var expandedPlacement = _positioning.ResolvePlacement(p, monitors, p.IslandExpandedWidth, _activeFollowMonitorIndex, 14.0, shadowTopMargin);
            double canvasWinW = p.IslandExpandedWidth + 28.0;
            double canvasWinH = p.IslandExpandedHeight + shadowTopMargin + 14.0;

            double curShellW = IslandShell.ActualWidth > 4 ? IslandShell.ActualWidth : (Width > 28 ? Width - 28 : compactW);
            double curShellH = IslandShell.ActualHeight > 4 ? IslandShell.ActualHeight : (Height > shadowTopMargin + 14 ? Height - shadowTopMargin - 14 : compactH);
            double curShellScreenX = Left + 14.0 + IslandShellTranslate.X;

            // Anchor transparent host Window cleanly to expanded bounds so HWND never flickers per-frame
            Width = canvasWinW;
            Height = canvasWinH;
            Left = expandedPlacement.WindowLeftDip;
            Top = expandedPlacement.WindowTopDip;

            IslandShell.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            IslandShell.VerticalAlignment = System.Windows.VerticalAlignment.Top;
            IslandShell.Width = curShellW;
            IslandShell.Height = curShellH;
            IslandShellTranslate.X = curShellScreenX - expandedPlacement.VisibleLeftDip;
            if (_isExpanded && ExpandedView.Visibility != Visibility.Visible)
            {
                ExpandedView.Opacity = 0.0;
                ExpandedViewScale.ScaleX = 0.86;
                ExpandedViewScale.ScaleY = 0.86;
            }

            double endTranslateX = placement.VisibleLeftDip - expandedPlacement.VisibleLeftDip;

            _animation.AnimateShellMorph(
                this,
                AnimatedCornerRadiusProperty,
                IslandShell,
                IslandShellTranslate,
                visibleW,
                visibleH,
                endTranslateX,
                targetCornerRadius,
                CompactView,
                ExpandedView,
                MinimalBarView,
                CompactViewScale,
                ExpandedViewScale,
                _isExpanded,
                isMinimalCollapsed);
        }
        else if (animate && p.ReducedMotion)
        {
            ExpandedView.Width = double.NaN;
            ExpandedView.Height = double.NaN;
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
                isMinimalCollapsed,
                IslandShell,
                IslandShellTranslate,
                CompactViewScale,
                ExpandedViewScale);
        }
        else
        {
            // Keep smooth transition intact if currently mid-animation unless layout explicitly snaps
            if (_animation.State is IslandTransitionState.Expanding or IslandTransitionState.Collapsing)
                return;

            ExpandedView.Width = double.NaN;
            ExpandedView.Height = double.NaN;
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
                isMinimalCollapsed,
                IslandShell,
                IslandShellTranslate,
                CompactViewScale,
                ExpandedViewScale);
        }

        if (!_isExpanded && !shouldAnimateMorph)
        {
            LockCompactBounds();
        }

        ApplyCompactWidgetVisibility(p, eyesOnly);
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

    private void ApplyCompactWidgetVisibility(CustomizationProfile p, bool eyesOnly)
    {
        var set = p.CompactWidgetsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool eyesOn = p.EyesEnabled && p.EyeOnlyMode && p.NotchStyle != NotchVisualStyle.Line && p.VisibilityMode != NotchVisibilityMode.Minimal;
        ExpandedMascot.Visibility = p.EyesEnabled ? Visibility.Visible : Visibility.Collapsed;
        CompactMascot.Visibility = eyesOn ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumnSpan(CompactLeftGroup, 1);

        if (eyesOnly)
        {
            Grid.SetColumn(CompactLeftGroup, 1);
            CompactLeftGroup.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
            CompactLeftTimeText.Visibility = Visibility.Collapsed;
            CompactCenterPanel.Visibility = Visibility.Collapsed;
            CompactRightGroup.Visibility = Visibility.Collapsed;
            CompactBatteryCluster.Visibility = Visibility.Collapsed;
            NotificationDot.Visibility = Visibility.Collapsed;
            if (!_isTempNotificationActive && CompactTempNotifHost.Visibility != Visibility.Visible)
            {
                CompactMascot.Opacity = 1.0;
            }
            return;
        }

        Grid.SetColumn(CompactLeftGroup, 0);
        CompactLeftGroup.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        CompactCenterPanel.Visibility = Visibility.Visible;
        CompactRightGroup.Visibility = Visibility.Visible;
        if (!_isTempNotificationActive && CompactTempNotifHost.Visibility != Visibility.Visible)
        {
            CompactMascot.Opacity = 1.0;
            CompactCenterPanel.Opacity = 1.0;
            CompactRightGroup.Opacity = 1.0;
        }

        bool hasLive = HasActiveLiveActivity();
        if (hasLive)
        {
            // Strict compact presentation: show only highest-priority contextual pill
            CompactLeftTimeText.Visibility = Visibility.Collapsed;
            CompactTimeText.Visibility = Visibility.Collapsed;
            CompactWeatherPill.Visibility = Visibility.Collapsed;
            CompactSystemPill.Visibility = Visibility.Collapsed;
            CompactBatteryCluster.Visibility = Visibility.Collapsed;
            NotificationDot.Visibility = _hasUnreadNotification ? Visibility.Visible : Visibility.Collapsed;

            bool notifActive = CompactNotifPill.Visibility == Visibility.Visible;
            bool recActive = !notifActive && CompactRecPill.Visibility == Visibility.Visible;
            bool timerActive = !notifActive && !recActive && CompactTimerPill.Visibility == Visibility.Visible;
            bool transferActive = !notifActive && !recActive && !timerActive && CompactTransferPill.Visibility == Visibility.Visible;
            bool musicActive = !notifActive && !recActive && !timerActive && !transferActive && CompactMusicPill.Visibility == Visibility.Visible;

            CompactNotifPill.Visibility = notifActive ? Visibility.Visible : Visibility.Collapsed;
            CompactRecPill.Visibility = recActive ? Visibility.Visible : Visibility.Collapsed;
            CompactTimerPill.Visibility = timerActive ? Visibility.Visible : Visibility.Collapsed;
            CompactTransferPill.Visibility = transferActive ? Visibility.Visible : Visibility.Collapsed;
            CompactMusicPill.Visibility = musicActive ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        // System Status Mode when Eye-Only Mode is disabled (or explicit RestingLayout)
        if (!p.EyeOnlyMode && p.RestingLayout is NotchRestingLayout.EyesOnly or NotchRestingLayout.Corners)
        {
            CompactMascot.Visibility = Visibility.Collapsed;
            CompactLeftTimeText.Visibility = p.StatusShowClock ? Visibility.Visible : Visibility.Collapsed;
            CompactTimeText.Visibility = Visibility.Collapsed;
            CompactWeatherPill.Visibility = Visibility.Collapsed;
            CompactSystemPill.Visibility = Visibility.Collapsed;
            CompactBatteryCluster.Visibility = p.StatusShowBattery ? Visibility.Visible : Visibility.Collapsed;
            NotificationDot.Visibility = _hasUnreadNotification ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        // Compact idle resting layouts tailored to fixed compact width
        switch (p.RestingLayout)
        {
            case NotchRestingLayout.Corners:
                CompactLeftTimeText.Visibility = Visibility.Visible;
                CompactTimeText.Visibility = Visibility.Collapsed;
                CompactWeatherPill.Visibility = Visibility.Collapsed;
                CompactBatteryCluster.Visibility = _sysMonitorVm.HasBattery ? Visibility.Visible : Visibility.Collapsed;
                CompactSystemPill.Visibility = Visibility.Collapsed;
                break;

            case NotchRestingLayout.Centered:
                CompactLeftTimeText.Visibility = Visibility.Collapsed;
                CompactTimeText.Visibility = Visibility.Visible;
                CompactWeatherPill.Visibility = Visibility.Collapsed;
                CompactBatteryCluster.Visibility = _sysMonitorVm.HasBattery ? Visibility.Visible : Visibility.Collapsed;
                CompactSystemPill.Visibility = Visibility.Collapsed;
                break;

            case NotchRestingLayout.ClockOnly:
                CompactLeftTimeText.Visibility = Visibility.Collapsed;
                CompactMascot.Visibility = Visibility.Collapsed;
                CompactTimeText.Visibility = Visibility.Visible;
                CompactWeatherPill.Visibility = Visibility.Collapsed;
                CompactBatteryCluster.Visibility = Visibility.Collapsed;
                CompactSystemPill.Visibility = Visibility.Collapsed;
                break;

            case NotchRestingLayout.Custom:
                CompactLeftTimeText.Visibility = Visibility.Collapsed;
                CompactTimeText.Visibility = set.Contains("Time") ? Visibility.Visible : Visibility.Collapsed;
                CompactWeatherPill.Visibility = set.Contains("Weather") && !set.Contains("Time") ? Visibility.Visible : Visibility.Collapsed;
                CompactSystemPill.Visibility = (set.Contains("System") || set.Contains("CPU")) && !set.Contains("Time") ? Visibility.Visible : Visibility.Collapsed;
                CompactBatteryCluster.Visibility = p.IslandMonitorLayout == IslandMonitorLayout.BatteryVolume ? Visibility.Visible : Visibility.Collapsed;
                break;

            default:
                CompactLeftTimeText.Visibility = Visibility.Collapsed;
                CompactTimeText.Visibility = Visibility.Collapsed;
                CompactWeatherPill.Visibility = Visibility.Collapsed;
                CompactBatteryCluster.Visibility = _sysMonitorVm.HasBattery ? Visibility.Visible : Visibility.Collapsed;
                CompactSystemPill.Visibility = Visibility.Collapsed;
                break;
        }

        NotificationDot.Visibility = _hasUnreadNotification ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetExpanded(bool expand)
    {
        if (_isExpanded == expand) return;
        _isExpanded = expand;
        _hoverOpenTimer.Stop();
        _collapseDelayTimer.Stop();

        if (expand && _hasUnreadNotification)
        {
            _hasUnreadNotification = false;
            NotificationDot.Visibility = Visibility.Collapsed;
        }

        if (expand)
        {
            ResetMascotAndNotificationOverlayImmediate();
            _ = _sysMonitorVm.SampleImmediateAsync();
            RefreshHud();
            RefreshActiveInPlacePageData();
            Activate();
        }
        else if (!_isTempNotificationActive)
        {
            ResetMascotAndNotificationOverlayImmediate();
        }
        ApplyProfileLayout(_settings.Current, animate: true);
    }

    private void ExplicitCollapse()
    {
        _interaction.MarkExplicitCollapse(Environment.TickCount64);
        _isPinned = false;
        SyncPinButtonVisual();
        SetExpanded(false);
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        var p = _settings.Current;
        if (_isExpanded &&
            !_isPinned &&
            !_isContextMenuOpen &&
            !_interaction.IsDragging &&
            !_isQuickNoteFocused &&
            p.AutoCollapse &&
            !IsCursorInsideIslandShell())
        {
            ExplicitCollapse();
        }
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

        // Reliable hover-boundary check without mid-collapse ping-pong
        if (_isExpanded)
        {
            bool inside = IsCursorInsideIslandShell();
            if (inside)
            {
                _collapseDelayTimer.Stop();
            }
            else if (!_collapseDelayTimer.IsEnabled &&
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

        UpdateBatteryTelemetryVisuals(p);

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
        CompactMusicArt.Source = _musicVm.AlbumArt;
        CompactMusicArtBorder.Visibility = _musicVm.AlbumArt != null ? Visibility.Visible : Visibility.Collapsed;
        CompactMusicText.Text = _musicVm.IsPlaying ? (_musicVm.AlbumArt != null ? _musicVm.TrackTitle : $"♫ {_musicVm.TrackTitle}") : "♫ Music";
        CompactMusicPill.Visibility = p.IntegrationMusicEnabled && _musicVm.IsPlaying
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
        CompactTimerPill.Visibility = p.IntegrationTimerEnabled && _timerVm.IsRunning
            ? Visibility.Visible
            : Visibility.Collapsed;

        string dropSummary = _integrations.GetActiveTransfersSummary();
        ExpandedDropHeadline.Text = _dropServer.IsRunning ? dropSummary : string.Empty;
        bool hasTransferInProgress = _dropServer.ActiveTransfers.Any(t => t.Status == TransferStatus.InProgress);
        ExpandedDropCancelBtn.Visibility = hasTransferInProgress ? Visibility.Visible : Visibility.Collapsed;
        ExpandedActiveDropBlock.Visibility = (_dropServer.IsRunning || hasTransferInProgress) ? Visibility.Visible : Visibility.Collapsed;
        CompactTransferText.Text = _dropServer.IsRunning ? dropSummary : "Drop";
        CompactTransferPill.Visibility = p.IntegrationFileTransferEnabled && _dropServer.IsRunning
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

        if (p.IntegrationNotificationsEnabled
            && _isTempNotificationActive
            && !string.IsNullOrWhiteSpace(_tempNotificationText)
            && CompactTempNotifHost.Visibility != Visibility.Visible)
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
            RefreshActiveInPlacePageLiveFields();
        }

        bool eyesOnly = IsEyesOnlyCollapsedMode(p);
        bool liveNow = HasActiveLiveActivity();
        bool stateKey = eyesOnly || liveNow;
        if (!_isExpanded && _animation.State == IslandTransitionState.Collapsed)
        {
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
        bool transitioning = _animation.State is IslandTransitionState.Expanding or IslandTransitionState.Collapsing;

        if (_interaction.CanExpandOnHover(_isExpanded, transitioning, p.ExpandOnHover, p.OpenTrigger, Environment.TickCount64))
        {
            _hoverOpenTimer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(p.HoverDelayMs, 180, 1000));
            _hoverOpenTimer.Start();
        }
    }

    private void OnIslandMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _hoverOpenTimer.Stop();
        _holdActionTimer.Stop();

        if (!IsCursorInsideIslandShell())
        {
            _interaction.NotifyPointerExitedShell();
        }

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
        double shadowTopMargin = p.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line ? 0.0 : 12.0;
        var placement = _positioning.ResolvePlacement(p, monitors, Math.Max(40, Width - 28), _activeFollowMonitorIndex, 14.0, shadowTopMargin);
        _dragMonitor = placement.Monitor;

        if (!_isExpanded && p.GestureHoldQuickActionsEnabled && !hitExpandedMascot)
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
            // Never collapse when user clicks inside the expanded panel body/navigation;
            // only toggle open from compact or collapse via explicit header handle / close button / outside click
            if (!_isExpanded)
            {
                SetExpanded(true);
                string kind = _settings.Current.GestureDoubleClickExpandEnabled ? "Double-Click Expand" : "Single-Click Expand";
                _gestures.Report(kind, "Expanded");
            }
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
        CtxEyeOnlyModeItem.IsChecked = _settings.Current.EyeOnlyMode;
        CtxToggleEyesItem.IsChecked = _settings.Current.EyesEnabled;
        CtxToggleEdgeLightItem.IsChecked = _settings.Current.EdgeLightEnabled;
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

    private void OnCtxToggleEyeOnlyModeClick(object sender, RoutedEventArgs e)
    {
        var prof = _settings.Current.Clone();
        prof.EyeOnlyMode = !prof.EyeOnlyMode;
        if (prof.EyeOnlyMode)
        {
            prof.EyesEnabled = true;
        }
        _ = _settings.SaveAsync(prof);
    }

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
        // Only adjust master volume over the compact notch; never intercept wheel scrolling inside the expanded panel
        if (_isExpanded || _animation.State is IslandTransitionState.Expanding or IslandTransitionState.Expanded) return;
        if (!_settings.Current.GestureVolumeScrollEnabled) return;
        int newVol = _gestures.AdjustVolumeByScroll(e.Delta);
        ShowTemporaryBanner($"Volume {newVol}%", NotificationCategory.System);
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
        => ExplicitCollapse();

    private void OnTopToggleHandleClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_isExpanded) ExplicitCollapse();
        else SetExpanded(true);
    }

    private void OnBackToHomeClick(object sender, RoutedEventArgs e)
        => NavigateInPlace("Home", animate: true);

    private void OnBatteryBadgeClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        NavigateInPlace("System", animate: true);
    }

    private void OnNavigateInPlaceClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string route)
        {
            NavigateInPlace(route, animate: true);
        }
    }

    private void UpdateBatteryTelemetryVisuals(CustomizationProfile p)
    {
        string compactLabel;
        string expandedLabel;
        string glyph;
        double fillRatio;
        System.Windows.Media.Color barColor;

        if (!_sysMonitorVm.HasBattery)
        {
            compactLabel = "AC";
            expandedLabel = "AC Power";
            glyph = "🔌";
            fillRatio = 1.0;
            barColor = System.Windows.Media.Color.FromRgb(0x64, 0x74, 0x8B);
        }
        else if (_sysMonitorVm.IsBatteryUnavailable)
        {
            compactLabel = "N/A";
            expandedLabel = "Unavailable";
            glyph = "❓";
            fillRatio = 0.0;
            barColor = System.Windows.Media.Color.FromRgb(0x64, 0x74, 0x8B);
        }
        else
        {
            int pct = Math.Clamp(_sysMonitorVm.BatteryPercent, 0, 100);
            compactLabel = _sysMonitorVm.IsCharging && p.StatusShowChargingIndicator ? $"{pct}%" : $"{pct}%";
            expandedLabel = _sysMonitorVm.IsFullyCharged
                ? $"{pct}% Full"
                : _sysMonitorVm.IsCharging
                    ? $"{pct}% ⚡"
                    : $"{pct}%";
            glyph = _sysMonitorVm.BatteryIconGlyph;
            fillRatio = pct / 100.0;
            barColor = _sysMonitorVm.IsCharging || _sysMonitorVm.IsFullyCharged
                ? System.Windows.Media.Color.FromRgb(0x22, 0xC5, 0x5E)
                : pct <= 10
                    ? System.Windows.Media.Color.FromRgb(0xEF, 0x44, 0x44)
                    : pct <= 25
                        ? System.Windows.Media.Color.FromRgb(0xF5, 0x9E, 0x0B)
                        : System.Windows.Media.Color.FromRgb(0x22, 0xC5, 0x5E);
        }

        CompactRightBatteryText.Text = compactLabel;
        CompactBatteryIconText.Text = _sysMonitorVm.IsCharging ? "⚡" : "🔋";
        CompactBatteryIconText.Visibility = (_sysMonitorVm.HasBattery && _sysMonitorVm.IsCharging && p.StatusShowChargingIndicator)
            ? Visibility.Visible
            : Visibility.Collapsed;
        CompactBatteryFill.Width = Math.Max(2.0, Math.Round(14.0 * fillRatio));
        CompactBatteryFill.Background = new SolidColorBrush(barColor);

        ExpandedBatteryIconText.Text = glyph;
        ExpandedBatteryText.Text = expandedLabel;
        ExpandedBatteryFill.Width = Math.Max(2.0, Math.Round(12.0 * fillRatio));
        ExpandedBatteryFill.Background = new SolidColorBrush(barColor);
        ExpandedBatteryBadge.Visibility = _sysMonitorVm.HasBattery && !_sysMonitorVm.IsBatteryUnavailable
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    // ==================== IN-PLACE NAVIGATION & CUSTOMIZABLE DOCK ====================

    private void NavigateInPlace(string route, bool animate)
    {
        if (string.IsNullOrWhiteSpace(route)) route = "Home";

        // Preserve vertical scroll offset of outgoing scrollable page
        if (_activeExpandedRoute == "System") _inPlaceScrollOffsets["System"] = PageSystem.VerticalOffset;
        if (_activeExpandedRoute == "Settings") _inPlaceScrollOffsets["Settings"] = PageSettings.VerticalOffset;

        _activeExpandedRoute = route;
        _confirmingClipClear = false;
        if (InlineClipConfirmClearBtn != null) InlineClipConfirmClearBtn.Visibility = Visibility.Collapsed;

        PageHome.Visibility = route == "Home" ? Visibility.Visible : Visibility.Collapsed;
        PageClipboard.Visibility = route == "Clipboard" ? Visibility.Visible : Visibility.Collapsed;
        PageNotes.Visibility = route == "Notes" ? Visibility.Visible : Visibility.Collapsed;
        PageFocus.Visibility = route == "Focus" ? Visibility.Visible : Visibility.Collapsed;
        PageSystem.Visibility = route == "System" ? Visibility.Visible : Visibility.Collapsed;
        PageAlerts.Visibility = route == "Alerts" ? Visibility.Visible : Visibility.Collapsed;
        PageMusic.Visibility = route == "Music" ? Visibility.Visible : Visibility.Collapsed;
        PageFileShelf.Visibility = route == "FileShelf" ? Visibility.Visible : Visibility.Collapsed;
        PageWeather.Visibility = route == "Weather" ? Visibility.Visible : Visibility.Collapsed;
        PageSettings.Visibility = route == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        PageNavCustomizer.Visibility = route == "NavCustomizer" ? Visibility.Visible : Visibility.Collapsed;

        ExpandedBackHomeBtn.Visibility = route == "Home" ? Visibility.Collapsed : Visibility.Visible;
        ExpandedHeaderTitle.Text = route == "Home" ? "GogoGaga" : route switch
        {
            "FileShelf" => "File Shelf",
            "NavCustomizer" => "Customize Dock",
            _ => route
        };

        RefreshActiveInPlacePageData();
        RebuildCustomNavDock();

        if (route == "System" && _inPlaceScrollOffsets.TryGetValue("System", out double sysOff))
            PageSystem.ScrollToVerticalOffset(sysOff);
        else if (route == "Settings" && _inPlaceScrollOffsets.TryGetValue("Settings", out double setOff))
            PageSettings.ScrollToVerticalOffset(setOff);

        if (animate && !_settings.Current.ReducedMotion)
        {
            UIElement activeEl = route switch
            {
                "Clipboard" => PageClipboard,
                "Notes" => PageNotes,
                "Focus" => PageFocus,
                "System" => PageSystem,
                "Alerts" => PageAlerts,
                "Music" => PageMusic,
                "FileShelf" => PageFileShelf,
                "Weather" => PageWeather,
                "Settings" => PageSettings,
                "NavCustomizer" => PageNavCustomizer,
                _ => PageHome
            };
            AnimationHelpers.AnimatePageEntrance(activeEl, 145);
        }
    }

    private void RefreshActiveInPlacePageData()
    {
        switch (_activeExpandedRoute)
        {
            case "Clipboard":
                RefreshInlineClipboardItems();
                break;
            case "Notes":
                InlineNotesList.ItemsSource = _notesVm.Notes;
                if (InlineNotesList.SelectedItem == null && _notesVm.Notes.Count > 0)
                    InlineNotesList.SelectedItem = _notesVm.SelectedNote ?? _notesVm.Notes[0];
                break;
            case "System":
                InlineTopProcList.ItemsSource = _sysMonitorVm.TopProcesses.Take(6).ToList();
                break;
            case "Alerts":
                InlineAlertsList.ItemsSource = _sysMonitorVm.RecentSystemAlerts;
                InlineAlertCapabilitiesText.Text = _sysMonitorVm.HardwareCapabilityBanner;
                break;
            case "FileShelf":
                InlineShelfList.ItemsSource = _fileShelfVm.Items;
                break;
            case "Settings":
                SyncInlineSettingsControls();
                break;
            case "NavCustomizer":
                RefreshNavCustomizerLists();
                break;
        }
        RefreshActiveInPlacePageLiveFields();
    }

    private void RefreshActiveInPlacePageLiveFields()
    {
        if (_activeExpandedRoute == "Focus")
        {
            InlineFocusTimeText.Text = _timerVm.DisplayTime;
            InlineFocusPhaseText.Text = _timerVm.IsRunning
                ? (_timerVm.IsBreakPhase ? "BREAK PHASE" : "FOCUSING")
                : "FOCUS READY";
            InlineFocusStartPauseBtn.Content = _timerVm.IsRunning ? "⏸ Pause" : "▶ Start";
            InlineFocusScreenTimeText.Text = string.IsNullOrWhiteSpace(_focusRadarVm.TotalUsageText)
                ? "0m today"
                : $"{_focusRadarVm.TotalUsageText} today";
        }
        else if (_activeExpandedRoute == "System")
        {
            InlineSysCpuText.Text = $"{_sysMonitorVm.CpuPercent:0.0}%";
            InlineSysCpuTempText.Text = _sysMonitorVm.HasTemperature ? $"{_sysMonitorVm.TemperatureCelsius:0.0} °C" : "Temp: Unsupported";
            InlineSysRamText.Text = $"{_sysMonitorVm.RamPercent:0}%";
            InlineSysRamDetailText.Text = $"{_sysMonitorVm.RamUsedGb:0.1} / {_sysMonitorVm.RamTotalGb:0.0} GB";
            InlineSysBatteryText.Text = _sysMonitorVm.HasBattery
                ? (_sysMonitorVm.IsBatteryUnavailable ? "N/A" : $"{_sysMonitorVm.BatteryPercent}%")
                : "AC";
            InlineSysBatteryStateText.Text = _sysMonitorVm.BatteryStateLabel;
            InlineSysNetText.Text = $"↓ {_sysMonitorVm.NetworkDownKbps:0} • ↑ {_sysMonitorVm.NetworkUpKbps:0} KB/s";
            InlineSysGpuText.Text = _sysMonitorVm.HasGpu ? $"GPU {_sysMonitorVm.GpuPercent:0}%" : "GPU: Unsupported";
            InlineSysDiskText.Text = $"Disk {_sysMonitorVm.SelectedDrivePercent:0}% • {_sysMonitorVm.DiskReadKbps:0} KB/s R";
        }
        else if (_activeExpandedRoute == "Music")
        {
            InlineMusicPageArt.Source = _musicVm.AlbumArt;
            InlineMusicPageSource.Text = _musicVm.SourceAppName;
            InlineMusicPageTitle.Text = _musicVm.TrackTitle;
            InlineMusicPageArtist.Text = string.IsNullOrWhiteSpace(_musicVm.AlbumTitle)
                ? _musicVm.TrackArtist
                : $"{_musicVm.TrackArtist} • {_musicVm.AlbumTitle}";
            InlineMusicPagePlayBtn.Content = _musicVm.IsPlaying ? "⏸" : "▶";
            InlineMusicPageSlider.Maximum = Math.Max(1, _musicVm.DurationSeconds);
            if (!InlineMusicPageSlider.IsMouseCaptureWithin)
                InlineMusicPageSlider.Value = Math.Clamp(_musicVm.PositionSeconds, 0, Math.Max(1, _musicVm.DurationSeconds));
            InlineMusicPageElapsedText.Text = _musicVm.ElapsedText;
            InlineMusicPageDurationText.Text = _musicVm.DurationText;
            if (!InlineMusicPageVolSlider.IsMouseCaptureWithin)
                InlineMusicPageVolSlider.Value = Math.Clamp(_musicVm.Volume, 0, 1);
        }
        else if (_activeExpandedRoute == "Weather")
        {
            var cur = _weatherVm.CurrentWeather;
            InlineWeatherPageLocation.Text = cur?.LocationName ?? _settings.Current.WeatherLocation;
            InlineWeatherPageTemp.Text = cur != null ? $"{Math.Round(cur.TemperatureC):0}°" : _weatherVm.TemperatureDisplay;
            InlineWeatherPageCond.Text = cur?.ConditionLabel ?? "Weather";
            InlineWeatherPageGlyph.Text = ResolveWeatherGlyph(InlineWeatherPageCond.Text, DateTime.Now.Hour);
            InlineWeatherPageDetails.Text = cur != null
                ? $"Wind {cur.WindSpeedKmh:0} km/h  •  Humidity {cur.HumidityPercent}%"
                : "Click Refresh to fetch latest weather";
        }
    }

    private void RebuildCustomNavDock()
    {
        if (ExpandedCustomNavGrid == null || DockHomeBtn == null) return;

        bool homeActive = _activeExpandedRoute == "Home";
        DockHomeBtn.Foreground = new SolidColorBrush(homeActive
            ? System.Windows.Media.Color.FromRgb(0x85, 0x85, 0xFF)
            : System.Windows.Media.Color.FromRgb(0x8F, 0x9B, 0xB0));
        DockHomeBtn.Background = homeActive
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1E, 0x27, 0x38))
            : System.Windows.Media.Brushes.Transparent;

        ExpandedCustomNavGrid.Children.Clear();
        var items = _settings.Current.GetNormalizedNotchNavItems();
        foreach (var route in items)
        {
            bool isActive = string.Equals(_activeExpandedRoute, route, StringComparison.OrdinalIgnoreCase);
            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("DockIconBtnStyle"),
                Tag = route,
                ToolTip = $"{GetNavDisplayLabel(route)} (Click to open • Drag to reorder)",
                AllowDrop = true,
                Background = isActive
                    ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1E, 0x27, 0x38))
                    : System.Windows.Media.Brushes.Transparent,
                Foreground = new SolidColorBrush(isActive
                    ? System.Windows.Media.Color.FromRgb(0x85, 0x85, 0xFF)
                    : System.Windows.Media.Color.FromRgb(0x8F, 0x9B, 0xB0)),
                Content = BuildNavButtonContent(route)
            };

            btn.Click += (_, _) => NavigateInPlace(route, animate: true);
            btn.PreviewMouseLeftButtonDown += (_, e) =>
            {
                _navDragRoute = route;
                _navDragStartPoint = e.GetPosition(ExpandedCustomNavGrid);
            };
            btn.MouseMove += (_, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && _navDragRoute == route)
                {
                    var cur = e.GetPosition(ExpandedCustomNavGrid);
                    if (Math.Abs(cur.X - _navDragStartPoint.X) > 10 || Math.Abs(cur.Y - _navDragStartPoint.Y) > 10)
                    {
                        DragDrop.DoDragDrop(btn, new System.Windows.DataObject("GogoNavRoute", route), System.Windows.DragDropEffects.Move);
                        _navDragRoute = null;
                    }
                }
            };
            btn.Drop += async (_, e) =>
            {
                if (e.Data.GetDataPresent("GogoNavRoute") && e.Data.GetData("GogoNavRoute") is string sourceRoute)
                {
                    e.Handled = true;
                    await ReorderNotchNavItemAsync(sourceRoute, route);
                }
            };
            ExpandedCustomNavGrid.Children.Add(btn);
        }
    }

    private static string GetNavDisplayLabel(string route) => route switch
    {
        "FileShelf" => "File Shelf",
        "NavCustomizer" => "Customize Nav",
        _ => route
    };

    private static UIElement BuildNavButtonContent(string route)
    {
        string pathData = route switch
        {
            "Clipboard" => "M19,3H14.82C14.4,1.84 13.3,1 12,1C10.7,1 9.6,1.84 9.18,3H5A2,2 0 0,0 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5A2,2 0 0,0 19,3Z",
            "Notes" => "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2Z",
            "Focus" => "M12,20A7,7 0 0,1 5,13A7,7 0 0,1 12,6A7,7 0 0,1 19,13A7,7 0 0,1 12,20M12,4A9,9 0 0,0 3,13A9,9 0 0,0 12,22A9,9 0 0,0 21,13A9,9 0 0,0 12,4M12.5,8H11V14L15.75,16.85L16.5,15.62L12.5,13.25V8Z",
            "System" => "M3,17H6V10H3V17M10,17H13V5H10V17M17,17H20V12H17V17Z",
            "Alerts" => "M12,22A2,2 0 0,0 14,20H10A2,2 0 0,0 12,22M18,16V11C18,7.93 16.36,5.36 13.5,4.68V4A1.5,1.5 0 0,0 12,2.5A1.5,1.5 0 0,0 10.5,4V4.68C7.63,5.36 6,7.92 6,11V16L4,18V19H20V18L18,16Z",
            "Music" => "M12,3V13.55A4,4 0 1,0 14,17V7H18V3H12Z",
            "FileShelf" => "M10,4H4C2.89,4 2,4.89 2,6V18A2,2 0 0,0 4,20H20A2,2 0 0,0 22,18V8C22,6.89 21.1,6 20,6H12L10,4Z",
            "Weather" => "M6,19A5,5 0 0,1 1,14A5,5 0 0,1 6,9C7,6.65 9.3,5 12,5A6,6 0 0,1 18,11C19.66,11 21,12.34 21,14A5,5 0 0,1 16,19H6Z",
            _ => "M12,15.5A3.5,3.5 0 0,1 8.5,12A3.5,3.5 0 0,1 12,8.5A3.5,3.5 0 0,1 15.5,12A3.5,3.5 0 0,1 12,15.5M19.43,12.97C19.47,12.65 19.5,12.33 19.5,12C19.5,11.67 19.47,11.34 19.43,11L21.54,9.37L19.66,5.27L16.56,6.05C16.04,5.66 15.5,5.32 14.87,5.07L14.5,2.42H9.5L9.13,5.07C8.5,5.32 7.96,5.66 7.44,6.05L4.95,5.05L2.34,8.73L4.57,11C4.53,11.34 4.5,11.67 4.5,12C4.5,12.33 4.53,12.65 4.57,12.97L2.34,15.27L4.34,18.73L7.44,17.94C7.96,18.34 8.5,18.68 9.13,18.93L9.5,21.58H14.5L14.87,18.93C15.5,18.67 16.04,18.34 16.56,17.94L19.66,18.73L21.66,15.27L19.43,12.97Z"
        };

        var panel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var icon = new System.Windows.Shapes.Path
        {
            Width = 12,
            Height = 12,
            Stretch = Stretch.Uniform,
            Data = Geometry.Parse(pathData)
        };
        icon.SetBinding(System.Windows.Shapes.Shape.FillProperty, new System.Windows.Data.Binding("Foreground")
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(System.Windows.Controls.Button), 1)
        });
        panel.Children.Add(icon);
        return panel;
    }

    private async Task ReorderNotchNavItemAsync(string sourceRoute, string targetRoute)
    {
        if (string.Equals(sourceRoute, targetRoute, StringComparison.OrdinalIgnoreCase)) return;
        var list = _settings.Current.GetNormalizedNotchNavItems().ToList();
        int fromIdx = list.FindIndex(x => string.Equals(x, sourceRoute, StringComparison.OrdinalIgnoreCase));
        int toIdx = list.FindIndex(x => string.Equals(x, targetRoute, StringComparison.OrdinalIgnoreCase));
        if (fromIdx < 0 || toIdx < 0) return;

        var item = list[fromIdx];
        list.RemoveAt(fromIdx);
        list.Insert(toIdx, item);

        var prof = _settings.Current.Clone();
        prof.NotchNavItemsCsv = string.Join(",", list);
        await _settings.SaveAsync(prof);
        RefreshNavCustomizerLists();
    }

    // Inline Clipboard handlers
    private void SyncInlineClipboardControls()
    {
        if (InlineClipCategoryCombo != null && InlineClipCategoryCombo.ItemsSource == null)
        {
            _inlineComboInitializing = true;
            try
            {
                InlineClipCategoryCombo.ItemsSource = new[] { "All", "Pinned", "Text", "Links", "Snippet", "Images", "Files" };
                InlineClipCategoryCombo.SelectedIndex = 0;
            }
            finally { _inlineComboInitializing = false; }
        }
        if (InlineClipMonitorToggle != null) InlineClipMonitorToggle.IsChecked = _clipboardVm.MonitoringEnabled;
        if (InlineClipSensitiveToggle != null) InlineClipSensitiveToggle.IsChecked = _clipboardVm.ExcludeSensitive;
    }

    private void RefreshInlineClipboardItems()
    {
        SyncInlineClipboardControls();
        string q = InlineClipSearchBox?.Text?.Trim() ?? string.Empty;
        string cat = InlineClipCategoryCombo?.SelectedItem as string ?? "All";
        var filtered = _clipboardVm.Entries
            .Where(x =>
                (cat == "All" ||
                 (cat == "Pinned" && x.IsPinned) ||
                 string.Equals(x.Category, cat, StringComparison.OrdinalIgnoreCase)) &&
                (string.IsNullOrEmpty(q) ||
                 (!string.IsNullOrEmpty(x.PreviewText) && x.PreviewText.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                 x.Content.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(x => x.IsPinned)
            .ThenByDescending(x => x.CreatedAtUtc)
            .Take(50)
            .ToList();
        InlineClipList.ItemsSource = filtered;
    }

    private void OnInlineClipSearchChanged(object sender, TextChangedEventArgs e) => RefreshInlineClipboardItems();
    private void OnInlineClipCategoryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_inlineComboInitializing) RefreshInlineClipboardItems();
    }

    private async void OnInlineClipPinClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is ClipboardEntry entry)
        {
            await _clipboardVm.TogglePinAsync(entry);
            RefreshInlineClipboardItems();
        }
    }

    private async void OnInlineClipMonitorToggleClick(object sender, RoutedEventArgs e)
    {
        _clipboardVm.MonitoringEnabled = InlineClipMonitorToggle.IsChecked == true;
        await _clipboardVm.SavePrivacyOptionsAsync();
    }

    private async void OnInlineClipSensitiveToggleClick(object sender, RoutedEventArgs e)
    {
        _clipboardVm.ExcludeSensitive = InlineClipSensitiveToggle.IsChecked == true;
        await _clipboardVm.SavePrivacyOptionsAsync();
    }

    private void OnInlineClipCopyClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is ClipboardEntry entry)
            _ = _clipboardVm.CopyEntryAsync(entry);
    }

    private async void OnInlineClipDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is ClipboardEntry entry)
        {
            await _clipboardVm.DeleteEntryAsync(entry);
            RefreshInlineClipboardItems();
        }
    }

    private void OnInlineClipClearClick(object sender, RoutedEventArgs e)
    {
        _confirmingClipClear = !_confirmingClipClear;
        InlineClipConfirmClearBtn.Visibility = _confirmingClipClear ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnInlineClipConfirmClearClick(object sender, RoutedEventArgs e)
    {
        _confirmingClipClear = false;
        InlineClipConfirmClearBtn.Visibility = Visibility.Collapsed;
        await _clipboardVm.ClearUnpinnedAsync();
        RefreshInlineClipboardItems();
    }

    // Inline Notes handlers
    private async void OnInlineNoteNewClick(object sender, RoutedEventArgs e)
    {
        await _notesVm.CreateNoteAsync();
        InlineNotesList.ItemsSource = _notesVm.Notes;
        InlineNotesList.SelectedItem = _notesVm.SelectedNote;
        if (_notesVm.SelectedNote != null)
        {
            InlineNoteTitleBox.Text = _notesVm.SelectedNote.Title;
            InlineNoteContentBox.Text = _notesVm.SelectedNote.Content;
            InlineNoteStatusText.Text = "New note created";
        }
    }

    private void OnInlineNoteSelected(object sender, SelectionChangedEventArgs e)
    {
        if (InlineNotesList.SelectedItem is NoteItem note)
        {
            _notesVm.SelectedNote = note;
            InlineNoteTitleBox.Text = note.Title;
            InlineNoteContentBox.Text = note.Content;
            InlineNoteStatusText.Text = $"Updated {note.UpdatedAtUtc.ToLocalTime():g}";
        }
    }

    private async void OnInlineNoteSaveClick(object sender, RoutedEventArgs e)
    {
        if (_notesVm.SelectedNote == null)
        {
            await _notesVm.CreateNoteAsync();
        }
        if (_notesVm.SelectedNote != null)
        {
            _notesVm.SelectedNote.Title = string.IsNullOrWhiteSpace(InlineNoteTitleBox.Text) ? "Untitled Note" : InlineNoteTitleBox.Text.Trim();
            _notesVm.SelectedNote.Content = InlineNoteContentBox.Text ?? string.Empty;
            await _notesVm.SaveSelectedNoteAsync();
            InlineNotesList.Items.Refresh();
            InlineNoteStatusText.Text = $"Saved at {DateTime.Now:t}";
        }
    }

    private async void OnInlineNoteDeleteClick(object sender, RoutedEventArgs e)
    {
        if (_notesVm.SelectedNote != null)
        {
            await _notesVm.DeleteNoteAsync(_notesVm.SelectedNote);
            InlineNotesList.ItemsSource = _notesVm.Notes;
            InlineNoteTitleBox.Text = _notesVm.SelectedNote?.Title ?? string.Empty;
            InlineNoteContentBox.Text = _notesVm.SelectedNote?.Content ?? string.Empty;
            InlineNoteStatusText.Text = "Note deleted";
        }
    }

    // Inline Focus / System / Alerts / Music / Weather handlers
    private void OnInlineFocusPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && int.TryParse(fe.Tag?.ToString(), out int mins))
        {
            _timerVm.CountdownMinutes = mins;
            _timerVm.SelectMode("Countdown");
            if (!_timerVm.IsRunning) _timerVm.StartPause();
            RefreshActiveInPlacePageLiveFields();
        }
    }

    private void OnInlineAlertsClearClick(object sender, RoutedEventArgs e)
        => _sysMonitorVm.ClearSystemAlerts();

    private void OnInlineMusicSeekMouseUp(object sender, MouseButtonEventArgs e)
        => _musicVm.SeekToSeconds(InlineMusicPageSlider.Value);

    private void OnInlineMusicVolChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_musicVm != null && InlineMusicPageVolSlider != null && IsLoaded)
            _musicVm.Volume = Math.Clamp(InlineMusicPageVolSlider.Value, 0.0, 1.0);
    }

    private void OnInlineWeatherRefreshClick(object sender, RoutedEventArgs e)
        => _ = _weatherVm.LoadAsync();

    // Inline Settings & Compact Mode Switching
    private void SyncInlineSettingsControls()
    {
        _inlineComboInitializing = true;
        try
        {
            var p = _settings.Current;
            InlineEyeStyleCombo.ItemsSource = _mascotVm.EyePresets;
            InlineEyeStyleCombo.SelectedItem = _mascotVm.EyePresets.FirstOrDefault(x => x.Id == _mascotVm.ActiveEyePreset.Id)
                ?? _mascotVm.ActiveEyePreset;
            InlineOpenTriggerCombo.ItemsSource = Enum.GetValues<NotchOpenTrigger>();
            InlineOpenTriggerCombo.SelectedItem = p.OpenTrigger;
            InlineThemeToggle.IsChecked = p.ThemeMode == AppThemeMode.Dark;
            InlineNotifSoundToggle.IsChecked = p.NotificationSoundEnabled;

            InlineModeEyesBtn.BorderBrush = new SolidColorBrush(p.EyeOnlyMode
                ? System.Windows.Media.Color.FromRgb(0x85, 0x85, 0xFF)
                : System.Windows.Media.Color.FromRgb(0x25, 0x30, 0x44));
            InlineModeStatusBtn.BorderBrush = new SolidColorBrush(!p.EyeOnlyMode
                ? System.Windows.Media.Color.FromRgb(0x85, 0x85, 0xFF)
                : System.Windows.Media.Color.FromRgb(0x25, 0x30, 0x44));
        }
        finally
        {
            _inlineComboInitializing = false;
        }
    }

    private async void OnInlineSelectEyeModeClick(object sender, RoutedEventArgs e)
    {
        var prof = _settings.Current.Clone();
        prof.EyeOnlyMode = true;
        prof.EyesEnabled = true;
        prof.CompactDisplayMode = CompactDisplayContentMode.MascotEyes;
        prof.RestingLayout = NotchRestingLayout.EyesOnly;
        await _settings.SaveAsync(prof);
        SyncInlineSettingsControls();
    }

    private async void OnInlineSelectStatusModeClick(object sender, RoutedEventArgs e)
    {
        var prof = _settings.Current.Clone();
        prof.EyeOnlyMode = false;
        prof.CompactDisplayMode = CompactDisplayContentMode.SystemStatus;
        prof.RestingLayout = NotchRestingLayout.Corners;
        await _settings.SaveAsync(prof);
        SyncInlineSettingsControls();
    }

    private async void OnInlineEyeStyleChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_inlineComboInitializing) return;
        if (InlineEyeStyleCombo.SelectedItem is EyePreset preset)
        {
            await _mascotVm.SelectEyePresetAsync(preset);
            var prof = _settings.Current.Clone();
            prof.EyePresetId = preset.Id;
            await _settings.SaveAsync(prof);
            SyncMascotPresets();
        }
    }

    private async void OnInlineOpenTriggerChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_inlineComboInitializing) return;
        if (InlineOpenTriggerCombo.SelectedItem is NotchOpenTrigger trig)
        {
            var prof = _settings.Current.Clone();
            prof.OpenTrigger = trig;
            prof.ExpandOnHover = trig == NotchOpenTrigger.Hover;
            await _settings.SaveAsync(prof);
        }
    }

    private async void OnInlineThemeToggleClick(object sender, RoutedEventArgs e)
    {
        var prof = _settings.Current.Clone();
        prof.ThemeMode = InlineThemeToggle.IsChecked == true ? AppThemeMode.Dark : AppThemeMode.Light;
        await _settings.SaveAsync(prof);
    }

    private async void OnInlineNotifSoundToggleClick(object sender, RoutedEventArgs e)
    {
        var prof = _settings.Current.Clone();
        prof.NotificationSoundEnabled = InlineNotifSoundToggle.IsChecked == true;
        await _settings.SaveAsync(prof);
    }

    // Inline Customizable Dock Editor (Add / Remove / Drag Reorder / Restore)
    private void RefreshNavCustomizerLists()
    {
        var active = _settings.Current.GetNormalizedNotchNavItems().ToList();
        var activeSet = active.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var available = CustomizationProfile.AllAvailableNotchNavItems
            .Where(a => !activeSet.Contains(a))
            .ToList();

        NavActiveItemsList.ItemsSource = active;
        NavAvailableItemsList.ItemsSource = available;
    }

    private void OnNavActiveItemMouseDown(object sender, MouseButtonEventArgs e)
    {
        _navDragStartPoint = e.GetPosition(NavActiveItemsList);
    }

    private void OnNavActiveItemMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && NavActiveItemsList.SelectedItem is string route)
        {
            var pos = e.GetPosition(NavActiveItemsList);
            if (Math.Abs(pos.X - _navDragStartPoint.X) > 6 || Math.Abs(pos.Y - _navDragStartPoint.Y) > 6)
            {
                DragDrop.DoDragDrop(NavActiveItemsList, new System.Windows.DataObject("GogoNavListRoute", route), System.Windows.DragDropEffects.Move);
            }
        }
    }

    private async void OnNavActiveItemDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent("GogoNavListRoute") && e.Data.GetData("GogoNavListRoute") is string sourceRoute)
        {
            var targetContainer = FindAncestor<System.Windows.Controls.ListBoxItem>(e.OriginalSource as DependencyObject);
            if (targetContainer?.DataContext is string targetRoute)
            {
                await ReorderNotchNavItemAsync(sourceRoute, targetRoute);
            }
        }
    }

    private async void OnNavMoveUpClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string route)
        {
            var list = _settings.Current.GetNormalizedNotchNavItems().ToList();
            int idx = list.FindIndex(x => string.Equals(x, route, StringComparison.OrdinalIgnoreCase));
            if (idx > 0)
            {
                (list[idx - 1], list[idx]) = (list[idx], list[idx - 1]);
                await SaveNotchNavListAsync(list);
            }
        }
    }

    private async void OnNavMoveDownClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string route)
        {
            var list = _settings.Current.GetNormalizedNotchNavItems().ToList();
            int idx = list.FindIndex(x => string.Equals(x, route, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0 && idx < list.Count - 1)
            {
                (list[idx], list[idx + 1]) = (list[idx + 1], list[idx]);
                await SaveNotchNavListAsync(list);
            }
        }
    }

    private async void OnNavRemoveItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string route)
        {
            var list = _settings.Current.GetNormalizedNotchNavItems().ToList();
            if (list.Count <= 1) return; // Keep at least 1 shortcut
            list.RemoveAll(x => string.Equals(x, route, StringComparison.OrdinalIgnoreCase));
            await SaveNotchNavListAsync(list);
        }
    }

    private async void OnNavAddItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string route)
        {
            var list = _settings.Current.GetNormalizedNotchNavItems().ToList();
            if (!list.Contains(route, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(route);
                await SaveNotchNavListAsync(list);
            }
        }
    }

    private async void OnRestoreDefaultNavClick(object sender, RoutedEventArgs e)
        => await SaveNotchNavListAsync(CustomizationProfile.DefaultNotchNavItems.ToList());

    private async Task SaveNotchNavListAsync(List<string> list)
    {
        var prof = _settings.Current.Clone();
        prof.NotchNavItemsCsv = string.Join(",", list.Distinct(StringComparer.OrdinalIgnoreCase));
        await _settings.SaveAsync(prof);
        RefreshNavCustomizerLists();
    }

    private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T match) return match;
            d = VisualTreeHelper.GetParent(d);
        }
        return null;
    }

    private void OnOpenDashboardClick(object sender, RoutedEventArgs e)
        => ((App)System.Windows.Application.Current).OpenDashboardTab("Overview");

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
