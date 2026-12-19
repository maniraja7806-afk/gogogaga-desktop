using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Domain;

public sealed record EyeStyleMetadata(
    EyeStyle Style,
    string InternalKey,
    string DisplayName,
    string BuiltInPresetId,
    string Description);

public static class EyeStyleRegistry
{
    private static readonly IReadOnlyDictionary<EyeStyle, EyeStyleMetadata> ByStyle =
        new Dictionary<EyeStyle, EyeStyleMetadata>
        {
            [EyeStyle.Vayli] = new(EyeStyle.Vayli, "vayli", "Lumi", "builtin-vayli",
                "Two vertical rounded pill-shaped eyes with a clean minimalist appearance."),
            [EyeStyle.Bubble] = new(EyeStyle.Bubble, "bubble", "Bubble", "builtin-bubble",
                "Large glossy circular eyes with bright reflections and playful blinking."),
            [EyeStyle.Honey] = new(EyeStyle.Honey, "honey", "Honey", "builtin-honey",
                "Warm amber irises with expressive pupils that widen as the cursor approaches."),
            [EyeStyle.Jade] = new(EyeStyle.Jade, "jade", "Jade", "builtin-jade",
                "Emerald cat-like eyes with slit pupils that round out when the cursor nears."),
            [EyeStyle.Galaxy] = new(EyeStyle.Galaxy, "galaxy", "Galaxy", "builtin-galaxy",
                "Cosmic purple and blue eyes with tiny stars, glowing rings and moving sparkles."),
            [EyeStyle.Neon] = new(EyeStyle.Neon, "neon", "Neon", "builtin-neon",
                "Futuristic glowing eyes with customizable neon colours and animated pulse rings."),
            [EyeStyle.Anime] = new(EyeStyle.Anime, "anime", "Anime", "builtin-anime",
                "Large expressive anime eyes with layered irises, lashes and detailed highlights."),
            [EyeStyle.Pixel] = new(EyeStyle.Pixel, "pixel", "Pixel", "builtin-pixel",
                "Retro 8-bit pixel-art eyes with block pupils, pixel blinking and crisp edges."),
            [EyeStyle.Cyber] = new(EyeStyle.Cyber, "cyber", "Cyber", "builtin-cyber",
                "Mechanical robotic eyes with rotating iris rings and digital scanning sweep."),
            [EyeStyle.Crystal] = new(EyeStyle.Crystal, "crystal", "Crystal", "builtin-crystal",
                "Transparent glass-like faceted eyes with shimmering prism reflections."),
            [EyeStyle.Heart] = new(EyeStyle.Heart, "heart", "Heart", "builtin-heart",
                "Cute heart-shaped pupils with bouncy reactions and customizable heart colours."),
            [EyeStyle.Flame] = new(EyeStyle.Flame, "flame", "Flame", "builtin-flame",
                "Fiery orange and red eyes with animated ember glow and flame-inspired flicker."),
            [EyeStyle.Ocean] = new(EyeStyle.Ocean, "ocean", "Ocean", "builtin-ocean",
                "Deep aquatic blue eyes with wave-like iris gradients and gentle fluid motion."),
            [EyeStyle.Shadow] = new(EyeStyle.Shadow, "shadow", "Shadow", "builtin-shadow",
                "Mysterious dark eyes with smoky edges and subtle adjustable glowing pupils.")
        };

    public static IReadOnlyList<EyeStyleMetadata> All { get; } = ByStyle.Values.ToList();

    public static EyeStyleMetadata GetMetadata(EyeStyle style)
        => ByStyle.TryGetValue(style, out var meta) ? meta : ByStyle[EyeStyle.Vayli];

    public static string GetDisplayName(EyeStyle style)
        => GetMetadata(style).DisplayName;

    public static string GetInternalId(EyeStyle style)
        => GetMetadata(style).BuiltInPresetId;

    public static string NormalizePresetId(string? presetId)
    {
        if (string.IsNullOrWhiteSpace(presetId))
            return "builtin-vayli";

        var trimmed = presetId.Trim();
        if (trimmed.Equals("builtin-lumi", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("lumi", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("vayli", StringComparison.OrdinalIgnoreCase))
        {
            return "builtin-vayli";
        }

        return trimmed;
    }

    public static bool TryParseStyle(string? value, out EyeStyle style)
    {
        style = EyeStyle.Vayli;
        if (string.IsNullOrWhiteSpace(value)) return false;

        var trimmed = value.Trim();
        if (trimmed.Equals("Lumi", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Vayli", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("builtin-lumi", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("builtin-vayli", StringComparison.OrdinalIgnoreCase))
        {
            style = EyeStyle.Vayli;
            return true;
        }

        if (Enum.TryParse<EyeStyle>(trimmed, ignoreCase: true, out var parsed) && ByStyle.ContainsKey(parsed))
        {
            style = parsed;
            return true;
        }

        foreach (var kv in ByStyle)
        {
            if (trimmed.Equals(kv.Value.DisplayName, StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals(kv.Value.BuiltInPresetId, StringComparison.OrdinalIgnoreCase))
            {
                style = kv.Key;
                return true;
            }
        }

        return false;
    }

    public static EyePreset NormalizePreset(EyePreset preset)
    {
        preset.Id = NormalizePresetId(preset.Id);
        if (preset.Id == "builtin-vayli" &&
            (string.IsNullOrWhiteSpace(preset.Name) || preset.Name.Equals("Vayli", StringComparison.OrdinalIgnoreCase)))
        {
            preset.Name = "Lumi";
        }
        return preset;
    }
}
