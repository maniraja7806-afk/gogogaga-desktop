using System.Windows;
using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class DevUtilitiesView : System.Windows.Controls.UserControl
{
    private readonly DevUtilitiesViewModel _vm;

    public DevUtilitiesView(DevUtilitiesViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += (_, _) => _vm.GenerateQrCommand.Execute(null);
    }

    private void OnReadQrClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
        if (dlg.ShowDialog() == true)
            _vm.DecodeQrFromImagePath(dlg.FileName);
    }

    private void OnPickScreenColorClick(object sender, RoutedEventArgs e)
    {
        var overlay = new RegionOverlayWindow(RegionOverlayWindow.OverlayMode.ColorPick);
        if (overlay.ShowDialog() == true && !string.IsNullOrEmpty(overlay.PickedColorHex))
        {
            _vm.PickedColorHex = overlay.PickedColorHex;
            System.Windows.Clipboard.SetText(overlay.PickedColorHex);
            _vm.StatusText = $"Picked {overlay.PickedColorHex} (copied to clipboard).";
        }
    }
}
