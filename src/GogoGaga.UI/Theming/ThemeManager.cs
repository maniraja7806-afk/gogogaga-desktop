using System.Windows;
using System.Windows.Media;
using GogoGaga.Domain.Enums;

namespace GogoGaga.UI.Theming;

public static class ThemeManager
{
    public static void ApplyTheme(AppThemeMode mode, string accentHex, double islandTransparency = 0.90)
    {
        var res = Application.Current?.Resources;
        if (res == null) return;

        Color accent = ParseColor(accentHex, Color.FromRgb(99, 102, 241));
        Color accentLight = Color.FromRgb(
            (byte)Math.Min(255, accent.R + 40),
            (byte)Math.Min(255, accent.G + 40),
            (byte)Math.Min(255, accent.B + 40));

        byte glassAlpha = (byte)Math.Clamp(Math.Round(islandTransparency * 255), 90, 250);

        if (mode == AppThemeMode.Dark)
        {
            res["IslandBgBrush"] = new LinearGradientBrush(
                Color.FromArgb(glassAlpha, 15, 23, 42),
                Color.FromArgb(glassAlpha, 9, 13, 26), 90);
            res["WindowBgBrush"] = new SolidColorBrush(Color.FromRgb(11, 15, 28));
            res["SurfaceBrush"] = new SolidColorBrush(Color.FromRgb(22, 29, 48));
            res["SurfaceAltBrush"] = new SolidColorBrush(Color.FromRgb(30, 41, 64));
            res["GlassBorderBrush"] = new SolidColorBrush(Color.FromArgb(58, 255, 255, 255));
            res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(148, 163, 184));
        }
        else
        {
            res["IslandBgBrush"] = new LinearGradientBrush(
                Color.FromArgb(glassAlpha, 255, 255, 255),
                Color.FromArgb(glassAlpha, 241, 245, 249), 90);
            res["WindowBgBrush"] = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            res["SurfaceBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            res["SurfaceAltBrush"] = new SolidColorBrush(Color.FromRgb(241, 245, 249));
            res["GlassBorderBrush"] = new SolidColorBrush(Color.FromArgb(42, 15, 23, 42));
            res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(15, 23, 42));
            res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(71, 85, 105));
        }

        res["AccentBrush"] = new SolidColorBrush(accent);
        res["AccentGradientBrush"] = new LinearGradientBrush(accent, accentLight, 45);
        res["AccentSoftBrush"] = new SolidColorBrush(Color.FromArgb(42, accent.R, accent.G, accent.B));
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
