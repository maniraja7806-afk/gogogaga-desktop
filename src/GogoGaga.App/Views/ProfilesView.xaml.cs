using System.Windows.Controls;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class ProfilesView : System.Windows.Controls.UserControl
{
    public ProfilesView(ProfilesViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }
}
