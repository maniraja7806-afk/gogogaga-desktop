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

    private double _cachedWidth = -1;
    private double _cachedHeight = -1;
    private CornerRadius _cachedCornerRadius;
    private Geometry? _cachedClipGeometry;
    private Geometry? _cachedGeometry;
    private List<Point>? _cachedPerimeterPoints;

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

        EdgeLightAnimationService.ValidateHexColor(LightColorHex, out var color, out _);
        double intensity = Math.Clamp(Intensity, 0.0, 1.0);
        double phase = Phase;
        double unitPhase = ((phase % 1.0) + 1.0) % 1.0;

        EnsureGeometryCache(w, h, CornerRadiusValue);
        var geo = _cachedGeometry;
        var pts = _cachedPerimeterPoints;
        if (geo == null) return;

        bool clipped = _cachedClipGeometry != null;
        if (clipped) dc.PushClip(_cachedClipGeometry);
        try
        {
            switch (EffectMode)
            {
                case EdgeLightEffect.StaticGlow:
                    RenderStaticGlow(dc, geo, color, intensity);
                    break;

                case EdgeLightEffect.Breathe:
                    RenderBreathing(dc, geo, color, intensity, unitPhase);
                    break;

                case EdgeLightEffect.NeonPulse:
                    RenderNeonPulse(dc, geo, color, intensity, unitPhase);
                    break;

                case EdgeLightEffect.ColorCycle:
                    RenderColorCycle(dc, geo, color, intensity, phase);
                    break;

                case EdgeLightEffect.ColorBreathing:
                    RenderColorBreathing(dc, geo, color, intensity, phase);
                    break;

                default:
                    if (pts == null || pts.Count < 4) return;
                    switch (EffectMode)
                    {
                        case EdgeLightEffect.Comet:
                            DrawBaseTrack(dc, geo, color, intensity, 40);
                            DrawCometAlongLoop(dc, pts, unitPhase, 0.24, direction: 1, color, intensity);
                            break;

                        case EdgeLightEffect.TwinComets:
                            DrawBaseTrack(dc, geo, color, intensity, 38);
                            DrawCometAlongLoop(dc, pts, unitPhase, 0.19, direction: 1, color, intensity);
                            DrawCometAlongLoop(dc, pts, (unitPhase + 0.5) % 1.0, 0.19, direction: 1, color, intensity);
                            break;

                        case EdgeLightEffect.Rainbow:
                            RenderRainbow(dc, pts, unitPhase, intensity);
                            break;

                        case EdgeLightEffect.RunningBorder:
                            DrawBaseTrack(dc, geo, color, intensity, 32);
                            RenderRunningBorder(dc, pts, unitPhase, color, intensity);
                            break;

                        case EdgeLightEffect.Aurora:
                            RenderAurora(dc, pts, unitPhase, color, intensity);
                            break;

                        case EdgeLightEffect.Sparkle:
                            DrawBaseTrack(dc, geo, color, intensity, 45);
                            RenderSparkle(dc, pts, phase, color, intensity);
                            break;

                        case EdgeLightEffect.GradientFlow:
                            RenderGradientFlow(dc, pts, unitPhase, color, intensity);
                            break;

                        case EdgeLightEffect.Wave:
                            DrawBaseTrack(dc, geo, color, intensity, 35);
                            RenderWave(dc, pts, unitPhase, color, intensity);
                            break;

                        case EdgeLightEffect.Scanner:
                            DrawBaseTrack(dc, geo, color, intensity, 35);
                            RenderScanner(dc, pts, unitPhase, color, intensity);
                            break;
                    }
                    break;
            }
        }
        finally
        {
            if (clipped) dc.Pop();
        }
    }

    private void EnsureGeometryCache(double w, double h, CornerRadius cr)
    {
        if (_cachedGeometry != null &&
            _cachedClipGeometry != null &&
            _cachedPerimeterPoints != null &&
            Math.Abs(_cachedWidth - w) < 0.25 &&
            Math.Abs(_cachedHeight - h) < 0.25 &&
            _cachedCornerRadius.Equals(cr))
        {
            return;
        }

        _cachedWidth = w;
        _cachedHeight = h;
        _cachedCornerRadius = cr;

        var clipGeo = BuildRoundedRectPath(new Rect(0, 0, w, h), cr, isFilled: true);
        clipGeo.Freeze();
        _cachedClipGeometry = clipGeo;

        const double inset = 2.0;
        var rect = new Rect(inset, inset, Math.Max(1.0, w - inset * 2.0), Math.Max(1.0, h - inset * 2.0));
        var insetCr = new CornerRadius(
            cr.TopLeft > 0 ? Math.Max(1.0, cr.TopLeft - inset) : 0,
            cr.TopRight > 0 ? Math.Max(1.0, cr.TopRight - inset) : 0,
            cr.BottomRight > 0 ? Math.Max(1.0, cr.BottomRight - inset) : 0,
            cr.BottomLeft > 0 ? Math.Max(1.0, cr.BottomLeft - inset) : 0);
        var geo = BuildRoundedRectPath(rect, insetCr, isFilled: false);
        geo.Freeze();
        _cachedGeometry = geo;
        _cachedPerimeterPoints = SampleOutlinePoints(rect, insetCr, 240);
    }

    private static void DrawBaseTrack(DrawingContext dc, Geometry geo, Color color, double intensity, double maxAlpha)
    {
        byte trackAlpha = (byte)Math.Clamp(intensity * maxAlpha, 0, 120);
        var pen = CreatePen(Color.FromArgb(trackAlpha, color.R, color.G, color.B), 1.2);
        dc.DrawGeometry(null, pen, geo);
    }

    private static void RenderStaticGlow(DrawingContext dc, Geometry geo, Color color, double intensity)
    {
        byte outerAlpha = (byte)Math.Clamp(intensity * 90, 0, 170);
        byte midAlpha = (byte)Math.Clamp(intensity * 155, 0, 220);
        byte coreAlpha = (byte)Math.Clamp(intensity * 240, 0, 255);

        dc.DrawGeometry(null, CreatePen(Color.FromArgb(outerAlpha, color.R, color.G, color.B), 6.0), geo);
        dc.DrawGeometry(null, CreatePen(Color.FromArgb(midAlpha, color.R, color.G, color.B), 3.0), geo);
        dc.DrawGeometry(null, CreatePen(Color.FromArgb(coreAlpha, color.R, color.G, color.B), 1.5), geo);
    }

    private static void RenderBreathing(DrawingContext dc, Geometry geo, Color color, double intensity, double unitPhase)
    {
        double breathe = 0.18 + 0.82 * (0.5 - 0.5 * Math.Cos(unitPhase * Math.PI * 2.0));
        byte glowAlpha = (byte)Math.Clamp(intensity * breathe * 125, 0, 210);
        byte coreAlpha = (byte)Math.Clamp(intensity * breathe * 245, 0, 255);

        dc.DrawGeometry(null, CreatePen(Color.FromArgb(glowAlpha, color.R, color.G, color.B), 5.5), geo);
        dc.DrawGeometry(null, CreatePen(Color.FromArgb(coreAlpha, color.R, color.G, color.B), 1.8), geo);
    }

    private static void RenderNeonPulse(DrawingContext dc, Geometry geo, Color color, double intensity, double unitPhase)
    {
        double pulse = 0.35 + 0.65 * Math.Pow(0.5 + 0.5 * Math.Sin(unitPhase * Math.PI * 2.0), 1.4);
        byte bloomA = (byte)Math.Clamp(intensity * pulse * 115, 0, 200);
        byte neonA = (byte)Math.Clamp(intensity * pulse * 230, 0, 255);
        byte whiteCoreA = (byte)Math.Clamp(intensity * pulse * 210, 0, 255);

        dc.DrawGeometry(null, CreatePen(Color.FromArgb(bloomA, color.R, color.G, color.B), 7.5), geo);
        dc.DrawGeometry(null, CreatePen(Color.FromArgb(neonA, color.R, color.G, color.B), 3.2), geo);
        dc.DrawGeometry(null, CreatePen(Color.FromArgb(whiteCoreA, 255, 255, 255), 1.1), geo);
    }

    private static void RenderColorCycle(DrawingContext dc, Geometry geo, Color baseColor, double intensity, double phase)
    {
        double startHue = EdgeLightAnimationService.GetHueDegrees(baseColor);
        double hue = (startHue + phase * 120.0) % 360.0;
        var cycled = EdgeLightAnimationService.ColorFromHsv(hue, 0.88, 1.0);
        double subtlePulse = 0.82 + 0.18 * Math.Sin(phase * Math.PI * 2.0);

        byte glowA = (byte)Math.Clamp(intensity * subtlePulse * 115, 0, 200);
        byte coreA = (byte)Math.Clamp(intensity * subtlePulse * 240, 0, 255);

        dc.DrawGeometry(null, CreatePen(Color.FromArgb(glowA, cycled.R, cycled.G, cycled.B), 5.2), geo);
        dc.DrawGeometry(null, CreatePen(Color.FromArgb(coreA, cycled.R, cycled.G, cycled.B), 1.9), geo);
    }

    private static void RenderColorBreathing(DrawingContext dc, Geometry geo, Color baseColor, double intensity, double phase)
    {
        double startHue = EdgeLightAnimationService.GetHueDegrees(baseColor);
        double hue = (startHue + phase * 90.0) % 360.0;
        var cycled = EdgeLightAnimationService.ColorFromHsv(hue, 0.88, 1.0);
        double breathe = 0.15 + 0.85 * (0.5 - 0.5 * Math.Cos(phase * Math.PI * 2.0));

        byte glowA = (byte)Math.Clamp(intensity * breathe * 130, 0, 215);
        byte coreA = (byte)Math.Clamp(intensity * breathe * 245, 0, 255);

        dc.DrawGeometry(null, CreatePen(Color.FromArgb(glowA, cycled.R, cycled.G, cycled.B), 5.8), geo);
        dc.DrawGeometry(null, CreatePen(Color.FromArgb(coreA, cycled.R, cycled.G, cycled.B), 2.0), geo);
    }

    private static void RenderRainbow(DrawingContext dc, List<Point> pts, double unitPhase, double intensity)
    {
        int n = pts.Count;
        const int step = 2;
        byte glowA = (byte)Math.Clamp(intensity * 105, 0, 195);
        byte coreA = (byte)Math.Clamp(intensity * 235, 0, 255);

        for (int i = 0; i < n; i += step)
        {
            int next = (i + step) % n;
            double frac = (double)i / n;
            double hue = (frac + unitPhase) * 360.0;
            var col = EdgeLightAnimationService.ColorFromHsv(hue, 0.92, 1.0);

            dc.DrawLine(CreateRoundPen(Color.FromArgb(glowA, col.R, col.G, col.B), 5.0), pts[i], pts[next]);
            dc.DrawLine(CreateRoundPen(Color.FromArgb(coreA, col.R, col.G, col.B), 2.0), pts[i], pts[next]);
        }
    }

    private static void RenderRunningBorder(DrawingContext dc, List<Point> pts, double unitPhase, Color color, double intensity)
    {
        int n = pts.Count;
        const int dashCount = 4;
        const int step = 2;

        for (int i = 0; i < n; i += step)
        {
            int next = (i + step) % n;
            double frac = ((double)i / n - unitPhase + 1.0) % 1.0;
            double cell = (frac * dashCount) % 1.0;
            if (cell > 0.56) continue;

            double edgeFade = Math.Sin((cell / 0.56) * Math.PI);
            double weight = Math.Pow(edgeFade, 0.65) * intensity;
            byte glowA = (byte)Math.Clamp(weight * 125, 0, 210);
            byte coreA = (byte)Math.Clamp(weight * 245, 0, 255);

            dc.DrawLine(CreateRoundPen(Color.FromArgb(glowA, color.R, color.G, color.B), 4.8), pts[i], pts[next]);
            dc.DrawLine(CreateRoundPen(Color.FromArgb(coreA, 255, 255, 255), 1.6), pts[i], pts[next]);
        }
    }

    private static void RenderAurora(DrawingContext dc, List<Point> pts, double unitPhase, Color accent, double intensity)
    {
        int n = pts.Count;
        const int step = 2;
        var c1 = Color.FromRgb(16, 185, 129);  // Emerald
        var c2 = Color.FromRgb(56, 189, 248);  // Cyan
        var c3 = Color.FromRgb(168, 85, 247);  // Violet
        var c4 = accent;

        for (int i = 0; i < n; i += step)
        {
            int next = (i + step) % n;
            double t = (double)i / n;
            double waveA = 0.5 + 0.5 * Math.Sin((t * 2.0 + unitPhase) * Math.PI * 2.0);
            double waveB = 0.5 + 0.5 * Math.Cos((t * 3.0 - unitPhase * 2.0) * Math.PI * 2.0);

            var mix1 = EdgeLightAnimationService.LerpColor(c1, c2, waveA);
            var mix2 = EdgeLightAnimationService.LerpColor(c3, c4, waveB);
            var finalCol = EdgeLightAnimationService.LerpColor(mix1, mix2, 0.5 + 0.4 * Math.Sin((t - unitPhase) * Math.PI * 2.0));

            double energy = 0.45 + 0.55 * (0.5 + 0.5 * Math.Sin((t * 2.0 - unitPhase) * Math.PI * 2.0));
            byte glowA = (byte)Math.Clamp(intensity * energy * 125, 0, 210);
            byte coreA = (byte)Math.Clamp(intensity * energy * 225, 0, 255);

            dc.DrawLine(CreateRoundPen(Color.FromArgb(glowA, finalCol.R, finalCol.G, finalCol.B), 6.2), pts[i], pts[next]);
            dc.DrawLine(CreateRoundPen(Color.FromArgb(coreA, finalCol.R, finalCol.G, finalCol.B), 2.1), pts[i], pts[next]);
        }
    }

    private static void RenderSparkle(DrawingContext dc, List<Point> pts, double phase, Color color, double intensity)
    {
        const int sparkCount = 10;
        for (int s = 0; s < sparkCount; s++)
        {
            double anchor = ((s * 0.61803398875) + Math.Floor(phase * 0.5 + s * 0.13) * 0.17) % 1.0;
            double twinkle = Math.Pow(Math.Max(0.0, Math.Sin((phase * 2.4 + s * 0.71) * Math.PI)), 2.2);
            if (twinkle < 0.05) continue;

            Point pt = SampleAt(pts, anchor);
            double rGlow = 3.2 + twinkle * 3.4;
            double rCore = 1.2 + twinkle * 1.4;

            byte glowA = (byte)Math.Clamp(intensity * twinkle * 170, 0, 220);
            byte coreA = (byte)Math.Clamp(intensity * twinkle * 255, 0, 255);

            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(glowA, color.R, color.G, color.B)), null, pt, rGlow, rGlow);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(coreA, 255, 255, 255)), null, pt, rCore, rCore);
        }
    }

    private static void RenderGradientFlow(DrawingContext dc, List<Point> pts, double unitPhase, Color color, double intensity)
    {
        double baseHue = EdgeLightAnimationService.GetHueDegrees(color);
        var cA = color;
        var cB = EdgeLightAnimationService.ColorFromHsv((baseHue + 65.0) % 360.0, 0.90, 1.0);
        var cC = EdgeLightAnimationService.ColorFromHsv((baseHue + 150.0) % 360.0, 0.85, 1.0);

        int n = pts.Count;
        const int step = 2;
        byte glowA = (byte)Math.Clamp(intensity * 105, 0, 195);
        byte coreA = (byte)Math.Clamp(intensity * 235, 0, 255);

        for (int i = 0; i < n; i += step)
        {
            int next = (i + step) % n;
            double u = ((double)i / n - unitPhase + 1.0) % 1.0;
            Color col = u < 0.333
                ? EdgeLightAnimationService.LerpColor(cA, cB, u / 0.333)
                : u < 0.666
                    ? EdgeLightAnimationService.LerpColor(cB, cC, (u - 0.333) / 0.333)
                    : EdgeLightAnimationService.LerpColor(cC, cA, (u - 0.666) / 0.334);

            dc.DrawLine(CreateRoundPen(Color.FromArgb(glowA, col.R, col.G, col.B), 5.2), pts[i], pts[next]);
            dc.DrawLine(CreateRoundPen(Color.FromArgb(coreA, col.R, col.G, col.B), 2.0), pts[i], pts[next]);
        }
    }

    private static void RenderWave(DrawingContext dc, List<Point> pts, double unitPhase, Color color, double intensity)
    {
        int n = pts.Count;
        const int step = 2;
        const double waveCycles = 3.0;

        for (int i = 0; i < n; i += step)
        {
            int next = (i + step) % n;
            double t = (double)i / n;
            double crest = Math.Pow(0.5 + 0.5 * Math.Sin((t * waveCycles - unitPhase) * Math.PI * 2.0), 1.8);
            double wFactor = (0.12 + 0.88 * crest) * intensity;

            byte glowA = (byte)Math.Clamp(wFactor * 125, 0, 210);
            byte coreA = (byte)Math.Clamp(wFactor * 245, 0, 255);

            dc.DrawLine(CreateRoundPen(Color.FromArgb(glowA, color.R, color.G, color.B), 2.5 + crest * 3.5), pts[i], pts[next]);
            dc.DrawLine(CreateRoundPen(Color.FromArgb(coreA, 255, 255, 255), 1.0 + crest * 1.1), pts[i], pts[next]);
        }
    }

    private static void RenderScanner(DrawingContext dc, List<Point> pts, double unitPhase, Color color, double intensity)
    {
        // Smooth ping-pong sweep across top and bottom edges along perimeter
        double pingPong = unitPhase <= 0.5 ? unitPhase * 2.0 : (1.0 - unitPhase) * 2.0;
        double eased = 0.5 - 0.5 * Math.Cos(pingPong * Math.PI);
        int dir = unitPhase <= 0.5 ? 1 : -1;

        double topHead = (0.85 + eased * 0.30) % 1.0;
        DrawCometAlongLoop(dc, pts, topHead, 0.14, dir, color, intensity);
    }

    private static void DrawCometAlongLoop(
        DrawingContext dc, List<Point> pts, double headT, double tailLengthT,
        int direction, Color color, double intensity)
    {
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
            byte glowA = (byte)Math.Clamp(fade * 130, 0, 210);
            byte coreA = (byte)Math.Clamp(fade * 255, 0, 255);

            dc.DrawLine(CreateRoundPen(Color.FromArgb(glowA, color.R, color.G, color.B), 4.8), p0, p1);
            dc.DrawLine(CreateRoundPen(Color.FromArgb(coreA, 255, 255, 255), 1.6), p0, p1);
        }

        Point headPt = SampleAt(pts, ((headT % 1.0) + 1.0) % 1.0);
        byte hA = (byte)Math.Clamp(intensity * 245, 0, 255);
        var headBrush = new SolidColorBrush(Color.FromArgb(hA, 255, 255, 255));
        headBrush.Freeze();
        dc.DrawEllipse(headBrush, null, headPt, 2.3, 2.3);
    }

    private static Pen CreatePen(Color c, double thickness)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        var p = new Pen(b, thickness);
        p.Freeze();
        return p;
    }

    private static Pen CreateRoundPen(Color c, double thickness)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        var p = new Pen(b, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        p.Freeze();
        return p;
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

    private static Geometry BuildRoundedRectPath(Rect r, CornerRadius cr, bool isFilled = false)
    {
        double tl = Math.Min(cr.TopLeft, Math.Min(r.Width, r.Height) * 0.5);
        double tr = Math.Min(cr.TopRight, Math.Min(r.Width, r.Height) * 0.5);
        double br = Math.Min(cr.BottomRight, Math.Min(r.Width, r.Height) * 0.5);
        double bl = Math.Min(cr.BottomLeft, Math.Min(r.Width, r.Height) * 0.5);

        var g = new StreamGeometry();
        using var ctx = g.Open();
        ctx.BeginFigure(new Point(r.Left + tl, r.Top), isFilled, true);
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
        double maxR = Math.Min(r.Width, r.Height) * 0.5;
        double tl = Math.Clamp(cr.TopLeft, 0, maxR);
        double tr = Math.Clamp(cr.TopRight, 0, maxR);
        double br = Math.Clamp(cr.BottomRight, 0, maxR);
        double bl = Math.Clamp(cr.BottomLeft, 0, maxR);

        // Build dense polyline clockwise starting from top-center
        var raw = new List<Point>(180);
        double topSpan = Math.Max(0, r.Width - tl - tr);
        double rightSpan = Math.Max(0, r.Height - tr - br);
        double bottomSpan = Math.Max(0, r.Width - br - bl);
        double leftSpan = Math.Max(0, r.Height - bl - tl);

        void AddLine(Point a, Point b, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                double t = (double)i / steps;
                raw.Add(new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
            }
        }

        void AddArc(double cx, double cy, double rad, double startDeg, double endDeg, int steps)
        {
            if (rad <= 0.1) return;
            for (int i = 0; i < steps; i++)
            {
                double a = (startDeg + (endDeg - startDeg) * i / steps) * Math.PI / 180.0;
                raw.Add(new Point(cx + Math.Cos(a) * rad, cy + Math.Sin(a) * rad));
            }
        }

        double topMidX = r.Left + tl + topSpan * 0.5;
        AddLine(new Point(topMidX, r.Top), new Point(r.Right - tr, r.Top), 12);
        AddArc(r.Right - tr, r.Top + tr, tr, -90, 0, 14);
        AddLine(new Point(r.Right, r.Top + tr), new Point(r.Right, r.Bottom - br), 10);
        AddArc(r.Right - br, r.Bottom - br, br, 0, 90, 14);
        AddLine(new Point(r.Right - br, r.Bottom), new Point(r.Left + bl, r.Bottom), 24);
        AddArc(r.Left + bl, r.Bottom - bl, bl, 90, 180, 14);
        AddLine(new Point(r.Left, r.Bottom - bl), new Point(r.Left, r.Top + tl), 10);
        AddArc(r.Left + tl, r.Top + tl, tl, 180, 270, 14);
        AddLine(new Point(r.Left + tl, r.Top), new Point(topMidX, r.Top), 12);

        var pts = new List<Point>(targetCount);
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

        int segIdx = 0;
        for (int k = 0; k < targetCount; k++)
        {
            double d = total * k / targetCount;
            while (segIdx < raw.Count - 1 && cumLen[segIdx + 1] < d) segIdx++;
            double segLen = Math.Max(0.001, cumLen[segIdx + 1] - cumLen[segIdx]);
            double frac = (d - cumLen[segIdx]) / segLen;
            var a = raw[segIdx];
            var b = raw[(segIdx + 1) % raw.Count];
            pts.Add(new Point(a.X + (b.X - a.X) * frac, a.Y + (b.Y - a.Y) * frac));
        }
        return pts;
    }
}
