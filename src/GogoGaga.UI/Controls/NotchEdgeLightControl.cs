using System.Windows;
using System.Windows.Media;
using GogoGaga.Domain.Enums;

namespace GogoGaga.UI.Controls;

public sealed class NotchEdgeLightControl : FrameworkElement
{
    public static readonly DependencyProperty IsLightEnabledProperty =
        DependencyProperty.Register(nameof(IsLightEnabled), typeof(bool), typeof(NotchEdgeLightControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EffectModeProperty =
        DependencyProperty.Register(nameof(EffectMode), typeof(EdgeLightEffect), typeof(NotchEdgeLightControl),
            new FrameworkPropertyMetadata(EdgeLightEffect.Comet, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LightColorHexProperty =
        DependencyProperty.Register(nameof(LightColorHex), typeof(string), typeof(NotchEdgeLightControl),
            new FrameworkPropertyMetadata("#38BDF8", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IntensityProperty =
        DependencyProperty.Register(nameof(Intensity), typeof(double), typeof(NotchEdgeLightControl),
            new FrameworkPropertyMetadata(0.75, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CornerRadiusValueProperty =
        DependencyProperty.Register(nameof(CornerRadiusValue), typeof(CornerRadius), typeof(NotchEdgeLightControl),
            new FrameworkPropertyMetadata(new CornerRadius(24), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PhaseProperty =
        DependencyProperty.Register(nameof(Phase), typeof(double), typeof(NotchEdgeLightControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool IsLightEnabled
    {
        get => (bool)GetValue(IsLightEnabledProperty);
        set => SetValue(IsLightEnabledProperty, value);
    }

    public EdgeLightEffect EffectMode
    {
        get => (EdgeLightEffect)GetValue(EffectModeProperty);
        set => SetValue(EffectModeProperty, value);
    }

    public string LightColorHex
    {
        get => (string)GetValue(LightColorHexProperty);
        set => SetValue(LightColorHexProperty, value);
    }

    public double Intensity
    {
        get => (double)GetValue(IntensityProperty);
        set => SetValue(IntensityProperty, value);
    }

    public CornerRadius CornerRadiusValue
    {
        get => (CornerRadius)GetValue(CornerRadiusValueProperty);
        set => SetValue(CornerRadiusValueProperty, value);
    }

    public double Phase
    {
        get => (double)GetValue(PhaseProperty);
        set => SetValue(PhaseProperty, value);
    }

    public NotchEdgeLightControl()
    {
        IsHitTestVisible = false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (!IsLightEnabled || Intensity <= 0.01) return;

        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 8 || h <= 8) return;

        var color = ParseColor(LightColorHex, Color.FromRgb(56, 189, 248));
        double intensity = Math.Clamp(Intensity, 0.0, 1.0);
        var rect = new Rect(1.5, 1.5, w - 3.0, h - 3.0);

        if (EffectMode == EdgeLightEffect.Breathe)
        {
            double breathe = 0.22 + 0.78 * (0.5 + 0.5 * Math.Sin(Phase * Math.PI * 2));
            byte glowAlpha = (byte)Math.Clamp(intensity * breathe * 110, 0, 200);
            byte coreAlpha = (byte)Math.Clamp(intensity * breathe * 235, 0, 255);

            var geo = BuildRoundedRectPath(rect, CornerRadiusValue);
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(glowAlpha, color.R, color.G, color.B)), 5.0), geo);
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(coreAlpha, color.R, color.G, color.B)), 1.8), geo);
            return;
        }

        // Sample perimeter polyline starting from top-center clockwise
        var pts = SampleOutlinePoints(rect, CornerRadiusValue, 120);
        if (pts.Count < 4) return;

        // Subtle base track
        byte trackAlpha = (byte)Math.Clamp(intensity * 45, 0, 90);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(trackAlpha, color.R, color.G, color.B)), 1.2),
            BuildRoundedRectPath(rect, CornerRadiusValue));

        if (EffectMode == EdgeLightEffect.Comet)
        {
            double headT = Phase % 1.0;
            DrawCometAlongLoop(dc, pts, headT, 0.22, direction: 1, color, intensity);
        }
        else if (EffectMode == EdgeLightEffect.TwinComets)
        {
            // Twin comets: sweep from top (0.0) down left & right to bottom (0.5) and return
            double cycle = Phase % 1.0;
            double halfProgress = cycle <= 0.5 ? cycle * 2.0 : (1.0 - cycle) * 2.0; // 0 -> 1 -> 0
            double rightHead = halfProgress * 0.5;
            double leftHead = 1.0 - halfProgress * 0.5;
            int dirR = cycle <= 0.5 ? 1 : -1;
            int dirL = cycle <= 0.5 ? -1 : 1;

            DrawCometAlongLoop(dc, pts, rightHead, 0.16, dirR, color, intensity);
            DrawCometAlongLoop(dc, pts, leftHead, 0.16, dirL, color, intensity);
        }
    }

    private static void DrawCometAlongLoop(
        DrawingContext dc, List<Point> pts, double headT, double tailLengthT,
        int direction, Color color, double intensity)
    {
        int n = pts.Count;
        const int segments = 16;
        for (int i = 0; i < segments; i++)
        {
            double frac0 = (double)i / segments;
            double frac1 = (double)(i + 1) / segments;
            double t0 = ((headT - direction * tailLengthT * frac0) % 1.0 + 1.0) % 1.0;
            double t1 = ((headT - direction * tailLengthT * frac1) % 1.0 + 1.0) % 1.0;

            Point p0 = SampleAt(pts, t0);
            Point p1 = SampleAt(pts, t1);

            double fade = Math.Pow(1.0 - frac0, 1.8) * intensity;
            byte glowA = (byte)Math.Clamp(fade * 120, 0, 200);
            byte coreA = (byte)Math.Clamp(fade * 255, 0, 255);

            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(glowA, color.R, color.G, color.B)), 4.6)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, p0, p1);
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(coreA, 255, 255, 255)), 1.6)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, p0, p1);
        }

        Point headPt = SampleAt(pts, ((headT % 1.0) + 1.0) % 1.0);
        byte hA = (byte)Math.Clamp(intensity * 240, 0, 255);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(hA, 255, 255, 255)), null, headPt, 2.2, 2.2);
    }

    private static Point SampleAt(List<Point> pts, double t)
    {
        double f = t * pts.Count;
        int i0 = ((int)Math.Floor(f)) % pts.Count;
        int i1 = (i0 + 1) % pts.Count;
        double frac = f - Math.Floor(f);
        return new Point(
            pts[i0].X + (pts[i1].X - pts[i0].X) * frac,
            pts[i0].Y + (pts[i1].Y - pts[i0].Y) * frac);
    }

    private static Geometry BuildRoundedRectPath(Rect r, CornerRadius cr)
    {
        double tl = Math.Min(cr.TopLeft, Math.Min(r.Width, r.Height) * 0.5);
        double tr = Math.Min(cr.TopRight, Math.Min(r.Width, r.Height) * 0.5);
        double br = Math.Min(cr.BottomRight, Math.Min(r.Width, r.Height) * 0.5);
        double bl = Math.Min(cr.BottomLeft, Math.Min(r.Width, r.Height) * 0.5);

        var g = new StreamGeometry();
        using var ctx = g.Open();
        ctx.BeginFigure(new Point(r.Left + tl, r.Top), false, true);
        ctx.LineTo(new Point(r.Right - tr, r.Top), true, false);
        if (tr > 0) ctx.ArcTo(new Point(r.Right, r.Top + tr), new Size(tr, tr), 0, false, SweepDirection.Clockwise, true, false);
        ctx.LineTo(new Point(r.Right, r.Bottom - br), true, false);
        if (br > 0) ctx.ArcTo(new Point(r.Right - br, r.Bottom), new Size(br, br), 0, false, SweepDirection.Clockwise, true, false);
        ctx.LineTo(new Point(r.Left + bl, r.Bottom), true, false);
        if (bl > 0) ctx.ArcTo(new Point(r.Left, r.Bottom - bl), new Size(bl, bl), 0, false, SweepDirection.Clockwise, true, false);
        ctx.LineTo(new Point(r.Left, r.Top + tl), true, false);
        if (tl > 0) ctx.ArcTo(new Point(r.Left + tl, r.Top), new Size(tl, tl), 0, false, SweepDirection.Clockwise, true, false);
        return g;
    }

    private static List<Point> SampleOutlinePoints(Rect r, CornerRadius cr, int targetCount)
    {
        var pathGeo = PathGeometry.CreateFromGeometry(BuildRoundedRectPath(r, cr));
        var flat = pathGeo.GetFlattenedPathGeometry(0.5, ToleranceType.Absolute);
        var pts = new List<Point>();

        // Collect vertices along flattened perimeter and resample uniformly starting from top-center
        var raw = new List<Point>();
        foreach (var fig in flat.Figures)
        {
            raw.Add(fig.StartPoint);
            foreach (var seg in fig.Segments)
            {
                if (seg is PolyLineSegment pls) raw.AddRange(pls.Points);
                else if (seg is LineSegment ls) raw.Add(ls.Point);
            }
        }
        if (raw.Count < 2) return pts;

        var cumLen = new double[raw.Count + 1];
        for (int i = 0; i < raw.Count; i++)
        {
            var a = raw[i];
            var b = raw[(i + 1) % raw.Count];
            cumLen[i + 1] = cumLen[i] + Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));
        }
        double total = cumLen[^1];
        if (total < 1) return pts;

        // Top-center starts halfway along top edge (~0 offset from StartPoint -> top edge mid)
        double topMidDist = (r.Width - Math.Min(cr.TopLeft, r.Width * 0.5) - Math.Min(cr.TopRight, r.Width * 0.5)) * 0.5;
        for (int k = 0; k < targetCount; k++)
        {
            double d = (topMidDist + total * k / targetCount) % total;
            int idx = 0;
            while (idx < raw.Count - 1 && cumLen[idx + 1] < d) idx++;
            double segLen = Math.Max(0.001, cumLen[idx + 1] - cumLen[idx]);
            double frac = (d - cumLen[idx]) / segLen;
            var a = raw[idx];
            var b = raw[(idx + 1) % raw.Count];
            pts.Add(new Point(a.X + (b.X - a.X) * frac, a.Y + (b.Y - a.Y) * frac));
        }
        return pts;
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
