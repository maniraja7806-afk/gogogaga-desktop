using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Data.Seed;

public static class BuiltInDefaults
{
    public static IReadOnlyList<EyePreset> GetDefaultEyePresets() =>
    [
        new()
        {
            Id = "builtin-classic-round", Name = "Classic Round", Style = EyeStyle.ClassicRound,
            EyeWidth = 32, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.64, PupilSizeRatio = 0.52,
            IrisColorHex = "#38BDF8", IrisSecondaryColorHex = "#818CF8", PupilColorHex = "#0F172A",
            ScleraColorHex = "#F8FAFC", GlowColorHex = "#38BDF8", GlowIntensity = 0.45,
            BorderColorHex = "#6366F1", BorderThickness = 1.6, HighlightOpacity = 0.92,
            ReflectionIntensity = 0.45, AnimationSpeed = 1.0, BlinkFrequencySeconds = 4.2,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-anime", Name = "Anime Expressive", Style = EyeStyle.AnimeExpressive,
            EyeWidth = 34, EyeHeight = 42, EyeSpacing = 15, IrisSizeRatio = 0.74, PupilSizeRatio = 0.44,
            IrisColorHex = "#A855F7", IrisSecondaryColorHex = "#EC4899", PupilColorHex = "#1E1B4B",
            ScleraColorHex = "#FFFFFF", GlowColorHex = "#C084FC", GlowIntensity = 0.60,
            BorderColorHex = "#1E1B4B", BorderThickness = 2.4, HighlightOpacity = 0.98,
            ReflectionIntensity = 0.75, AnimationSpeed = 1.1, BlinkFrequencySeconds = 3.8,
            CursorTrackingEnabled = true, CursorSensitivity = 1.05, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-cute-cartoon", Name = "Cute Cartoon", Style = EyeStyle.CuteCartoon,
            EyeWidth = 30, EyeHeight = 36, EyeSpacing = 16, IrisSizeRatio = 0.78, PupilSizeRatio = 0.65,
            IrisColorHex = "#1E293B", IrisSecondaryColorHex = "#334155", PupilColorHex = "#020617",
            ScleraColorHex = "#FFFBEB", GlowColorHex = "#FDE68A", GlowIntensity = 0.25,
            BorderColorHex = "#0F172A", BorderThickness = 2.2, HighlightOpacity = 0.95,
            ReflectionIntensity = 0.65, AnimationSpeed = 1.15, BlinkFrequencySeconds = 3.5,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-minimal-led", Name = "Minimal LED", Style = EyeStyle.MinimalLed,
            EyeWidth = 28, EyeHeight = 34, EyeSpacing = 18, IrisSizeRatio = 0.70, PupilSizeRatio = 0.45,
            IrisColorHex = "#38BDF8", IrisSecondaryColorHex = "#0EA5E9", PupilColorHex = "#E0F2FE",
            ScleraColorHex = "#090D16", GlowColorHex = "#38BDF8", GlowIntensity = 0.85,
            BorderColorHex = "#1E293B", BorderThickness = 1.2, HighlightOpacity = 0.50,
            ReflectionIntensity = 0.20, AnimationSpeed = 1.0, BlinkFrequencySeconds = 4.6,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-futuristic-robot", Name = "Futuristic Robotic", Style = EyeStyle.FuturisticRobotic,
            EyeWidth = 36, EyeHeight = 28, EyeSpacing = 16, IrisSizeRatio = 0.62, PupilSizeRatio = 0.42,
            IrisColorHex = "#22D3EE", IrisSecondaryColorHex = "#0284C7", PupilColorHex = "#ECFEFF",
            ScleraColorHex = "#0B1120", GlowColorHex = "#06B6D4", GlowIntensity = 0.90,
            BorderColorHex = "#22D3EE", BorderThickness = 1.8, HighlightOpacity = 0.70,
            ReflectionIntensity = 0.35, AnimationSpeed = 1.2, BlinkFrequencySeconds = 5.0,
            CursorTrackingEnabled = true, CursorSensitivity = 1.1, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-cyberpunk-neon", Name = "Cyberpunk Neon", Style = EyeStyle.CyberpunkNeon,
            EyeWidth = 36, EyeHeight = 30, EyeSpacing = 15, IrisSizeRatio = 0.65, PupilSizeRatio = 0.38,
            IrisColorHex = "#F43F5E", IrisSecondaryColorHex = "#22D3EE", PupilColorHex = "#FFF1F2",
            ScleraColorHex = "#11091D", GlowColorHex = "#F43F5E", GlowIntensity = 1.0,
            BorderColorHex = "#22D3EE", BorderThickness = 2.0, HighlightOpacity = 0.80,
            ReflectionIntensity = 0.55, AnimationSpeed = 1.25, BlinkFrequencySeconds = 4.4,
            CursorTrackingEnabled = true, CursorSensitivity = 1.15, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-pixel-art", Name = "Pixel Art 8-Bit", Style = EyeStyle.PixelArt,
            EyeWidth = 32, EyeHeight = 32, EyeSpacing = 16, IrisSizeRatio = 0.66, PupilSizeRatio = 0.50,
            IrisColorHex = "#22C55E", IrisSecondaryColorHex = "#15803D", PupilColorHex = "#052E16",
            ScleraColorHex = "#F0FDF4", GlowColorHex = "#4ADE80", GlowIntensity = 0.35,
            BorderColorHex = "#166534", BorderThickness = 2.0, HighlightOpacity = 0.90,
            ReflectionIntensity = 0.25, AnimationSpeed = 1.0, BlinkFrequencySeconds = 4.0,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-gradient-glass", Name = "Gradient Glass", Style = EyeStyle.GradientGlass,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.72, PupilSizeRatio = 0.42,
            IrisColorHex = "#60A5FA", IrisSecondaryColorHex = "#C084FC", PupilColorHex = "#0F172A",
            ScleraColorHex = "#E2E8F0", GlowColorHex = "#818CF8", GlowIntensity = 0.70,
            BorderColorHex = "#FFFFFF", BorderThickness = 1.5, HighlightOpacity = 0.95,
            ReflectionIntensity = 0.85, AnimationSpeed = 0.95, BlinkFrequencySeconds = 4.5,
            CursorTrackingEnabled = true, CursorSensitivity = 0.95, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-holographic", Name = "Holographic Prism", Style = EyeStyle.Holographic,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.75, PupilSizeRatio = 0.35,
            IrisColorHex = "#2DD4BF", IrisSecondaryColorHex = "#E879F9", PupilColorHex = "#F0FDFA",
            ScleraColorHex = "#0F172A", GlowColorHex = "#2DD4BF", GlowIntensity = 0.95,
            BorderColorHex = "#A78BFA", BorderThickness = 1.4, HighlightOpacity = 0.85,
            ReflectionIntensity = 0.70, AnimationSpeed = 1.15, BlinkFrequencySeconds = 4.8,
            CursorTrackingEnabled = true, CursorSensitivity = 1.05, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-cat", Name = "Cat Inspired", Style = EyeStyle.CatInspired,
            EyeWidth = 34, EyeHeight = 32, EyeSpacing = 16, IrisSizeRatio = 0.74, PupilSizeRatio = 0.30,
            IrisColorHex = "#F59E0B", IrisSecondaryColorHex = "#10B981", PupilColorHex = "#09090B",
            ScleraColorHex = "#FEFCE8", GlowColorHex = "#FBBF24", GlowIntensity = 0.50,
            BorderColorHex = "#18181B", BorderThickness = 2.0, HighlightOpacity = 0.92,
            ReflectionIntensity = 0.50, AnimationSpeed = 1.05, BlinkFrequencySeconds = 5.2,
            CursorTrackingEnabled = true, CursorSensitivity = 1.15, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-oval-minimal", Name = "Oval Minimalist", Style = EyeStyle.OvalMinimalist,
            EyeWidth = 24, EyeHeight = 36, EyeSpacing = 20, IrisSizeRatio = 0.65, PupilSizeRatio = 0.50,
            IrisColorHex = "#475569", IrisSecondaryColorHex = "#94A3B8", PupilColorHex = "#0F172A",
            ScleraColorHex = "#F8FAFC", GlowColorHex = "#94A3B8", GlowIntensity = 0.15,
            BorderColorHex = "#CBD5E1", BorderThickness = 1.2, HighlightOpacity = 0.85,
            ReflectionIntensity = 0.30, AnimationSpeed = 0.9, BlinkFrequencySeconds = 4.4,
            CursorTrackingEnabled = true, CursorSensitivity = 0.9, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-mechanical", Name = "Mechanical Aperture", Style = EyeStyle.Mechanical,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.72, PupilSizeRatio = 0.40,
            IrisColorHex = "#D97706", IrisSecondaryColorHex = "#78716C", PupilColorHex = "#38BDF8",
            ScleraColorHex = "#1C1917", GlowColorHex = "#F59E0B", GlowIntensity = 0.45,
            BorderColorHex = "#A8A29E", BorderThickness = 2.2, HighlightOpacity = 0.75,
            ReflectionIntensity = 0.40, AnimationSpeed = 0.95, BlinkFrequencySeconds = 5.5,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-digital-display", Name = "Digital OLED Display", Style = EyeStyle.DigitalDisplay,
            EyeWidth = 36, EyeHeight = 28, EyeSpacing = 14, IrisSizeRatio = 0.68, PupilSizeRatio = 0.46,
            IrisColorHex = "#34D399", IrisSecondaryColorHex = "#10B981", PupilColorHex = "#ECFDF5",
            ScleraColorHex = "#020617", GlowColorHex = "#34D399", GlowIntensity = 0.80,
            BorderColorHex = "#334155", BorderThickness = 1.8, HighlightOpacity = 0.65,
            ReflectionIntensity = 0.30, AnimationSpeed = 1.1, BlinkFrequencySeconds = 4.1,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-glowing-ring", Name = "Glowing Ring", Style = EyeStyle.GlowingRing,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.72, PupilSizeRatio = 0.36,
            IrisColorHex = "#6366F1", IrisSecondaryColorHex = "#38BDF8", PupilColorHex = "#FFFFFF",
            ScleraColorHex = "#030712", GlowColorHex = "#818CF8", GlowIntensity = 1.0,
            BorderColorHex = "#6366F1", BorderThickness = 1.5, HighlightOpacity = 0.88,
            ReflectionIntensity = 0.45, AnimationSpeed = 1.05, BlinkFrequencySeconds = 4.3,
            CursorTrackingEnabled = true, CursorSensitivity = 1.05, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-custom", Name = "Custom Studio Eye", Style = EyeStyle.Custom,
            CustomShape = CustomEyeShape.RoundedRect,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.66, PupilSizeRatio = 0.48,
            IrisColorHex = "#EC4899", IrisSecondaryColorHex = "#8B5CF6", PupilColorHex = "#0F172A",
            ScleraColorHex = "#F8FAFC", GlowColorHex = "#EC4899", GlowIntensity = 0.65,
            BorderColorHex = "#A855F7", BorderThickness = 1.8, HighlightOpacity = 0.90,
            ReflectionIntensity = 0.50, AnimationSpeed = 1.0, BlinkFrequencySeconds = 4.2,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        }
    ];

    public static IReadOnlyList<MascotPreset> GetDefaultMascotPresets() =>
    [
        new() { Id = "mascot-futuristic", Name = "Gogo Futuristic", Skin = MascotSkin.Futuristic, MascotSize = 1.0, BodyColorHex = "#1E293B", BodySecondaryColorHex = "#0F172A", AccentColorHex = "#38BDF8", EyePresetId = "builtin-classic-round", IsBuiltIn = true },
        new() { Id = "mascot-cute", Name = "Gogo Cute", Skin = MascotSkin.Cute, MascotSize = 1.0, BodyColorHex = "#FDF2F8", BodySecondaryColorHex = "#FCE7F3", AccentColorHex = "#F472B6", EyePresetId = "builtin-cute-cartoon", IsBuiltIn = true },
        new() { Id = "mascot-minimal", Name = "Gogo Minimal", Skin = MascotSkin.Minimal, MascotSize = 0.95, BodyColorHex = "#18181B", BodySecondaryColorHex = "#27272A", AccentColorHex = "#A1A1AA", EyePresetId = "builtin-oval-minimal", IsBuiltIn = true },
        new() { Id = "mascot-robot", Name = "Gogo Bot", Skin = MascotSkin.Robot, MascotSize = 1.0, BodyColorHex = "#334155", BodySecondaryColorHex = "#1E293B", AccentColorHex = "#22D3EE", EyePresetId = "builtin-futuristic-robot", IsBuiltIn = true },
        new() { Id = "mascot-neon", Name = "Gogo Neon", Skin = MascotSkin.Neon, MascotSize = 1.0, BodyColorHex = "#090D16", BodySecondaryColorHex = "#111827", AccentColorHex = "#818CF8", EyePresetId = "builtin-glowing-ring", IsBuiltIn = true },
        new() { Id = "mascot-cyber", Name = "Gogo Cyber", Skin = MascotSkin.Cyber, MascotSize = 1.0, BodyColorHex = "#140B24", BodySecondaryColorHex = "#090514", AccentColorHex = "#F43F5E", EyePresetId = "builtin-cyberpunk-neon", IsBuiltIn = true },
        new() { Id = "mascot-professional", Name = "Gogo Pro", Skin = MascotSkin.Professional, MascotSize = 0.95, BodyColorHex = "#0F172A", BodySecondaryColorHex = "#1E293B", AccentColorHex = "#6366F1", EyePresetId = "builtin-gradient-glass", IsBuiltIn = true },
        new() { Id = "mascot-playful", Name = "Gogo Playful", Skin = MascotSkin.Playful, MascotSize = 1.05, BodyColorHex = "#312E81", BodySecondaryColorHex = "#1E1B4B", AccentColorHex = "#FBBF24", EyePresetId = "builtin-anime", IsBuiltIn = true }
    ];

    public static IReadOnlyList<SearchEngineItem> GetDefaultSearchEngines() =>
    [
        new() { Id = "se-google", Name = "Google", Keyword = "g", UrlTemplate = "https://www.google.com/search?q={query}", IsBuiltIn = true },
        new() { Id = "se-youtube", Name = "YouTube", Keyword = "yt", UrlTemplate = "https://www.youtube.com/results?search_query={query}", IsBuiltIn = true },
        new() { Id = "se-github", Name = "GitHub", Keyword = "gh", UrlTemplate = "https://github.com/search?q={query}", IsBuiltIn = true },
        new() { Id = "se-stackoverflow", Name = "Stack Overflow", Keyword = "so", UrlTemplate = "https://stackoverflow.com/search?q={query}", IsBuiltIn = true },
        new() { Id = "se-ddg", Name = "DuckDuckGo", Keyword = "ddg", UrlTemplate = "https://duckduckgo.com/?q={query}", IsBuiltIn = true }
    ];

    public static IReadOnlyList<WorldClockCity> GetDefaultWorldClockCities() =>
    [
        new() { Id = "wc-local", DisplayName = "Local Time", TimeZoneId = TimeZoneInfo.Local.Id },
        new() { Id = "wc-utc", DisplayName = "UTC", TimeZoneId = TimeZoneInfo.Utc.Id },
        new() { Id = "wc-nyc", DisplayName = "New York", TimeZoneId = "Eastern Standard Time" },
        new() { Id = "wc-lon", DisplayName = "London", TimeZoneId = "GMT Standard Time" },
        new() { Id = "wc-tyo", DisplayName = "Tokyo", TimeZoneId = "Tokyo Standard Time" }
    ];
}
