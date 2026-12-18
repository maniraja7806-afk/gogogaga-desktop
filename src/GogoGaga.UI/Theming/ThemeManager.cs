using System.Windows;
using System.Windows.Media;
using GogoGaga.Domain.Enums;

namespace GogoGaga.UI.Theming;

public static class ThemeManager
{
    public static void ApplyTheme(AppThemeMode mode, string accentHex, double islandTransparency = 0.92)
    {
        var res = Application.Current?.Resources;
        if (res == null) return;

        Color accent = ParseColor(accentHex, Color.FromRgb(99, 102, 241));
        Color accentLight = Color.FromRgb(
            (byte)Math.Min(255, accent.R + 42),
            (byte)Math.Min(255, accent.G + 42),
            (byte)Math.Min(255, accent.B + 42));

        byte glassAlpha = (byte)Math.Clamp(Math.Round(islandTransparency * 255), 110, 252);

        if (mode == AppThemeMode.Dark)
        {
            res["IslandBgBrush"] = new SolidColorBrush(Color.FromArgb(glassAlpha, 10, 12, 18));
            res["NotchBlackPillBrush"] = new SolidColorBrush(Color.FromArgb(glassAlpha, 5, 6, 10));
            res["WindowBgBrush"] = new SolidColorBrush(Color.FromRgb(10, 13, 22));
            res["SidebarBgBrush"] = new SolidColorBrush(Color.FromRgb(14, 18, 30));
            res["SurfaceBrush"] = new SolidColorBrush(Color.FromRgb(20, 26, 42));
            res["SurfaceAltBrush"] = new SolidColorBrush(Color.FromRgb(28, 36, 56));
            res["SurfaceHoverBrush"] = new SolidColorBrush(Color.FromRgb(35, 45, 70));
            res["GlassBorderBrush"] = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255));
            res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(148, 163, 184));
        }
        else
        {
            res["IslandBgBrush"] = new SolidColorBrush(Color.FromArgb(glassAlpha, 255, 255, 255));
            res["NotchBlackPillBrush"] = new SolidColorBrush(Color.FromArgb(glassAlpha, 12, 15, 24));
            res["WindowBgBrush"] = new SolidColorBrush(Color.FromRgb(244, 246, 251));
            res["SidebarBgBrush"] = new SolidColorBrush(Color.FromRgb(250, 251, 255));
            res["SurfaceBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            res["SurfaceAltBrush"] = new SolidColorBrush(Color.FromRgb(241, 245, 249));
            res["SurfaceHoverBrush"] = new SolidColorBrush(Color.FromRgb(226, 232, 240));
            res["GlassBorderBrush"] = new SolidColorBrush(Color.FromArgb(34, 15, 23, 42));
            res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(15, 23, 42));
            res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(71, 85, 105));
        }

        res["AccentBrush"] = new SolidColorBrush(accent);
        res["AccentGradientBrush"] = new LinearGradientBrush(accent, accentLight, 45);
        res["AccentSoftBrush"] = new SolidColorBrush(Color.FromArgb(40, accent.R, accent.G, accent.B));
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
