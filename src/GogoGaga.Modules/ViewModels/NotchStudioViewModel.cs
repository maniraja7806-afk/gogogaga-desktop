using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.Services;
using GogoGaga.Windows.Interop;

namespace GogoGaga.Modules.ViewModels;

public sealed record EdgeLightColorSwatch(string Name, string Hex);

public sealed partial class NotchStudioViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IslandPositioningService? _positioning;

    [ObservableProperty] private CustomizationProfile _draft = new();
    [ObservableProperty] private bool _hasUnsavedChanges;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private int _edgeLightIntensityPercent = 75;
    [ObservableProperty] private string _edgeLightColorHex = "#38BDF8";
    [ObservableProperty] private string _edgeLightColorError = string.Empty;
    [ObservableProperty] private double _horizontalPositionPercent = 50.0;
    [ObservableProperty] private double _currentXCoordinate;
    [ObservableProperty] private MonitorDescriptor? _selectedMonitor;
    private bool _suppressLiveApply;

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
    public IReadOnlyList<SnapStrength> SnapStrengths { get; } = Enum.GetValues<SnapStrength>();
    public IReadOnlyList<MonitorDescriptor> Monitors { get; private set; } = DesktopWindowHelper.GetMonitors();
    public IReadOnlyList<MonitorPositionRecord> SavedMonitorPositions => _positioning?.SavedMonitorPositions ?? [];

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

    public NotchStudioViewModel(ISettingsService settings, IslandPositioningService? positioning = null)
    {
        _settings = settings;
        _positioning = positioning;
    }

    public void LoadFromSettings()
    {
        _suppressLiveApply = true;
        try
        {
            Monitors = DesktopWindowHelper.GetMonitors();
            OnPropertyChanged(nameof(Monitors));
            Draft = _settings.LastSaved.Clone();
            EdgeLightIntensityPercent = (int)Math.Round(Draft.EdgeLightIntensity * 100);
            EdgeLightColorHex = Draft.EdgeLightColorHex;
            EdgeLightColorError = string.Empty;
            HorizontalPositionPercent = Math.Clamp(Draft.HorizontalPositionPercent, 0, 100);
            SelectedMonitor = Monitors.FirstOrDefault(m => string.Equals(m.DeviceName, Draft.SelectedMonitorId, StringComparison.OrdinalIgnoreCase))
                ?? Monitors.ElementAtOrDefault(Math.Clamp(Draft.MonitorIndex, 0, Math.Max(0, Monitors.Count - 1)))
                ?? Monitors.FirstOrDefault();
            UpdateComputedCoordinate();
            HasUnsavedChanges = false;
            StatusMessage = string.Empty;
        }
        finally
        {
            _suppressLiveApply = false;
        }
        LivePreviewRequested?.Invoke(this, Draft);
    }

    partial void OnHorizontalPositionPercentChanged(double value)
    {
        if (_suppressLiveApply || Draft == null) return;
        double clamped = Math.Clamp(value, 0.0, 100.0);
        if (Math.Abs(Draft.HorizontalPositionPercent - clamped) < 0.01)
        {
            UpdateComputedCoordinate();
            return;
        }
        Draft.HorizontalPositionPercent = clamped;
        UpdateComputedCoordinate();
        MarkChangedAndApplyLive();
    }

    partial void OnSelectedMonitorChanged(MonitorDescriptor? value)
    {
        if (_suppressLiveApply || value == null || Draft == null) return;
        if (string.Equals(Draft.SelectedMonitorId, value.DeviceName, StringComparison.OrdinalIgnoreCase)) return;
        Draft.SelectedMonitorId = value.DeviceName;
        Draft.MonitorIndex = value.Index;
        UpdateComputedCoordinate();
        MarkChangedAndApplyLive();
    }

    [RelayCommand]
    public void AlignHorizontal(string percentText)
    {
        if (!double.TryParse(percentText, out var pct)) pct = 50.0;
        HorizontalPositionPercent = Math.Clamp(pct, 0.0, 100.0);
        StatusMessage = $"Aligned island horizontally to {HorizontalPositionPercent:0}%.";
    }

    [RelayCommand]
    public void ResetHorizontalPosition()
    {
        HorizontalPositionPercent = 50.0;
        Draft.IslandOffsetX = 0;
        Draft.IslandOffsetY = 10;
        Draft.IsPositionLocked = false;
        PersistMonitorPlacementSnapshot();
        MarkChangedAndApplyLive();
        StatusMessage = "Reset island position to screen centre (50%).";
    }

    private void UpdateComputedCoordinate()
    {
        var mon = SelectedMonitor ?? Monitors.FirstOrDefault();
        double monLeft = mon?.BoundsDip.Left ?? 0;
        double monWidth = mon?.BoundsDip.Width ?? 1920;
        double visW = Math.Round(Draft.IslandCompactWidth * Math.Clamp(Draft.NotchScale, 0.7, 1.4));
        CurrentXCoordinate = Math.Round(IslandPositioningService.ComputeVisibleLeftFromPercent(
            HorizontalPositionPercent, monLeft, monWidth, visW), 0);
    }

    private void PersistMonitorPlacementSnapshot()
    {
        var mon = SelectedMonitor ?? Monitors.FirstOrDefault();
        if (mon == null || _positioning == null) return;
        _ = _positioning.SaveHorizontalPositionAsync(
            mon, mon.Index, HorizontalPositionPercent, CurrentXCoordinate, Draft.IslandOffsetY);
        OnPropertyChanged(nameof(SavedMonitorPositions));
    }

    partial void OnEdgeLightIntensityPercentChanged(int value)
    {
        if (_suppressLiveApply || Draft == null) return;
        Draft.EdgeLightIntensity = Math.Clamp(value, 0, 100) / 100.0;
        MarkChangedAndApplyLive();
    }

    partial void OnEdgeLightColorHexChanged(string value)
    {
        if (_suppressLiveApply || Draft == null) return;
        if (IsValidHexColor(value))
        {
            EdgeLightColorError = string.Empty;
            Draft.EdgeLightColorHex = value.Trim();
            MarkChangedAndApplyLive();
        }
        else
        {
            EdgeLightColorError = "Invalid hex colour. Use #RGB, #RRGGBB, or #AARRGGBB.";
            HasUnsavedChanges = true;
        }
    }

    private static bool IsValidHexColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return false;
        var t = hex.Trim();
        if (!t.StartsWith('#') || (t.Length != 4 && t.Length != 7 && t.Length != 9))
            return false;
        for (int i = 1; i < t.Length; i++)
        {
            char c = t[i];
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                return false;
        }
        return true;
    }

    [RelayCommand]
    public void SelectCompactMode(CompactNotchMode mode)
    {
        Draft.CompactNotchMode = mode;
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
        EdgeLightColorError = string.Empty;
        EdgeLightColorHex = hex;
        Draft.EdgeLightColorHex = hex;
        MarkChangedAndApplyLive();
    }

    public void MarkChangedAndApplyLive()
    {
        if (_suppressLiveApply) return;
        HasUnsavedChanges = true;
        _settings.ApplyLivePreview(Draft);
        LivePreviewRequested?.Invoke(this, Draft);
    }

    [RelayCommand]
    public Task ApplyAsync()
    {
        _settings.ApplyLivePreview(Draft);
        HasUnsavedChanges = true;
        StatusMessage = "Live preview applied (click Save Changes to persist).";
        LivePreviewRequested?.Invoke(this, Draft);
        return Task.CompletedTask;
    }

    [RelayCommand]
    public async Task SaveChangesAsync()
    {
        if (!string.IsNullOrEmpty(EdgeLightColorError))
        {
            StatusMessage = EdgeLightColorError;
            return;
        }
        PersistMonitorPlacementSnapshot();
        await _settings.SaveAsync(Draft);
        HasUnsavedChanges = false;
        StatusMessage = "Saved Notch Studio settings.";
    }

    [RelayCommand]
    public Task CancelChangesAsync()
    {
        _settings.CancelPreview();
        LoadFromSettings();
        StatusMessage = "Reverted unsaved changes.";
        return Task.CompletedTask;
    }

    [RelayCommand]
    public Task ResetDefaultsAsync()
    {
        var def = new CustomizationProfile
        {
            Id = Draft.Id,
            Name = Draft.Name,
            ThemeMode = Draft.ThemeMode,
            AccentColorHex = Draft.AccentColorHex,
            EyePresetId = Draft.EyePresetId,
            MascotPresetId = Draft.MascotPresetId,
            EyesEnabled = Draft.EyesEnabled,
            SelectedMonitorId = Draft.SelectedMonitorId,
            HorizontalPositionPercent = Draft.HorizontalPositionPercent,
            SavedHorizontalX = Draft.SavedHorizontalX,
            IsPositionLocked = Draft.IsPositionLocked
        };
        _suppressLiveApply = true;
        try
        {
            Draft = def;
            EdgeLightIntensityPercent = (int)Math.Round(def.EdgeLightIntensity * 100);
            EdgeLightColorHex = def.EdgeLightColorHex;
            EdgeLightColorError = string.Empty;
        }
        finally
        {
            _suppressLiveApply = false;
        }
        HasUnsavedChanges = true;
        _settings.ApplyLivePreview(Draft);
        LivePreviewRequested?.Invoke(this, Draft);
        StatusMessage = "Reset Notch Studio preview to default. Click Save Changes to persist.";
        return Task.CompletedTask;
    }
}
