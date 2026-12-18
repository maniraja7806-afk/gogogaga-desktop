using System.Windows;
using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Services;

namespace GogoGaga.App.Views;

public partial class CaptureAndSystemView : System.Windows.Controls.UserControl
{
    private readonly CaptureAndSystemViewModel _vm;
    private readonly ScreenCaptureAndRecordingService _capture;

    public CaptureAndSystemView(CaptureAndSystemViewModel vm, ScreenCaptureAndRecordingService capture)
    {
        InitializeComponent();
        _vm = vm;
        _capture = capture;
        DataContext = vm;
    }

    private async void OnRegionSnipClick(object sender, RoutedEventArgs e)
    {
        var overlay = new RegionOverlayWindow(RegionOverlayWindow.OverlayMode.RegionSelect);
        if (overlay.ShowDialog() == true && overlay.SelectedPixelRect.HasValue)
        {
            var path = _capture.CaptureRegion(overlay.SelectedPixelRect.Value, _vm.SaveDirectory, "region");
            await _vm.HandleScreenshotCapturedAsync(path);
        }
    }

    private void OnPickFolderClick(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            _vm.SaveDirectory = dlg.SelectedPath;
    }
}
