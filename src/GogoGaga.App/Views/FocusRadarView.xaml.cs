using System.Windows.Controls;
using GogoGaga.Domain.Enums;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class FocusRadarView : System.Windows.Controls.UserControl
{
    private readonly FocusRadarViewModel _vm;

    public FocusRadarView(FocusRadarViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    private async void OnAppCategoryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        if (sender is System.Windows.Controls.ComboBox cb && cb.Tag is string appName && e.AddedItems.Count > 0 && e.AddedItems[0] is AppUsageCategory cat)
        {
            await _vm.ChangeCategoryAsync(appName, cat);
        }
    }
}
