using GogoGaga.Core.Interfaces;
using GogoGaga.Domain;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Windows.Interop;

namespace GogoGaga.Modules.Services;

public sealed class FloatingIslandSettingsService
{
    private readonly ISettingsService _settings;

    public FloatingIslandSettingsService(ISettingsService settings)
    {
        _settings = settings;
    }

    public CustomizationProfile LastSaved => _settings.LastSaved;
    public CustomizationProfile Current => _settings.Current;
    public bool HasActivePreview => _settings.HasActivePreview;

    public CustomizationProfile SanitizeForIsland(CustomizationProfile source, IReadOnlyList<MonitorDescriptor>? monitors = null)
    {
        var p = source.Clone();
        p.IslandCompactWidth = Math.Clamp(p.IslandCompactWidth, 56, 680);
        p.IslandCompactHeight = Math.Clamp(p.IslandCompactHeight, 10, 76);
        p.IslandExpandedWidth = Math.Clamp(p.IslandExpandedWidth, 320, 960);
        p.IslandExpandedHeight = Math.Clamp(p.IslandExpandedHeight, 180, 680);
        p.IslandCornerRadius = Math.Clamp(p.IslandCornerRadius, 4, 38);
        p.IslandTransparency = Math.Clamp(p.IslandTransparency, 0.45, 1.0);
        p.IslandOffsetX = Math.Clamp(p.IslandOffsetX, -500, 500);
        p.IslandOffsetY = Math.Clamp(p.IslandOffsetY, 0, 120);
        p.NotchScale = Math.Clamp(p.NotchScale, 0.7, 1.4);
        p.EdgeLightIntensity = Math.Clamp(p.EdgeLightIntensity, 0.0, 1.0);
        p.EyePresetId = EyeStyleRegistry.NormalizePresetId(p.EyePresetId);

        var mons = monitors ?? DesktopWindowHelper.GetMonitors();
        if (mons.Count > 0)
        {
            int clampedIdx = Math.Clamp(p.MonitorIndex, 0, mons.Count - 1);
            p.MonitorIndex = clampedIdx;
            if (string.IsNullOrWhiteSpace(p.SelectedMonitorId))
                p.SelectedMonitorId = mons[clampedIdx].DeviceName;
        }
        else
        {
            p.MonitorIndex = 0;
        }

        return p;
    }

    public void ApplyLivePreview(CustomizationProfile draft)
    {
        var sanitized = SanitizeForIsland(draft);
        _settings.ApplyLivePreview(sanitized);
    }

    public void CancelPreview()
    {
        _settings.CancelPreview();
    }

    public async Task SaveAsync(CustomizationProfile draft)
    {
        var sanitized = SanitizeForIsland(draft);
        await _settings.SaveAsync(sanitized);
    }

    public CustomizationProfile CreateDefaultDraft(CustomizationProfile existing)
    {
        return new CustomizationProfile
        {
            Id = existing.Id,
            Name = existing.Name
        };
    }
}
