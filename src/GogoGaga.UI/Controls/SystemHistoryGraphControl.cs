using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GogoGaga.Domain.Models;

namespace GogoGaga.UI.Controls;

public sealed class SystemHistoryGraphControl : FrameworkElement
{
    public static readonly DependencyProperty PointsProperty =
        DependencyProperty.Register(nameof(Points), typeof(IReadOnlyList<HistoryGraphPoint>), typeof(SystemHistoryGraphControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LineColorHexProperty =
        DependencyProperty.Register(nameof(LineColorHex), typeof(string), typeof(SystemHistoryGraphControl),
            new FrameworkPropertyMetadata("#38BDF8", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaxYProperty =
        DependencyProperty.Register(nameof(MaxY), typeof(double), typeof(SystemHistoryGraphControl),
            new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty UnitSuffixProperty =
        DependencyProperty.Register(nameof(UnitSuffix), typeof(string), typeof(SystemHistoryGraphControl),
            new FrameworkPropertyMetadata("%", FrameworkPropertyMetadataOptions.AffectsRender));

    private int _hoverIndex = -1;

    public IReadOnlyList<HistoryGraphPoint>? Points
    {
        get => (IReadOnlyList<HistoryGraphPoint>?)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public string LineColorHex
    {
        get => (string)GetValue(LineColorHexProperty);
        set => SetValue(LineColorHexProperty, value);
    }

    public double MaxY
    {
        get => (double)GetValue(MaxYProperty);
        set => SetValue(MaxYProperty, value);
    }

    public string UnitSuffix
    {
        get => (string)GetValue(UnitSuffixProperty);
        set => SetValue(UnitSuffixProperty, value);
    }

    public SystemHistoryGraphControl()
    {
        MouseMove += OnGraphMouseMove;
        MouseLeave += (_, _) => { _hoverIndex = -1; InvalidateVisual(); };
        Loaded += (_, _) => Theming.ThemeManager.ThemeApplied += OnThemeApplied;
        Unloaded += (_, _) => Theming.ThemeManager.ThemeApplied -= OnThemeApplied;
    }

    private void OnThemeApplied(object? sender, GogoGaga.Domain.Enums.AppThemeMode _)
        => InvalidateVisual();

    private void OnGraphMouseMove(object sender, MouseEventArgs e)
    {
        var pts = Points;
        if (pts == null || pts.Count < 2 || ActualWidth <= 20) return;

        var pos = e.GetPosition(this);
        double plotW = ActualWidth - 16;
        double frac = Math.Clamp((pos.X - 8) / plotW, 0, 1);
        int idx = (int)Math.Round(frac * (pts.Count - 1));
        if (idx != _hoverIndex)
        {
            _hoverIndex = idx;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 30 || h <= 30) return;

        double padL = 8, padR = 8, padT = 10, padB = 22;
        double plotW = w - padL - padR;
        double plotH = h - padT - padB;

        var gridBrush = TryFindResource("GlassBorderBrush") as Brush ?? new SolidColorBrush(Color.FromArgb(26, 255, 255, 255));
        var gridPen = new Pen(gridBrush, 1);
        for (int g = 0; g <= 4; g++)
        {
            double gy = padT + plotH * g / 4.0;
            dc.DrawLine(gridPen, new Point(padL, gy), new Point(w - padR, gy));
        }

        // Time axis labels
        var typeface = new Typeface("Segoe UI");
        var labelBrush = TryFindResource("TextSecondaryBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(148, 163, 184));
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        DrawText(dc, "-60s", padL, h - 16, typeface, labelBrush, dpi);
        DrawText(dc, "-30s", padL + plotW * 0.48, h - 16, typeface, labelBrush, dpi);
        DrawText(dc, "Now", w - padR - 24, h - 16, typeface, labelBrush, dpi);

        var pts = Points;
        if (pts == null || pts.Count == 0) return;

        var color = ParseColor(LineColorHex, Color.FromRgb(56, 189, 248));
        double max = Math.Max(1.0, MaxY);

        var screenPts = new List<Point>(pts.Count);
        int count = pts.Count;
        for (int i = 0; i < count; i++)
        {
            double x = count == 1 ? padL + plotW : padL + plotW * i / Math.Max(1, count - 1);
            double normY = Math.Clamp(pts[i].Value / max, 0, 1);
            double y = padT + plotH * (1.0 - normY);
            screenPts.Add(new Point(x, y));
        }

        if (screenPts.Count >= 2)
        {
            // Area fill
            var fillGeo = new StreamGeometry();
            using (var ctx = fillGeo.Open())
            {
                ctx.BeginFigure(new Point(screenPts[0].X, padT + plotH), true, true);
                foreach (var p in screenPts) ctx.LineTo(p, true, false);
                ctx.LineTo(new Point(screenPts[^1].X, padT + plotH), true, false);
            }
            var fillBrush = new LinearGradientBrush(
                Color.FromArgb(85, color.R, color.G, color.B),
                Color.FromArgb(5, color.R, color.G, color.B), 90);
            dc.DrawGeometry(fillBrush, null, fillGeo);

            // Smooth polyline
            var lineGeo = new StreamGeometry();
            using (var ctx = lineGeo.Open())
            {
                ctx.BeginFigure(screenPts[0], false, false);
                for (int i = 1; i < screenPts.Count; i++) ctx.LineTo(screenPts[i], true, false);
            }
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(color), 2.2) { LineJoin = PenLineJoin.Round }, lineGeo);
        }

        // Hover indicator & tooltip
        if (_hoverIndex >= 0 && _hoverIndex < screenPts.Count)
        {
            var hp = screenPts[_hoverIndex];
            var sample = pts[_hoverIndex];
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)), 1) { DashStyle = DashStyles.Dash },
                new Point(hp.X, padT), new Point(hp.X, padT + plotH));
            dc.DrawEllipse(new SolidColorBrush(Colors.White), new Pen(new SolidColorBrush(color), 2.2), hp, 4.2, 4.2);

            string tip = $"{sample.TimestampLocal:HH:mm:ss} • {sample.Value:0.#}{UnitSuffix}";
            var ft = new FormattedText(tip, System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, typeface, 11, Brushes.White, dpi);
            double bx = Math.Clamp(hp.X - ft.Width * 0.5 - 8, padL, w - ft.Width - 20);
            double by = Math.Max(4, hp.Y - 28);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220, 15, 23, 42)),
                new Pen(new SolidColorBrush(color), 1),
                new Rect(bx, by, ft.Width + 14, ft.Height + 6), 6, 6);
            dc.DrawText(ft, new Point(bx + 7, by + 3));
        }
    }

    private static void DrawText(DrawingContext dc, string text, double x, double y, Typeface tf, Brush brush, double dpi)
    {
        var ft = new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, tf, 10.5, brush, dpi);
        dc.DrawText(ft, new Point(x, y));
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            if (ColorConverter.ConvertFromString(hex) is Color c) return c;
        }
        catch { }
        return fallback;
    }
}
