using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GogoGaga.Domain.Models;

namespace GogoGaga.UI.Controls;

public partial class ColorPickerField : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(ColorPickerField),
            new PropertyMetadata("Colour", (d, e) => ((ColorPickerField)d).LabelText.Text = e.NewValue?.ToString() ?? "Colour"));

    public static readonly DependencyProperty ColorHexProperty =
        DependencyProperty.Register(nameof(ColorHex), typeof(string), typeof(ColorPickerField),
            new FrameworkPropertyMetadata("#38BDF8", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnColorHexChanged));

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string ColorHex
    {
        get => (string)GetValue(ColorHexProperty);
        set => SetValue(ColorHexProperty, value);
    }

    public event EventHandler<string>? ColorChanged;

    private bool _suppressUiSync;
    private bool _draggingSv;
    private bool _draggingHue;
    private double _hue = 199.0;
    private double _sat = 0.77;
    private double _val = 0.97;

    public ColorPickerField()
    {
        InitializeComponent();
        PopulatePresetSwatches();
        SyncControlsFromHex(ColorHex);
    }

    private void PopulatePresetSwatches()
    {
        PresetGrid.Children.Clear();
        foreach (var swatch in MascotAppearancePresets.SuggestedColors.Where(s => !s.Name.Equals("Custom", StringComparison.OrdinalIgnoreCase)))
        {
            var btn = new Button
            {
                Width = 36,
                Height = 20,
                Margin = new Thickness(2),
                Padding = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = $"{swatch.Name} ({swatch.Hex})",
                Background = new SolidColorBrush(ParseColor(swatch.Hex, Colors.DeepSkyBlue)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            var hex = swatch.Hex;
            btn.Click += (_, _) => ApplyColorFromPicker(ParseColor(hex, Colors.DeepSkyBlue));
            PresetGrid.Children.Add(btn);
        }
    }

    private static void OnColorHexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ColorPickerField field && !field._suppressUiSync)
        {
            field.SyncControlsFromHex(e.NewValue?.ToString() ?? "#38BDF8");
        }
    }

    private void SyncControlsFromHex(string hex)
    {
        var col = ParseColor(hex, Color.FromRgb(56, 189, 248));
        _suppressUiSync = true;
        try
        {
            var brush = new SolidColorBrush(col);
            SwatchPreviewBorder.Background = brush;
            PopupPreviewChip.Background = brush;

            string canonical = $"#{col.R:X2}{col.G:X2}{col.B:X2}";
            if (InlineHexTextBox.Text != canonical) InlineHexTextBox.Text = canonical;
            if (PopupHexBox.Text != canonical) PopupHexBox.Text = canonical;
            RBox.Text = col.R.ToString();
            GBox.Text = col.G.ToString();
            BBox.Text = col.B.ToString();

            RgbToHsv(col, out _hue, out _sat, out _val);
            UpdatePickerVisuals();
        }
        finally
        {
            _suppressUiSync = false;
        }
    }

    private void ApplyColorFromPicker(Color col)
    {
        string canonical = $"#{col.R:X2}{col.G:X2}{col.B:X2}";
        _suppressUiSync = true;
        try
        {
            var brush = new SolidColorBrush(col);
            SwatchPreviewBorder.Background = brush;
            PopupPreviewChip.Background = brush;
            InlineHexTextBox.Text = canonical;
            PopupHexBox.Text = canonical;
            RBox.Text = col.R.ToString();
            GBox.Text = col.G.ToString();
            BBox.Text = col.B.ToString();
            RgbToHsv(col, out _hue, out _sat, out _val);
            UpdatePickerVisuals();
        }
        finally
        {
            _suppressUiSync = false;
        }

        ColorHex = canonical;
        ColorChanged?.Invoke(this, canonical);
    }

    private void OnSwatchButtonClick(object sender, RoutedEventArgs e)
        => PickerPopup.IsOpen = !PickerPopup.IsOpen;

    private void OnPopupOpened(object? sender, EventArgs e)
        => UpdatePickerVisuals();

    private void OnInlineHexChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUiSync) return;
        if (TryParseHex(InlineHexTextBox.Text, out var col))
        {
            ApplyColorFromPicker(col);
        }
    }

    private void OnPopupHexChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUiSync) return;
        if (TryParseHex(PopupHexBox.Text, out var col))
        {
            ApplyColorFromPicker(col);
        }
    }

    private void OnRgbChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUiSync) return;
        if (byte.TryParse(RBox.Text, out byte r) &&
            byte.TryParse(GBox.Text, out byte g) &&
            byte.TryParse(BBox.Text, out byte b))
        {
            ApplyColorFromPicker(Color.FromRgb(r, g, b));
        }
    }

    private void OnSvMouseDown(object sender, MouseButtonEventArgs e)
    {
        _draggingSv = true;
        SvCanvas.CaptureMouse();
        UpdateSvFromPoint(e.GetPosition(SvCanvas));
    }

    private void OnSvMouseMove(object sender, MouseEventArgs e)
    {
        if (_draggingSv && e.LeftButton == MouseButtonState.Pressed)
            UpdateSvFromPoint(e.GetPosition(SvCanvas));
    }

    private void OnSvMouseUp(object sender, MouseButtonEventArgs e)
    {
        _draggingSv = false;
        if (SvCanvas.IsMouseCaptured) SvCanvas.ReleaseMouseCapture();
    }

    private void UpdateSvFromPoint(Point p)
    {
        double w = SvCanvas.ActualWidth > 1 ? SvCanvas.ActualWidth : 196;
        double h = SvCanvas.ActualHeight > 1 ? SvCanvas.ActualHeight : 124;
        _sat = Math.Clamp(p.X / w, 0.0, 1.0);
        _val = Math.Clamp(1.0 - p.Y / h, 0.0, 1.0);
        ApplyHsvColor();
    }

    private void OnHueMouseDown(object sender, MouseButtonEventArgs e)
    {
        _draggingHue = true;
        HueCanvas.CaptureMouse();
        UpdateHueFromPoint(e.GetPosition(HueCanvas));
    }

    private void OnHueMouseMove(object sender, MouseEventArgs e)
    {
        if (_draggingHue && e.LeftButton == MouseButtonState.Pressed)
            UpdateHueFromPoint(e.GetPosition(HueCanvas));
    }

    private void OnHueMouseUp(object sender, MouseButtonEventArgs e)
    {
        _draggingHue = false;
        if (HueCanvas.IsMouseCaptured) HueCanvas.ReleaseMouseCapture();
    }

    private void UpdateHueFromPoint(Point p)
    {
        double h = HueCanvas.ActualHeight > 1 ? HueCanvas.ActualHeight : 124;
        _hue = Math.Clamp(p.Y / h, 0.0, 0.999) * 360.0;
        ApplyHsvColor();
    }

    private void ApplyHsvColor()
    {
        var col = HsvToRgb(_hue, _sat, _val);
        string canonical = $"#{col.R:X2}{col.G:X2}{col.B:X2}";
        _suppressUiSync = true;
        try
        {
            var brush = new SolidColorBrush(col);
            SwatchPreviewBorder.Background = brush;
            PopupPreviewChip.Background = brush;
            InlineHexTextBox.Text = canonical;
            PopupHexBox.Text = canonical;
            RBox.Text = col.R.ToString();
            GBox.Text = col.G.ToString();
            BBox.Text = col.B.ToString();
            UpdatePickerVisuals();
        }
        finally
        {
            _suppressUiSync = false;
        }

        ColorHex = canonical;
        ColorChanged?.Invoke(this, canonical);
    }

    private void UpdatePickerVisuals()
    {
        SvHueBase.Background = new SolidColorBrush(HsvToRgb(_hue, 1.0, 1.0));
        double svW = SvCanvas.ActualWidth > 1 ? SvCanvas.ActualWidth : 196;
        double svH = SvCanvas.ActualHeight > 1 ? SvCanvas.ActualHeight : 124;
        Canvas.SetLeft(SvThumb, Math.Clamp(_sat * svW - 6, -4, svW - 8));
        Canvas.SetTop(SvThumb, Math.Clamp((1.0 - _val) * svH - 6, -4, svH - 8));

        double hH = HueCanvas.ActualHeight > 1 ? HueCanvas.ActualHeight : 124;
        Canvas.SetTop(HueThumb, Math.Clamp((_hue / 360.0) * hH - 2, 0, hH - 4));
    }

    private static bool TryParseHex(string? text, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim();
        if (!t.StartsWith('#')) t = "#" + t;
        if (t.Length != 7 && t.Length != 4) return false;
        try
        {
            if (ColorConverter.ConvertFromString(t) is Color parsed)
            {
                color = parsed;
                return true;
            }
        }
        catch { }
        return false;
    }

    private static Color ParseColor(string? hex, Color fallback)
        => TryParseHex(hex, out var col) ? col : fallback;

    private static void RgbToHsv(Color c, out double h, out double s, out double v)
    {
        double r = c.R / 255.0;
        double g = c.G / 255.0;
        double b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        h = 0;
        if (delta > 0.0001)
        {
            if (max == r) h = 60.0 * (((g - b) / delta) % 6.0);
            else if (max == g) h = 60.0 * ((b - r) / delta + 2.0);
            else h = 60.0 * ((r - g) / delta + 4.0);
            if (h < 0) h += 360.0;
        }
        s = max <= 0.0001 ? 0 : delta / max;
        v = max;
    }

    private static Color HsvToRgb(double h, double s, double v)
    {
        double c = v * s;
        double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        double m = v - c;
        double r1, g1, b1;
        if (h < 60) { r1 = c; g1 = x; b1 = 0; }
        else if (h < 120) { r1 = x; g1 = c; b1 = 0; }
        else if (h < 180) { r1 = 0; g1 = c; b1 = x; }
        else if (h < 240) { r1 = 0; g1 = x; b1 = c; }
        else if (h < 300) { r1 = x; g1 = 0; b1 = c; }
        else { r1 = c; g1 = 0; b1 = x; }

        return Color.FromRgb(
            (byte)Math.Clamp(Math.Round((r1 + m) * 255), 0, 255),
            (byte)Math.Clamp(Math.Round((g1 + m) * 255), 0, 255),
            (byte)Math.Clamp(Math.Round((b1 + m) * 255), 0, 255));
    }
}
