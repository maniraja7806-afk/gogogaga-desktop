using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GogoGaga.Windows.Interop;

namespace GogoGaga.App;

public partial class RegionOverlayWindow : Window
{
    public enum OverlayMode { RegionSelect, ColorPick }

    private readonly OverlayMode _mode;
    private System.Windows.Point _startDip;
    private bool _dragging;

    public Rect? SelectedPixelRect { get; private set; }
    public string? PickedColorHex { get; private set; }

    public RegionOverlayWindow(OverlayMode mode)
    {
        InitializeComponent();
        _mode = mode;

        var vs = System.Windows.Forms.SystemInformation.VirtualScreen;
        Left = vs.Left;
        Top = vs.Top;
        Width = vs.Width;
        Height = vs.Height;

        if (_mode == OverlayMode.ColorPick)
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(12, 0, 0, 0));
            ColorSwatch.Visibility = Visibility.Visible;
            InstructionText.Text = "Click anywhere to pick screen colour • Esc to cancel";
        }
    }

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_mode == OverlayMode.ColorPick)
        {
            var pt = DesktopWindowHelper.GetCursorScreenPosition();
            var c = DesktopWindowHelper.GetPixelColorAt((int)pt.X, (int)pt.Y);
            PickedColorHex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            DialogResult = true;
            Close();
            return;
        }

        _dragging = true;
        _startDip = e.GetPosition(OverlayCanvas);
        SelectionBox.Visibility = Visibility.Visible;
        Canvas.SetLeft(SelectionBox, _startDip.X);
        Canvas.SetTop(SelectionBox, _startDip.Y);
        SelectionBox.Width = 0;
        SelectionBox.Height = 0;
        CaptureMouse();
    }

    private void OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_mode == OverlayMode.ColorPick)
        {
            var pt = DesktopWindowHelper.GetCursorScreenPosition();
            var c = DesktopWindowHelper.GetPixelColorAt((int)pt.X, (int)pt.Y);
            ColorSwatch.Background = new SolidColorBrush(c);
            InstructionText.Text = $"#{c.R:X2}{c.G:X2}{c.B:X2} (RGB {c.R}, {c.G}, {c.B}) • Click to pick";
            return;
        }

        if (!_dragging) return;
        var cur = e.GetPosition(OverlayCanvas);
        double x = Math.Min(_startDip.X, cur.X);
        double y = Math.Min(_startDip.Y, cur.Y);
        double w = Math.Abs(cur.X - _startDip.X);
        double h = Math.Abs(cur.Y - _startDip.Y);
        Canvas.SetLeft(SelectionBox, x);
        Canvas.SetTop(SelectionBox, y);
        SelectionBox.Width = w;
        SelectionBox.Height = h;
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_mode != OverlayMode.RegionSelect || !_dragging) return;
        _dragging = false;
        ReleaseMouseCapture();

        double x = Canvas.GetLeft(SelectionBox);
        double y = Canvas.GetTop(SelectionBox);
        double w = SelectionBox.Width;
        double h = SelectionBox.Height;

        if (w >= 4 && h >= 4)
        {
            var topLeftScreen = PointToScreen(new System.Windows.Point(x, y));
            var botRightScreen = PointToScreen(new System.Windows.Point(x + w, y + h));
            SelectedPixelRect = new Rect(
                topLeftScreen.X,
                topLeftScreen.Y,
                Math.Max(1, botRightScreen.X - topLeftScreen.X),
                Math.Max(1, botRightScreen.Y - topLeftScreen.Y));
            DialogResult = true;
        }
        else
        {
            DialogResult = false;
        }
        Close();
    }
}
