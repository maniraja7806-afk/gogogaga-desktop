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

    public static readonly DependencyProperty ShowMascotBodyProperty =
        DependencyProperty.Register(nameof(ShowMascotBody), typeof(bool), typeof(GogoMascotControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AppearanceProperty =
        DependencyProperty.Register(nameof(Appearance), typeof(MascotAppearanceConfig), typeof(GogoMascotControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public MascotAppearanceConfig? Appearance
    {
        get => (MascotAppearanceConfig?)GetValue(AppearanceProperty);
        set => SetValue(AppearanceProperty, value);
    }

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

    public bool ShowMascotBody
    {
        get => (bool)GetValue(ShowMascotBodyProperty);
        set => SetValue(ShowMascotBodyProperty, value);
    }

    public MascotEngineController? Controller { get; set; }

    private bool ShouldRenderReferenceDesign(EyePreset eye, MascotAppearanceConfig app)
        => app.UseReferenceMascotDesign && (ShowMascotBody || eye.Style == EyeStyle.Vayli);

    private static double ComputeReferenceScale(double w, double h)
    {
        // Reserve ~2 px outer breathing room on each edge so upper bubbles & bottom oval stroke never clip
        double fit = Math.Min(Math.Max(16, w - 4.0) / 112.0, Math.Max(12, h - 4.0) / 62.0);
        return Math.Clamp(fit, 0.24, 4.5);
    }

    public (Point LeftEyeScreen, Point RightEyeScreen) GetEyeCentersScreen()
    {
        var w = ActualWidth > 0 ? ActualWidth : Width;
        var h = ActualHeight > 0 ? ActualHeight : Height;
        var eye = EyePreset ?? new EyePreset();
        var app = Appearance ?? MascotAppearanceConfig.CreateOriginalIceBlue();

        double halfGap;
        if (ShouldRenderReferenceDesign(eye, app))
        {
            double u = ComputeReferenceScale(w, h);
            double spacingDelta = Math.Clamp((eye.EyeSpacing - 24.0) * 0.20, -3.5, 3.5);
            halfGap = (22.0 + spacingDelta) * u;
        }
        else
        {
            double scale = ScaleMultiplier * (ShowMascotBody ? (MascotPreset?.MascotSize ?? 1.0) : 1.0);
            halfGap = (eye.EyeWidth * 0.5 + eye.EyeSpacing * 0.5) * scale;
        }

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
        var app = Appearance ?? MascotAppearanceConfig.CreateOriginalIceBlue();

        if (ShouldRenderReferenceDesign(eye, app))
        {
            DrawReferenceMascot(dc, w, h, eye, mascot, state, app);
            return;
        }

        double scale = Math.Clamp(ScaleMultiplier * (ShowMascotBody ? mascot.MascotSize : 1.0), 0.45, 2.5);
        double bobY = state.BobOffsetY * scale * (eye.Style == EyeStyle.Ocean ? 1.35 : 1.0);

        double eyeW = eye.EyeWidth * scale;
        double eyeH = eye.EyeHeight * scale;
        double spacing = eye.EyeSpacing * scale;

        double cx = w * 0.5;
        double cy = h * 0.5 + bobY;

        double bodyW = Math.Max(eyeW * 2 + spacing + 22 * scale, 72 * scale);
        double bodyH = Math.Max(eyeH + 18 * scale, 40 * scale);

        if (ShowMascotBody)
        {
            DrawMascotSkinBody(dc, cx, cy, bodyW, bodyH, scale, mascot, state);
        }

        double leftCx = cx - (eyeW * 0.5 + spacing * 0.5);
        double rightCx = cx + (eyeW * 0.5 + spacing * 0.5);

        double lOffX = (Controller?.GazePhysics.LeftPupilOffsetX ?? 0) * scale;
        double lOffY = (Controller?.GazePhysics.LeftPupilOffsetY ?? 0) * scale;
        double rOffX = (Controller?.GazePhysics.RightPupilOffsetX ?? 0) * scale;
        double rOffY = (Controller?.GazePhysics.RightPupilOffsetY ?? 0) * scale;

        DrawSingleEye(dc, leftCx, cy, eyeW, eyeH, lOffX, lOffY, true, eye, state, scale);
        DrawSingleEye(dc, rightCx, cy, eyeW, eyeH, rOffX, rOffY, false, eye, state, scale);

        DrawExpressionAccents(dc, cx, cy, bodyW, bodyH, leftCx, rightCx, eyeW, eyeH, mascot, state, scale);
    }

    private static void DrawMascotSkinBody(
        DrawingContext dc, double cx, double cy, double bodyW, double bodyH,
        double scale, MascotPreset mascot, MascotAnimationState state)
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

        if (mascot.Skin is MascotSkin.Neon or MascotSkin.Cyber or MascotSkin.Futuristic)
        {
            var glowRect = new Rect(rect.X - 3 * scale, rect.Y - 3 * scale, rect.Width + 6 * scale, rect.Height + 6 * scale);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(40, accent.R, accent.G, accent.B)), null, glowRect, radius + 3 * scale, radius + 3 * scale);
        }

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

        var borderColor = mascot.Skin == MascotSkin.Minimal
            ? Color.FromArgb(120, 255, 255, 255)
            : Color.FromArgb(190, accent.R, accent.G, accent.B);

        dc.DrawRoundedRectangle(new LinearGradientBrush(primary, secondary, 90), new Pen(new SolidColorBrush(borderColor), 1.4 * scale), rect, radius, radius);

        if (state.ActiveExpression is MascotExpression.Happy or MascotExpression.Excited or MascotExpression.Playful)
        {
            var cheekBrush = new SolidColorBrush(Color.FromArgb(95, 244, 114, 182));
            dc.DrawEllipse(cheekBrush, null, new Point(rect.Left + 11 * scale, cy + bodyH * 0.24), 4.5 * scale, 2.5 * scale);
            dc.DrawEllipse(cheekBrush, null, new Point(rect.Right - 11 * scale, cy + bodyH * 0.24), 4.5 * scale, 2.5 * scale);
        }
    }

    private static void DrawSingleEye(
        DrawingContext dc, double cx, double cy, double eyeW, double eyeH,
        double offX, double offY, bool isLeft, EyePreset preset, MascotAnimationState state, double scale)
    {
        double br = Math.Clamp(preset.EyeBrightness, 0.4, 1.5);
        var iris1 = ApplyBrightness(ParseColor(preset.IrisColorHex, Color.FromRgb(56, 189, 248)), br);
        var iris2 = ApplyBrightness(ParseColor(preset.IrisSecondaryColorHex, Color.FromRgb(129, 140, 248)), br);
        var pupilCol = ParseColor(preset.PupilColorHex, Color.FromRgb(15, 23, 42));
        var scleraCol = ApplyBrightness(ParseColor(preset.ScleraColorHex, Colors.White), br);
        var glowCol = ApplyBrightness(ParseColor(preset.GlowColorHex, iris1), br);
        var borderCol = ApplyBrightness(ParseColor(preset.BorderColorHex, iris2), br);

        // Happy / Playful curved smiling eyes (except Pixel which keeps 8-bit arc)
        if (state.ActiveExpression is MascotExpression.Happy or MascotExpression.Playful)
        {
            if (preset.Style == EyeStyle.Pixel)
            {
                double g = Math.Max(2.5, 3.5 * scale);
                var pBrush = new SolidColorBrush(iris1);
                dc.DrawRectangle(pBrush, null, new Rect(cx - g * 2.5, cy, g, g));
                dc.DrawRectangle(pBrush, null, new Rect(cx - g * 1.5, cy - g, g, g));
                dc.DrawRectangle(pBrush, null, new Rect(cx - g * 0.5, cy - g * 2, g, g));
                dc.DrawRectangle(pBrush, null, new Rect(cx + g * 0.5, cy - g, g, g));
                dc.DrawRectangle(pBrush, null, new Rect(cx + g * 1.5, cy, g, g));
                return;
            }

            var arcPen = new Pen(new SolidColorBrush(preset.Style == EyeStyle.Vayli ? scleraCol : iris1),
                Math.Max(2.4 * scale, preset.BorderThickness * scale))
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                double halfW = eyeW * 0.42;
                ctx.BeginFigure(new Point(cx - halfW, cy + 2 * scale), false, false);
                ctx.QuadraticBezierTo(new Point(cx, cy - eyeH * 0.36), new Point(cx + halfW, cy + 2 * scale), true, false);
            }
            dc.DrawGeometry(null, arcPen, geo);
            return;
        }

        double openFactor = Math.Clamp(state.BlinkOpenness, 0.04, 1.0);
        if (preset.Style == EyeStyle.Pixel)
        {
            // Retro stepped 8-bit blink quantization
            openFactor = Math.Clamp(Math.Round(openFactor * 4.0) / 4.0, 0.12, 1.0);
        }
        if (state.ActiveExpression == MascotExpression.Surprised)
            openFactor = Math.Min(1.14, openFactor * 1.14);

        double drawH = Math.Max(2.5 * scale, eyeH * openFactor);
        var eyeRect = new Rect(cx - eyeW * 0.5, cy - drawH * 0.5, eyeW, drawH);

        // Outer glow halo
        if (preset.GlowIntensity > 0.02)
        {
            double glowBoost = preset.Style is EyeStyle.Neon or EyeStyle.Shadow or EyeStyle.Flame ? 1.15 : 0.85;
            byte alpha = (byte)Math.Clamp(preset.GlowIntensity * 115 * glowBoost, 0, 175);
            var glowBrush = new RadialGradientBrush(
                Color.FromArgb(alpha, glowCol.R, glowCol.G, glowCol.B),
                Color.FromArgb(0, glowCol.R, glowCol.G, glowCol.B));
            dc.DrawEllipse(glowBrush, null, new Point(cx, cy), eyeW * 0.78, drawH * 0.78);
        }

        Geometry clipGeo = BuildEyeGeometry(preset, eyeRect, isLeft, scale);
        dc.DrawGeometry(new SolidColorBrush(scleraCol), null, clipGeo);
        dc.PushClip(clipGeo);

        double px = cx + offX;
        double py = cy + offY;
        double minDim = Math.Min(eyeW, eyeH);
        double irisR = minDim * Math.Clamp(preset.IrisSizeRatio, 0.25, 0.92) * 0.5;
        double pupilR = irisR * Math.Clamp(preset.PupilSizeRatio, 0.18, 0.88) * state.PupilScale;

        switch (preset.Style)
        {
            case EyeStyle.Vayli:
                DrawVayliInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, scleraCol);
                break;
            case EyeStyle.Bubble:
                DrawBubbleInterior(dc, eyeRect, px, py, irisR, pupilR, iris1, iris2, pupilCol, preset.ReflectionIntensity);
                break;
            case EyeStyle.Honey:
                DrawHoneyInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.CursorProximity, scale);
                break;
            case EyeStyle.Jade:
                DrawJadeInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.CursorProximity, scale);
                break;
            case EyeStyle.Galaxy:
                DrawGalaxyInterior(dc, eyeRect, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.Neon:
                DrawNeonInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.Anime:
                DrawAnimeInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, preset.HighlightOpacity, scale);
                break;
            case EyeStyle.Pixel:
                DrawPixelInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, preset.HighlightOpacity, scale);
                break;
            case EyeStyle.Cyber:
                DrawCyberInterior(dc, eyeRect, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.Crystal:
                DrawCrystalInterior(dc, eyeRect, px, py, irisR, pupilR, iris1, iris2, pupilCol, preset.ReflectionIntensity, state.PulsePhase, scale);
                break;
            case EyeStyle.Heart:
                DrawHeartInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase);
                break;
            case EyeStyle.Flame:
                DrawFlameInterior(dc, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.Ocean:
                DrawOceanInterior(dc, eyeRect, px, py, irisR, pupilR, iris1, iris2, pupilCol, state.PulsePhase, scale);
                break;
            case EyeStyle.Shadow:
                DrawShadowInterior(dc, eyeRect, px, py, irisR, pupilR, iris1, iris2, pupilCol, preset.GlowIntensity, state.PulsePhase);
                break;
        }

        // Specular catchlight & reflection (except Pixel which renders crisp square highlights)
        if (preset.Style != EyeStyle.Pixel && preset.HighlightOpacity > 0.05)
        {
            byte ha = (byte)Math.Clamp(preset.HighlightOpacity * 245, 0, 255);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(ha, 255, 255, 255)), null,
                new Point(px - irisR * 0.34, py - irisR * 0.34), Math.Max(1.4, irisR * 0.24), Math.Max(1.4, irisR * 0.24));

            if (preset.ReflectionIntensity > 0.20)
            {
                byte ra = (byte)Math.Clamp(preset.ReflectionIntensity * 155, 0, 215);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(ra, 255, 255, 255)), null,
                    new Point(px + irisR * 0.30, py + irisR * 0.32), Math.Max(1.0, irisR * 0.13), Math.Max(1.0, irisR * 0.13));
            }
        }

        DrawEyelidExpressionMask(dc, eyeRect, isLeft, state.ActiveExpression);
        dc.Pop();

        if (preset.BorderThickness > 0.1)
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(borderCol), preset.BorderThickness * scale), clipGeo);

        if (preset.Style == EyeStyle.Anime)
        {
            var lashPen = new Pen(new SolidColorBrush(borderCol), 3.0 * scale) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(lashPen, new Point(eyeRect.Left - 1.5 * scale, eyeRect.Top + eyeRect.Height * 0.22), new Point(eyeRect.Left + eyeRect.Width * 0.5, eyeRect.Top - 1.0 * scale));
            dc.DrawLine(lashPen, new Point(eyeRect.Left + eyeRect.Width * 0.5, eyeRect.Top - 1.0 * scale), new Point(eyeRect.Right + 1.5 * scale, eyeRect.Top + eyeRect.Height * 0.22));
        }
    }

    private static Geometry BuildEyeGeometry(EyePreset preset, Rect rect, bool isLeft, double scale)
    {
        if (preset.CustomShape != CustomEyeShape.Auto)
        {
            return preset.CustomShape switch
            {
                CustomEyeShape.Pill => new RectangleGeometry(rect, rect.Width * 0.5, rect.Width * 0.5),
                CustomEyeShape.RoundedRect => new RectangleGeometry(rect, rect.Width * 0.26, rect.Height * 0.26),
                CustomEyeShape.Hexagon => CreatePolygon(rect, 6),
                CustomEyeShape.Almond or CustomEyeShape.CatSlit => CreateAlmondGeometry(rect),
                CustomEyeShape.Circle or CustomEyeShape.Oval => new EllipseGeometry(rect),
                _ => new EllipseGeometry(rect)
            };
        }

        return preset.Style switch
        {
            EyeStyle.Vayli => new RectangleGeometry(rect, rect.Width * 0.5, rect.Width * 0.5),
            EyeStyle.Jade => CreateAlmondGeometry(rect),
            EyeStyle.Pixel => new RectangleGeometry(rect, 1.5 * scale, 1.5 * scale),
            EyeStyle.Cyber => CreateHexVisorGeometry(rect),
            EyeStyle.Crystal => CreatePolygon(rect, 8),
            EyeStyle.Neon => new RectangleGeometry(rect, rect.Width * 0.34, rect.Height * 0.34),
            _ => new EllipseGeometry(rect)
        };
    }

    private static Geometry CreateAlmondGeometry(Rect r)
    {
        var g = new StreamGeometry();
        using var ctx = g.Open();
        ctx.BeginFigure(new Point(r.Left, r.Top + r.Height * 0.56), true, true);
        ctx.QuadraticBezierTo(new Point(r.Left + r.Width * 0.5, r.Top - r.Height * 0.10), new Point(r.Right, r.Top + r.Height * 0.44), true, true);
        ctx.QuadraticBezierTo(new Point(r.Left + r.Width * 0.5, r.Bottom + r.Height * 0.10), new Point(r.Left, r.Top + r.Height * 0.56), true, true);
        return g;
    }

    private static Geometry CreateHexVisorGeometry(Rect r)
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

    // 1. Vayli: Clean minimalist pill iris & pupil
    private static void DrawVayliInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, Color sclera)
    {
        dc.DrawEllipse(new RadialGradientBrush(i1, i2), null, new Point(px, py), irisR * 0.9, irisR * 1.15);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR * 0.92, pupilR * 1.25);
    }

    // 2. Bubble: Glossy orb with curved top glass reflection
    private static void DrawBubbleInterior(DrawingContext dc, Rect eyeRect, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double refl)
    {
        var iris = new RadialGradientBrush(i1, i2);
        dc.DrawEllipse(iris, null, new Point(px, py), irisR, irisR);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR, pupilR);
        byte ra = (byte)Math.Clamp(refl * 130, 0, 170);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(ra, 255, 255, 255)), null,
            new Point(eyeRect.Left + eyeRect.Width * 0.5, eyeRect.Top + eyeRect.Height * 0.22),
            eyeRect.Width * 0.34, eyeRect.Height * 0.14);
    }

    // 3. Honey: Warm amber iris + pupil widens as cursor approaches
    private static void DrawHoneyInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double proximity, double scale)
    {
        dc.DrawEllipse(new RadialGradientBrush(i1, i2), null, new Point(px, py), irisR, irisR);
        var rayPen = new Pen(new SolidColorBrush(Color.FromArgb(95, 254, 240, 138)), 1.0 * scale);
        for (int k = 0; k < 8; k++)
        {
            double a = k * Math.PI / 4;
            dc.DrawLine(rayPen,
                new Point(px + Math.Cos(a) * irisR * 0.35, py + Math.Sin(a) * irisR * 0.35),
                new Point(px + Math.Cos(a) * irisR * 0.90, py + Math.Sin(a) * irisR * 0.90));
        }
        double widenedR = Math.Min(irisR * 0.86, pupilR * (1.0 + 0.58 * proximity));
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), widenedR, widenedR);
    }

    // 4. Jade: Emerald cat iris + slit pupil becomes round when cursor approaches
    private static void DrawJadeInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double proximity, double scale)
    {
        dc.DrawEllipse(new RadialGradientBrush(i1, i2), new Pen(new SolidColorBrush(Color.FromArgb(140, 167, 243, 208)), 1.0 * scale), new Point(px, py), irisR, irisR);
        double rx = Math.Max(1.8 * scale, irisR * (0.20 + 0.44 * proximity));
        double ry = irisR * (0.88 - 0.24 * proximity);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), rx, ry);
    }

    // 5. Galaxy: Cosmic nebula, orbital ring & twinkling stars
    private static void DrawGalaxyInterior(DrawingContext dc, Rect r, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        dc.DrawEllipse(new RadialGradientBrush(i1, i2), null, new Point(px, py), irisR, irisR);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(130, 196, 181, 253)), 1.2 * scale), new Point(px, py), irisR * 0.82, irisR * 0.82);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR, pupilR);

        for (int s = 0; s < 4; s++)
        {
            double ang = phase * 0.6 + s * 1.57;
            double sr = irisR * (0.55 + 0.15 * Math.Sin(phase + s));
            byte a = (byte)(140 + 110 * Math.Abs(Math.Sin(phase * 1.8 + s * 1.2)));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(a, 248, 250, 252)), null,
                new Point(px + Math.Cos(ang) * sr, py + Math.Sin(ang) * sr), 1.3 * scale, 1.3 * scale);
        }
    }

    // 6. Neon: Glowing cyber rings & outer pulse
    private static void DrawNeonInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        double pulse = 0.88 + 0.12 * Math.Sin(phase * 2.2);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(i1), 2.4 * scale), new Point(px, py), irisR * pulse, irisR * pulse);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(i2), 1.5 * scale), new Point(px, py), irisR * 0.60, irisR * 0.60);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR * 0.72, pupilR * 0.72);
    }

    // 7. Anime: Multi-layered gradient iris & lower rim glow
    private static void DrawAnimeInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double hlOpacity, double scale)
    {
        var irisGrad = new LinearGradientBrush(pupil, i1, 90);
        irisGrad.GradientStops.Add(new GradientStop(i2, 0.86));
        dc.DrawEllipse(irisGrad, null, new Point(px, py), irisR * 0.92, irisR * 1.12);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py - irisR * 0.08), pupilR, pupilR * 1.15);
        byte a = (byte)(hlOpacity * 235);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)), null,
            new Point(px, py + irisR * 0.45), irisR * 0.35, irisR * 0.14);
    }

    // 8. Pixel: 8-bit grid iris, blocky pupil & square highlight
    private static void DrawPixelInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double hlOpacity, double scale)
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

    // 9. Cyber: Rotating iris ticks & digital scanning beam
    private static void DrawCyberInterior(DrawingContext dc, Rect r, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(i1), 1.8 * scale), new Point(px, py), irisR, irisR);
        dc.DrawEllipse(new RadialGradientBrush(i2, Color.FromArgb(30, i1.R, i1.G, i1.B)), null, new Point(px, py), irisR * 0.72, irisR * 0.72);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR * 0.85, pupilR * 0.85);
        var tickPen = new Pen(new SolidColorBrush(i1), 1.1 * scale);
        for (int k = 0; k < 6; k++)
        {
            double ang = phase * 0.9 + k * Math.PI / 3;
            dc.DrawLine(tickPen,
                new Point(px + Math.Cos(ang) * irisR * 0.62, py + Math.Sin(ang) * irisR * 0.62),
                new Point(px + Math.Cos(ang) * irisR * 1.04, py + Math.Sin(ang) * irisR * 1.04));
        }
        double scanY = r.Top + (0.5 + 0.5 * Math.Sin(phase * 1.8)) * r.Height;
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(140, 34, 211, 238)), 1.2 * scale),
            new Point(r.Left, scanY), new Point(r.Right, scanY));
    }

    // 10. Crystal: Faceted glass planes & moving diagonal shimmer
    private static void DrawCrystalInterior(DrawingContext dc, Rect r, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double refl, double phase, double scale)
    {
        dc.DrawEllipse(new LinearGradientBrush(i1, i2, 45), new Pen(new SolidColorBrush(Colors.White), 1.0 * scale), new Point(px, py), irisR, irisR);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR, pupilR);
        double shim = Math.Sin(phase * 1.4) * r.Width * 0.25;
        byte ra = (byte)Math.Clamp(refl * 135, 25, 175);
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(ra, 255, 255, 255)), 4.0 * scale),
            new Point(r.Left + shim, r.Bottom), new Point(r.Right + shim - r.Width * 0.35, r.Top));
    }

    // 11. Heart: Soft iris with expressive vector heart pupil
    private static void DrawHeartInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase)
    {
        dc.DrawEllipse(new RadialGradientBrush(i1, i2), null, new Point(px, py), irisR, irisR);
        double beat = 1.0 + 0.06 * Math.Sin(phase * 2.6);
        double hs = pupilR * 1.25 * beat;
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(px, py + hs * 0.78), true, true);
            ctx.BezierTo(new Point(px - hs * 1.15, py + hs * 0.05), new Point(px - hs * 0.85, py - hs * 0.90), new Point(px, py - hs * 0.26), true, true);
            ctx.BezierTo(new Point(px + hs * 0.85, py - hs * 0.90), new Point(px + hs * 1.15, py + hs * 0.05), new Point(px, py + hs * 0.78), true, true);
        }
        dc.DrawGeometry(new SolidColorBrush(pupil), null, g);
    }

    // 12. Flame: Fiery ember core & flickering corona
    private static void DrawFlameInterior(DrawingContext dc, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        var fire = new RadialGradientBrush(pupil, i1);
        fire.GradientStops.Add(new GradientStop(i2, 0.95));
        double flicker = 1.0 + 0.08 * Math.Sin(phase * 4.2);
        dc.DrawEllipse(fire, null, new Point(px, py), irisR * flicker, irisR * (2.0 - flicker));
        for (int f = 0; f < 5; f++)
        {
            double ang = phase * 1.6 + f * (Math.PI * 2 / 5);
            double r = irisR * (0.72 + 0.14 * Math.Sin(phase * 3.5 + f));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(145, 251, 146, 60)), null,
                new Point(px + Math.Cos(ang) * r, py + Math.Sin(ang) * r), 2.2 * scale, 2.2 * scale);
        }
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR * 0.75, pupilR * 0.95);
    }

    // 13. Ocean: Aquatic wave gradients & gentle caustic curve
    private static void DrawOceanInterior(DrawingContext dc, Rect r, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double phase, double scale)
    {
        dc.DrawEllipse(new LinearGradientBrush(i1, i2, 90), null, new Point(px, py), irisR, irisR);
        double waveY = py + Math.Sin(phase * 1.6) * irisR * 0.18;
        var wavePen = new Pen(new SolidColorBrush(Color.FromArgb(150, 186, 230, 253)), 1.6 * scale);
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(px - irisR * 0.85, waveY), false, false);
            ctx.QuadraticBezierTo(new Point(px, waveY - 3.5 * scale), new Point(px + irisR * 0.85, waveY), true, false);
        }
        dc.DrawGeometry(null, wavePen, g);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR, pupilR);
    }

    // 14. Shadow: Smoky dark gradient & subtle glowing pupil
    private static void DrawShadowInterior(DrawingContext dc, Rect r, double px, double py, double irisR, double pupilR, Color i1, Color i2, Color pupil, double glowIntensity, double phase)
    {
        var smoke = new RadialGradientBrush(i1, Color.FromArgb(20, i2.R, i2.G, i2.B));
        dc.DrawEllipse(smoke, null, new Point(px, py), irisR * 1.1, irisR * 1.1);
        byte ga = (byte)Math.Clamp(glowIntensity * (120 + 60 * Math.Sin(phase * 1.4)), 25, 210);
        dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(ga, pupil.R, pupil.G, pupil.B), Colors.Transparent), null,
            new Point(px, py), pupilR * 1.6, pupilR * 1.6);
        dc.DrawEllipse(new SolidColorBrush(pupil), null, new Point(px, py), pupilR * 0.82, pupilR * 0.82);
    }

    private static void DrawEyelidExpressionMask(DrawingContext dc, Rect r, bool isLeft, MascotExpression expr)
    {
        if (expr is not (MascotExpression.Angry or MascotExpression.Sad)) return;
        var g = new StreamGeometry();
        using var ctx = g.Open();
        bool tiltLeft = (expr == MascotExpression.Angry && isLeft) || (expr == MascotExpression.Sad && !isLeft);
        double drop = expr == MascotExpression.Angry ? 0.42 : 0.36;
        ctx.BeginFigure(new Point(r.Left, r.Top), true, true);
        ctx.LineTo(new Point(r.Right, r.Top), true, true);
        ctx.LineTo(tiltLeft ? new Point(r.Right, r.Top + r.Height * drop) : new Point(r.Left, r.Top + r.Height * drop), true, true);
        dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(15, 23, 42)), null, g);
    }

    private static void DrawExpressionAccents(
        DrawingContext dc, double cx, double cy, double bodyW, double bodyH,
        double leftCx, double rightCx, double eyeW, double eyeH,
        MascotPreset mascot, MascotAnimationState state, double scale)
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
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(244, 63, 94)), null,
                    new Point(cx + bodyW * 0.5 - 4 * scale, cy - bodyH * 0.5 + 4 * scale), 3.2 * scale, 3.2 * scale);
                break;
            case MascotExpression.Confused:
                dc.DrawLine(pen, new Point(leftCx - eyeW * 0.3, cy - eyeH * 0.62), new Point(leftCx + eyeW * 0.3, cy - eyeH * 0.50));
                dc.DrawLine(pen, new Point(rightCx - eyeW * 0.3, cy - eyeH * 0.68), new Point(rightCx + eyeW * 0.3, cy - eyeH * 0.68));
                break;
        }
    }

    private void DrawReferenceMascot(
        DrawingContext dc,
        double w,
        double h,
        EyePreset eye,
        MascotPreset mascot,
        MascotAnimationState state,
        MascotAppearanceConfig app)
    {
        double u = ComputeReferenceScale(w, h);
        double cx = w * 0.5;
        double cy = h * 0.5 + (ShowMascotBody ? 1.0 * u : 0);

        double ovalW = 100.0 * u;
        double ovalH = 50.0 * u;
        double ovalRadius = mascot.Skin switch
        {
            MascotSkin.Robot => Math.Min(ovalH * 0.34, 14.0 * u),
            MascotSkin.Cyber => Math.Min(ovalH * 0.32, 13.0 * u),
            _ => ovalH * 0.5
        };
        var ovalRect = new Rect(cx - ovalW * 0.5, cy - ovalH * 0.5, ovalW, ovalH);

        double spacingDelta = Math.Clamp((eye.EyeSpacing - 24.0) * 0.20, -3.5, 3.5);
        double leftEyeCx = cx - (22.0 + spacingDelta) * u;
        double rightEyeCx = cx + (22.0 + spacingDelta) * u;
        double eyeD = 35.0 * u;
        double eyeR = eyeD * 0.5;

        double lOffX = (Controller?.GazePhysics.LeftPupilOffsetX ?? 0) * (u * 0.65);
        double lOffY = (Controller?.GazePhysics.LeftPupilOffsetY ?? 0) * (u * 0.65);
        double rOffX = (Controller?.GazePhysics.RightPupilOffsetX ?? 0) * (u * 0.65);
        double rOffY = (Controller?.GazePhysics.RightPupilOffsetY ?? 0) * (u * 0.65);

        if (ShowMascotBody)
        {
            // Upper-left & upper-right decorative bubbles (Minimal omits shoulder ears for clean capsule look)
            double bubbleR = mascot.Skin is MascotSkin.Cute or MascotSkin.Playful ? 8.3 * u : 7.4 * u;
            var leftBubbleCenter = new Point(cx - 33.5 * u, cy - 20.5 * u);
            var rightBubbleCenter = new Point(cx + 33.5 * u, cy - 20.5 * u);

            var skinAccent = ParseColor(mascot.AccentColorHex, Color.FromRgb(56, 189, 248));
            if (mascot.Skin == MascotSkin.Robot)
            {
                var antPen = new Pen(new SolidColorBrush(skinAccent), Math.Max(0.9, 1.5 * u));
                dc.DrawLine(antPen, new Point(cx, ovalRect.Top), new Point(cx, ovalRect.Top - 5.2 * u));
                dc.DrawEllipse(new SolidColorBrush(skinAccent), null, new Point(cx, ovalRect.Top - 6.0 * u), 2.1 * u, 2.1 * u);
            }

            if (mascot.Skin != MascotSkin.Minimal)
            {
                var bubbleGlowCol = ParseColor(app.BubbleGlowColorHex, Color.FromRgb(56, 189, 248));
                double bubbleGlowI = Math.Clamp(app.BubbleGlowIntensity, 0, 1) * Math.Clamp(app.BubbleGlowOpacity, 0, 1);
                if (bubbleGlowI > 0.01)
                {
                    double bGlowR = bubbleR * (1.1 + 0.85 * Math.Clamp(app.BubbleGlowRadius, 0.3, 2.0));
                    byte bAlpha = (byte)Math.Clamp(bubbleGlowI * 145, 0, 200);
                    var bGlowBrush = new RadialGradientBrush(
                        Color.FromArgb(bAlpha, bubbleGlowCol.R, bubbleGlowCol.G, bubbleGlowCol.B),
                        Color.FromArgb(0, bubbleGlowCol.R, bubbleGlowCol.G, bubbleGlowCol.B));
                    dc.DrawEllipse(bGlowBrush, null, leftBubbleCenter, bGlowR, bGlowR);
                    dc.DrawEllipse(bGlowBrush, null, rightBubbleCenter, bGlowR, bGlowR);
                }

                var leftBubbleFill = ParseColor(app.LeftBubbleColorHex, Color.FromRgb(17, 26, 46));
                var rightBubbleFill = ParseColor(app.EffectiveRightBubbleColorHex, leftBubbleFill);
                var leftBubbleBorder = ParseColor(app.LeftBubbleBorderColorHex, Color.FromRgb(56, 189, 248));
                var rightBubbleBorder = ParseColor(app.EffectiveRightBubbleBorderHex, leftBubbleBorder);

                dc.DrawEllipse(new SolidColorBrush(leftBubbleFill), new Pen(new SolidColorBrush(leftBubbleBorder), Math.Max(0.9, 1.55 * u)), leftBubbleCenter, bubbleR, bubbleR);
                dc.DrawEllipse(new SolidColorBrush(rightBubbleFill), new Pen(new SolidColorBrush(rightBubbleBorder), Math.Max(0.9, 1.55 * u)), rightBubbleCenter, bubbleR, bubbleR);
            }

            // Subtle outer oval glow
            var ovalGlowCol = mascot.Skin == MascotSkin.Neon
                ? skinAccent
                : ParseColor(app.OvalGlowColorHex, Color.FromRgb(56, 189, 248));
            double ovalGlowI = Math.Clamp(app.OvalGlowIntensity, 0, 1) * Math.Clamp(app.OvalGlowOpacity, 0, 1);
            if (mascot.Skin == MascotSkin.Neon)
                ovalGlowI = Math.Max(ovalGlowI, 0.65);
            if (ovalGlowI > 0.01)
            {
                double gRad = Math.Clamp(app.OvalGlowRadius, 0.3, 2.0);
                for (int layer = 3; layer >= 1; layer--)
                {
                    double pad = layer * 1.45 * gRad * u;
                    byte a = (byte)Math.Clamp(ovalGlowI * (layer == 1 ? 75 : layer == 2 ? 42 : 22), 0, 180);
                    var gRect = new Rect(ovalRect.X - pad, ovalRect.Y - pad, ovalRect.Width + pad * 2, ovalRect.Height + pad * 2);
                    dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(a, ovalGlowCol.R, ovalGlowCol.G, ovalGlowCol.B)), 2.1 * u), gRect, ovalRadius + pad, ovalRadius + pad);
                }
            }

            // Main horizontal pill/oval container (preserve user OvalBackgroundColorHex if customized, else reflect selected mascot skin)
            bool hasDefaultOvalBg = string.Equals(app.OvalBackgroundColorHex, "#0E1627", StringComparison.OrdinalIgnoreCase);
            var ovalBg = hasDefaultOvalBg && mascot.Skin != MascotSkin.Futuristic
                ? ParseColor(mascot.BodyColorHex, Color.FromRgb(14, 22, 39))
                : ParseColor(app.OvalBackgroundColorHex, Color.FromRgb(14, 22, 39));
            var ovalInner = hasDefaultOvalBg && mascot.Skin != MascotSkin.Futuristic
                ? ParseColor(mascot.BodySecondaryColorHex, Color.FromRgb(27, 44, 74))
                : ParseColor(app.OvalInnerGlowColorHex, Color.FromRgb(27, 44, 74));
            var ovalBorder = ParseColor(app.OvalBorderColorHex, Color.FromRgb(56, 189, 248));
            byte ovalBorderAlpha = (byte)Math.Clamp(Math.Round(Math.Clamp(app.OvalBorderOpacity, 0, 1) * 255), 0, 255);
            var ovalBorderBrush = new SolidColorBrush(Color.FromArgb(ovalBorderAlpha, ovalBorder.R, ovalBorder.G, ovalBorder.B));

            var ovalFill = new RadialGradientBrush(ovalInner, ovalBg)
            {
                RadiusX = 0.65,
                RadiusY = 0.85
            };
            double ovalStroke = mascot.Skin == MascotSkin.Minimal ? Math.Max(0.85, 1.2 * u) : Math.Max(0.95, 1.65 * u);
            dc.DrawRoundedRectangle(ovalFill, new Pen(ovalBorderBrush, ovalStroke), ovalRect, ovalRadius, ovalRadius);

            if (mascot.Skin == MascotSkin.Cyber)
            {
                var tickPen = new Pen(new SolidColorBrush(Color.FromArgb(190, skinAccent.R, skinAccent.G, skinAccent.B)), Math.Max(0.8, 1.15 * u));
                dc.DrawLine(tickPen, new Point(cx - 10 * u, ovalRect.Top + 3 * u), new Point(cx + 10 * u, ovalRect.Top + 3 * u));
                dc.DrawLine(tickPen, new Point(cx - 8 * u, ovalRect.Bottom - 3 * u), new Point(cx + 8 * u, ovalRect.Bottom - 3 * u));
            }
            else if (mascot.Skin is MascotSkin.Cute or MascotSkin.Playful)
            {
                var cheekBrush = new SolidColorBrush(Color.FromArgb(95, 244, 114, 182));
                dc.DrawEllipse(cheekBrush, null, new Point(ovalRect.Left + 10.5 * u, cy + 12.0 * u), 4.2 * u, 2.3 * u);
                dc.DrawEllipse(cheekBrush, null, new Point(ovalRect.Right - 10.5 * u, cy + 12.0 * u), 4.2 * u, 2.3 * u);
            }
        }

        // Render Lumi reference circular eyes OR whichever of the 14 eye styles / custom shapes the user selected!
        bool useReferenceCircularEyes = eye.Style == EyeStyle.Vayli && eye.CustomShape is CustomEyeShape.Auto or CustomEyeShape.Circle;
        if (useReferenceCircularEyes)
        {
            DrawReferenceCircularEye(dc, leftEyeCx, cy, eyeR, lOffX, lOffY, isLeft: true, eye, state, app, u);
            DrawReferenceCircularEye(dc, rightEyeCx, cy, eyeR, rOffX, rOffY, isLeft: false, eye, state, app, u);
        }
        else
        {
            double maxSpan = Math.Max(14.0, Math.Max(eye.EyeWidth, eye.EyeHeight));
            double scaleRatio = 34.0 / maxSpan;
            double scaledW = eye.EyeWidth * scaleRatio * u;
            double scaledH = eye.EyeHeight * scaleRatio * u;
            double scaledUnit = Math.Max(0.28, (scaledH / 34.0));
            DrawSingleEye(dc, leftEyeCx, cy, scaledW, scaledH, lOffX, lOffY, true, eye, state, scaledUnit);
            DrawSingleEye(dc, rightEyeCx, cy, scaledW, scaledH, rOffX, rOffY, false, eye, state, scaledUnit);
        }

        if (ShowMascotBody)
        {
            DrawExpressionAccents(dc, cx, cy, ovalW, ovalH, leftEyeCx, rightEyeCx, eyeD, eyeD, mascot, state, u);
        }
    }

    private static void DrawReferenceCircularEye(
        DrawingContext dc,
        double cx,
        double cy,
        double eyeR,
        double offX,
        double offY,
        bool isLeft,
        EyePreset preset,
        MascotAnimationState state,
        MascotAppearanceConfig app,
        double u)
    {
        double openFactor = Math.Clamp(state.BlinkOpenness, 0.05, 1.0);
        if (state.ActiveExpression == MascotExpression.Surprised)
            openFactor = Math.Min(1.10, openFactor * 1.08);
        else if (state.ActiveExpression == MascotExpression.Sleepy)
            openFactor = Math.Min(openFactor, 0.56);

        double drawRy = Math.Max(1.6 * u, eyeR * openFactor);
        var center = new Point(cx, cy);

        // Eye outer glow
        var eyeGlowCol = ParseColor(app.EyeGlowColorHex, Color.FromRgb(96, 165, 250));
        double eyeGlowI = Math.Clamp(app.EyeGlowIntensity, 0, 1) * Math.Clamp(app.EyeGlowOpacity, 0, 1);
        if (eyeGlowI > 0.01)
        {
            double gRad = Math.Clamp(app.EyeGlowRadius, 0.3, 2.0);
            byte alpha = (byte)Math.Clamp(eyeGlowI * 145, 0, 200);
            var glowBrush = new RadialGradientBrush(
                Color.FromArgb(alpha, eyeGlowCol.R, eyeGlowCol.G, eyeGlowCol.B),
                Color.FromArgb(0, eyeGlowCol.R, eyeGlowCol.G, eyeGlowCol.B));
            dc.DrawEllipse(glowBrush, null, center, eyeR * (1.08 + 0.42 * gRad), drawRy * (1.08 + 0.42 * gRad));
        }

        // Crisp circular outer sclera ring + luminous halo rim
        string ringHex = isLeft ? app.LeftEyeOuterRingColorHex : app.EffectiveRightEyeOuterRingHex;
        string haloHex = isLeft ? app.LeftEyeHaloColorHex : app.EffectiveRightEyeHaloHex;
        string iris1Hex = isLeft ? app.LeftIrisColorHex : app.EffectiveRightIrisHex;
        string iris2Hex = isLeft ? app.LeftIrisSecondaryColorHex : app.EffectiveRightIrisSecondaryHex;
        string pupilHex = isLeft ? app.LeftPupilColorHex : app.EffectiveRightPupilHex;

        double br = Math.Clamp(preset.EyeBrightness, 0.4, 1.5);
        var ringCol = ParseColor(ringHex, Colors.White);
        var haloCol = ParseColor(haloHex, Color.FromRgb(124, 196, 255));
        var iris1 = ApplyBrightness(ParseColor(iris1Hex, Color.FromRgb(99, 142, 255)), br);
        var iris2 = ApplyBrightness(ParseColor(iris2Hex, Color.FromRgb(59, 102, 245)), br);
        var pupilCol = ParseColor(pupilHex, Color.FromRgb(10, 17, 32));
        var highlightCol = ParseColor(app.EyeHighlightColorHex, Colors.White);

        var eyeClip = new EllipseGeometry(center, eyeR, drawRy);
        dc.DrawEllipse(new SolidColorBrush(ringCol), new Pen(new SolidColorBrush(haloCol), Math.Max(0.85, 1.55 * u)), center, eyeR, drawRy);
        dc.PushClip(eyeClip);

        // Happy curved arc option keeps circular glow aesthetic while blinking/smiling smoothly
        double irisR = eyeR * 0.715;
        double pupilR = irisR * 0.54 * Math.Clamp(state.PupilScale, 0.75, 1.25);

        // Clamp pupil strictly inside the iris circle so it never leaks into the outer white ring
        double maxTravel = Math.Max(0.5 * u, irisR - pupilR * 0.92);
        double dist = Math.Sqrt(offX * offX + offY * offY);
        if (dist > maxTravel && dist > 0.0001)
        {
            offX = offX / dist * maxTravel;
            offY = offY / dist * maxTravel;
        }

        double px = cx + offX;
        double py = cy + offY;

        // Blue gradient iris (centered slightly subtly, shifting slightly with gaze for natural 3D depth)
        double ix = cx + offX * 0.28;
        double iy = cy + offY * 0.28;
        var irisGrad = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(iris1, 0.0),
                new(iris2, 0.55),
                new(iris1, 1.0)
            },
            new Point(0.5, 0.0),
            new Point(0.5, 1.0));
        dc.DrawEllipse(irisGrad, null, new Point(ix, iy), irisR, irisR);

        // Subtle curved top gloss crescent on the upper iris matching reference image
        var irisClip = new EllipseGeometry(new Point(ix, iy), irisR, irisR);
        dc.PushClip(irisClip);
        var sheenCol = Color.FromArgb(62, highlightCol.R, highlightCol.G, highlightCol.B);
        dc.DrawEllipse(new SolidColorBrush(sheenCol), null, new Point(ix, iy - irisR * 0.52), irisR * 0.96, irisR * 0.56);

        // Dark circular pupil
        dc.DrawEllipse(new SolidColorBrush(pupilCol), null, new Point(px, py), pupilR, pupilR);

        // Glossy specular white catchlights (upper-left bright dot + lower-right softer glint)
        double hlAlpha = Math.Clamp(preset.HighlightOpacity, 0.2, 1.0);
        byte primaryAlpha = (byte)Math.Clamp(hlAlpha * 250, 0, 255);
        dc.DrawEllipse(
            new SolidColorBrush(Color.FromArgb(primaryAlpha, highlightCol.R, highlightCol.G, highlightCol.B)),
            null,
            new Point(px - irisR * 0.35, py - irisR * 0.34),
            Math.Max(1.0, irisR * 0.235),
            Math.Max(1.0, irisR * 0.235));

        byte secAlpha = (byte)Math.Clamp(hlAlpha * 145, 0, 220);
        dc.DrawEllipse(
            new SolidColorBrush(Color.FromArgb(secAlpha, highlightCol.R, highlightCol.G, highlightCol.B)),
            null,
            new Point(px + irisR * 0.36, py + irisR * 0.34),
            Math.Max(0.7, irisR * 0.11),
            Math.Max(0.7, irisR * 0.11));

        dc.Pop(); // pop irisClip

        if (state.ActiveExpression is MascotExpression.Angry or MascotExpression.Sad)
        {
            DrawEyelidExpressionMask(dc, new Rect(cx - eyeR, cy - drawRy, eyeR * 2, drawRy * 2), isLeft, state.ActiveExpression);
        }

        dc.Pop(); // pop eyeClip
    }

    private static Color ApplyBrightness(Color c, double brightness)
    {
        if (Math.Abs(brightness - 1.0) < 0.01) return c;
        byte Clamp(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);
        return Color.FromArgb(c.A, Clamp(c.R * brightness), Clamp(c.G * brightness), Clamp(c.B * brightness));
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
