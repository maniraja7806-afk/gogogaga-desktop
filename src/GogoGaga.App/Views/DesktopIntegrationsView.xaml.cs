using System.Windows.Controls;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class DesktopIntegrationsView : System.Windows.Controls.UserControl
{
    public DesktopIntegrationsView(DesktopIntegrationsViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += (_, _) => vm.LoadFromProfile();
    }
}
