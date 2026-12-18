using System.Windows.Controls;
using System.Windows.Input;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class CalculatorAndTimerView : System.Windows.Controls.UserControl
{
    private readonly CalculatorViewModel _calcVm;

    public CalculatorAndTimerView(CalculatorViewModel calcVm, TimerProductivityViewModel timerVm)
    {
        InitializeComponent();
        _calcVm = calcVm;
        CalcCard.DataContext = calcVm;
        TimerCard.DataContext = timerVm;
        Loaded += async (_, _) => await timerVm.LoadAsync();
    }

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _calcVm.EvaluateCommand.Execute(null);
            e.Handled = true;
        }
    }
}
