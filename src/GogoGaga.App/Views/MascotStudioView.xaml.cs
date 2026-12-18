using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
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
    private readonly DispatcherTimer _previewTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<(GogoMascotControl Control, MascotEngineController Engine)> _cardPreviews = new();
    private double _lastSec;

    public MascotStudioView(MascotStudioViewModel vm, MascotEngineController controller)
    {
        InitializeComponent();
        _vm = vm;
        _controller = controller;
        DataContext = vm;

        LivePreviewMascot.Controller = _controller;

        _previewTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(28)
        };
        _previewTimer.Tick += OnPreviewTick;

        Loaded += (_, _) =>
        {
            LivePreviewMascot.EyePreset = _vm.ActiveEyePreset;
            LivePreviewMascot.MascotPreset = _vm.ActiveMascotPreset;
            _previewTimer.Start();
        };
        Unloaded += (_, _) => _previewTimer.Stop();
    }

    private void OnPreviewTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = now - _lastSec;
        _lastSec = now;
        if (dt <= 0) dt = 0.016;

        var cursor = DesktopWindowHelper.GetCursorScreenPosition();

        // Main live preview
        var (l, r) = LivePreviewMascot.GetEyeCentersScreen();
        _controller.Step(dt, _vm.ActiveEyePreset, l.X, l.Y, r.X, r.Y, cursor.X, cursor.Y);
        LivePreviewMascot.EyePreset = _vm.ActiveEyePreset;
        LivePreviewMascot.MascotPreset = _vm.ActiveMascotPreset;
        LivePreviewMascot.Visibility = _vm.EyesEnabled ? Visibility.Visible : Visibility.Collapsed;
        LivePreviewMascot.InvalidateAnimationFrame();

        // All 14 live animated eye cards stepped efficiently on one shared timer
        foreach (var (ctrl, eng) in _cardPreviews)
        {
            var preset = ctrl.EyePreset ?? _vm.ActiveEyePreset;
            var (cl, cr) = ctrl.GetEyeCentersScreen();
            eng.Step(dt, preset, cl.X, cl.Y, cr.X, cr.Y, cursor.X, cursor.Y);
            ctrl.InvalidateAnimationFrame();
        }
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

    private void OnVisualControlChanged(object sender, SelectionChangedEventArgs e) => _vm?.NotifyVisualChanged();
    private void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => _vm?.NotifyVisualChanged();
    private void OnColorTextChanged(object sender, TextChangedEventArgs e) => _vm?.NotifyVisualChanged();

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
