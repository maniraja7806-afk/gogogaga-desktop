using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Models;

namespace GogoGaga.Modules.ViewModels;

public sealed partial class MascotAppearanceViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly Action _notifyVisualChanged;
    private bool _suppressLiveApply;

    public ObservableCollection<MascotColorPreset> SavedPresets { get; } = new();
    public IReadOnlyList<NamedColorSwatch> SuggestedColorSwatches { get; } = MascotAppearancePresets.SuggestedColors;

    [ObservableProperty] private MascotColorPreset? _selectedSavedPreset;
    [ObservableProperty] private string _newPresetName = string.Empty;
    [ObservableProperty] private string _statusMessage = string.Empty;

    [ObservableProperty] private bool _useReferenceMascotDesign = true;
    [ObservableProperty] private string _activeColorPresetName = "Original Ice Blue";

    // A. Oval customization
    [ObservableProperty] private string _ovalBackgroundColorHex = "#0E1627";
    [ObservableProperty] private string _ovalInnerGlowColorHex = "#1B2C4A";
    [ObservableProperty] private string _ovalBorderColorHex = "#38BDF8";
    [ObservableProperty] private double _ovalBorderOpacity = 0.95;
    [ObservableProperty] private string _ovalGlowColorHex = "#38BDF8";
    [ObservableProperty] private double _ovalGlowIntensity = 0.42;
    [ObservableProperty] private double _ovalGlowRadius = 1.0;
    [ObservableProperty] private double _ovalGlowOpacity = 0.45;

    // B. Eye customization (linked or independent)
    [ObservableProperty] private bool _linkEyeColors = true;
    [ObservableProperty] private string _leftEyeOuterRingColorHex = "#FFFFFF";
    [ObservableProperty] private string _rightEyeOuterRingColorHex = "#FFFFFF";
    [ObservableProperty] private string _leftEyeHaloColorHex = "#7CC4FF";
    [ObservableProperty] private string _rightEyeHaloColorHex = "#7CC4FF";
    [ObservableProperty] private string _leftIrisColorHex = "#638EFF";
    [ObservableProperty] private string _rightIrisColorHex = "#638EFF";
    [ObservableProperty] private string _leftIrisSecondaryColorHex = "#3B66F5";
    [ObservableProperty] private string _rightIrisSecondaryColorHex = "#3B66F5";
    [ObservableProperty] private string _leftPupilColorHex = "#0A1120";
    [ObservableProperty] private string _rightPupilColorHex = "#0A1120";
    [ObservableProperty] private string _eyeHighlightColorHex = "#FFFFFF";
    [ObservableProperty] private string _eyeGlowColorHex = "#60A5FA";
    [ObservableProperty] private double _eyeGlowIntensity = 0.42;
    [ObservableProperty] private double _eyeGlowRadius = 1.0;
    [ObservableProperty] private double _eyeGlowOpacity = 0.48;

    // C. Upper Bubble customization (linked or independent)
    [ObservableProperty] private bool _linkBubbleColors = true;
    [ObservableProperty] private string _leftBubbleColorHex = "#111A2E";
    [ObservableProperty] private string _rightBubbleColorHex = "#111A2E";
    [ObservableProperty] private string _leftBubbleBorderColorHex = "#38BDF8";
    [ObservableProperty] private string _rightBubbleBorderColorHex = "#38BDF8";
    [ObservableProperty] private string _bubbleGlowColorHex = "#38BDF8";
    [ObservableProperty] private double _bubbleGlowIntensity = 0.35;
    [ObservableProperty] private double _bubbleGlowRadius = 1.0;
    [ObservableProperty] private double _bubbleGlowOpacity = 0.40;

    public MascotAppearanceConfig LiveConfig { get; private set; } = MascotAppearanceConfig.CreateOriginalIceBlue();

    public MascotAppearanceViewModel(ISettingsService settings, Action notifyVisualChanged)
    {
        _settings = settings;
        _notifyVisualChanged = notifyVisualChanged;
        LoadFromProfile(_settings.Current);
    }

    public void LoadFromProfile(CustomizationProfile profile)
    {
        profile.EnsureMascotAppearanceInitialized();
        var src = profile.MascotAppearance ?? MascotAppearanceConfig.CreateOriginalIceBlue();

        _suppressLiveApply = true;
        try
        {
            SavedPresets.Clear();
            foreach (var p in profile.SavedAppearancePresets)
                SavedPresets.Add(p.Clone());

            SyncFieldsFromConfig(src);
            SelectedSavedPreset = SavedPresets.FirstOrDefault(p => string.Equals(p.Name, ActiveColorPresetName, StringComparison.OrdinalIgnoreCase))
                ?? SavedPresets.FirstOrDefault();
        }
        finally
        {
            _suppressLiveApply = false;
        }
    }

    private void SyncFieldsFromConfig(MascotAppearanceConfig cfg)
    {
        UseReferenceMascotDesign = cfg.UseReferenceMascotDesign;
        ActiveColorPresetName = cfg.ActiveColorPresetName;

        OvalBackgroundColorHex = cfg.OvalBackgroundColorHex;
        OvalInnerGlowColorHex = cfg.OvalInnerGlowColorHex;
        OvalBorderColorHex = cfg.OvalBorderColorHex;
        OvalBorderOpacity = cfg.OvalBorderOpacity;
        OvalGlowColorHex = cfg.OvalGlowColorHex;
        OvalGlowIntensity = cfg.OvalGlowIntensity;
        OvalGlowRadius = cfg.OvalGlowRadius;
        OvalGlowOpacity = cfg.OvalGlowOpacity;

        LinkEyeColors = cfg.LinkEyeColors;
        LeftEyeOuterRingColorHex = cfg.LeftEyeOuterRingColorHex;
        RightEyeOuterRingColorHex = cfg.EffectiveRightEyeOuterRingHex;
        LeftEyeHaloColorHex = cfg.LeftEyeHaloColorHex;
        RightEyeHaloColorHex = cfg.EffectiveRightEyeHaloHex;
        LeftIrisColorHex = cfg.LeftIrisColorHex;
        RightIrisColorHex = cfg.EffectiveRightIrisHex;
        LeftIrisSecondaryColorHex = cfg.LeftIrisSecondaryColorHex;
        RightIrisSecondaryColorHex = cfg.EffectiveRightIrisSecondaryHex;
        LeftPupilColorHex = cfg.LeftPupilColorHex;
        RightPupilColorHex = cfg.EffectiveRightPupilHex;
        EyeHighlightColorHex = cfg.EyeHighlightColorHex;
        EyeGlowColorHex = cfg.EyeGlowColorHex;
        EyeGlowIntensity = cfg.EyeGlowIntensity;
        EyeGlowRadius = cfg.EyeGlowRadius;
        EyeGlowOpacity = cfg.EyeGlowOpacity;

        LinkBubbleColors = cfg.LinkBubbleColors;
        LeftBubbleColorHex = cfg.LeftBubbleColorHex;
        RightBubbleColorHex = cfg.EffectiveRightBubbleColorHex;
        LeftBubbleBorderColorHex = cfg.LeftBubbleBorderColorHex;
        RightBubbleBorderColorHex = cfg.EffectiveRightBubbleBorderHex;
        BubbleGlowColorHex = cfg.BubbleGlowColorHex;
        BubbleGlowIntensity = cfg.BubbleGlowIntensity;
        BubbleGlowRadius = cfg.BubbleGlowRadius;
        BubbleGlowOpacity = cfg.BubbleGlowOpacity;

        LiveConfig = BuildConfig();
    }

    public MascotAppearanceConfig BuildConfig() => new()
    {
        UseReferenceMascotDesign = UseReferenceMascotDesign,
        ActiveColorPresetName = ActiveColorPresetName,
        OvalBackgroundColorHex = NormalizeHex(OvalBackgroundColorHex, "#0E1627"),
        OvalInnerGlowColorHex = NormalizeHex(OvalInnerGlowColorHex, "#1B2C4A"),
        OvalBorderColorHex = NormalizeHex(OvalBorderColorHex, "#38BDF8"),
        OvalBorderOpacity = Math.Clamp(OvalBorderOpacity, 0, 1),
        OvalGlowColorHex = NormalizeHex(OvalGlowColorHex, "#38BDF8"),
        OvalGlowIntensity = Math.Clamp(OvalGlowIntensity, 0, 1),
        OvalGlowRadius = Math.Clamp(OvalGlowRadius, 0.3, 2.0),
        OvalGlowOpacity = Math.Clamp(OvalGlowOpacity, 0, 1),
        LinkEyeColors = LinkEyeColors,
        LeftEyeOuterRingColorHex = NormalizeHex(LeftEyeOuterRingColorHex, "#FFFFFF"),
        RightEyeOuterRingColorHex = LinkEyeColors ? NormalizeHex(LeftEyeOuterRingColorHex, "#FFFFFF") : NormalizeHex(RightEyeOuterRingColorHex, "#FFFFFF"),
        LeftEyeHaloColorHex = NormalizeHex(LeftEyeHaloColorHex, "#7CC4FF"),
        RightEyeHaloColorHex = LinkEyeColors ? NormalizeHex(LeftEyeHaloColorHex, "#7CC4FF") : NormalizeHex(RightEyeHaloColorHex, "#7CC4FF"),
        LeftIrisColorHex = NormalizeHex(LeftIrisColorHex, "#638EFF"),
        RightIrisColorHex = LinkEyeColors ? NormalizeHex(LeftIrisColorHex, "#638EFF") : NormalizeHex(RightIrisColorHex, "#638EFF"),
        LeftIrisSecondaryColorHex = NormalizeHex(LeftIrisSecondaryColorHex, "#3B66F5"),
        RightIrisSecondaryColorHex = LinkEyeColors ? NormalizeHex(LeftIrisSecondaryColorHex, "#3B66F5") : NormalizeHex(RightIrisSecondaryColorHex, "#3B66F5"),
        LeftPupilColorHex = NormalizeHex(LeftPupilColorHex, "#0A1120"),
        RightPupilColorHex = LinkEyeColors ? NormalizeHex(LeftPupilColorHex, "#0A1120") : NormalizeHex(RightPupilColorHex, "#0A1120"),
        EyeHighlightColorHex = NormalizeHex(EyeHighlightColorHex, "#FFFFFF"),
        EyeGlowColorHex = NormalizeHex(EyeGlowColorHex, "#60A5FA"),
        EyeGlowIntensity = Math.Clamp(EyeGlowIntensity, 0, 1),
        EyeGlowRadius = Math.Clamp(EyeGlowRadius, 0.3, 2.0),
        EyeGlowOpacity = Math.Clamp(EyeGlowOpacity, 0, 1),
        LinkBubbleColors = LinkBubbleColors,
        LeftBubbleColorHex = NormalizeHex(LeftBubbleColorHex, "#111A2E"),
        RightBubbleColorHex = LinkBubbleColors ? NormalizeHex(LeftBubbleColorHex, "#111A2E") : NormalizeHex(RightBubbleColorHex, "#111A2E"),
        LeftBubbleBorderColorHex = NormalizeHex(LeftBubbleBorderColorHex, "#38BDF8"),
        RightBubbleBorderColorHex = LinkBubbleColors ? NormalizeHex(LeftBubbleBorderColorHex, "#38BDF8") : NormalizeHex(RightBubbleBorderColorHex, "#38BDF8"),
        BubbleGlowColorHex = NormalizeHex(BubbleGlowColorHex, "#38BDF8"),
        BubbleGlowIntensity = Math.Clamp(BubbleGlowIntensity, 0, 1),
        BubbleGlowRadius = Math.Clamp(BubbleGlowRadius, 0.3, 2.0),
        BubbleGlowOpacity = Math.Clamp(BubbleGlowOpacity, 0, 1)
    };

    private void CommitLiveChange()
    {
        if (_suppressLiveApply) return;
        LiveConfig = BuildConfig();
        var prof = _settings.Current.Clone();
        prof.EnsureMascotAppearanceInitialized();
        prof.MascotAppearance = LiveConfig.Clone();
        prof.SavedAppearancePresets = SavedPresets.Select(p => p.Clone()).ToList();
        _settings.ApplyLivePreview(prof);
        _ = _settings.SaveAsync(prof);
        _notifyVisualChanged();
    }

    // Linked-colour propagation hooks
    partial void OnLinkEyeColorsChanged(bool value)
    {
        if (value && !_suppressLiveApply)
        {
            _suppressLiveApply = true;
            RightEyeOuterRingColorHex = LeftEyeOuterRingColorHex;
            RightEyeHaloColorHex = LeftEyeHaloColorHex;
            RightIrisColorHex = LeftIrisColorHex;
            RightIrisSecondaryColorHex = LeftIrisSecondaryColorHex;
            RightPupilColorHex = LeftPupilColorHex;
            _suppressLiveApply = false;
        }
        CommitLiveChange();
    }

    partial void OnLinkBubbleColorsChanged(bool value)
    {
        if (value && !_suppressLiveApply)
        {
            _suppressLiveApply = true;
            RightBubbleColorHex = LeftBubbleColorHex;
            RightBubbleBorderColorHex = LeftBubbleBorderColorHex;
            _suppressLiveApply = false;
        }
        CommitLiveChange();
    }

    partial void OnLeftEyeOuterRingColorHexChanged(string value) { if (LinkEyeColors && !_suppressLiveApply) { _suppressLiveApply = true; RightEyeOuterRingColorHex = value; _suppressLiveApply = false; } CommitLiveChange(); }
    partial void OnLeftEyeHaloColorHexChanged(string value) { if (LinkEyeColors && !_suppressLiveApply) { _suppressLiveApply = true; RightEyeHaloColorHex = value; _suppressLiveApply = false; } CommitLiveChange(); }
    partial void OnLeftIrisColorHexChanged(string value) { if (LinkEyeColors && !_suppressLiveApply) { _suppressLiveApply = true; RightIrisColorHex = value; _suppressLiveApply = false; } CommitLiveChange(); }
    partial void OnLeftIrisSecondaryColorHexChanged(string value) { if (LinkEyeColors && !_suppressLiveApply) { _suppressLiveApply = true; RightIrisSecondaryColorHex = value; _suppressLiveApply = false; } CommitLiveChange(); }
    partial void OnLeftPupilColorHexChanged(string value) { if (LinkEyeColors && !_suppressLiveApply) { _suppressLiveApply = true; RightPupilColorHex = value; _suppressLiveApply = false; } CommitLiveChange(); }

    partial void OnLeftBubbleColorHexChanged(string value) { if (LinkBubbleColors && !_suppressLiveApply) { _suppressLiveApply = true; RightBubbleColorHex = value; _suppressLiveApply = false; } CommitLiveChange(); }
    partial void OnLeftBubbleBorderColorHexChanged(string value) { if (LinkBubbleColors && !_suppressLiveApply) { _suppressLiveApply = true; RightBubbleBorderColorHex = value; _suppressLiveApply = false; } CommitLiveChange(); }

    partial void OnUseReferenceMascotDesignChanged(bool value) => CommitLiveChange();
    partial void OnOvalBackgroundColorHexChanged(string value) => CommitLiveChange();
    partial void OnOvalInnerGlowColorHexChanged(string value) => CommitLiveChange();
    partial void OnOvalBorderColorHexChanged(string value) => CommitLiveChange();
    partial void OnOvalBorderOpacityChanged(double value) => CommitLiveChange();
    partial void OnOvalGlowColorHexChanged(string value) => CommitLiveChange();
    partial void OnOvalGlowIntensityChanged(double value) => CommitLiveChange();
    partial void OnOvalGlowRadiusChanged(double value) => CommitLiveChange();
    partial void OnOvalGlowOpacityChanged(double value) => CommitLiveChange();

    partial void OnRightEyeOuterRingColorHexChanged(string value) => CommitLiveChange();
    partial void OnRightEyeHaloColorHexChanged(string value) => CommitLiveChange();
    partial void OnRightIrisColorHexChanged(string value) => CommitLiveChange();
    partial void OnRightIrisSecondaryColorHexChanged(string value) => CommitLiveChange();
    partial void OnRightPupilColorHexChanged(string value) => CommitLiveChange();
    partial void OnEyeHighlightColorHexChanged(string value) => CommitLiveChange();
    partial void OnEyeGlowColorHexChanged(string value) => CommitLiveChange();
    partial void OnEyeGlowIntensityChanged(double value) => CommitLiveChange();
    partial void OnEyeGlowRadiusChanged(double value) => CommitLiveChange();
    partial void OnEyeGlowOpacityChanged(double value) => CommitLiveChange();

    partial void OnRightBubbleColorHexChanged(string value) => CommitLiveChange();
    partial void OnRightBubbleBorderColorHexChanged(string value) => CommitLiveChange();
    partial void OnBubbleGlowColorHexChanged(string value) => CommitLiveChange();
    partial void OnBubbleGlowIntensityChanged(double value) => CommitLiveChange();
    partial void OnBubbleGlowRadiusChanged(double value) => CommitLiveChange();
    partial void OnBubbleGlowOpacityChanged(double value) => CommitLiveChange();

    [RelayCommand]
    public void ApplyColorSwatchPreset(NamedColorSwatch? swatch)
    {
        if (swatch == null) return;
        var cfg = BuildConfig();
        MascotAppearancePresets.ApplyPaletteTint(cfg, swatch.Name, swatch.Hex);
        _suppressLiveApply = true;
        try { SyncFieldsFromConfig(cfg); }
        finally { _suppressLiveApply = false; }
        CommitLiveChange();
        StatusMessage = $"Applied colour preset '{swatch.Name}'.";
    }

    [RelayCommand]
    public void ApplySavedPreset(MascotColorPreset? preset)
    {
        if (preset == null) return;
        SelectedSavedPreset = preset;
        _suppressLiveApply = true;
        try { SyncFieldsFromConfig(preset.Appearance.Clone()); }
        finally { _suppressLiveApply = false; }
        CommitLiveChange();
        StatusMessage = $"Applied mascot preset '{preset.Name}'.";
    }

    [RelayCommand]
    public void SaveNewPreset()
    {
        string name = string.IsNullOrWhiteSpace(NewPresetName) ? $"Custom {SavedPresets.Count + 1}" : NewPresetName.Trim();
        var cfg = BuildConfig();
        cfg.ActiveColorPresetName = name;
        var item = new MascotColorPreset
        {
            Id = "ref-custom-" + Guid.NewGuid().ToString("N")[..8],
            Name = name,
            IsBuiltIn = false,
            Appearance = cfg,
            UpdatedAtUtc = DateTime.UtcNow
        };
        SavedPresets.Add(item);
        SelectedSavedPreset = item;
        ActiveColorPresetName = name;
        NewPresetName = string.Empty;
        CommitLiveChange();
        StatusMessage = $"Saved custom preset '{name}'.";
    }

    [RelayCommand]
    public void RenameSelectedPreset()
    {
        if (SelectedSavedPreset == null)
        {
            StatusMessage = "Select a preset to rename.";
            return;
        }
        if (SelectedSavedPreset.IsBuiltIn)
        {
            StatusMessage = "Built-in reference presets cannot be renamed.";
            return;
        }
        if (string.IsNullOrWhiteSpace(NewPresetName))
        {
            StatusMessage = "Enter a new preset name first.";
            return;
        }
        SelectedSavedPreset.Name = NewPresetName.Trim();
        SelectedSavedPreset.Appearance.ActiveColorPresetName = SelectedSavedPreset.Name;
        ActiveColorPresetName = SelectedSavedPreset.Name;
        NewPresetName = string.Empty;
        CommitLiveChange();
        StatusMessage = $"Renamed preset to '{SelectedSavedPreset.Name}'.";
    }

    [RelayCommand]
    public void DeleteSelectedPreset()
    {
        if (SelectedSavedPreset == null)
        {
            StatusMessage = "Select a preset to delete.";
            return;
        }
        if (SelectedSavedPreset.IsBuiltIn)
        {
            StatusMessage = "Built-in reference presets cannot be deleted.";
            return;
        }
        var target = SelectedSavedPreset;
        SavedPresets.Remove(target);
        SelectedSavedPreset = SavedPresets.FirstOrDefault();
        if (SelectedSavedPreset != null)
            ApplySavedPreset(SelectedSavedPreset);
        else
            CommitLiveChange();
        StatusMessage = $"Deleted custom preset '{target.Name}'.";
    }

    [RelayCommand]
    public void RestoreReferenceDefaults()
    {
        var def = MascotAppearanceConfig.CreateOriginalIceBlue();
        _suppressLiveApply = true;
        try
        {
            SyncFieldsFromConfig(def);
            SelectedSavedPreset = SavedPresets.FirstOrDefault(p => p.Id == "ref-ice-blue") ?? SavedPresets.FirstOrDefault();
        }
        finally
        {
            _suppressLiveApply = false;
        }
        CommitLiveChange();
        StatusMessage = "Restored Original Ice Blue reference mascot colours.";
    }

    private static string NormalizeHex(string? hex, string fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        var t = hex.Trim();
        if (!t.StartsWith('#')) t = "#" + t;
        return (t.Length == 7 || t.Length == 4) ? t.ToUpperInvariant() : fallback;
    }
}
