using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class CalendarView : System.Windows.Controls.UserControl
{
    public CalendarView(CalendarViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }
}
