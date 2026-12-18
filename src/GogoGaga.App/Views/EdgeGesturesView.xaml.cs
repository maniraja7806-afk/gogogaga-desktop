using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GogoGaga.Modules.Services;

namespace GogoGaga.App.Views;

public partial class EdgeGesturesView : System.Windows.Controls.UserControl
{
    private readonly EdgeGesturesViewModel _vm;
    private readonly DispatcherTimer _holdTimer;

    public EdgeGesturesView(EdgeGesturesViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += (_, _) => vm.LoadFromProfile();

        _holdTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
        _holdTimer.Tick += (_, _) =>
        {
            _holdTimer.Stop();
            _vm.RecordTestInteraction("Press & Hold", "550ms quick-actions threshold reached!");
        };
    }

    private void OnTestPadMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        => _vm.RecordTestInteraction("Hover Enter", $"Would expand after {_vm.HoverDelayMs} ms");

    private void OnTestPadMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _holdTimer.Stop();
        _vm.RecordTestInteraction("Move Away", _vm.MoveAwayCollapseEnabled ? $"Would collapse after {_vm.AutoCollapseDelayMs} ms" : "Move-away collapse disabled");
    }

    private void OnTestPadMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var vol = _vm.TestScrollVolume(e.Delta);
        _vm.RecordTestInteraction("Scroll Wheel", $"Windows master volume is now {vol}%");
        e.Handled = true;
    }

    private void OnTestPadMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount >= 2)
        {
            _holdTimer.Stop();
            _vm.RecordTestInteraction("Double-Click", _vm.DoubleClickExpandEnabled ? "Double-click expand fired!" : "Double-click expand disabled");
        }
        else
        {
            _holdTimer.Start();
            _vm.RecordTestInteraction("Click", "Mouse down — hold 550ms to test Quick Actions hold");
        }
    }

    private void OnTestPadMouseUp(object sender, MouseButtonEventArgs e)
        => _holdTimer.Stop();

    private void OnTestPadDragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)
            ? System.Windows.DragDropEffects.Copy
            : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void OnTestPadDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) &&
            e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files)
        {
            _vm.RecordTestInteraction("File Drop", $"Detected {files.Length} dropped file(s) -> would park in File Shelf");
        }
    }
}
