using System.IO;
using System.Windows;
using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class CustomizationStudioView : System.Windows.Controls.UserControl
{
    private readonly CustomizationStudioViewModel _vm;

    public CustomizationStudioView(CustomizationStudioViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private void OnOpenSubStudio(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string tab)
            ((App)System.Windows.Application.Current).OpenDashboardTab(tab);
    }

    private void OnExportConfigClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "GogoGaga Config (*.json)|*.json", FileName = "gogogaga-profile.json" };
        if (dlg.ShowDialog() == true)
        {
            File.WriteAllText(dlg.FileName, _vm.ExportProfileJson());
            _vm.StatusMessage = "Exported configuration.";
        }
    }

    private async void OnImportConfigClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "GogoGaga Config (*.json)|*.json" };
        if (dlg.ShowDialog() == true)
            await _vm.ImportProfileJsonAsync(File.ReadAllText(dlg.FileName));
    }

    private async void OnBackupDbClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "SQLite Backup (*.db)|*.db", FileName = $"gogogaga_backup_{DateTime.Now:yyyyMMdd}.db" };
        if (dlg.ShowDialog() == true)
        {
            await _vm.BackupDbAsync(dlg.FileName);
            _vm.StatusMessage = "Database backed up.";
        }
    }

    private async void OnRestoreDbClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "SQLite Backup (*.db)|*.db" };
        if (dlg.ShowDialog() == true)
        {
            await _vm.RestoreDbAsync(dlg.FileName);
            _vm.StatusMessage = "Database restored. Reloading profile...";
            await _vm.LoadAsync();
        }
    }
}
