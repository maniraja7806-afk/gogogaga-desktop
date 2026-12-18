using System.Windows;
using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class FilesAppsClockExtrasView : System.Windows.Controls.UserControl
{
    private readonly FileUtilitiesViewModel _fileVm;
    private readonly ExtraUtilitiesViewModel _extrasVm;

    public FilesAppsClockExtrasView(
        FileUtilitiesViewModel fileVm,
        AppLauncherViewModel appVm,
        WorldClockViewModel clockVm,
        ExtraUtilitiesViewModel extrasVm)
    {
        InitializeComponent();
        _fileVm = fileVm;
        _extrasVm = extrasVm;

        FileUtilsPanel.DataContext = fileVm;
        AppLauncherPanel.DataContext = appVm;
        WorldClockPanel.DataContext = clockVm;
        ExtrasPanel.DataContext = extrasVm;

        Loaded += async (_, _) =>
        {
            await appVm.LoadAsync();
            await clockVm.LoadAsync();
            extrasVm.Initialize();
        };
    }

    private void OnBrowseFileForHashClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog();
        if (dlg.ShowDialog() == true)
        {
            _fileVm.SelectedFilePath = dlg.FileName;
            _fileVm.InspectAndHashFileCommand.Execute(null);
        }
    }

    private void OnSelectImageMetaClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tiff" };
        if (dlg.ShowDialog() == true)
            _extrasVm.InspectImageMetadata(dlg.FileName);
    }
}
