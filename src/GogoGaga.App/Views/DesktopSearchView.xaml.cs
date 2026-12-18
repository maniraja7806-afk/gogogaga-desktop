using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class DesktopSearchView : System.Windows.Controls.UserControl
{
    private readonly DesktopSearchViewModel _vm;

    public DesktopSearchView(DesktopSearchViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private async void OnAddExclusionClick(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            await _vm.AddExclusionAsync(dlg.SelectedPath);
    }

    private void OnPickScopeFolderClick(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            _vm.FolderScope = dlg.SelectedPath;
    }

    private void OnClearScopeClick(object sender, RoutedEventArgs e)
        => _vm.FolderScope = string.Empty;

    private void OnResultDoubleClick(object sender, MouseButtonEventArgs e)
        => _vm.OpenSelectedCommand.Execute(null);
}
