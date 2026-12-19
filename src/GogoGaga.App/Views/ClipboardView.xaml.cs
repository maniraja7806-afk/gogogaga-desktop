using System.IO;
using System.Windows;
using System.Windows.Controls;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class ClipboardView : System.Windows.Controls.UserControl
{
    private readonly ClipboardViewModel _vm;

    public ClipboardView(ClipboardViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private void OnSaveImageClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is ClipboardEntry entry &&
            !string.IsNullOrEmpty(entry.ImagePath) && File.Exists(entry.ImagePath))
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PNG Image (*.png)|*.png",
                FileName = Path.GetFileName(entry.ImagePath)
            };
            if (dlg.ShowDialog() == true)
            {
                File.Copy(entry.ImagePath, dlg.FileName, overwrite: true);
                _vm.ClipboardStatusMessage = $"Saved image to {Path.GetFileName(dlg.FileName)}.";
            }
        }
    }
}
