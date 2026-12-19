using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GogoGaga.UI.Controls;

public sealed class CircularGaugeControl : FrameworkElement
{
    public static readonly DependencyProperty PercentageProperty =
        DependencyProperty.Register(nameof(Percentage), typeof(double), typeof(CircularGaugeControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(CircularGaugeControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RingColorHexProperty =
        DependencyProperty.Register(nameof(RingColorHex), typeof(string), typeof(CircularGaugeControl),
            new FrameworkPropertyMetadata("#EA580C", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackColorHexProperty =
        DependencyProperty.Register(nameof(TrackColorHex), typeof(string), typeof(CircularGaugeControl),
            new FrameworkPropertyMetadata("#23262E", FrameworkPropertyMetadataOptions.AffectsRender));

    public double Percentage
    {
        get => (double)GetValue(PercentageProperty);
        set => SetValue(PercentageProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string RingColorHex
    {
        get => (string)GetValue(RingColorHexProperty);
        set => SetValue(RingColorHexProperty, value);
    }

    public string TrackColorHex
    {
        get => (string)GetValue(TrackColorHexProperty);
        set => SetValue(TrackColorHexProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 24 || h < 24) return;

        double ringSize = Math.Min(w, Math.Max(24, h - 18));
        double stroke = Math.Clamp(ringSize * 0.11, 3.2, 5.5);
        double radius = Math.Max(8, ringSize * 0.5 - stroke * 0.5 - 1);
        var center = new Point(w * 0.5, ringSize * 0.5 + 1);

        var trackColor = EdgeLightAnimationService.ValidateHexColor(TrackColorHex, out var tc, out _)
            ? tc
            : Color.FromRgb(35, 38, 46);
        var ringColor = EdgeLightAnimationService.ValidateHexColor(RingColorHex, out var rc, out _)
            ? rc
            : Color.FromRgb(234, 88, 12);

        var trackPen = new Pen(new SolidColorBrush(trackColor), stroke);
        trackPen.Freeze();
        dc.DrawEllipse(null, trackPen, center, radius, radius);

        double pct = Math.Clamp(Percentage, 0.0, 100.0);
        if (pct > 0.5)
        {
            double angleDeg = Math.Min(359.5, pct / 100.0 * 360.0);
            double startRad = -Math.PI * 0.5;
            double endRad = startRad + angleDeg * Math.PI / 180.0;

            var startPt = new Point(center.X + Math.Cos(startRad) * radius, center.Y + Math.Sin(startRad) * radius);
            var endPt = new Point(center.X + Math.Cos(endRad) * radius, center.Y + Math.Sin(endRad) * radius);

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(startPt, false, false);
                ctx.ArcTo(endPt, new Size(radius, radius), 0, angleDeg > 180.0, SweepDirection.Clockwise, true, false);
            }
            geo.Freeze();

            var ringPen = new Pen(new SolidColorBrush(ringColor), stroke)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            ringPen.Freeze();
            dc.DrawGeometry(null, ringPen, geo);
        }

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var pctBrush = new SolidColorBrush(Color.FromRgb(244, 246, 255));
        pctBrush.Freeze();

        var pctText = new FormattedText(
            $"{Math.Round(pct)}%",
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            Math.Clamp(ringSize * 0.24, 9.5, 13.0),
            pctBrush,
            dpi);
        dc.DrawText(pctText, new Point(center.X - pctText.Width * 0.5, center.Y - pctText.Height * 0.5));

        if (!string.IsNullOrWhiteSpace(Label))
        {
            var lblTypeface = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            var lblBrush = new SolidColorBrush(Color.FromRgb(142, 149, 165));
            lblBrush.Freeze();
            var lblText = new FormattedText(
                Label,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                lblTypeface,
                10.0,
                lblBrush,
                dpi);
            dc.DrawText(lblText, new Point(w * 0.5 - lblText.Width * 0.5, ringSize + 4));
        }
    }
}
