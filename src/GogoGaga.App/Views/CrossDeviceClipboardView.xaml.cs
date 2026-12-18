using System.Windows.Controls;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class CrossDeviceClipboardView : System.Windows.Controls.UserControl
{
    public CrossDeviceClipboardView(CrossDeviceClipboardViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }
}
