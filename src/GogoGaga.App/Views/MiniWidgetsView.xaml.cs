using System.Windows;
using System.Windows.Controls;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class MiniWidgetsView : System.Windows.Controls.UserControl
{
    private readonly MiniWidgetsViewModel _vm;

    public MiniWidgetsView(MiniWidgetsViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private void OnRefreshPreviewClick(object sender, RoutedEventArgs e)
        => _vm.RefreshPreviewTiles();
}
