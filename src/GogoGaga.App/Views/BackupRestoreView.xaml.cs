using System.Windows;
using System.Windows.Controls;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class BackupRestoreView : System.Windows.Controls.UserControl
{
    private readonly BackupRestoreViewModel _vm;

    public BackupRestoreView(BackupRestoreViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private async void OnChooseFolderClick(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            await _vm.UpdateBackupDirectoryAsync(dlg.SelectedPath);
    }

    private async void OnExportSelectiveClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "JSON Backup (*.json)|*.json",
            FileName = $"gogogaga-selective-{DateTime.Now:yyyyMMdd-HHmm}.json"
        };
        if (dlg.ShowDialog() == true)
        {
            await _vm.ExportSelectiveAsync(dlg.FileName);
            await _vm.LoadAsync();
        }
    }

    private async void OnImportRestoreClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "GogoGaga Backups (*.db;*.json)|*.db;*.json"
        };
        if (dlg.ShowDialog() != true) return;
        await ConfirmAndRestoreAsync(dlg.FileName);
    }

    private async void OnRestoreSelectedClick(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedBackup == null) return;
        await ConfirmAndRestoreAsync(_vm.SelectedBackup.FilePath);
    }

    private async Task ConfirmAndRestoreAsync(string path)
    {
        var answer = System.Windows.MessageBox.Show(
            $"Restore data from:\n{path}\n\nA recovery backup of your current data will be saved automatically first. Continue?",
            "Confirm GogoGaga Restore",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (answer != MessageBoxResult.Yes) return;
        var result = await _vm.RestoreSelectedWithConfirmationAsync(path);
        System.Windows.MessageBox.Show(result, "Restore Result", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
