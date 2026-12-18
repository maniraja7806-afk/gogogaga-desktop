using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Windows.Interop;

namespace GogoGaga.Modules.ViewModels;

public sealed record EdgeLightColorSwatch(string Name, string Hex);

public sealed partial class NotchStudioViewModel : ObservableObject
{
    private readonly ISettingsService _settings;

    [ObservableProperty] private CustomizationProfile _draft = new();
    [ObservableProperty] private bool _hasUnsavedChanges;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private int _edgeLightIntensityPercent = 75;

    public IReadOnlyList<NotchShapePreset> Shapes { get; } = Enum.GetValues<NotchShapePreset>();
    public IReadOnlyList<NotchRestingLayout> RestingLayouts { get; } = Enum.GetValues<NotchRestingLayout>();
    public IReadOnlyList<NotchOpenTrigger> OpenTriggers { get; } = Enum.GetValues<NotchOpenTrigger>();
    public IReadOnlyList<DisplaySelectionMode> DisplayModes { get; } = Enum.GetValues<DisplaySelectionMode>();
    public IReadOnlyList<NotchVisibilityMode> VisibilityModes { get; } = Enum.GetValues<NotchVisibilityMode>();
    public IReadOnlyList<NotchVisualStyle> NotchStyles { get; } = Enum.GetValues<NotchVisualStyle>();
    public IReadOnlyList<EdgeLightEffect> EdgeEffects { get; } = Enum.GetValues<EdgeLightEffect>();
    public IReadOnlyList<EdgeLightSpeed> EdgeSpeeds { get; } = Enum.GetValues<EdgeLightSpeed>();
    public IReadOnlyList<EdgeLightTrigger> EdgeTriggers { get; } = Enum.GetValues<EdgeLightTrigger>();
    public IReadOnlyList<IslandMonitorLayout> MonitorLayouts { get; } = Enum.GetValues<IslandMonitorLayout>();
    public IReadOnlyList<MonitorDescriptor> Monitors { get; private set; } = DesktopWindowHelper.GetMonitors();

    public IReadOnlyList<EdgeLightColorSwatch> EdgeColorSwatches { get; } =
    [
        new("White", "#FFFFFF"),
        new("Yellow", "#FACC15"),
        new("Orange", "#F97316"),
        new("Green", "#22C55E"),
        new("Cyan", "#22D3EE"),
        new("Blue", "#3B82F6"),
        new("Purple", "#A855F7"),
        new("Pink", "#EC4899"),
        new("Red", "#EF4444")
    ];

    public event EventHandler<CustomizationProfile>? LivePreviewRequested;

    public NotchStudioViewModel(ISettingsService settings)
    {
        _settings = settings;
    }

    public void LoadFromSettings()
    {
        Monitors = DesktopWindowHelper.GetMonitors();
        Draft = _settings.Current.Clone();
        EdgeLightIntensityPercent = (int)Math.Round(Draft.EdgeLightIntensity * 100);
        HasUnsavedChanges = false;
        StatusMessage = string.Empty;
        LivePreviewRequested?.Invoke(this, Draft);
    }

    partial void OnEdgeLightIntensityPercentChanged(int value)
    {
        if (Draft == null) return;
        Draft.EdgeLightIntensity = Math.Clamp(value, 0, 100) / 100.0;
        MarkChangedAndApplyLive();
    }

    [RelayCommand]
    public void SelectShape(NotchShapePreset shape)
    {
        Draft.NotchShape = shape;
        switch (shape)
        {
            case NotchShapePreset.Compact:
                Draft.IslandCompactWidth = 220;
                Draft.IslandCompactHeight = 40;
                Draft.IslandCornerRadius = 20;
                break;
            case NotchShapePreset.Wide:
                Draft.IslandCompactWidth = 480;
                Draft.IslandCompactHeight = 48;
                Draft.IslandCornerRadius = 24;
                break;
            case NotchShapePreset.Circular:
                Draft.IslandCompactWidth = 56;
                Draft.IslandCompactHeight = 56;
                Draft.IslandCornerRadius = 28;
                break;
            case NotchShapePreset.Minimal:
                Draft.IslandCompactWidth = 148;
                Draft.IslandCompactHeight = 36;
                Draft.IslandCornerRadius = 18;
                break;
            case NotchShapePreset.Dynamic:
                Draft.IslandCompactWidth = 360;
                Draft.IslandCompactHeight = 44;
                Draft.IslandCornerRadius = 22;
                break;
            default:
                Draft.IslandCompactWidth = 390;
                Draft.IslandCompactHeight = 48;
                Draft.IslandCornerRadius = 24;
                break;
        }
        MarkChangedAndApplyLive();
    }

    [RelayCommand]
    public void SelectVisibilityMode(NotchVisibilityMode mode)
    {
        Draft.VisibilityMode = mode;
        Draft.ShowNotch = mode != NotchVisibilityMode.Hidden;
        MarkChangedAndApplyLive();
    }

    [RelayCommand]
    public void SelectNotchStyle(NotchVisualStyle style)
    {
        Draft.NotchStyle = style;
        if (style == NotchVisualStyle.Line)
        {
            Draft.IslandOffsetY = 0;
            Draft.IslandCompactHeight = 14;
            Draft.IslandCornerRadius = 7;
        }
        else if (style == NotchVisualStyle.Notch)
        {
            Draft.IslandOffsetY = 0;
            Draft.IslandCompactHeight = 42;
            Draft.IslandCornerRadius = 18;
        }
        else
        {
            Draft.IslandOffsetY = 10;
            Draft.IslandCompactHeight = 48;
            Draft.IslandCornerRadius = 24;
        }
        MarkChangedAndApplyLive();
    }

    [RelayCommand]
    public void SelectEdgeColor(string hex)
    {
        Draft.EdgeLightColorHex = hex;
        MarkChangedAndApplyLive();
    }

    public void MarkChangedAndApplyLive()
    {
        HasUnsavedChanges = true;
        LivePreviewRequested?.Invoke(this, Draft);
        // Immediately apply visual notch/visibility/edge-light changes while keeping Draft editable
        _ = _settings.SaveAsync(Draft);
    }

    [RelayCommand]
    public async Task ApplyAsync()
    {
        await _settings.SaveAsync(Draft);
        StatusMessage = "Applied notch & island settings.";
        LivePreviewRequested?.Invoke(this, Draft);
    }

    [RelayCommand]
    public async Task SaveChangesAsync()
    {
        await _settings.SaveAsync(Draft);
        HasUnsavedChanges = false;
        StatusMessage = "Saved Notch Studio settings.";
    }

    [RelayCommand]
    public async Task CancelChangesAsync()
    {
        LoadFromSettings();
        await _settings.SaveAsync(Draft);
        StatusMessage = "Reverted unsaved changes.";
    }

    [RelayCommand]
    public async Task ResetDefaultsAsync()
    {
        var def = new CustomizationProfile
        {
            Id = Draft.Id,
            Name = Draft.Name,
            ThemeMode = Draft.ThemeMode,
            AccentColorHex = Draft.AccentColorHex,
            EyePresetId = Draft.EyePresetId,
            MascotPresetId = Draft.MascotPresetId,
            EyesEnabled = Draft.EyesEnabled
        };
        Draft = def;
        EdgeLightIntensityPercent = (int)Math.Round(def.EdgeLightIntensity * 100);
        await _settings.SaveAsync(Draft);
        HasUnsavedChanges = false;
        LivePreviewRequested?.Invoke(this, Draft);
        StatusMessage = "Reset Notch Studio settings to default.";
    }
}
