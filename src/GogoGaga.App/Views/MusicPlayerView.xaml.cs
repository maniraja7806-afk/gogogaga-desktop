using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class MusicPlayerView : System.Windows.Controls.UserControl
{
    private readonly MusicPlayerViewModel _vm;

    public MusicPlayerView(MusicPlayerViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private void OnSeekMouseUp(object sender, MouseButtonEventArgs e)
        => _vm.SeekToSeconds(SeekSlider.Value);

    private void OnAddFilesClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Multiselect = true,
            Filter = "Audio Files|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma;*.ogg|All Files|*.*"
        };
        if (dlg.ShowDialog() == true)
            _vm.AddAndPlayFiles(dlg.FileNames, replaceQueue: _vm.Queue.Count == 0);
    }

    private void OnAddFolderClick(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".wma" };
            var files = Directory.EnumerateFiles(dlg.SelectedPath, "*.*", SearchOption.AllDirectories)
                .Where(f => exts.Contains(Path.GetExtension(f)))
                .ToList();
            _vm.AddAndPlayFiles(files, replaceQueue: _vm.Queue.Count == 0);
        }
    }
}
