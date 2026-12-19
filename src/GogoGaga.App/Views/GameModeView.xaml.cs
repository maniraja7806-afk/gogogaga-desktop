using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class GameModeView : System.Windows.Controls.UserControl
{
    public GameModeView(GameModeViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
    }
}
