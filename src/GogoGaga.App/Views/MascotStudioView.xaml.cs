using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GogoGaga.Core.Events;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Mascot.Engine;
using GogoGaga.Mascot.Rendering;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Interop;

namespace GogoGaga.App.Views;

public partial class MascotStudioView : System.Windows.Controls.UserControl
{
    private readonly MascotStudioViewModel _vm;
    private readonly MascotEngineController _controller;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<(GogoMascotControl Control, MascotEngineController Engine)> _cardPreviews = new();
    private double _lastSec;
    private double _lastCursorPollSec;
    private System.Windows.Point _cachedCursor;
    private bool _isRenderingAttached;

    public MascotStudioView(MascotStudioViewModel vm, MascotEngineController controller)
    {
        InitializeComponent();
        _vm = vm;
        _controller = controller;
        DataContext = vm;

        LivePreviewMascot.Controller = _controller;
        CalibrationMascot.Controller = _controller;

        Loaded += (_, _) =>
        {
            LivePreviewMascot.EyePreset = _vm.ActiveEyePreset;
            LivePreviewMascot.MascotPreset = _vm.ActiveMascotPreset;
            LivePreviewMascot.Appearance = _vm.EyeAppearance.LiveConfig;
            CalibrationMascot.EyePreset = _vm.ActiveEyePreset;
            CalibrationMascot.MascotPreset = _vm.ActiveMascotPreset;
            CalibrationMascot.Appearance = _vm.EyeAppearance.LiveConfig;
            EyeAppearanceEditor.SyncPreview(_controller, _vm.ActiveEyePreset, _vm.ActiveMascotPreset);
            if (!_isRenderingAttached)
            {
                CompositionTarget.Rendering += OnCompositionRendering;
                _isRenderingAttached = true;
            }
        };
        Unloaded += (_, _) =>
        {
            if (_isRenderingAttached)
            {
                CompositionTarget.Rendering -= OnCompositionRendering;
                _isRenderingAttached = false;
            }
        };
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = now - _lastSec;
        if (dt < 0.015) return; // Cap up to ~60 FPS cleanly
        _lastSec = now;
        if (dt > 0.1) dt = 0.016;

        // Throttle Win32 GetCursorPos calls cleanly
        double pollIntervalSec = Math.Clamp(_vm.CurrentSettingsSnapshot.CursorPollIntervalMs, 12, 60) / 1000.0;
        if (now - _lastCursorPollSec >= pollIntervalSec)
        {
            _cachedCursor = DesktopWindowHelper.GetCursorScreenPosition();
            _lastCursorPollSec = now;
        }
        var cursor = _cachedCursor;

        // Main live preview + Real-Time Calibration Preview
        var targetControl = CalibrationMascot.IsVisible ? CalibrationMascot : LivePreviewMascot;
        var (l, r) = targetControl.GetEyeCentersScreen();
        var snap = _vm.CurrentSettingsSnapshot;
        _controller.ActiveProfile = snap;
        _controller.Step(dt, _vm.ActiveEyePreset, l.X, l.Y, r.X, r.Y, cursor.X, cursor.Y, snap);

        LivePreviewMascot.EyePreset = _vm.ActiveEyePreset;
        LivePreviewMascot.MascotPreset = _vm.ActiveMascotPreset;
        LivePreviewMascot.Appearance = _vm.EyeAppearance.LiveConfig;
        LivePreviewMascot.Visibility = _vm.EyesEnabled ? Visibility.Visible : Visibility.Collapsed;
        LivePreviewMascot.InvalidateAnimationFrame();

        CalibrationMascot.EyePreset = _vm.ActiveEyePreset;
        CalibrationMascot.MascotPreset = _vm.ActiveMascotPreset;
        CalibrationMascot.Appearance = _vm.EyeAppearance.LiveConfig;
        CalibrationMascot.InvalidateAnimationFrame();
        EyeAppearanceEditor.SyncPreview(_controller, _vm.ActiveEyePreset, _vm.ActiveMascotPreset);
        UpdateCalibrationVisualizer(cursor);

        // All 14 live animated eye cards stepped efficiently inside the same frame pass
        foreach (var (ctrl, eng) in _cardPreviews)
        {
            var preset = ctrl.EyePreset ?? _vm.ActiveEyePreset;
            var (cl, cr) = ctrl.GetEyeCentersScreen();
            eng.Step(dt, preset, cl.X, cl.Y, cr.X, cr.Y, cursor.X, cursor.Y, snap);
            ctrl.InvalidateAnimationFrame();
        }
    }

    private void UpdateCalibrationVisualizer(System.Windows.Point cursor)
    {
        var eng = _controller.GazePhysics.Engine;
        _vm.CalibrationCursorText = $"Cursor: ({cursor.X:0}, {cursor.Y:0})  Speed: {eng.CursorSpeedPxPerSec:0} px/s";
        _vm.CalibrationLeftPupilText = $"Left Pupil: ({eng.LeftPupilOffsetX:0.0}, {eng.LeftPupilOffsetY:0.0})";
        _vm.CalibrationRightPupilText = $"Right Pupil: ({eng.RightPupilOffsetX:0.0}, {eng.RightPupilOffsetY:0.0})";
        _vm.CalibrationGazeVectorText = $"Gaze Dir: ({eng.GazeDirectionX:0.00}, {eng.GazeDirectionY:0.00}) • Conv: {eng.ConvergenceAmount * 100:0}% {(eng.IsSaccading ? "• SACCADE" : "• FIXATION")}";
        _vm.CalibrationBoundaryText = $"Max Travel: ±{eng.AllowedRadiusX:0.0} x ±{eng.AllowedRadiusY:0.0} px";

        // Update 2D Canvas dots inside CalibrationCanvas
        double rx = Math.Max(1.0, eng.AllowedRadiusX);
        double ry = Math.Max(1.0, eng.AllowedRadiusY);
        double boxR = 26.0;
        double lxPos = 55 + (eng.LeftPupilOffsetX / rx) * boxR;
        double lyPos = 45 + (eng.LeftPupilOffsetY / ry) * boxR;
        double rxPos = 155 + (eng.RightPupilOffsetX / rx) * boxR;
        double ryPos = 45 + (eng.RightPupilOffsetY / ry) * boxR;

        Canvas.SetLeft(CalibLeftDot, lxPos - 5);
        Canvas.SetTop(CalibLeftDot, lyPos - 5);
        Canvas.SetLeft(CalibRightDot, rxPos - 5);
        Canvas.SetTop(CalibRightDot, ryPos - 5);

        CalibGazeRay.X1 = 105;
        CalibGazeRay.Y1 = 45;
        CalibGazeRay.X2 = 105 + eng.GazeDirectionX * 36;
        CalibGazeRay.Y2 = 45 + eng.GazeDirectionY * 36;
    }

    private void OnCardMascotLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is GogoMascotControl ctrl && _cardPreviews.All(x => !ReferenceEquals(x.Control, ctrl)))
        {
            var eng = new MascotEngineController(new ActivityBus());
            ctrl.Controller = eng;
            _cardPreviews.Add((ctrl, eng));
        }
    }

    private void OnCardMascotUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is GogoMascotControl ctrl)
        {
            var idx = _cardPreviews.FindIndex(x => ReferenceEquals(x.Control, ctrl));
            if (idx >= 0)
            {
                _cardPreviews[idx].Engine.Dispose();
                _cardPreviews.RemoveAt(idx);
            }
        }
    }

    private async void OnEyeCardClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is EyeCardItemViewModel card)
        {
            await _vm.SelectEyeCardAsync(card);
        }
    }

    private async void OnMascotSkinComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && e.AddedItems.Count > 0 && e.AddedItems[0] is MascotPreset m)
            await _vm.SelectMascotPresetAsync(m);
    }

    private async void OnMascotSkinEnumChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _vm == null || e.AddedItems.Count == 0 || e.AddedItems[0] is not MascotSkin skin)
            return;
        await _vm.SelectMascotSkinAsync(skin);
    }

    private async void OnVisualControlChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _vm == null) return;
        // If user switched EyeStyle via ComboBox and a built-in preset matches, load its distinctive defaults when switching styles
        if (sender is System.Windows.Controls.ComboBox cb && cb.ItemsSource == _vm.EyeStyles && e.AddedItems.Count > 0 && e.AddedItems[0] is EyeStyle chosen)
        {
            await _vm.SelectEyeStyleAsync(chosen);
            return;
        }
        await _vm.SyncActiveEyePresetLiveAsync();
    }

    private void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IsLoaded) _ = _vm?.SyncActiveEyePresetLiveAsync();
    }

    private void OnColorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) _ = _vm?.SyncActiveEyePresetLiveAsync();
    }

    private void OnExpressionBtnClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is MascotExpression expr)
        {
            _vm.ApplyPreviewExpression(expr);
            _controller.SetBaseExpression(expr);
        }
    }

    private void OnExportClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "GogoGaga Mascot Preset (*.json)|*.json",
            FileName = $"{_vm.ActiveEyePreset.Name}.json"
        };
        if (dlg.ShowDialog() == true)
        {
            File.WriteAllText(dlg.FileName, _vm.ExportActivePresetJson());
            _vm.StatusMessage = "Exported preset JSON.";
        }
    }

    private async void OnImportClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "GogoGaga Mascot Preset (*.json)|*.json"
        };
        if (dlg.ShowDialog() == true)
        {
            await _vm.ImportPresetJsonAsync(File.ReadAllText(dlg.FileName));
        }
    }
}
