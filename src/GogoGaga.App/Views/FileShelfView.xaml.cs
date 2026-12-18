using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class FileShelfView : System.Windows.Controls.UserControl
{
    private readonly FileShelfViewModel _vm;
    private System.Windows.Point _dragStart;

    public FileShelfView(FileShelfViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private void OnDragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)
            ? System.Windows.DragDropEffects.Copy
            : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) &&
            e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files)
        {
            await _vm.AddFilesAsync(files);
        }
    }

    private void OnListMouseDown(object sender, MouseButtonEventArgs e)
        => _dragStart = e.GetPosition(null);

    private void OnListMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _vm.SelectedItem == null) return;
        var pos = e.GetPosition(null);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        if (!_vm.SelectedItem.Model.IsMissing && File.Exists(_vm.SelectedItem.Model.FilePath))
        {
            var data = new System.Windows.DataObject(System.Windows.DataFormats.FileDrop, new[] { _vm.SelectedItem.Model.FilePath });
            DragDrop.DoDragDrop(ShelfList, data, System.Windows.DragDropEffects.Copy | System.Windows.DragDropEffects.Move);
        }
    }

    private async void OnAddFilesClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true };
        if (dlg.ShowDialog() == true)
            await _vm.AddFilesAsync(dlg.FileNames);
    }

    private async void OnCopyToClick(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            await _vm.CopyOrMoveSelectedToFolderAsync(dlg.SelectedPath, move: false);
    }

    private async void OnMoveToClick(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            await _vm.CopyOrMoveSelectedToFolderAsync(dlg.SelectedPath, move: true);
    }
}
