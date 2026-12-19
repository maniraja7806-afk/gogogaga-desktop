using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class AnalyticsAndRevenueView : System.Windows.Controls.UserControl
{
    public AnalyticsAndRevenueView(AnalyticsAndRevenueViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }
}
