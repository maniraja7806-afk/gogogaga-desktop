using System.Windows;
using System.Windows.Input;
using GogoGaga.Modules.Services;

namespace GogoGaga.App;

public partial class CommandPaletteWindow : Window
{
    private readonly CommandPaletteViewModel _vm;

    public CommandPaletteWindow(CommandPaletteViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        vm.RequestClose += (_, _) => Dispatcher.Invoke(Hide);
    }

    public async Task OpenAndFocusAsync()
    {
        _vm.Query = string.Empty;
        await _vm.RefreshResultsAsync();
        if (!IsVisible) Show();
        Activate();
        QueryBox.Focus();
        QueryBox.SelectAll();
    }

    private async void OnWindowPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            await _vm.ExecuteSelectedAsync();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Down && _vm.Results.Count > 0)
        {
            var idx = ResultsList.SelectedIndex;
            ResultsList.SelectedIndex = Math.Min(_vm.Results.Count - 1, idx + 1);
            ResultsList.ScrollIntoView(ResultsList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && _vm.Results.Count > 0)
        {
            var idx = ResultsList.SelectedIndex;
            ResultsList.SelectedIndex = Math.Max(0, idx - 1);
            ResultsList.ScrollIntoView(ResultsList.SelectedItem);
            e.Handled = true;
        }
    }

    private async void OnResultDoubleClick(object sender, MouseButtonEventArgs e)
        => await _vm.ExecuteSelectedAsync();

    private void OnWindowDeactivated(object sender, EventArgs e)
    {
        if (IsVisible) Hide();
    }
}
