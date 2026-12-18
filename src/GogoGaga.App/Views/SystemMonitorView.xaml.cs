using System.Windows;
using System.Windows.Controls;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App.Views;

public partial class SystemMonitorView : System.Windows.Controls.UserControl
{
    private readonly SystemMonitorDashboardViewModel _vm;

    public SystemMonitorView(SystemMonitorDashboardViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void OnEndTaskClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not ProcessRowViewModel proc)
            return;

        if (proc.IsProtected)
        {
            System.Windows.MessageBox.Show(
                $"'{proc.Name}' (PID {proc.Pid}) is a protected system or host process and cannot be terminated from here.",
                "Protected Process",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            $"Are you sure you want to end '{proc.Name}' (PID {proc.Pid})?\nUnsaved data in that application may be lost.",
            "Confirm End Task",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm == MessageBoxResult.Yes)
        {
            _vm.EndProcessConfirmed(proc);
        }
    }
}
