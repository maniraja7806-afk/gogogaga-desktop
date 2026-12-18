using System.Windows;
using System.Windows.Media;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Mascot.Engine;

namespace GogoGaga.Mascot.Rendering;

public sealed class GogoMascotControl : FrameworkElement
{
    public static readonly DependencyProperty EyePresetProperty =
        DependencyProperty.Register(nameof(EyePreset), typeof(EyePreset), typeof(GogoMascotControl),
            new FrameworkPropertyMetadata(new EyePreset(), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MascotPresetProperty =
        DependencyProperty.Register(nameof(MascotPreset), typeof(MascotPreset), typeof(GogoMascotControl),
            new FrameworkPropertyMetadata(new MascotPreset(), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ScaleMultiplierProperty =
        DependencyProperty.Register(nameof(ScaleMultiplier), typeof(double), typeof(GogoMascotControl),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public EyePreset EyePreset
    {
        get => (EyePreset)GetValue(EyePresetProperty);
        set => SetValue(EyePresetProperty, value);
    }

    public MascotPreset MascotPreset
    {
        get => (MascotPreset)GetValue(MascotPresetProperty);
        set => SetValue(MascotPresetProperty, value);
    }

    public double ScaleMultiplier
    {
        get => (double)GetValue(ScaleMultiplierProperty);
        set => SetValue(ScaleMultiplierProperty, value);
    }

    public MascotEngineController? Controller { get; set; }

    public (Point LeftEyeScreen, Point RightEyeScreen) GetEyeCentersScreen()
    {
        var w = ActualWidth > 0 ? ActualWidth : Width;
        var h = ActualHeight > 0 ? ActualHeight : Height;
        var eye = EyePreset ?? new EyePreset();
        double scale = ScaleMultiplier * (MascotPreset?.MascotSize ?? 1.0);
        double halfGap = (eye.EyeWidth * 0.5 + eye.EyeSpacing * 0.5) * scale;

        var leftLocal = new Point(w * 0.5 - halfGap, h * 0.5);
        var rightLocal = new Point(w * 0.5 + halfGap, h * 0.5);

        try
        {
            if (PresentationSource.FromVisual(this) != null)
            {
                return (PointToScreen(leftLocal), PointToScreen(rightLocal));
            }
        }
        catch { }

        return (leftLocal, rightLocal);
    }

    public void InvalidateAnimationFrame() => InvalidateVisual();

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 2 || h <= 2) return;

        var eye = EyePreset ?? new EyePreset();
        var mascot = MascotPreset ?? new MascotPreset();
        var state = Controller?.State ?? new MascotAnimationState();

        double scale = Math.Clamp(ScaleMultiplier * mascot.MascotSize, 0.45, 2.5);
        double bobY = state.BobOffsetY * scale;

        double eyeW = eye.EyeWidth * scale;
        double eyeH = eye.EyeHeight * scale;
        double spacing = eye.EyeSpacing * scale;

        double cx = w * 0.5;
        double cy = h * 0.5 + bobY;

        // Draw mascot companion body/head container
        double bodyW = Math.Max(eyeW * 2 + spacing + 22 * scale, 72 * scale);
        double bodyH = Math.Max(eyeH + 18 * scale, 40 * scale);
        DrawMascotSkinBody(dc, cx, cy, bodyW, bodyH, scale, mascot, state);

        // Draw left & right eyes
        double leftCx = cx - (eyeW * 0.5 + spacing * 0.5);
        double rightCx = cx + (eyeW * 0.5 + spacing * 0.5);

        double lOffX = (Controller?.GazePhysics.LeftPupilOffsetX ?? 0) * scale;
        double lOffY = (Controller?.GazePhysics.LeftPupilOffsetY ?? 0) * scale;
        double rOffX = (Controller?.GazePhysics.RightPupilOffsetX ?? 0) * scale;
        double rOffY = (Controller?.GazePhysics.RightPupilOffsetY ?? 0) * scale;

        DrawSingleEye(dc, leftCx, cy, eyeW, eyeH, lOffX, lOffY, true, eye, state, scale);
        DrawSingleEye(dc, rightCx, cy, eyeW, eyeH, rOffX, rOffY, false, eye, state, scale);

        // Expression overlays (eyebrows, music notes, loading ring, download arrow, Zzz, notification ping)
        DrawExpressionAccents(dc, cx, cy, bodyW, bodyH, leftCx, rightCx, eyeW, eyeH, eye, mascot, state, scale);
    }

    private static void DrawMascotSkinBody(
        DrawingContext dc,
        double cx,
        double cy,
        double bodyW,
        double bodyH,
        double scale,
        MascotPreset mascot,
        MascotAnimationState state)
    {
        var primary = ParseColor(mascot.BodyColorHex, Color.FromRgb(30, 41, 59));
        var secondary = ParseColor(mascot.BodySecondaryColorHex, Color.FromRgb(15, 23, 42));
        var accent = ParseColor(mascot.AccentColorHex, Color.FromRgb(99, 102, 241));

        var rect = new Rect(cx - bodyW * 0.5, cy - bodyH * 0.5, bodyW, bodyH);
        double radius = mascot.Skin switch
        {
            MascotSkin.Robot => 10 * scale,
            MascotSkin.Cyber => 8 * scale,
            MascotSkin.Cute or MascotSkin.Playful => bodyH * 0.48,
            _ => bodyH * 0.42
        };

        // Subtle outer glow for Neon/Cyber/Futuristic skins
        if (mascot.Skin is MascotSkin.Neon or MascotSkin.Cyber or MascotSkin.Futuristic)
        {
            var glowRect = new Rect(rect.X - 3 * scale, rect.Y - 3 * scale, rect.Width + 6 * scale, rect.Height + 6 * scale);
            var glowBrush = new SolidColorBrush(Color.FromArgb(42, accent.R, accent.G, accent.B));
            dc.DrawRoundedRectangle(glowBrush, null, glowRect, radius + 3 * scale, radius + 3 * scale);
        }

        // Skin-specific ear/antenna silhouette
        if (mascot.Skin == MascotSkin.Robot)
        {
            var antPen = new Pen(new SolidColorBrush(accent), 2.0 * scale);
            dc.DrawLine(antPen, new Point(cx, rect.Top), new Point(cx, rect.Top - 6 * scale));
            dc.DrawEllipse(new SolidColorBrush(accent), null, new Point(cx, rect.Top - 7 * scale), 2.6 * scale, 2.6 * scale);
        }
        else if (mascot.Skin is MascotSkin.Cute or MascotSkin.Playful)
        {
            var earBrush = new SolidColorBrush(primary);
            var earPen = new Pen(new SolidColorBrush(accent), 1.2 * scale);
            dc.DrawEllipse(earBrush, earPen, new Point(rect.Left + 8 * scale, rect.Top + 3 * scale), 6 * scale, 6 * scale);
            dc.DrawEllipse(earBrush, earPen, new Point(rect.Right - 8 * scale, rect.Top + 3 * scale), 6 * scale, 6 * scale);
        }

        var bodyBrush = new LinearGradientBrush(primary, secondary, 90);
        var borderColor = mascot.Skin == MascotSkin.Minimal
            ? Color.FromArgb(120, 255, 255, 255)
            : Color.FromArgb(190, accent.R, accent.G, accent.B);

        dc.DrawRoundedRectangle(bodyBrush, new Pen(new SolidColorBrush(borderColor), 1.4 * scale), rect, radius, radius);

        // Cute rosy cheeks when Happy or Excited
        if (state.ActiveExpression is MascotExpression.Happy or MascotExpression.Excited or MascotExpression.Playful)
        {
            var cheekBrush = new SolidColorBrush(Color.FromArgb(95, 244, 114, 182));
            dc.DrawEllipse(cheekBrush, null, new Point(rect.Left + 11 * scale, cy + bodyH * 0.24), 4.5 * scale, 2.5 * scale);
            dc.DrawEllipse(cheekBrush, null, new Point(rect.Right - 11 * scale, cy + bodyH * 0.24), 4.5 * scale, 2.5 * scale);
        }
    }

    private static void DrawSingleEye(
        DrawingContext dc,
        double cx,
        double cy,
        double eyeW,
        double eyeH,
        double offX,
        double offY,
        bool isLeft,
        EyePreset preset,
        MascotAnimationState state,
        double scale)
    {
        var iris1 = ParseColor(preset.IrisColorHex, Color.FromRgb(56, 189, 248));
        var iris2 = ParseColor(preset.IrisSecondaryColorHex, Color.FromRgb(129, 140, 248));
        var pupilCol = ParseColor(preset.PupilColorHex, Color.FromRgb(15, 23, 42));
        var scleraCol = ParseColor(preset.ScleraColorHex, Colors.White);
        var glowCol = ParseColor(preset.GlowColorHex, iris1);
        var borderCol = ParseColor(preset.BorderColorHex, iris2);

        // Happy / Playful closed-arc smiling eyes
        if (state.ActiveExpression is MascotExpression.Happy or MascotExpression.Playful &&
            preset.Style != EyeStyle.DigitalDisplay)
        {
            var arcPen = new Pen(new SolidColorBrush(iris1), Math.Max(2.2 * scale, preset.BorderThickness * scale))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                double halfW = eyeW * 0.42;
                ctx.BeginFigure(new Point(cx - halfW, cy + 2 * scale), false, false);
                ctx.QuadraticBezierTo(new Point(cx, cy - eyeH * 0.38), new Point(cx + halfW, cy + 2 * scale), true, false);
            }
            dc.DrawGeometry(null, arcPen, geo);
            return;
        }

        // Apply blinking vertical squish
        double openFactor = Math.Clamp(state.BlinkOpenness, 0.04, 1.0);
        if (state.ActiveExpression == MascotExpression.Surprised)
            openFactor = Math.Min(1.12, openFactor * 1.12);

        double drawH = Math.Max(2.0 * scale, eyeH * openFactor);
        var eyeRect = new Rect(cx - eyeW * 0.5, cy - drawH * 0.5, eyeW, drawH);

        // Glow halo
        if (preset.GlowIntensity > 0.02)
        {
            byte alpha = (byte)Math.Clamp(preset.GlowIntensity * 95, 0, 140);
            var glowBrush = new RadialGradientBrush(
                Color.FromArgb(alpha, glowCol.R, glowCol.G, glowCol.B),
                Color.FromArgb(0, glowCol.R, glowCol.G, glowCol.B));
            dc.DrawEllipse(glowBrush, null, new Point(cx, cy), eyeW * 0.72, drawH * 0.72);
        }

        // Digital Display style renders expressive OLED glyphs directly
        if (preset.Style == EyeStyle.DigitalDisplay)
        {
            DrawDigitalDisplayEye(dc, eyeRect, offX, offY, iris1, scleraCol, borderCol, preset, state, scale);
            return;
        }

        // Build eye boundary geometry based on EyeStyle
        Geometry clipGeo = BuildEyeGeometry(preset, eyeRect, isLeft, scale);

        // Draw sclera
        dc.DrawGeometry(new SolidColorBrush(scleraCol), null, clipGeo);

        // Clip interior to eye boundary so pupil/iris NEVER exit the eye!
        dc.PushClip(clipGeo);

        double px = cx + offX;
        double py = cy + offY;
        double minDim = Math.Min(eyeW, eyeH);
        double irisR = minDim * Math.Clamp(preset.IrisSizeRatio, 0.25, 0.90) * 0.5;
        double pupilR = irisR * Math.Clamp(preset.PupilSizeRatio, 0.20, 0.85) * state.PupilScale;

        switch (preset.Style)
        {
            case EyeStyle.MinimalLed:
                DrawMinimalLedInterior(dc, eyeRect, px, py, irisR, pupilR, iris1, iris2, pupilCol, scale);
                break;
            case EyeStyle.FuturisticRobotic:
                DrawFuturisticInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.CyberpunkNeon:
                DrawCyberpunkInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.PixelArt:
                DrawPixelArtInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, preset.HighlightOpacity, scale);
                break;
            case EyeStyle.GradientGlass:
                DrawGradientGlassInterior(dc, eyeRect, px, py, irisR, pupilR, iris1, iris2, pupilCol, preset.ReflectionIntensity, scale);
                break;
            case EyeStyle.Holographic:
                DrawHolographicInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.CatInspired:
                DrawCatInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol);
                break;
            case EyeStyle.Mechanical:
                DrawMechanicalInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.GlowingRing:
                DrawGlowingRingInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.AnimeExpressive:
                DrawAnimeInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, preset.HighlightOpacity, scale);
                break;
            default:
                DrawStandardIrisAndPupil(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol);
                break;
        }

        // Specular catchlight & glass reflection (unless PixelArt which draws blocky highlight)
        if (preset.Style != EyeStyle.PixelArt && preset.HighlightOpacity > 0.05)
        {
            byte ha = (byte)Math.Clamp(preset.HighlightOpacity * 245, 0, 255);
            var hlBrush = new SolidColorBrush(Color.FromArgb(ha, 255, 255, 255));
            dc.DrawEllipse(hlBrush, null, new Point(px - irisR * 0.34, py - irisR * 0.34), Math.Max(1.4, irisR * 0.24), Math.Max(1.4, irisR * 0.24));
            if (preset.ReflectionIntensity > 0.25)
            {
                byte ra = (byte)Math.Clamp(preset.ReflectionIntensity * 140, 0, 200);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(ra, 255, 255, 255)), null,
                    new Point(px + irisR * 0.28, py + irisR * 0.32), Math.Max(1.0, irisR * 0.12), Math.Max(1.0, irisR * 0.12));
            }
        }

        // Confused / Angry / Sad eyelid tilt overlays
        DrawEyelidExpressionMask(dc, eyeRect, isLeft, state.ActiveExpression, scleraCol, borderCol);

        dc.Pop(); // pop clip

        // Eye border stroke
        if (preset.BorderThickness > 0.1)
        {
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(borderCol), preset.BorderThickness * scale), clipGeo);
        }

        // Anime upper eyelash accent
        if (preset.Style == EyeStyle.AnimeExpressive)
        {
            var lashPen = new Pen(new SolidColorBrush(borderCol), 3.0 * scale)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            dc.DrawLine(lashPen, new Point(eyeRect.Left - 1.5 * scale, eyeRect.Top + eyeRect.Height * 0.22),
                new Point(eyeRect.Left + eyeRect.Width * 0.5, eyeRect.Top - 1.0 * scale));
            dc.DrawLine(lashPen, new Point(eyeRect.Left + eyeRect.Width * 0.5, eyeRect.Top - 1.0 * scale),
                new Point(eyeRect.Right + 1.5 * scale, eyeRect.Top + eyeRect.Height * 0.22));
        }
    }

    private static Geometry BuildEyeGeometry(EyePreset preset, Rect rect, bool isLeft, double scale)
    {
        if (preset.Style == EyeStyle.Custom)
        {
            return preset.CustomShape switch
            {
                CustomEyeShape.RoundedRect => new RectangleGeometry(rect, rect.Width * 0.26, rect.Height * 0.26),
                CustomEyeShape.Hexagon => CreatePolygon(rect, 6),
                CustomEyeShape.Diamond => CreatePolygon(rect, 4),
                CustomEyeShape.Almond or CustomEyeShape.CatSlit => CreateAlmondGeometry(rect),
                CustomEyeShape.PixelBlock => new RectangleGeometry(rect, 2 * scale, 2 * scale),
                _ => new EllipseGeometry(rect)
            };
        }

        return preset.Style switch
        {
            EyeStyle.MinimalLed => new RectangleGeometry(rect, rect.Width * 0.35, rect.Height * 0.35),
            EyeStyle.FuturisticRobotic => CreateHexVisorGeometry(rect, isLeft),
            EyeStyle.CyberpunkNeon => CreateSlantedCyberGeometry(rect, isLeft),
            EyeStyle.PixelArt => new RectangleGeometry(rect, 1.5 * scale, 1.5 * scale),
            EyeStyle.CatInspired => CreateAlmondGeometry(rect),
            EyeStyle.CuteCartoon => new RectangleGeometry(rect, rect.Width * 0.45, rect.Height * 0.45),
            _ => new EllipseGeometry(rect)
        };
    }

    private static Geometry CreateAlmondGeometry(Rect r)
    {
        var g = new StreamGeometry();
        using var ctx = g.Open();
        ctx.BeginFigure(new Point(r.Left, r.Top + r.Height * 0.55), true, true);
        ctx.QuadraticBezierTo(new Point(r.Left + r.Width * 0.5, r.Top - r.Height * 0.12), new Point(r.Right, r.Top + r.Height * 0.45), true, true);
        ctx.QuadraticBezierTo(new Point(r.Left + r.Width * 0.5, r.Bottom + r.Height * 0.12), new Point(r.Left, r.Top + r.Height * 0.55), true, true);
        return g;
    }

    private static Geometry CreateHexVisorGeometry(Rect r, bool isLeft)
    {
        double cut = r.Width * 0.20;
        var g = new StreamGeometry();
        using var ctx = g.Open();
        ctx.BeginFigure(new Point(r.Left + cut, r.Top), true, true);
        ctx.LineTo(new Point(r.Right - cut, r.Top), true, true);
        ctx.LineTo(new Point(r.Right, r.Top + r.Height * 0.5), true, true);
        ctx.LineTo(new Point(r.Right - cut, r.Bottom), true, true);
        ctx.LineTo(new Point(r.Left + cut, r.Bottom), true, true);
        ctx.LineTo(new Point(r.Left, r.Top + r.Height * 0.5), true, true);
        return g;
    }

    private static Geometry CreateSlantedCyberGeometry(Rect r, bool isLeft)
    {
        double slant = r.Height * 0.22;
        var g = new StreamGeometry();
        using var ctx = g.Open();
        if (isLeft)
        {
            ctx.BeginFigure(new Point(r.Left, r.Top), true, true);
            ctx.LineTo(new Point(r.Right, r.Top + slant), true, true);
            ctx.LineTo(new Point(r.Right - r.Width * 0.12, r.Bottom), true, true);
            ctx.LineTo(new Point(r.Left + r.Width * 0.08, r.Bottom - slant * 0.5), true, true);
        }
        else
        {
            ctx.BeginFigure(new Point(r.Left, r.Top + slant), true, true);
            ctx.LineTo(new Point(r.Right, r.Top), true, true);
            ctx.LineTo(new Point(r.Right - r.Width * 0.08, r.Bottom - slant * 0.5), true, true);
            ctx.LineTo(new Point(r.Left + r.Width * 0.12, r.Bottom), true, true);
        }
        return g;
    }

    private static Geometry CreatePolygon(Rect r, int sides)
    {
        var g = new StreamGeometry();
        using var ctx = g.Open();
        double cx = r.Left + r.Width * 0.5;
        double cy = r.Top + r.Height * 0.5;
        for (int i = 0; i < sides; i++)
        {
            double angle = -Math.PI / 2 + i * 2 * Math.PI / sides;
            var pt = new Point(cx + Math.Cos(angle) * r.Width * 0.5, cy + Math.Sin(angle) * r.Height * 0.5);
            if (i == 0) ctx.BeginFigure(pt, true, true);
            else ctx.LineTo(pt, true, true);
        }
        return g;
    }

    private static void DrawStandardIrisAndPupil(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil)
    {
        var irisBrush = new RadialGradientBrush(i1, i2);
        dc.DrawEllipse(irisBrush, null, new Point(px, py), irisR, irisR);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR, pupilR);
    }

    private static void DrawAnimeInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double hlOpacity, double scale)
    {
        var irisGrad = new LinearGradientBrush(pupil, i1, 90);
        irisGrad.GradientStops.Add(new GradientStop(i2, 0.85));
        dc.DrawEllipse(irisGrad, null, new Point(px, py), irisR * 0.92, irisR * 1.12);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py - irisR * 0.08), pupilR, pupilR * 1.15);
        byte a = (byte)(hlOpacity * 235);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)), null,
            new Point(px, py + irisR * 0.45), irisR * 0.35, irisR * 0.14);
    }

    private static void DrawMinimalLedInterior(DrawingContext dc, Rect eyeRect, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double scale)
    {
        var ledRect = new Rect(px - irisR * 0.72, py - irisR * 0.9, irisR * 1.44, irisR * 1.8);
        dc.DrawRoundedRectangle(new LinearGradientBrush(i1, i2, 90), null, ledRect, 4 * scale, 4 * scale);
        dc.DrawRoundedRectangle(new SolidColorBrush(pupil), null,
            new Rect(px - pupilR * 0.65, py - pupilR * 0.75, pupilR * 1.3, pupilR * 1.5), 2 * scale, 2 * scale);
    }

    private static void DrawFuturisticInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        var ringPen = new Pen(new SolidColorBrush(i1), 1.8 * scale);
        dc.DrawEllipse(null, ringPen, new Point(px, py), irisR, irisR);
        dc.DrawEllipse(new RadialGradientBrush(i2, Color.FromArgb(40, i1.R, i1.G, i1.B)), null, new Point(px, py), irisR * 0.75, irisR * 0.75);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR * 0.85, pupilR * 0.85);
        var tickPen = new Pen(new SolidColorBrush(i1), 1.0 * scale);
        for (int k = 0; k < 4; k++)
        {
            double ang = phase * 0.5 + k * Math.PI / 2;
            dc.DrawLine(tickPen,
                new Point(px + Math.Cos(ang) * irisR * 0.62, py + Math.Sin(ang) * irisR * 0.62),
                new Point(px + Math.Cos(ang) * irisR * 1.05, py + Math.Sin(ang) * irisR * 1.05));
        }
    }

    private static void DrawCyberpunkInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(i1), 2.0 * scale), new Point(px, py), irisR, irisR);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(i2), 1.2 * scale) { DashStyle = DashStyles.Dash }, new Point(px, py), irisR * 0.66, irisR * 0.66);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR * 0.72, pupilR * 0.72);
    }

    private static void DrawPixelArtInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double hlOpacity, double scale)
    {
        double grid = Math.Max(2.0, 3.0 * scale);
        double qx = Math.Round(px / grid) * grid;
        double qy = Math.Round(py / grid) * grid;
        dc.DrawRectangle(new SolidColorBrush(i1), null, new Rect(qx - irisR, qy - irisR, irisR * 2, irisR * 2));
        dc.DrawRectangle(new SolidColorBrush(pupil), null, new Rect(qx - pupilR, qy - pupilR, pupilR * 2, pupilR * 2));
        byte a = (byte)(hlOpacity * 255);
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)), null,
            new Rect(qx - irisR * 0.65, qy - irisR * 0.65, grid * 1.3, grid * 1.3));
    }

    private static void DrawGradientGlassInterior(DrawingContext dc, Rect eyeRect, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double refl, double scale)
    {
        var prism = new LinearGradientBrush(i1, i2, 45);
        dc.DrawEllipse(prism, new Pen(new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)), 1.0 * scale), new Point(px, py), irisR, irisR);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR, pupilR);
        byte ra = (byte)Math.Clamp(refl * 120, 0, 160);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(ra, 255, 255, 255)), null,
            new Point(eyeRect.Left + eyeRect.Width * 0.5, eyeRect.Top + eyeRect.Height * 0.22),
            eyeRect.Width * 0.34, eyeRect.Height * 0.14);
    }

    private static void DrawHolographicInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(i1), 1.6 * scale), new Point(px, py), irisR, irisR);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(i2), 1.4 * scale), new Point(px + Math.Sin(phase) * 1.2, py), irisR * 0.72, irisR * 0.72);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR * 0.8, pupilR * 0.8);
    }

    private static void DrawCatInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil)
    {
        var iris = new RadialGradientBrush(i1, i2);
        dc.DrawEllipse(iris, null, new Point(px, py), irisR, irisR);
        // Vertical feline slit pupil
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), Math.Max(1.6, pupilR * 0.55), irisR * 0.88);
    }

    private static void DrawMechanicalInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        dc.DrawEllipse(new RadialGradientBrush(i2, i1), new Pen(new SolidColorBrush(i1), 1.5 * scale), new Point(px, py), irisR, irisR);
        var bladePen = new Pen(new SolidColorBrush(Color.FromRgb(41, 37, 36)), 1.2 * scale);
        for (int b = 0; b < 6; b++)
        {
            double ang = phase * 0.3 + b * Math.PI / 3;
            dc.DrawLine(bladePen,
                new Point(px + Math.Cos(ang) * pupilR, py + Math.Sin(ang) * pupilR),
                new Point(px + Math.Cos(ang + 0.45) * irisR, py + Math.Sin(ang + 0.45) * irisR));
        }
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR, pupilR);
    }

    private static void DrawGlowingRingInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(i1), 2.4 * scale), new Point(px, py), irisR * 0.9, irisR * 0.9);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(i2), 1.5 * scale), new Point(px, py), irisR * 0.58, irisR * 0.58);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR * 0.65, pupilR * 0.65);
    }

    private static void DrawDigitalDisplayEye(DrawingContext dc, Rect eyeRect, double offX, double offY, Color i1, Color scleraCol, Color borderCol, EyePreset preset, MascotAnimationState state, double scale)
    {
        dc.DrawRoundedRectangle(new SolidColorBrush(scleraCol), new Pen(new SolidColorBrush(borderCol), preset.BorderThickness * scale), eyeRect, 6 * scale, 6 * scale);
        var pen = new Pen(new SolidColorBrush(i1), 2.4 * scale) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        double cx = eyeRect.Left + eyeRect.Width * 0.5 + offX * 0.55;
        double cy = eyeRect.Top + eyeRect.Height * 0.5 + offY * 0.55;

        if (state.ActiveExpression is MascotExpression.Happy or MascotExpression.Playful)
        {
            dc.DrawLine(pen, new Point(cx - 7 * scale, cy + 2 * scale), new Point(cx, cy - 5 * scale));
            dc.DrawLine(pen, new Point(cx, cy - 5 * scale), new Point(cx + 7 * scale, cy + 2 * scale));
        }
        else if (state.ActiveExpression == MascotExpression.Sleepy)
        {
            dc.DrawLine(pen, new Point(cx - 7 * scale, cy), new Point(cx + 7 * scale, cy));
        }
        else
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(i1), null,
                new Rect(cx - 5.5 * scale, cy - 6.5 * scale, 11 * scale, 13 * scale * state.BlinkOpenness), 3 * scale, 3 * scale);
        }
    }

    private static void DrawEyelidExpressionMask(DrawingContext dc, Rect r, bool isLeft, MascotExpression expr, Color scleraCol, Color borderCol)
    {
        if (expr == MascotExpression.Angry)
        {
            var g = new StreamGeometry();
            using var ctx = g.Open();
            if (isLeft)
            {
                ctx.BeginFigure(new Point(r.Left, r.Top), true, true);
                ctx.LineTo(new Point(r.Right, r.Top), true, true);
                ctx.LineTo(new Point(r.Right, r.Top + r.Height * 0.42), true, true);
            }
            else
            {
                ctx.BeginFigure(new Point(r.Left, r.Top), true, true);
                ctx.LineTo(new Point(r.Right, r.Top), true, true);
                ctx.LineTo(new Point(r.Left, r.Top + r.Height * 0.42), true, true);
            }
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(15, 23, 42)), null, g);
        }
        else if (expr == MascotExpression.Sad)
        {
            var g = new StreamGeometry();
            using var ctx = g.Open();
            if (isLeft)
            {
                ctx.BeginFigure(new Point(r.Left, r.Top), true, true);
                ctx.LineTo(new Point(r.Right, r.Top), true, true);
                ctx.LineTo(new Point(r.Left, r.Top + r.Height * 0.36), true, true);
            }
            else
            {
                ctx.BeginFigure(new Point(r.Left, r.Top), true, true);
                ctx.LineTo(new Point(r.Right, r.Top), true, true);
                ctx.LineTo(new Point(r.Right, r.Top + r.Height * 0.36), true, true);
            }
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(15, 23, 42)), null, g);
        }
    }

    private static void DrawExpressionAccents(
        DrawingContext dc,
        double cx,
        double cy,
        double bodyW,
        double bodyH,
        double leftCx,
        double rightCx,
        double eyeW,
        double eyeH,
        EyePreset eye,
        MascotPreset mascot,
        MascotAnimationState state,
        double scale)
    {
        var accent = ParseColor(mascot.AccentColorHex, Color.FromRgb(99, 102, 241));
        var pen = new Pen(new SolidColorBrush(accent), 1.8 * scale) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        switch (state.ActiveExpression)
        {
            case MascotExpression.Loading:
            {
                double r = 5.5 * scale;
                double ax = cx + bodyW * 0.5 - 6 * scale;
                double ay = cy - bodyH * 0.5 + 6 * scale;
                double a = state.PulsePhase * 2.2;
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(65, accent.R, accent.G, accent.B)), 1.5 * scale), new Point(ax, ay), r, r);
                dc.DrawLine(pen, new Point(ax, ay), new Point(ax + Math.Cos(a) * r, ay + Math.Sin(a) * r));
                break;
            }
            case MascotExpression.Downloading:
            {
                double ax = cx + bodyW * 0.5 - 7 * scale;
                double ay = cy - bodyH * 0.5 + 7 * scale + Math.Sin(state.PulsePhase * 2.0) * 1.8 * scale;
                dc.DrawLine(pen, new Point(ax, ay - 4 * scale), new Point(ax, ay + 4 * scale));
                dc.DrawLine(pen, new Point(ax - 3 * scale, ay + 1 * scale), new Point(ax, ay + 4 * scale));
                dc.DrawLine(pen, new Point(ax + 3 * scale, ay + 1 * scale), new Point(ax, ay + 4 * scale));
                break;
            }
            case MascotExpression.MusicListening:
            {
                for (int b = 0; b < 3; b++)
                {
                    double bh = (4 + 4 * Math.Abs(Math.Sin(state.PulsePhase * 2.5 + b * 1.1))) * scale;
                    double bx = cx + bodyW * 0.5 + (3 + b * 3.2) * scale;
                    dc.DrawLine(pen, new Point(bx, cy + 4 * scale), new Point(bx, cy + 4 * scale - bh));
                }
                break;
            }
            case MascotExpression.NotificationReaction:
            {
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(244, 63, 94)), null,
                    new Point(cx + bodyW * 0.5 - 4 * scale, cy - bodyH * 0.5 + 4 * scale), 3.2 * scale, 3.2 * scale);
                break;
            }
            case MascotExpression.Confused:
            {
                dc.DrawLine(pen, new Point(leftCx - eyeW * 0.3, cy - eyeH * 0.62), new Point(leftCx + eyeW * 0.3, cy - eyeH * 0.50));
                dc.DrawLine(pen, new Point(rightCx - eyeW * 0.3, cy - eyeH * 0.68), new Point(rightCx + eyeW * 0.3, cy - eyeH * 0.68));
                break;
            }
        }
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            if (ColorConverter.ConvertFromString(hex) is Color c)
                return c;
        }
        catch { }
        return fallback;
    }
}
