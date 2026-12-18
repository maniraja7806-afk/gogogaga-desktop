using System.Windows;
using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class NotesView : System.Windows.Controls.UserControl
{
    private readonly NotesViewModel _vm;

    public NotesView(NotesViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private void OnNoteFieldEdited(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) _vm.NotifyContentEdited();
    }

    private async void OnChecklistToggled(object sender, RoutedEventArgs e)
    {
        await _vm.SaveSelectedNoteAsync();
    }
}
