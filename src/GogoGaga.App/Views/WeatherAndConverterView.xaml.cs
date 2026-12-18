using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class WeatherAndConverterView : System.Windows.Controls.UserControl
{
    public WeatherAndConverterView(WeatherViewModel weatherVm, ConverterViewModel converterVm)
    {
        InitializeComponent();
        WeatherCard.DataContext = weatherVm;
        ConverterCard.DataContext = converterVm;
        Loaded += async (_, _) =>
        {
            await weatherVm.LoadAsync();
            await converterVm.LoadAsync();
        };
    }
}
