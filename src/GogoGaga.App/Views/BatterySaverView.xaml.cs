using System.Windows.Controls;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class BatterySaverView : System.Windows.Controls.UserControl
{
    public BatterySaverView(BatterySaverViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += (_, _) => vm.Load();
    }
}
