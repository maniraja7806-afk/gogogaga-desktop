using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Mascot.Engine;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Interop;

namespace GogoGaga.App.Views;

public partial class MascotStudioView : System.Windows.Controls.UserControl
{
    private readonly MascotStudioViewModel _vm;
    private readonly MascotEngineController _controller;
    private readonly DispatcherTimer _previewTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastSec;

    public MascotStudioView(MascotStudioViewModel vm, MascotEngineController controller)
    {
        InitializeComponent();
        _vm = vm;
        _controller = controller;
        DataContext = _vm;

        LivePreviewMascot.Controller = _controller;

        _previewTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(22)
        };
        _previewTimer.Tick += (_, _) =>
        {
            double now = _clock.Elapsed.TotalSeconds;
            double dt = now - _lastSec;
            _lastSec = now;
            if (dt <= 0) dt = 0.016;

            var cursor = DesktopWindowHelper.GetCursorScreenPosition();
            var (l, r) = LivePreviewMascot.GetEyeCentersScreen();
            _controller.Step(dt, _vm.ActiveEyePreset, l.X, l.Y, r.X, r.Y, cursor.X, cursor.Y);
            LivePreviewMascot.EyePreset = _vm.ActiveEyePreset;
            LivePreviewMascot.MascotPreset = _vm.ActiveMascotPreset;
            LivePreviewMascot.InvalidateAnimationFrame();
        };

        Loaded += (_, _) =>
        {
            LivePreviewMascot.EyePreset = _vm.ActiveEyePreset;
            LivePreviewMascot.MascotPreset = _vm.ActiveMascotPreset;
            _previewTimer.Start();
        };
        Unloaded += (_, _) => _previewTimer.Stop();
    }

    private async void OnEyePresetSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is EyePreset p)
            await _vm.SelectEyePresetAsync(p);
    }

    private async void OnMascotPresetSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is MascotPreset m)
            await _vm.SelectMascotPresetAsync(m);
    }

    private void OnVisualControlChanged(object sender, SelectionChangedEventArgs e) => _vm.NotifyVisualChanged();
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
