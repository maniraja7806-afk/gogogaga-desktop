using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Mascot.Engine;
using GogoGaga.Modules.ViewModels;
using GogoGaga.UI.Controls;
using GogoGaga.Windows.Interop;

namespace GogoGaga.App.Views;

public partial class NotchStudioView : System.Windows.Controls.UserControl
{
    private readonly NotchStudioViewModel _vm;
    private readonly MascotStudioViewModel _mascotVm;
    private readonly MascotEngineController _previewController;
    private readonly DispatcherTimer _animTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastSec;
    private double _edgeLightPhase;

    public NotchStudioView(NotchStudioViewModel vm, MascotStudioViewModel mascotVm)
    {
        InitializeComponent();
        _vm = vm;
        _mascotVm = mascotVm;
        DataContext = vm;

        _previewController = new MascotEngineController(new Core.Events.ActivityBus());
        PreviewMascot.Controller = _previewController;

        _animTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(24)
        };
        _animTimer.Tick += OnPreviewTick;

        _vm.LivePreviewRequested += (_, draft) => SyncPreviewBox(draft);

        Loaded += (_, _) =>
        {
            _vm.LoadFromSettings();
            SyncPreviewBox(_vm.Draft);
            _lastSec = _clock.Elapsed.TotalSeconds;
            _animTimer.Start();
        };
        Unloaded += (_, _) => _animTimer.Stop();
    }

    private void SyncPreviewBox(CustomizationProfile p)
    {
        double previewW = CustomizationProfile.FixedCompactWidth;
        double previewH = p.NotchStyle == NotchVisualStyle.Line ? 14.0 : CustomizationProfile.FixedCompactHeight;
        PreviewNotchPill.Width = previewW;
        PreviewNotchPill.Height = previewH;

        double clampedRadius = Math.Min(CustomizationProfile.FixedCompactCornerRadius, previewH * 0.5);
        CornerRadius cr = p.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line
            ? new CornerRadius(0, 0, clampedRadius, clampedRadius)
            : new CornerRadius(clampedRadius);

        PreviewNotchPill.CornerRadius = cr;
        PreviewNotchPill.Margin = p.NotchStyle == NotchVisualStyle.Island
            ? new Thickness(0, 14, 0, 0)
            : new Thickness(0, 0, 0, 0);

        PreviewEdgeLight.IsLightEnabled = p.EdgeLightEnabled;
        PreviewEdgeLight.EffectMode = p.EdgeLightEffect;
        PreviewEdgeLight.LightColorHex = p.EdgeLightColorHex;
        PreviewEdgeLight.Intensity = p.EdgeLightIntensity;
        PreviewEdgeLight.CornerRadiusValue = cr;

        PreviewMascot.Visibility = p.EyesEnabled && p.NotchStyle != NotchVisualStyle.Line ? Visibility.Visible : Visibility.Collapsed;
        PreviewMascot.Width = 60;
        PreviewMascot.Height = 30;
        PreviewMascot.ScaleMultiplier = 1.0;
        PreviewMascot.EyePreset = _mascotVm.ActiveEyePreset;
        PreviewMascot.MascotPreset = _mascotVm.ActiveMascotPreset;
        PreviewMascot.Appearance = _mascotVm.EyeAppearance.LiveConfig ?? p.MascotAppearance;

        // Reflect HorizontalPositionPercent inside the preview container
        double containerW = PreviewCanvasGrid.ActualWidth > 40 ? PreviewCanvasGrid.ActualWidth : 640;
        double maxOffset = Math.Max(0, (containerW - previewW) * 0.5 - 12);
        double frac = (Math.Clamp(p.HorizontalPositionPercent, 0, 100) - 50.0) / 50.0;
        PreviewNotchPill.RenderTransform = new TranslateTransform(frac * maxOffset, 0);
    }

    private void OnPreviewTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = now - _lastSec;
        _lastSec = now;
        if (dt <= 0 || dt > 0.1) dt = 0.016;

        var d = _vm.Draft;
        if (d.EdgeLightEnabled && EdgeLightAnimationService.IsAnimatedEffect(d.EdgeLightEffect))
        {
            _edgeLightPhase = EdgeLightAnimationService.StepPhase(_edgeLightPhase, dt, d.EdgeLightEffect, d.EdgeLightSpeed);
            PreviewEdgeLight.Phase = _edgeLightPhase;
        }

        var cursor = DesktopWindowHelper.GetCursorScreenPosition();
        var (l, r) = PreviewMascot.GetEyeCentersScreen();
        _previewController.Step(dt, _mascotVm.ActiveEyePreset, l.X, l.Y, r.X, r.Y, cursor.X, cursor.Y);
        PreviewMascot.EyePreset = _mascotVm.ActiveEyePreset;
        PreviewMascot.MascotPreset = _mascotVm.ActiveMascotPreset;
        PreviewMascot.Appearance = _mascotVm.EyeAppearance.LiveConfig ?? d.MascotAppearance;
        PreviewMascot.InvalidateAnimationFrame();
    }

    private void OnToggleOrFieldChanged(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) _vm.MarkChangedAndApplyLive();
    }

    private void OnComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) _vm.MarkChangedAndApplyLive();
    }

    private void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        if (sender is Slider slider && slider.Maximum >= 600 && _vm.Draft.RestingLayout == NotchRestingLayout.EyesOnly)
        {
            _vm.Draft.RestingLayout = NotchRestingLayout.Custom;
        }
        _vm.MarkChangedAndApplyLive();
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) _vm.MarkChangedAndApplyLive();
    }
}
