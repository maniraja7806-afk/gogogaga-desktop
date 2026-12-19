namespace GogoGaga.Domain.Models;

/// <summary>
/// Separate colour and lighting customization for the fixed-geometry reference mascot:
/// horizontal dark oval face, two symmetrical circular glowing eyes, and two upper decorative bubbles.
/// </summary>
public sealed class MascotAppearanceConfig
{
    // Reference structural lock (colours & lighting only change appearance, never geometry)
    public bool UseReferenceMascotDesign { get; set; } = true;
    public string ActiveColorPresetName { get; set; } = "Original Ice Blue";

    // A. Main Horizontal Oval Face Container
    public string OvalBackgroundColorHex { get; set; } = "#0E1627";
    public string OvalInnerGlowColorHex { get; set; } = "#1B2C4A";
    public string OvalBorderColorHex { get; set; } = "#38BDF8";
    public double OvalBorderOpacity { get; set; } = 0.95;
    public string OvalGlowColorHex { get; set; } = "#38BDF8";
    public double OvalGlowIntensity { get; set; } = 0.42;
    public double OvalGlowRadius { get; set; } = 1.0;
    public double OvalGlowOpacity { get; set; } = 0.45;

    // B. Left & Right Large Circular Eyes
    public bool LinkEyeColors { get; set; } = true;
    public string LeftEyeOuterRingColorHex { get; set; } = "#FFFFFF";
    public string RightEyeOuterRingColorHex { get; set; } = "#FFFFFF";
    public string LeftEyeHaloColorHex { get; set; } = "#7CC4FF";
    public string RightEyeHaloColorHex { get; set; } = "#7CC4FF";
    public string LeftIrisColorHex { get; set; } = "#638EFF";
    public string RightIrisColorHex { get; set; } = "#638EFF";
    public string LeftIrisSecondaryColorHex { get; set; } = "#3B66F5";
    public string RightIrisSecondaryColorHex { get; set; } = "#3B66F5";
    public string LeftPupilColorHex { get; set; } = "#0A1120";
    public string RightPupilColorHex { get; set; } = "#0A1120";
    public string EyeHighlightColorHex { get; set; } = "#FFFFFF";
    public string EyeGlowColorHex { get; set; } = "#60A5FA";
    public double EyeGlowIntensity { get; set; } = 0.42;
    public double EyeGlowRadius { get; set; } = 1.0;
    public double EyeGlowOpacity { get; set; } = 0.48;

    // C. Upper Decorative Bubbles (upper-left & upper-right ears)
    public bool LinkBubbleColors { get; set; } = true;
    public string LeftBubbleColorHex { get; set; } = "#111A2E";
    public string RightBubbleColorHex { get; set; } = "#111A2E";
    public string LeftBubbleBorderColorHex { get; set; } = "#38BDF8";
    public string RightBubbleBorderColorHex { get; set; } = "#38BDF8";
    public string BubbleGlowColorHex { get; set; } = "#38BDF8";
    public double BubbleGlowIntensity { get; set; } = 0.35;
    public double BubbleGlowRadius { get; set; } = 1.0;
    public double BubbleGlowOpacity { get; set; } = 0.40;

    public string EffectiveRightEyeOuterRingHex => LinkEyeColors ? LeftEyeOuterRingColorHex : RightEyeOuterRingColorHex;
    public string EffectiveRightEyeHaloHex => LinkEyeColors ? LeftEyeHaloColorHex : RightEyeHaloColorHex;
    public string EffectiveRightIrisHex => LinkEyeColors ? LeftIrisColorHex : RightIrisColorHex;
    public string EffectiveRightIrisSecondaryHex => LinkEyeColors ? LeftIrisSecondaryColorHex : RightIrisSecondaryColorHex;
    public string EffectiveRightPupilHex => LinkEyeColors ? LeftPupilColorHex : RightPupilColorHex;

    public string EffectiveRightBubbleColorHex => LinkBubbleColors ? LeftBubbleColorHex : RightBubbleColorHex;
    public string EffectiveRightBubbleBorderHex => LinkBubbleColors ? LeftBubbleBorderColorHex : RightBubbleBorderColorHex;

    public MascotAppearanceConfig Clone() => (MascotAppearanceConfig)MemberwiseClone();

    public static MascotAppearanceConfig CreateOriginalIceBlue() => new();
}

public sealed class MascotColorPreset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Original Ice Blue";
    public bool IsBuiltIn { get; set; }
    public MascotAppearanceConfig Appearance { get; set; } = MascotAppearanceConfig.CreateOriginalIceBlue();
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public MascotColorPreset Clone() => new()
    {
        Id = Id,
        Name = Name,
        IsBuiltIn = IsBuiltIn,
        Appearance = Appearance.Clone(),
        UpdatedAtUtc = UpdatedAtUtc
    };
}

public sealed record NamedColorSwatch(string Name, string Hex);

public static class MascotAppearancePresets
{
    public static IReadOnlyList<NamedColorSwatch> SuggestedColors { get; } =
    [
        new("Ice Blue", "#7CC4FF"),
        new("Electric Blue", "#3B82F6"),
        new("Cyan", "#38BDF8"),
        new("Purple", "#A855F7"),
        new("Violet", "#8585FF"),
        new("Neon Pink", "#F472B6"),
        new("Emerald", "#10B981"),
        new("Gold", "#F59E0B"),
        new("White", "#FFFFFF"),
        new("Custom", "#638EFF")
    ];

    public static IReadOnlyList<MascotColorPreset> CreateDefaultReferencePresets() =>
    [
        BuildPreset("ref-ice-blue", "Original Ice Blue", "#0E1627", "#1B2C4A", "#38BDF8", "#638EFF", "#3B66F5", "#7CC4FF", "#0A1120", true),
        BuildPreset("ref-purple-galaxy", "Purple Galaxy", "#120D24", "#24184A", "#A855F7", "#C084FC", "#6D28D9", "#D8B4FE", "#090418", true),
        BuildPreset("ref-neon-cyan", "Neon Cyan", "#08141E", "#0E293D", "#22D3EE", "#22D3EE", "#0284C7", "#A5F3FC", "#050B14", true),
        BuildPreset("ref-emerald-glow", "Emerald Glow", "#091A16", "#103228", "#10B981", "#34D399", "#059669", "#6EE7B7", "#04120E", true),
        BuildPreset("ref-golden-eyes", "Golden Eyes", "#1B140A", "#312310", "#F59E0B", "#FBBF24", "#D97706", "#FDE68A", "#140D04", true)
    ];

    public static MascotColorPreset BuildPreset(
        string id,
        string name,
        string ovalBg,
        string ovalInnerGlow,
        string borderCyan,
        string irisPrimary,
        string irisSecondary,
        string haloColor,
        string pupilColor,
        bool isBuiltIn = false)
    {
        return new MascotColorPreset
        {
            Id = id,
            Name = name,
            IsBuiltIn = isBuiltIn,
            Appearance = new MascotAppearanceConfig
            {
                UseReferenceMascotDesign = true,
                ActiveColorPresetName = name,
                OvalBackgroundColorHex = ovalBg,
                OvalInnerGlowColorHex = ovalInnerGlow,
                OvalBorderColorHex = borderCyan,
                OvalBorderOpacity = 0.95,
                OvalGlowColorHex = borderCyan,
                OvalGlowIntensity = 0.42,
                OvalGlowRadius = 1.0,
                OvalGlowOpacity = 0.45,
                LinkEyeColors = true,
                LeftEyeOuterRingColorHex = "#FFFFFF",
                RightEyeOuterRingColorHex = "#FFFFFF",
                LeftEyeHaloColorHex = haloColor,
                RightEyeHaloColorHex = haloColor,
                LeftIrisColorHex = irisPrimary,
                RightIrisColorHex = irisPrimary,
                LeftIrisSecondaryColorHex = irisSecondary,
                RightIrisSecondaryColorHex = irisSecondary,
                LeftPupilColorHex = pupilColor,
                RightPupilColorHex = pupilColor,
                EyeHighlightColorHex = "#FFFFFF",
                EyeGlowColorHex = irisPrimary,
                EyeGlowIntensity = 0.42,
                EyeGlowRadius = 1.0,
                EyeGlowOpacity = 0.48,
                LinkBubbleColors = true,
                LeftBubbleColorHex = ovalBg,
                RightBubbleColorHex = ovalBg,
                LeftBubbleBorderColorHex = borderCyan,
                RightBubbleBorderColorHex = borderCyan,
                BubbleGlowColorHex = borderCyan,
                BubbleGlowIntensity = 0.35,
                BubbleGlowRadius = 1.0,
                BubbleGlowOpacity = 0.40
            }
        };
    }

    public static void ApplyPaletteTint(MascotAppearanceConfig target, string name, string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return;
        string normalized = hex.Trim();
        target.ActiveColorPresetName = name;
        target.OvalBorderColorHex = normalized;
        target.OvalGlowColorHex = normalized;
        target.LeftEyeHaloColorHex = normalized;
        target.RightEyeHaloColorHex = normalized;
        target.LeftIrisColorHex = normalized;
        target.RightIrisColorHex = normalized;
        target.EyeGlowColorHex = normalized;
        target.LeftBubbleBorderColorHex = normalized;
        target.RightBubbleBorderColorHex = normalized;
        target.BubbleGlowColorHex = normalized;
    }
}
