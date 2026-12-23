using System.Windows;
using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class FileConverterView : System.Windows.Controls.UserControl
{
    private readonly FileConverterViewModel _vm;

    public FileConverterView(FileConverterViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void OnPickFilesClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Multiselect = true,
            Filter = "All Supported Files (*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.ico;*.txt;*.md;*.html;*.htm;*.rtf;*.docx;*.csv;*.tsv;*.json;*.xml;*.xlsx)|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.ico;*.txt;*.md;*.html;*.htm;*.rtf;*.docx;*.csv;*.tsv;*.json;*.xml;*.xlsx|Images (*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.ico|Documents (*.txt;*.md;*.html;*.htm;*.rtf;*.docx)|*.txt;*.md;*.html;*.htm;*.rtf;*.docx|Data & Sheets (*.csv;*.tsv;*.json;*.xml;*.xlsx)|*.csv;*.tsv;*.json;*.xml;*.xlsx|All Files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
            _vm.AddFiles(dlg.FileNames);
    }

    private void OnBrowseFolderClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Select Converted Files Output Folder"
        };
        if (dlg.ShowDialog() == true)
            _vm.OutputDirectory = dlg.FolderName;
    }

    private void OnRemoveQueueItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string path)
            _vm.RemoveFile(path);
    }

    private void OnOpenResultClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string path && System.IO.File.Exists(path))
        {
            try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\""); } catch { }
        }
    }

    private void OnDragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)
            ? System.Windows.DragDropEffects.Copy
            : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) &&
            e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files)
        {
            _vm.AddFiles(files);
        }
    }
}
