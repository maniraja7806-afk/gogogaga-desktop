using System.Windows;
using System.Windows.Input;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class CommandPaletteView : System.Windows.Controls.UserControl
{
    private readonly CommandPaletteViewModel _vm;

    public CommandPaletteView(CommandPaletteViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.RefreshResultsAsync();
    }

    private void OnLaunchFloatingClick(object sender, RoutedEventArgs e)
    {
        if (System.Windows.Application.Current is App app)
            app.OpenCommandPalette();
    }

    private async void OnQueryKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            await _vm.ExecuteSelectedAsync();
    }

    private async void OnResultDoubleClick(object sender, MouseButtonEventArgs e)
        => await _vm.ExecuteSelectedAsync();
}
