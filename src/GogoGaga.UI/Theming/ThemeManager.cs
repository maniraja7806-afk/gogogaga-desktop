using System.Windows;
using System.Windows.Media;
using GogoGaga.Domain.Enums;

namespace GogoGaga.UI.Theming;

public static class ThemeManager
{
    public static AppThemeMode CurrentMode { get; private set; } = AppThemeMode.Dark;
    public static string CurrentAccentHex { get; private set; } = "#8585FF";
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
        Color defaultAccent = mode == AppThemeMode.Dark
            ? Color.FromRgb(133, 133, 255) // #8585FF
            : Color.FromRgb(104, 101, 232); // #6865E8
        Color accent = string.IsNullOrWhiteSpace(accentHex) ||
                       string.Equals(accentHex.Trim(), "#8585FF", StringComparison.OrdinalIgnoreCase) && mode == AppThemeMode.Light
            ? defaultAccent
            : ParseColor(accentHex, defaultAccent);
        Color accentLight = Color.FromRgb(
            (byte)Math.Min(255, accent.R + 36),
            (byte)Math.Min(255, accent.G + 36),
            (byte)Math.Min(255, accent.B + 36));
        Color accentSoft = Color.FromArgb(mode == AppThemeMode.Dark ? (byte)42 : (byte)28, accent.R, accent.G, accent.B);

        byte glassAlpha = (byte)Math.Clamp(Math.Round(islandTransparency * 255), 110, 252);

        if (mode == AppThemeMode.Dark)
        {
            return new ThemePalette(
                IslandBg: Color.FromArgb(glassAlpha, 12, 16, 26),
                NotchBlackPill: Color.FromArgb(glassAlpha, 7, 9, 14),
                WindowBg: Color.FromRgb(8, 11, 18),           // #080B12
                SidebarBg: Color.FromRgb(12, 16, 26),         // #0C101A
                CardBg: Color.FromRgb(16, 21, 31),            // #10151F
                Surface: Color.FromRgb(16, 21, 31),           // #10151F
                SurfaceAlt: Color.FromRgb(23, 30, 43),        // #171E2B
                SurfaceHover: Color.FromRgb(32, 41, 56),      // #202938
                InputBg: Color.FromRgb(23, 30, 43),           // #171E2B
                InputHoverBg: Color.FromRgb(32, 41, 56),      // #202938
                InputFocusedBg: Color.FromRgb(27, 35, 50),    // #1B2332
                InputDisabledBg: Color.FromRgb(15, 20, 30),   // #0F141E
                InputBorder: Color.FromRgb(41, 52, 71),       // #293447
                InputHoverBorder: Color.FromRgb(68, 84, 112), // #445470
                InputDisabledBorder: Color.FromRgb(31, 40, 56),
                GlassBorder: Color.FromRgb(41, 52, 71),       // #293447
                TextPrimary: Color.FromRgb(245, 247, 252),    // #F5F7FC
                TextSecondary: Color.FromRgb(164, 175, 192),  // #A4AFC0
                TextDisabled: Color.FromRgb(98, 111, 134),    // #626F86
                PlaceholderText: Color.FromRgb(122, 135, 158),
                PopupBg: Color.FromRgb(20, 27, 40),           // #141B28
                PopupBorder: Color.FromRgb(49, 62, 85),       // #313E55
                PopupItemHover: Color.FromRgb(32, 41, 56),    // #202938
                PopupItemSelected: Color.FromRgb(
                    (byte)Math.Clamp(22 + accent.R / 4, 34, 96),
                    (byte)Math.Clamp(28 + accent.G / 4, 40, 108),
                    (byte)Math.Clamp(44 + accent.B / 3, 68, 155)),
                SelectionHighlight: Color.FromArgb(90, accent.R, accent.G, accent.B),
                ScrollThumb: Color.FromRgb(49, 62, 85),
                ScrollThumbHover: Color.FromRgb(74, 92, 122),
                Error: Color.FromRgb(248, 113, 113),
                ErrorBg: Color.FromRgb(40, 20, 26),
                Accent: accent,
                AccentLight: accentLight,
                AccentSoft: accentSoft);
        }

        return new ThemePalette(
            IslandBg: Color.FromArgb(glassAlpha, 255, 255, 255),
            NotchBlackPill: Color.FromArgb(glassAlpha, 11, 14, 22),
            WindowBg: Color.FromRgb(245, 247, 250),           // #F5F7FA
            SidebarBg: Color.FromRgb(255, 255, 255),          // #FFFFFF
            CardBg: Color.FromRgb(255, 255, 255),             // #FFFFFF
            Surface: Color.FromRgb(255, 255, 255),            // #FFFFFF
            SurfaceAlt: Color.FromRgb(240, 242, 247),         // #F0F2F7
            SurfaceHover: Color.FromRgb(230, 234, 242),       // #E6EAF2
            InputBg: Color.FromRgb(255, 255, 255),            // #FFFFFF
            InputHoverBg: Color.FromRgb(248, 249, 252),       // #F8F9FC
            InputFocusedBg: Color.FromRgb(255, 255, 255),     // #FFFFFF
            InputDisabledBg: Color.FromRgb(242, 244, 248),    // #F2F4F8
            InputBorder: Color.FromRgb(223, 228, 236),        // #DFE4EC
            InputHoverBorder: Color.FromRgb(155, 168, 189),   // #9BA8BD
            InputDisabledBorder: Color.FromRgb(230, 234, 240),
            GlassBorder: Color.FromRgb(223, 228, 236),        // #DFE4EC
            TextPrimary: Color.FromRgb(23, 32, 51),           // #172033
            TextSecondary: Color.FromRgb(101, 112, 132),      // #657084
            TextDisabled: Color.FromRgb(148, 163, 184),       // #94A3B8
            PlaceholderText: Color.FromRgb(138, 150, 168),
            PopupBg: Color.FromRgb(255, 255, 255),            // #FFFFFF
            PopupBorder: Color.FromRgb(212, 219, 230),        // #D4DBE6
            PopupItemHover: Color.FromRgb(240, 242, 247),     // #F0F2F7
            PopupItemSelected: Color.FromRgb(228, 232, 252),  // #E4E8FC
            SelectionHighlight: Color.FromArgb(60, accent.R, accent.G, accent.B),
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
        CurrentAccentHex = string.IsNullOrWhiteSpace(accentHex) ? "#8585FF" : accentHex;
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
