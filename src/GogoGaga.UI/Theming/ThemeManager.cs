using System.Windows;
using System.Windows.Media;
using GogoGaga.Domain.Enums;

namespace GogoGaga.UI.Theming;

public static class ThemeManager
{
    public static AppThemeMode CurrentMode { get; private set; } = AppThemeMode.Dark;
    public static string CurrentAccentHex { get; private set; } = "#6366F1";
    public static double CurrentTransparency { get; private set; } = 0.92;

    public static event EventHandler<AppThemeMode>? ThemeApplied;

    public sealed record ThemePalette(
        Color IslandBg,
        Color NotchBlackPill,
        Color WindowBg,
        Color SidebarBg,
        Color CardBg,
        Color Surface,
        Color SurfaceAlt,
        Color SurfaceHover,
        Color InputBg,
        Color InputHoverBg,
        Color InputFocusedBg,
        Color InputDisabledBg,
        Color InputBorder,
        Color InputHoverBorder,
        Color InputDisabledBorder,
        Color GlassBorder,
        Color TextPrimary,
        Color TextSecondary,
        Color TextDisabled,
        Color PlaceholderText,
        Color PopupBg,
        Color PopupBorder,
        Color PopupItemHover,
        Color PopupItemSelected,
        Color SelectionHighlight,
        Color ScrollThumb,
        Color ScrollThumbHover,
        Color Error,
        Color ErrorBg,
        Color Accent,
        Color AccentLight,
        Color AccentSoft);

    public static ThemePalette BuildPalette(AppThemeMode mode, string accentHex, double islandTransparency = 0.92)
    {
        Color accent = ParseColor(accentHex, Color.FromRgb(99, 102, 241));
        Color accentLight = Color.FromRgb(
            (byte)Math.Min(255, accent.R + 42),
            (byte)Math.Min(255, accent.G + 42),
            (byte)Math.Min(255, accent.B + 42));
        Color accentSoft = Color.FromArgb(mode == AppThemeMode.Dark ? (byte)48 : (byte)32, accent.R, accent.G, accent.B);

        byte glassAlpha = (byte)Math.Clamp(Math.Round(islandTransparency * 255), 110, 252);

        if (mode == AppThemeMode.Dark)
        {
            return new ThemePalette(
                IslandBg: Color.FromArgb(glassAlpha, 11, 16, 32),
                NotchBlackPill: Color.FromArgb(glassAlpha, 5, 6, 10),
                WindowBg: Color.FromRgb(11, 16, 32),          // #0B1020
                SidebarBg: Color.FromRgb(14, 21, 40),         // #0E1528
                CardBg: Color.FromRgb(20, 28, 46),            // #141C2E
                Surface: Color.FromRgb(20, 28, 46),           // #141C2E
                SurfaceAlt: Color.FromRgb(28, 38, 58),        // #1C263A
                SurfaceHover: Color.FromRgb(37, 50, 76),      // #25324C
                InputBg: Color.FromRgb(28, 38, 58),           // #1C263A
                InputHoverBg: Color.FromRgb(34, 46, 70),      // #222E46
                InputFocusedBg: Color.FromRgb(31, 42, 66),    // #1F2A42
                InputDisabledBg: Color.FromRgb(19, 27, 44),   // #131B2C
                InputBorder: Color.FromRgb(48, 59, 83),       // #303B53
                InputHoverBorder: Color.FromRgb(75, 91, 124), // #4B5B7C
                InputDisabledBorder: Color.FromRgb(35, 44, 64),
                GlassBorder: Color.FromRgb(48, 59, 83),       // #303B53
                TextPrimary: Color.FromRgb(244, 246, 255),    // #F4F6FF
                TextSecondary: Color.FromRgb(170, 181, 204),  // #AAB5CC
                TextDisabled: Color.FromRgb(100, 116, 139),   // #64748B
                PlaceholderText: Color.FromRgb(124, 139, 166),
                PopupBg: Color.FromRgb(24, 34, 54),           // #182236
                PopupBorder: Color.FromRgb(58, 72, 102),      // #3A4866
                PopupItemHover: Color.FromRgb(38, 52, 80),    // #263450
                PopupItemSelected: Color.FromRgb(
                    (byte)Math.Clamp(24 + accent.R / 4, 36, 96),
                    (byte)Math.Clamp(34 + accent.G / 4, 44, 110),
                    (byte)Math.Clamp(54 + accent.B / 3, 72, 155)),
                SelectionHighlight: Color.FromArgb(95, accent.R, accent.G, accent.B),
                ScrollThumb: Color.FromRgb(58, 72, 102),
                ScrollThumbHover: Color.FromRgb(82, 100, 138),
                Error: Color.FromRgb(248, 113, 113),
                ErrorBg: Color.FromRgb(42, 21, 27),
                Accent: accent,
                AccentLight: accentLight,
                AccentSoft: accentSoft);
        }

        return new ThemePalette(
            IslandBg: Color.FromArgb(glassAlpha, 255, 255, 255),
            NotchBlackPill: Color.FromArgb(glassAlpha, 12, 15, 24),
            WindowBg: Color.FromRgb(245, 247, 252),           // #F5F7FC
            SidebarBg: Color.FromRgb(255, 255, 255),          // #FFFFFF
            CardBg: Color.FromRgb(255, 255, 255),             // #FFFFFF
            Surface: Color.FromRgb(255, 255, 255),            // #FFFFFF
            SurfaceAlt: Color.FromRgb(239, 243, 250),         // #EFF3FA
            SurfaceHover: Color.FromRgb(226, 232, 244),       // #E2E8F4
            InputBg: Color.FromRgb(255, 255, 255),            // #FFFFFF
            InputHoverBg: Color.FromRgb(248, 250, 255),       // #F8FAFF
            InputFocusedBg: Color.FromRgb(255, 255, 255),     // #FFFFFF
            InputDisabledBg: Color.FromRgb(241, 244, 249),    // #F1F4F9
            InputBorder: Color.FromRgb(216, 222, 234),        // #D8DEEA
            InputHoverBorder: Color.FromRgb(148, 163, 184),   // #94A3B8
            InputDisabledBorder: Color.FromRgb(226, 232, 240),
            GlassBorder: Color.FromRgb(216, 222, 234),        // #D8DEEA
            TextPrimary: Color.FromRgb(23, 32, 51),           // #172033
            TextSecondary: Color.FromRgb(89, 101, 121),       // #596579
            TextDisabled: Color.FromRgb(148, 163, 184),       // #94A3B8
            PlaceholderText: Color.FromRgb(138, 150, 168),
            PopupBg: Color.FromRgb(255, 255, 255),            // #FFFFFF
            PopupBorder: Color.FromRgb(203, 213, 225),        // #CBD5E1
            PopupItemHover: Color.FromRgb(238, 242, 255),     // #EEF2FF
            PopupItemSelected: Color.FromRgb(224, 231, 255),  // #E0E7FF
            SelectionHighlight: Color.FromArgb(64, accent.R, accent.G, accent.B),
            ScrollThumb: Color.FromRgb(203, 213, 225),
            ScrollThumbHover: Color.FromRgb(148, 163, 184),
            Error: Color.FromRgb(220, 38, 38),
            ErrorBg: Color.FromRgb(254, 242, 242),
            Accent: accent,
            AccentLight: accentLight,
            AccentSoft: accentSoft);
    }

    public static void ApplyTheme(AppThemeMode mode, string accentHex, double islandTransparency = 0.92)
    {
        CurrentMode = mode;
        CurrentAccentHex = string.IsNullOrWhiteSpace(accentHex) ? "#6366F1" : accentHex;
        CurrentTransparency = islandTransparency;

        var res = Application.Current?.Resources;
        if (res == null) return;

        var p = BuildPalette(mode, CurrentAccentHex, islandTransparency);

        SetBrush(res, "IslandBgBrush", p.IslandBg);
        SetBrush(res, "NotchBlackPillBrush", p.NotchBlackPill);
        SetBrush(res, "WindowBgBrush", p.WindowBg);
        SetBrush(res, "SidebarBgBrush", p.SidebarBg);
        SetBrush(res, "CardBgBrush", p.CardBg);
        SetBrush(res, "SurfaceBrush", p.Surface);
        SetBrush(res, "SurfaceAltBrush", p.SurfaceAlt);
        SetBrush(res, "SurfaceHoverBrush", p.SurfaceHover);

        SetBrush(res, "InputBgBrush", p.InputBg);
        SetBrush(res, "InputHoverBgBrush", p.InputHoverBg);
        SetBrush(res, "InputFocusedBgBrush", p.InputFocusedBg);
        SetBrush(res, "InputDisabledBgBrush", p.InputDisabledBg);
        SetBrush(res, "InputBorderBrush", p.InputBorder);
        SetBrush(res, "InputHoverBorderBrush", p.InputHoverBorder);
        SetBrush(res, "InputDisabledBorderBrush", p.InputDisabledBorder);
        SetBrush(res, "GlassBorderBrush", p.GlassBorder);

        SetBrush(res, "TextPrimaryBrush", p.TextPrimary);
        SetBrush(res, "TextSecondaryBrush", p.TextSecondary);
        SetBrush(res, "TextDisabledBrush", p.TextDisabled);
        SetBrush(res, "PlaceholderTextBrush", p.PlaceholderText);

        SetBrush(res, "PopupBgBrush", p.PopupBg);
        SetBrush(res, "PopupBorderBrush", p.PopupBorder);
        SetBrush(res, "PopupItemHoverBrush", p.PopupItemHover);
        SetBrush(res, "PopupItemSelectedBrush", p.PopupItemSelected);
        SetBrush(res, "SelectionHighlightBrush", p.SelectionHighlight);

        SetBrush(res, "ScrollThumbBrush", p.ScrollThumb);
        SetBrush(res, "ScrollThumbHoverBrush", p.ScrollThumbHover);
        SetBrush(res, "ErrorBrush", p.Error);
        SetBrush(res, "ErrorBgBrush", p.ErrorBg);

        SetBrush(res, "AccentBrush", p.Accent);
        var grad = new LinearGradientBrush(p.Accent, p.AccentLight, 45);
        grad.Freeze();
        res["AccentGradientBrush"] = grad;
        SetBrush(res, "AccentSoftBrush", p.AccentSoft);

        // Override WPF system brushes so popups, calendars, tooltips, and standard controls inherit active theme
        SetBrush(res, SystemColors.WindowBrushKey, p.PopupBg);
        SetBrush(res, SystemColors.WindowTextBrushKey, p.TextPrimary);
        SetBrush(res, SystemColors.ControlBrushKey, p.InputBg);
        SetBrush(res, SystemColors.ControlTextBrushKey, p.TextPrimary);
        SetBrush(res, SystemColors.HighlightBrushKey, p.PopupItemSelected);
        SetBrush(res, SystemColors.HighlightTextBrushKey, p.TextPrimary);
        SetBrush(res, SystemColors.InactiveSelectionHighlightBrushKey, p.PopupItemHover);
        SetBrush(res, SystemColors.InactiveSelectionHighlightTextBrushKey, p.TextPrimary);
        SetBrush(res, SystemColors.GrayTextBrushKey, p.TextDisabled);
        SetBrush(res, SystemColors.MenuBrushKey, p.PopupBg);
        SetBrush(res, SystemColors.MenuTextBrushKey, p.TextPrimary);
        SetBrush(res, SystemColors.InfoBrushKey, p.PopupBg);
        SetBrush(res, SystemColors.InfoTextBrushKey, p.TextPrimary);

        ThemeApplied?.Invoke(null, mode);
    }

    private static void SetBrush(ResourceDictionary res, object key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }

    public static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex) && ColorConverter.ConvertFromString(hex.Trim()) is Color c)
                return c;
        }
        catch { }
        return fallback;
    }
}
