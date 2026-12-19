using System.Text.RegularExpressions;
using System.Windows.Media;
using GogoGaga.Domain.Enums;

namespace GogoGaga.UI.Controls;

public static partial class EdgeLightAnimationService
{
    [GeneratedRegex("^#(?:[0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColorRegex();

    public static string GetEffectDisplayName(EdgeLightEffect effect) => effect switch
    {
        EdgeLightEffect.Breathe => "Breathing",
        EdgeLightEffect.Comet => "Comet",
        EdgeLightEffect.Rainbow => "Rainbow",
        EdgeLightEffect.RunningBorder => "Running Border",
        EdgeLightEffect.Aurora => "Aurora",
        EdgeLightEffect.NeonPulse => "Neon Pulse",
        EdgeLightEffect.ColorCycle => "Color Cycle",
        EdgeLightEffect.Sparkle => "Sparkle",
        EdgeLightEffect.GradientFlow => "Gradient Flow",
        EdgeLightEffect.Wave => "Wave",
        EdgeLightEffect.Scanner => "Scanner",
        EdgeLightEffect.TwinComets => "Double Comet",
        EdgeLightEffect.StaticGlow => "Static Glow",
        EdgeLightEffect.ColorBreathing => "Color Breathing",
        _ => effect.ToString()
    };

    public static string GetSpeedDisplayName(EdgeLightSpeed speed) => speed switch
    {
        EdgeLightSpeed.Slow => "Slow",
        EdgeLightSpeed.Normal => "Normal",
        EdgeLightSpeed.Fast => "Fast",
        EdgeLightSpeed.VeryFast => "Very Fast",
        _ => speed.ToString()
    };

    public static string GetTriggerDisplayName(EdgeLightTrigger trigger) => trigger switch
    {
        EdgeLightTrigger.Always => "Always",
        EdgeLightTrigger.EventsAndHover => "Hover & Activity",
        EdgeLightTrigger.Hover => "Hover",
        EdgeLightTrigger.Interaction => "Interaction",
        EdgeLightTrigger.Activity => "Activity",
        _ => trigger.ToString()
    };

    public static double GetSpeedCyclesPerSecond(EdgeLightSpeed speed) => speed switch
    {
        EdgeLightSpeed.Slow => 0.20,
        EdgeLightSpeed.Normal => 0.48,
        EdgeLightSpeed.Fast => 0.95,
        EdgeLightSpeed.VeryFast => 1.75,
        _ => 0.48
    };

    public static bool IsAnimatedEffect(EdgeLightEffect effect)
        => effect != EdgeLightEffect.StaticGlow;

    public static double StepPhase(double currentPhase, double dtSeconds, EdgeLightEffect effect, EdgeLightSpeed speed)
    {
        if (!IsAnimatedEffect(effect))
            return currentPhase;

        double dt = Math.Clamp(dtSeconds, 0.0, 0.1);
        double rate = GetSpeedCyclesPerSecond(speed);
        double next = currentPhase + dt * rate;
        if (next >= 1000.0) next %= 1000.0;
        return next;
    }

    public static bool IsTriggerActive(
        EdgeLightTrigger trigger,
        bool isMouseOver,
        bool isInteracting,
        bool hasLiveActivity,
        bool decorativeEffectsPaused)
    {
        if (decorativeEffectsPaused) return false;

        return trigger switch
        {
            EdgeLightTrigger.Always => true,
            EdgeLightTrigger.Hover => isMouseOver,
            EdgeLightTrigger.Interaction => isInteracting,
            EdgeLightTrigger.Activity => hasLiveActivity,
            EdgeLightTrigger.EventsAndHover => isMouseOver || isInteracting || hasLiveActivity,
            _ => true
        };
    }

    public static bool ValidateHexColor(string? hex, out Color color, out string? errorMessage)
    {
        color = Color.FromRgb(56, 189, 248);
        if (string.IsNullOrWhiteSpace(hex))
        {
            errorMessage = "Enter a hex colour (e.g. #38BDF8 or #FF38BDF8).";
            return false;
        }

        string trimmed = hex.Trim();
        if (!HexColorRegex().IsMatch(trimmed))
        {
            errorMessage = "Invalid hex colour. Use #RGB, #RRGGBB, or #AARRGGBB.";
            return false;
        }

        try
        {
            if (ColorConverter.ConvertFromString(trimmed) is Color parsed)
            {
                color = parsed;
                errorMessage = null;
                return true;
            }
        }
        catch { }

        errorMessage = "Invalid hex colour value.";
        return false;
    }

    public static Color ColorFromHsv(double hueDegrees, double saturation, double value, byte alpha = 255)
    {
        double h = ((hueDegrees % 360.0) + 360.0) % 360.0;
        double s = Math.Clamp(saturation, 0.0, 1.0);
        double v = Math.Clamp(value, 0.0, 1.0);

        double c = v * s;
        double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        double m = v - c;

        double r1, g1, b1;
        if (h < 60) (r1, g1, b1) = (c, x, 0);
        else if (h < 120) (r1, g1, b1) = (x, c, 0);
        else if (h < 180) (r1, g1, b1) = (0, c, x);
        else if (h < 240) (r1, g1, b1) = (0, x, c);
        else if (h < 300) (r1, g1, b1) = (x, 0, c);
        else (r1, g1, b1) = (c, 0, x);

        return Color.FromArgb(
            alpha,
            (byte)Math.Clamp(Math.Round((r1 + m) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round((g1 + m) * 255.0), 0, 255),
            (byte)Math.Clamp(Math.Round((b1 + m) * 255.0), 0, 255));
    }

    public static double GetHueDegrees(Color c)
    {
        double r = c.R / 255.0;
        double g = c.G / 255.0;
        double b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;
        if (delta < 1e-5) return 200.0;

        double hue = max == r
            ? 60.0 * (((g - b) / delta) % 6.0)
            : max == g
                ? 60.0 * ((b - r) / delta + 2.0)
                : 60.0 * ((r - g) / delta + 4.0);

        if (hue < 0) hue += 360.0;
        return hue;
    }

    public static Color LerpColor(Color a, Color b, double t, byte? overrideAlpha = null)
    {
        double k = Math.Clamp(t, 0.0, 1.0);
        return Color.FromArgb(
            overrideAlpha ?? (byte)Math.Round(a.A + (b.A - a.A) * k),
            (byte)Math.Round(a.R + (b.R - a.R) * k),
            (byte)Math.Round(a.G + (b.G - a.G) * k),
            (byte)Math.Round(a.B + (b.B - a.B) * k));
    }
}
