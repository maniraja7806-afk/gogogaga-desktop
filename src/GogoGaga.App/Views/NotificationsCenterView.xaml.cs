using System.Windows.Controls;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class NotificationsCenterView : System.Windows.Controls.UserControl
{
    public NotificationsCenterView(NotificationsCenterViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }
}
