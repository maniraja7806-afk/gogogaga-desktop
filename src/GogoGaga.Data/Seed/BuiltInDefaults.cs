using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Data.Seed;

public static class BuiltInDefaults
{
    public static IReadOnlyList<EyePreset> GetDefaultEyePresets() =>
    [
        new()
        {
            Id = "builtin-vayli", Name = "Lumi",
            Description = "Reference horizontal oval mascot with two large circular ice-blue eyes and upper decorative bubbles.",
            Style = EyeStyle.Vayli, CustomShape = CustomEyeShape.Circle,
            EyeWidth = 35, EyeHeight = 35, EyeSpacing = 10, IrisSizeRatio = 0.71, PupilSizeRatio = 0.55,
            IrisColorHex = "#638EFF", IrisSecondaryColorHex = "#3B66F5", PupilColorHex = "#0A1120",
            ScleraColorHex = "#FFFFFF", GlowColorHex = "#60A5FA", GlowIntensity = 0.42, EyeBrightness = 1.0,
            BorderColorHex = "#7CC4FF", BorderThickness = 1.5, HighlightOpacity = 0.96,
            ReflectionIntensity = 0.60, AnimationSpeed = 1.0, BlinkFrequencySeconds = 4.2,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-bubble", Name = "Bubble",
            Description = "Large glossy circular eyes with bright reflections and playful blinking.",
            Style = EyeStyle.Bubble, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.72, PupilSizeRatio = 0.50,
            IrisColorHex = "#38BDF8", IrisSecondaryColorHex = "#6366F1", PupilColorHex = "#0F172A",
            ScleraColorHex = "#FFFFFF", GlowColorHex = "#38BDF8", GlowIntensity = 0.45, EyeBrightness = 1.05,
            BorderColorHex = "#60A5FA", BorderThickness = 1.5, HighlightOpacity = 0.98,
            ReflectionIntensity = 0.82, AnimationSpeed = 1.1, BlinkFrequencySeconds = 3.6,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-honey", Name = "Honey",
            Description = "Warm amber irises with expressive pupils that widen as the cursor approaches.",
            Style = EyeStyle.Honey, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 33, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.74, PupilSizeRatio = 0.44,
            IrisColorHex = "#F59E0B", IrisSecondaryColorHex = "#B45309", PupilColorHex = "#1C1917",
            ScleraColorHex = "#FFFBEB", GlowColorHex = "#FBBF24", GlowIntensity = 0.50, EyeBrightness = 1.0,
            BorderColorHex = "#D97706", BorderThickness = 1.6, HighlightOpacity = 0.92,
            ReflectionIntensity = 0.55, AnimationSpeed = 1.05, BlinkFrequencySeconds = 4.0,
            CursorTrackingEnabled = true, CursorSensitivity = 1.05, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-jade", Name = "Jade",
            Description = "Emerald cat-like eyes with slit pupils that round out when the cursor nears.",
            Style = EyeStyle.Jade, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 30, EyeSpacing = 16, IrisSizeRatio = 0.76, PupilSizeRatio = 0.34,
            IrisColorHex = "#10B981", IrisSecondaryColorHex = "#047857", PupilColorHex = "#052E16",
            ScleraColorHex = "#ECFDF5", GlowColorHex = "#34D399", GlowIntensity = 0.48, EyeBrightness = 1.0,
            BorderColorHex = "#065F46", BorderThickness = 1.8, HighlightOpacity = 0.90,
            ReflectionIntensity = 0.50, AnimationSpeed = 1.05, BlinkFrequencySeconds = 4.8,
            CursorTrackingEnabled = true, CursorSensitivity = 1.15, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-galaxy", Name = "Galaxy",
            Description = "Cosmic purple and blue eyes with tiny stars, glowing rings and moving sparkles.",
            Style = EyeStyle.Galaxy, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.76, PupilSizeRatio = 0.40,
            IrisColorHex = "#7C3AED", IrisSecondaryColorHex = "#2563EB", PupilColorHex = "#090418",
            ScleraColorHex = "#0B1026", GlowColorHex = "#A78BFA", GlowIntensity = 0.80, EyeBrightness = 1.05,
            BorderColorHex = "#818CF8", BorderThickness = 1.5, HighlightOpacity = 0.95,
            ReflectionIntensity = 0.65, AnimationSpeed = 1.05, BlinkFrequencySeconds = 4.4,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-neon", Name = "Neon",
            Description = "Futuristic glowing eyes with customizable neon colours and animated pulse rings.",
            Style = EyeStyle.Neon, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 32, EyeSpacing = 16, IrisSizeRatio = 0.72, PupilSizeRatio = 0.38,
            IrisColorHex = "#22D3EE", IrisSecondaryColorHex = "#EC4899", PupilColorHex = "#ECFEFF",
            ScleraColorHex = "#050814", GlowColorHex = "#22D3EE", GlowIntensity = 0.95, EyeBrightness = 1.10,
            BorderColorHex = "#F472B6", BorderThickness = 1.8, HighlightOpacity = 0.82,
            ReflectionIntensity = 0.40, AnimationSpeed = 1.2, BlinkFrequencySeconds = 4.3,
            CursorTrackingEnabled = true, CursorSensitivity = 1.05, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-anime", Name = "Anime",
            Description = "Large expressive anime eyes with layered irises, lashes and detailed highlights.",
            Style = EyeStyle.Anime, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 40, EyeSpacing = 15, IrisSizeRatio = 0.76, PupilSizeRatio = 0.42,
            IrisColorHex = "#A855F7", IrisSecondaryColorHex = "#EC4899", PupilColorHex = "#1E1B4B",
            ScleraColorHex = "#FFFFFF", GlowColorHex = "#C084FC", GlowIntensity = 0.55, EyeBrightness = 1.0,
            BorderColorHex = "#1E1B4B", BorderThickness = 2.4, HighlightOpacity = 0.98,
            ReflectionIntensity = 0.78, AnimationSpeed = 1.1, BlinkFrequencySeconds = 3.8,
            CursorTrackingEnabled = true, CursorSensitivity = 1.05, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-pixel", Name = "Pixel",
            Description = "Retro 8-bit pixel-art eyes with block pupils, pixel blinking and crisp edges.",
            Style = EyeStyle.Pixel, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 32, EyeHeight = 32, EyeSpacing = 16, IrisSizeRatio = 0.68, PupilSizeRatio = 0.50,
            IrisColorHex = "#22C55E", IrisSecondaryColorHex = "#15803D", PupilColorHex = "#052E16",
            ScleraColorHex = "#F0FDF4", GlowColorHex = "#4ADE80", GlowIntensity = 0.35, EyeBrightness = 1.0,
            BorderColorHex = "#166534", BorderThickness = 2.0, HighlightOpacity = 0.90,
            ReflectionIntensity = 0.25, AnimationSpeed = 1.0, BlinkFrequencySeconds = 4.0,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-cyber", Name = "Cyber",
            Description = "Mechanical robotic eyes with rotating iris rings and digital scanning sweep.",
            Style = EyeStyle.Cyber, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 36, EyeHeight = 28, EyeSpacing = 16, IrisSizeRatio = 0.66, PupilSizeRatio = 0.40,
            IrisColorHex = "#06B6D4", IrisSecondaryColorHex = "#3B82F6", PupilColorHex = "#E0F2FE",
            ScleraColorHex = "#0A101F", GlowColorHex = "#22D3EE", GlowIntensity = 0.85, EyeBrightness = 1.05,
            BorderColorHex = "#38BDF8", BorderThickness = 1.8, HighlightOpacity = 0.72,
            ReflectionIntensity = 0.35, AnimationSpeed = 1.25, BlinkFrequencySeconds = 4.8,
            CursorTrackingEnabled = true, CursorSensitivity = 1.1, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-crystal", Name = "Crystal",
            Description = "Transparent glass-like faceted eyes with shimmering prism reflections.",
            Style = EyeStyle.Crystal, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.72, PupilSizeRatio = 0.38,
            IrisColorHex = "#93C5FD", IrisSecondaryColorHex = "#C4B5FD", PupilColorHex = "#1E293B",
            ScleraColorHex = "#E0F2FE", GlowColorHex = "#BAE6FD", GlowIntensity = 0.68, EyeBrightness = 1.10,
            BorderColorHex = "#FFFFFF", BorderThickness = 1.5, HighlightOpacity = 0.96,
            ReflectionIntensity = 0.92, AnimationSpeed = 0.95, BlinkFrequencySeconds = 4.5,
            CursorTrackingEnabled = true, CursorSensitivity = 0.95, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-heart", Name = "Heart",
            Description = "Cute heart-shaped pupils with bouncy reactions and customizable heart colours.",
            Style = EyeStyle.Heart, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.70, PupilSizeRatio = 0.56,
            IrisColorHex = "#F472B6", IrisSecondaryColorHex = "#FB7185", PupilColorHex = "#E11D48",
            ScleraColorHex = "#FFF1F2", GlowColorHex = "#FB7185", GlowIntensity = 0.55, EyeBrightness = 1.0,
            BorderColorHex = "#F43F5E", BorderThickness = 1.6, HighlightOpacity = 0.94,
            ReflectionIntensity = 0.55, AnimationSpeed = 1.15, BlinkFrequencySeconds = 3.7,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-flame", Name = "Flame",
            Description = "Fiery orange and red eyes with animated ember glow and flame-inspired flicker.",
            Style = EyeStyle.Flame, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 32, EyeSpacing = 16, IrisSizeRatio = 0.72, PupilSizeRatio = 0.42,
            IrisColorHex = "#F97316", IrisSecondaryColorHex = "#DC2626", PupilColorHex = "#FEF08A",
            ScleraColorHex = "#1C0B05", GlowColorHex = "#FB923C", GlowIntensity = 0.90, EyeBrightness = 1.08,
            BorderColorHex = "#EA580C", BorderThickness = 1.7, HighlightOpacity = 0.85,
            ReflectionIntensity = 0.45, AnimationSpeed = 1.25, BlinkFrequencySeconds = 4.6,
            CursorTrackingEnabled = true, CursorSensitivity = 1.1, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-ocean", Name = "Ocean",
            Description = "Deep aquatic blue eyes with wave-like iris gradients and gentle fluid motion.",
            Style = EyeStyle.Ocean, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 34, EyeSpacing = 16, IrisSizeRatio = 0.74, PupilSizeRatio = 0.44,
            IrisColorHex = "#0EA5E9", IrisSecondaryColorHex = "#0369A1", PupilColorHex = "#082F49",
            ScleraColorHex = "#F0F9FF", GlowColorHex = "#38BDF8", GlowIntensity = 0.55, EyeBrightness = 1.0,
            BorderColorHex = "#0284C7", BorderThickness = 1.6, HighlightOpacity = 0.92,
            ReflectionIntensity = 0.72, AnimationSpeed = 0.95, BlinkFrequencySeconds = 4.3,
            CursorTrackingEnabled = true, CursorSensitivity = 1.0, IdleGazeEnabled = true, IsBuiltIn = true
        },
        new()
        {
            Id = "builtin-shadow", Name = "Shadow",
            Description = "Mysterious dark eyes with smoky edges and subtle adjustable glowing pupils.",
            Style = EyeStyle.Shadow, CustomShape = CustomEyeShape.Auto,
            EyeWidth = 34, EyeHeight = 32, EyeSpacing = 16, IrisSizeRatio = 0.70, PupilSizeRatio = 0.38,
            IrisColorHex = "#4C1D95", IrisSecondaryColorHex = "#1E1B4B", PupilColorHex = "#C084FC",
            ScleraColorHex = "#07070D", GlowColorHex = "#9333EA", GlowIntensity = 0.75, EyeBrightness = 0.95,
            BorderColorHex = "#3B0764", BorderThickness = 1.6, HighlightOpacity = 0.55,
            ReflectionIntensity = 0.30, AnimationSpeed = 0.90, BlinkFrequencySeconds = 5.0,
            CursorTrackingEnabled = true, CursorSensitivity = 1.05, IdleGazeEnabled = true, IsBuiltIn = true
        }
    ];

    public static IReadOnlyList<MascotPreset> GetDefaultMascotPresets() =>
    [
        new() { Id = "mascot-futuristic", Name = "Gogo Futuristic", Skin = MascotSkin.Futuristic, MascotSize = 1.0, BodyColorHex = "#1E293B", BodySecondaryColorHex = "#0F172A", AccentColorHex = "#38BDF8", EyePresetId = "builtin-vayli", IsBuiltIn = true },
        new() { Id = "mascot-cute", Name = "Gogo Cute", Skin = MascotSkin.Cute, MascotSize = 1.0, BodyColorHex = "#FDF2F8", BodySecondaryColorHex = "#FCE7F3", AccentColorHex = "#F472B6", EyePresetId = "builtin-bubble", IsBuiltIn = true },
        new() { Id = "mascot-minimal", Name = "Gogo Minimal", Skin = MascotSkin.Minimal, MascotSize = 0.95, BodyColorHex = "#18181B", BodySecondaryColorHex = "#27272A", AccentColorHex = "#A1A1AA", EyePresetId = "builtin-vayli", IsBuiltIn = true },
        new() { Id = "mascot-robot", Name = "Gogo Bot", Skin = MascotSkin.Robot, MascotSize = 1.0, BodyColorHex = "#334155", BodySecondaryColorHex = "#1E293B", AccentColorHex = "#22D3EE", EyePresetId = "builtin-cyber", IsBuiltIn = true },
        new() { Id = "mascot-neon", Name = "Gogo Neon", Skin = MascotSkin.Neon, MascotSize = 1.0, BodyColorHex = "#090D16", BodySecondaryColorHex = "#111827", AccentColorHex = "#22D3EE", EyePresetId = "builtin-neon", IsBuiltIn = true },
        new() { Id = "mascot-cyber", Name = "Gogo Cyber", Skin = MascotSkin.Cyber, MascotSize = 1.0, BodyColorHex = "#140B24", BodySecondaryColorHex = "#090514", AccentColorHex = "#F43F5E", EyePresetId = "builtin-shadow", IsBuiltIn = true },
        new() { Id = "mascot-professional", Name = "Gogo Pro", Skin = MascotSkin.Professional, MascotSize = 0.95, BodyColorHex = "#0F172A", BodySecondaryColorHex = "#1E293B", AccentColorHex = "#6366F1", EyePresetId = "builtin-crystal", IsBuiltIn = true },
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

    public static IReadOnlyList<CustomizationProfile> GetDefaultPersonalizationProfiles() =>
    [
        new()
        {
            Id = "default", Name = "Default", ThemeMode = AppThemeMode.Dark, AccentColorHex = "#8585FF",
            CompactNotchMode = CompactNotchMode.HorizontalStatus,
            NotchShape = NotchShapePreset.Default, NotchStyle = NotchVisualStyle.Notch, VisibilityMode = NotchVisibilityMode.Always,
            RestingLayout = NotchRestingLayout.EyesOnly, EyePresetId = "builtin-vayli", EyeOnlyMode = true,
            NotificationToastDurationSeconds = 2, NotificationDurationSeconds = 2.0,
            IslandOffsetY = 0, IslandExpandedWidth = 760, IslandExpandedHeight = 384
        },
        new()
        {
            Id = "profile-study", Name = "Study", ThemeMode = AppThemeMode.Dark, AccentColorHex = "#10B981",
            NotchShape = NotchShapePreset.Compact, NotchStyle = NotchVisualStyle.Notch, VisibilityMode = NotchVisibilityMode.Always,
            RestingLayout = NotchRestingLayout.EyesOnly, EyePresetId = "builtin-vayli", MascotPersonality = MascotPersonality.Calm,
            FocusSuppressNotifications = true, DoNotDisturb = true, CompactWidgetsCsv = "Mascot,Timer,Notes,Calendar"
        },
        new()
        {
            Id = "profile-gaming", Name = "Gaming", ThemeMode = AppThemeMode.Dark, AccentColorHex = "#F43F5E",
            NotchShape = NotchShapePreset.Minimal, NotchStyle = NotchVisualStyle.Line, VisibilityMode = NotchVisibilityMode.Smart,
            RestingLayout = NotchRestingLayout.Custom, EyePresetId = "builtin-cyber", PowerMode = PowerOptimizationMode.Performance,
            NotificationsEnabled = false, IslandMonitorLayout = IslandMonitorLayout.CpuRam, CompactWidgetsCsv = "System"
        },
        new()
        {
            Id = "profile-work", Name = "Work", ThemeMode = AppThemeMode.Dark, AccentColorHex = "#3B82F6",
            NotchShape = NotchShapePreset.Wide, NotchStyle = NotchVisualStyle.Island, VisibilityMode = NotchVisibilityMode.Always,
            RestingLayout = NotchRestingLayout.Corners, EyePresetId = "builtin-crystal", MascotPersonality = MascotPersonality.Professional,
            IslandMonitorLayout = IslandMonitorLayout.CpuRamWifi, CompactWidgetsCsv = "Mascot,Time,Calendar,Clipboard,Notes,System"
        },
        new()
        {
            Id = "profile-relax", Name = "Relax", ThemeMode = AppThemeMode.Dark, AccentColorHex = "#A855F7",
            NotchShape = NotchShapePreset.Default, NotchStyle = NotchVisualStyle.Island, VisibilityMode = NotchVisibilityMode.Always,
            RestingLayout = NotchRestingLayout.EyesOnly, EyePresetId = "builtin-bubble", MascotPersonality = MascotPersonality.Playful,
            EdgeLightEnabled = true, EdgeLightEffect = EdgeLightEffect.Breathe, EdgeLightColorHex = "#A855F7",
            CompactWidgetsCsv = "Mascot,Music,Weather"
        },
        new()
        {
            Id = "profile-presentation", Name = "Presentation", ThemeMode = AppThemeMode.Light, AccentColorHex = "#6366F1",
            NotchShape = NotchShapePreset.Minimal, NotchStyle = NotchVisualStyle.Line, VisibilityMode = NotchVisibilityMode.Hidden,
            ShowNotch = false, DoNotDisturb = true, NotificationsEnabled = false
        }
    ];

    public static IReadOnlyList<MiniWidgetConfig> GetDefaultMiniWidgets()
    {
        var types = Enum.GetValues<MiniWidgetType>();
        var list = new List<MiniWidgetConfig>(types.Length);
        for (int i = 0; i < types.Length; i++)
        {
            var t = types[i];
            string title = t switch
            {
                MiniWidgetType.DigitalClock => "Digital Clock",
                MiniWidgetType.WorldClock => "World Clock",
                MiniWidgetType.CpuMonitor => "CPU Monitor",
                MiniWidgetType.MemoryMonitor => "Memory Monitor",
                MiniWidgetType.DiskMonitor => "Disk Monitor",
                MiniWidgetType.WifiMonitor => "Wi-Fi Monitor",
                MiniWidgetType.Battery => "Battery",
                MiniWidgetType.Volume => "Volume",
                MiniWidgetType.Calendar => "Calendar",
                MiniWidgetType.FocusTimer => "Focus Timer",
                MiniWidgetType.Stopwatch => "Stopwatch",
                MiniWidgetType.Weather => "Weather",
                MiniWidgetType.MusicPlayer => "Music Player",
                MiniWidgetType.QuickNotes => "Quick Notes",
                MiniWidgetType.Clipboard => "Clipboard",
                MiniWidgetType.NetworkSpeed => "Network Speed",
                MiniWidgetType.SystemUptime => "System Uptime",
                MiniWidgetType.UpcomingReminders => "Upcoming Reminders",
                _ => t.ToString()
            };
            list.Add(new MiniWidgetConfig
            {
                Id = $"mw-{t.ToString().ToLowerInvariant()}",
                WidgetType = t,
                Title = title,
                IsEnabled = i < 6 || t is MiniWidgetType.Weather or MiniWidgetType.MusicPlayer or MiniWidgetType.FocusTimer,
                SortOrder = i,
                SizeMode = "Compact"
            });
        }
        return list;
    }
}
