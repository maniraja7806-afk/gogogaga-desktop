using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Data.Seed;
using GogoGaga.Domain;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Modules.ViewModels;

public sealed partial class EyeCardItemViewModel : ObservableObject
{
    public EyePreset Preset { get; }
    public string Name => Preset.Name;
    public string Description => Preset.Description;
    public EyeStyle Style => Preset.Style;

    [ObservableProperty] private bool _isSelected;

    public EyeCardItemViewModel(EyePreset preset, bool isSelected)
    {
        Preset = preset;
        _isSelected = isSelected;
    }
}

public sealed partial class MascotStudioViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly IActivityBus _activityBus;

    public ObservableCollection<EyePreset> EyePresets { get; } = new();
    public ObservableCollection<EyeCardItemViewModel> EyeCards { get; } = new();
    public ObservableCollection<MascotPreset> MascotPresets { get; } = new();

    public IReadOnlyList<EyeStyle> EyeStyles { get; } = Enum.GetValues<EyeStyle>();
    public IReadOnlyList<CustomEyeShape> CustomShapes { get; } = Enum.GetValues<CustomEyeShape>();
    public IReadOnlyList<MascotSkin> MascotSkins { get; } = Enum.GetValues<MascotSkin>();
    public IReadOnlyList<MascotExpression> Expressions { get; } = Enum.GetValues<MascotExpression>();
    public IReadOnlyList<MascotPersonality> Personalities { get; } = Enum.GetValues<MascotPersonality>();
    public IReadOnlyList<EyeMovementPreset> EyeMovementPresets { get; } = Enum.GetValues<EyeMovementPreset>();

    [ObservableProperty] private EyePreset _activeEyePreset = new();
    [ObservableProperty] private MascotPreset _activeMascotPreset = new();
    [ObservableProperty] private MascotExpression _previewExpression = MascotExpression.Neutral;
    [ObservableProperty] private MascotPersonality _selectedPersonality = MascotPersonality.Curious;
    [ObservableProperty] private bool _eyesEnabled = true;
    [ObservableProperty] private string _newPresetName = string.Empty;
    [ObservableProperty] private string _statusMessage = string.Empty;

    // Advanced Eye Tracking Studio & Calibration Telemetry
    [ObservableProperty] private EyeMovementPreset _selectedEyeMovementPreset = EyeMovementPreset.Natural;
    [ObservableProperty] private double _eyeTrackingSpeed = 1.0;
    [ObservableProperty] private double _eyeSmoothness = 0.72;
    [ObservableProperty] private double _saccadeIntensity = 0.85;
    [ObservableProperty] private double _anticipationStrength = 0.25;
    [ObservableProperty] private double _microMovementIntensity = 0.35;
    [ObservableProperty] private double _idleGazeFrequency = 1.0;
    [ObservableProperty] private bool _blinkEnabled = true;
    [ObservableProperty] private double _blinkDurationMs = 165.0;
    [ObservableProperty] private double _doubleBlinkProbability = 0.18;
    [ObservableProperty] private double _convergenceStrength = 0.78;
    [ObservableProperty] private double _pupilMovementRange = 1.0;
    [ObservableProperty] private double _naturalMovementIntensity = 0.85;
    [ObservableProperty] private string _calibrationCursorText = "Cursor: (0, 0)";
    [ObservableProperty] private string _calibrationLeftPupilText = "Left Pupil: (0.0, 0.0)";
    [ObservableProperty] private string _calibrationRightPupilText = "Right Pupil: (0.0, 0.0)";
    [ObservableProperty] private string _calibrationGazeVectorText = "Gaze: (0.00, 0.00) • Parallel";
    [ObservableProperty] private string _calibrationBoundaryText = "Boundary: ±0.0 x ±0.0 px";

    public MascotAppearanceViewModel EyeAppearance { get; }

    public event EventHandler? ActivePresetVisualChanged;

    public MascotStudioViewModel(IStorageRepository repository, ISettingsService settings, IActivityBus activityBus)
    {
        _repository = repository;
        _settings = settings;
        _activityBus = activityBus;
        EyeAppearance = new MascotAppearanceViewModel(settings, NotifyVisualChanged);
    }

    public async Task LoadAsync()
    {
        EyesEnabled = _settings.Current.EyesEnabled;

        var eyes = await _repository.GetEyePresetsAsync();
        var activeEyeId = EyeStyleRegistry.NormalizePresetId(_settings.Current.EyePresetId);
        EyePresets.Clear();
        EyeCards.Clear();
        foreach (var e in eyes)
        {
            EyeStyleRegistry.NormalizePreset(e);
            EyePresets.Add(e);
            EyeCards.Add(new EyeCardItemViewModel(e, e.Id == activeEyeId));
        }

        var mascots = await _repository.GetMascotPresetsAsync();
        MascotPresets.Clear();
        foreach (var m in mascots)
        {
            m.EyePresetId = EyeStyleRegistry.NormalizePresetId(m.EyePresetId);
            MascotPresets.Add(m);
        }

        var selectedEye = EyePresets.FirstOrDefault(e => e.Id == activeEyeId)
            ?? EyePresets.FirstOrDefault() ?? new EyePreset();
        var selectedMascot = MascotPresets.FirstOrDefault(m => m.Id == _settings.Current.MascotPresetId)
            ?? MascotPresets.FirstOrDefault() ?? new MascotPreset();

        ActiveEyePreset = selectedEye.Clone();
        ActiveMascotPreset = selectedMascot.Clone();
        PreviewExpression = ActiveMascotPreset.DefaultExpression;
        SelectedPersonality = _settings.Current.MascotPersonality;
        SyncEyeTrackingFromSettings(_settings.Current);
        EyeAppearance.LoadFromProfile(_settings.Current);
        UpdateCardSelectionFlags(ActiveEyePreset.Id);
        NotifyVisualChanged();
    }

    private bool _suppressEyeTrackingAutoSave;

    partial void OnEyeTrackingSpeedChanged(double value) => AutoMarkCustomAndSave();
    partial void OnEyeSmoothnessChanged(double value) => AutoMarkCustomAndSave();
    partial void OnSaccadeIntensityChanged(double value) => AutoMarkCustomAndSave();
    partial void OnAnticipationStrengthChanged(double value) => AutoMarkCustomAndSave();
    partial void OnMicroMovementIntensityChanged(double value) => AutoMarkCustomAndSave();
    partial void OnIdleGazeFrequencyChanged(double value) => AutoMarkCustomAndSave();
    partial void OnBlinkEnabledChanged(bool value) => AutoMarkCustomAndSave();
    partial void OnBlinkDurationMsChanged(double value) => AutoMarkCustomAndSave();
    partial void OnDoubleBlinkProbabilityChanged(double value) => AutoMarkCustomAndSave();
    partial void OnConvergenceStrengthChanged(double value) => AutoMarkCustomAndSave();
    partial void OnPupilMovementRangeChanged(double value) => AutoMarkCustomAndSave();
    partial void OnNaturalMovementIntensityChanged(double value) => AutoMarkCustomAndSave();

    private void AutoMarkCustomAndSave()
    {
        if (_suppressEyeTrackingAutoSave) return;
        SelectedEyeMovementPreset = EyeMovementPreset.Custom;
        _ = SaveEyeTrackingSettingsAsync();
    }

    private void SyncEyeTrackingFromSettings(CustomizationProfile p)
    {
        _suppressEyeTrackingAutoSave = true;
        SelectedEyeMovementPreset = p.EyeTrackingPreset;
        EyeTrackingSpeed = p.EyeTrackingSpeed;
        EyeSmoothness = p.EyeSmoothness;
        SaccadeIntensity = p.SaccadeIntensity;
        AnticipationStrength = p.AnticipationStrength;
        MicroMovementIntensity = p.MicroMovementIntensity;
        IdleGazeFrequency = p.IdleGazeFrequency;
        BlinkEnabled = p.BlinkEnabled;
        BlinkDurationMs = p.BlinkDurationMs;
        DoubleBlinkProbability = p.DoubleBlinkProbability;
        ConvergenceStrength = p.ConvergenceStrength;
        PupilMovementRange = p.PupilMovementRange;
        NaturalMovementIntensity = p.NaturalMovementIntensity;
        _suppressEyeTrackingAutoSave = false;
    }

    [RelayCommand]
    public async Task ApplyEyeMovementPresetAsync(EyeMovementPreset preset)
    {
        _suppressEyeTrackingAutoSave = true;
        SelectedEyeMovementPreset = preset;
        switch (preset)
        {
            case EyeMovementPreset.Expressive:
                EyeTrackingSpeed = 1.45;
                EyeSmoothness = 0.55;
                SaccadeIntensity = 1.25;
                AnticipationStrength = 0.45;
                MicroMovementIntensity = 0.55;
                IdleGazeFrequency = 1.5;
                BlinkDurationMs = 140;
                DoubleBlinkProbability = 0.28;
                ConvergenceStrength = 1.05;
                PupilMovementRange = 1.12;
                NaturalMovementIntensity = 1.25;
                break;

            case EyeMovementPreset.Calm:
                EyeTrackingSpeed = 0.65;
                EyeSmoothness = 0.90;
                SaccadeIntensity = 0.45;
                AnticipationStrength = 0.12;
                MicroMovementIntensity = 0.20;
                IdleGazeFrequency = 0.65;
                BlinkDurationMs = 215;
                DoubleBlinkProbability = 0.10;
                ConvergenceStrength = 0.55;
                PupilMovementRange = 0.82;
                NaturalMovementIntensity = 0.60;
                break;

            case EyeMovementPreset.Natural:
                EyeTrackingSpeed = 1.0;
                EyeSmoothness = 0.72;
                SaccadeIntensity = 0.85;
                AnticipationStrength = 0.25;
                MicroMovementIntensity = 0.35;
                IdleGazeFrequency = 1.0;
                BlinkDurationMs = 165;
                DoubleBlinkProbability = 0.18;
                ConvergenceStrength = 0.78;
                PupilMovementRange = 1.0;
                NaturalMovementIntensity = 0.85;
                break;
        }
        _suppressEyeTrackingAutoSave = false;
        await SaveEyeTrackingSettingsAsync();
        StatusMessage = $"Applied '{preset}' natural eye movement preset.";
    }

    [RelayCommand]
    public async Task SaveEyeTrackingSettingsAsync()
    {
        if (_suppressEyeTrackingAutoSave) return;
        var p = _settings.Current.Clone();
        p.EyeTrackingPreset = SelectedEyeMovementPreset;
        p.EyeTrackingSpeed = EyeTrackingSpeed;
        p.EyeSmoothness = EyeSmoothness;
        p.SaccadeIntensity = SaccadeIntensity;
        p.AnticipationStrength = AnticipationStrength;
        p.MicroMovementIntensity = MicroMovementIntensity;
        p.IdleGazeFrequency = IdleGazeFrequency;
        p.BlinkEnabled = BlinkEnabled;
        p.BlinkDurationMs = BlinkDurationMs;
        p.DoubleBlinkProbability = DoubleBlinkProbability;
        p.ConvergenceStrength = ConvergenceStrength;
        p.PupilMovementRange = PupilMovementRange;
        p.NaturalMovementIntensity = NaturalMovementIntensity;
        await _settings.SaveAsync(p);
        await _repository.UpsertEyePresetAsync(ActiveEyePreset);
        NotifyVisualChanged();
    }

    public CustomizationProfile CurrentSettingsSnapshot => _settings.Current;

    partial void OnSelectedPersonalityChanged(MascotPersonality value)
    {
        ActiveMascotPreset.Personality = value;
        if (_settings.Current.MascotPersonality != value)
        {
            var prof = _settings.Current.Clone();
            prof.MascotPersonality = value;
            _ = _settings.SaveAsync(prof);
        }
    }

    partial void OnEyesEnabledChanged(bool value)
    {
        if (_settings.Current.EyesEnabled == value) return;
        var prof = _settings.Current.Clone();
        prof.EyesEnabled = value;
        _ = _settings.SaveAsync(prof);
        NotifyVisualChanged();
        StatusMessage = value ? "Mascot eyes enabled." : "Mascot eyes hidden (normal collapsed island restored).";
    }

    [RelayCommand]
    public async Task SelectEyeCardAsync(EyeCardItemViewModel? card)
    {
        if (card == null) return;
        await SelectEyePresetAsync(card.Preset);
    }

    [RelayCommand]
    public async Task SelectEyePresetAsync(EyePreset? preset)
    {
        if (preset == null) return;
        ActiveEyePreset = preset.Clone();
        UpdateCardSelectionFlags(preset.Id);

        var prof = _settings.Current.Clone();
        prof.EyePresetId = preset.Id;
        await _settings.SaveAsync(prof);

        NotifyVisualChanged();
        StatusMessage = $"Selected eye design: {preset.Name}";
    }

    [RelayCommand]
    public async Task SelectEyeStyleAsync(EyeStyle style)
    {
        var match = EyePresets.FirstOrDefault(e => e.Style == style && e.IsBuiltIn)
            ?? EyePresets.FirstOrDefault(e => e.Style == style);
        if (match != null)
        {
            await SelectEyePresetAsync(match);
            return;
        }
        ActiveEyePreset.Style = style;
        NotifyVisualChanged();
    }

    public async Task SyncActiveEyePresetLiveAsync()
    {
        await _repository.UpsertEyePresetAsync(ActiveEyePreset);
        await _repository.UpsertMascotPresetAsync(ActiveMascotPreset);
        await ReloadListsKeepingSelectionAsync();
        NotifyVisualChanged();
    }

    [RelayCommand]
    public async Task SelectMascotSkinAsync(MascotSkin skin)
    {
        var matchingPreset = MascotPresets.FirstOrDefault(p => p.Skin == skin);
        if (matchingPreset != null && matchingPreset.Id != ActiveMascotPreset.Id)
        {
            await SelectMascotPresetAsync(matchingPreset);
            return;
        }
        ActiveMascotPreset.Skin = skin;
        await _repository.UpsertMascotPresetAsync(ActiveMascotPreset);
        await ReloadListsKeepingSelectionAsync();
        NotifyVisualChanged();
        StatusMessage = $"Mascot skin updated to {skin}.";
    }

    [RelayCommand]
    public void ApplyPreview()
    {
        NotifyVisualChanged();
        StatusMessage = "Applied mascot changes to live desktop preview (click Save Changes to persist).";
    }

    [RelayCommand]
    public async Task CancelChangesAsync()
    {
        await LoadAsync();
        NotifyVisualChanged();
        StatusMessage = "Reverted to last saved mascot & eye settings.";
    }

    [RelayCommand]
    public async Task SelectMascotPresetAsync(MascotPreset? preset)
    {
        if (preset == null) return;
        ActiveMascotPreset = preset.Clone();
        var prof = _settings.Current.Clone();
        prof.MascotPresetId = preset.Id;
        await _settings.SaveAsync(prof);
        NotifyVisualChanged();
        StatusMessage = $"Selected mascot skin: {preset.Name}";
    }

    [RelayCommand]
    public void ApplyPreviewExpression(MascotExpression expression)
    {
        PreviewExpression = expression;
        ActiveMascotPreset.DefaultExpression = expression;
        NotifyVisualChanged();
    }

    [RelayCommand]
    public async Task SaveChangesAsync()
    {
        await _repository.UpsertEyePresetAsync(ActiveEyePreset);
        await _repository.UpsertMascotPresetAsync(ActiveMascotPreset);

        var prof = _settings.Current.Clone();
        prof.EyePresetId = ActiveEyePreset.Id;
        prof.MascotPresetId = ActiveMascotPreset.Id;
        prof.EyesEnabled = EyesEnabled;
        await _settings.SaveAsync(prof);

        await ReloadListsKeepingSelectionAsync();
        NotifyVisualChanged();
        _activityBus.Publish(new AppActivityEvent("Mascot Studio", "Saved eye customization", MascotExpression.Happy, 2200));
        StatusMessage = "Saved eye & mascot customization.";
    }

    [RelayCommand]
    public async Task SaveAsNewEyePresetAsync()
    {
        var name = string.IsNullOrWhiteSpace(NewPresetName) ? $"Custom {ActiveEyePreset.Name}" : NewPresetName.Trim();
        var copy = ActiveEyePreset.Clone();
        copy.Id = "custom-eye-" + Guid.NewGuid().ToString("N")[..8];
        copy.Name = name;
        copy.IsBuiltIn = false;
        copy.CreatedAtUtc = DateTime.UtcNow;

        await _repository.UpsertEyePresetAsync(copy);
        ActiveEyePreset = copy.Clone();

        var prof = _settings.Current.Clone();
        prof.EyePresetId = copy.Id;
        await _settings.SaveAsync(prof);

        NewPresetName = string.Empty;
        await ReloadListsKeepingSelectionAsync();
        NotifyVisualChanged();
        StatusMessage = $"Created preset '{copy.Name}'.";
    }

    [RelayCommand]
    public async Task DuplicateActiveEyePresetAsync()
    {
        var copy = ActiveEyePreset.Clone();
        copy.Id = "custom-eye-" + Guid.NewGuid().ToString("N")[..8];
        copy.Name = ActiveEyePreset.Name + " Copy";
        copy.IsBuiltIn = false;
        copy.CreatedAtUtc = DateTime.UtcNow;

        await _repository.UpsertEyePresetAsync(copy);
        ActiveEyePreset = copy.Clone();

        var prof = _settings.Current.Clone();
        prof.EyePresetId = copy.Id;
        await _settings.SaveAsync(prof);

        await ReloadListsKeepingSelectionAsync();
        NotifyVisualChanged();
        StatusMessage = $"Duplicated eye preset '{copy.Name}'.";
    }

    [RelayCommand]
    public async Task RenameActiveEyePresetAsync()
    {
        if (string.IsNullOrWhiteSpace(NewPresetName))
        {
            StatusMessage = "Enter a new name first.";
            return;
        }
        ActiveEyePreset.Name = NewPresetName.Trim();
        await _repository.UpsertEyePresetAsync(ActiveEyePreset);
        NewPresetName = string.Empty;
        await ReloadListsKeepingSelectionAsync();
        StatusMessage = $"Renamed preset to '{ActiveEyePreset.Name}'.";
    }

    [RelayCommand]
    public async Task DeleteActiveEyePresetAsync()
    {
        if (ActiveEyePreset.IsBuiltIn)
        {
            StatusMessage = "Built-in eye designs cannot be deleted.";
            return;
        }
        await _repository.DeleteEyePresetAsync(ActiveEyePreset.Id);
        var fallback = BuiltInDefaults.GetDefaultEyePresets()[0];
        await SelectEyePresetAsync(fallback);
        await ReloadListsKeepingSelectionAsync();
        StatusMessage = "Deleted custom preset.";
    }

    [RelayCommand]
    public async Task RestoreDefaultsAsync()
    {
        var defEye = BuiltInDefaults.GetDefaultEyePresets()[0].Clone();
        var defMascot = BuiltInDefaults.GetDefaultMascotPresets()[0].Clone();
        await _repository.UpsertEyePresetAsync(defEye);
        await _repository.UpsertMascotPresetAsync(defMascot);

        ActiveEyePreset = defEye;
        ActiveMascotPreset = defMascot;
        PreviewExpression = MascotExpression.Neutral;
        EyesEnabled = true;

        var prof = _settings.Current.Clone();
        prof.EyePresetId = defEye.Id;
        prof.MascotPresetId = defMascot.Id;
        prof.EyesEnabled = true;
        await _settings.SaveAsync(prof);
        EyeAppearance.RestoreReferenceDefaults();

        await ReloadListsKeepingSelectionAsync();
        NotifyVisualChanged();
        StatusMessage = "Restored default eye design (Lumi) and mascot settings.";
    }

    public string ExportActivePresetJson()
        => JsonSerializer.Serialize(new
        {
            Eye = ActiveEyePreset,
            Mascot = ActiveMascotPreset,
            EyeStyleDisplayName = EyeStyleRegistry.GetDisplayName(ActiveEyePreset.Style)
        },
        new JsonSerializerOptions { WriteIndented = true });

    public async Task<bool> ImportPresetJsonAsync(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("Eye", out var eyeEl))
            {
                var eye = JsonSerializer.Deserialize<EyePreset>(eyeEl.GetRawText());
                if (eye != null)
                {
                    if (eye.Name.Equals("Vayli", StringComparison.OrdinalIgnoreCase))
                        eye.Name = "Lumi";
                    if (doc.RootElement.TryGetProperty("EyeStyleDisplayName", out var styleDispEl) &&
                        EyeStyleRegistry.TryParseStyle(styleDispEl.GetString(), out var parsedStyle))
                    {
                        eye.Style = parsedStyle;
                    }
                    eye.Id = "imported-eye-" + Guid.NewGuid().ToString("N")[..8];
                    eye.IsBuiltIn = false;
                    await _repository.UpsertEyePresetAsync(eye);
                    ActiveEyePreset = eye;
                }
            }
            if (doc.RootElement.TryGetProperty("Mascot", out var mEl))
            {
                var m = JsonSerializer.Deserialize<MascotPreset>(mEl.GetRawText());
                if (m != null)
                {
                    m.Id = "imported-mascot-" + Guid.NewGuid().ToString("N")[..8];
                    m.IsBuiltIn = false;
                    m.EyePresetId = ActiveEyePreset.Id;
                    await _repository.UpsertMascotPresetAsync(m);
                    ActiveMascotPreset = m;
                }
            }
            await SaveChangesAsync();
            StatusMessage = "Imported mascot preset.";
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Import failed: {ex.Message}";
            return false;
        }
    }

    public void NotifyVisualChanged() => ActivePresetVisualChanged?.Invoke(this, EventArgs.Empty);

    private void UpdateCardSelectionFlags(string activeId)
    {
        foreach (var card in EyeCards)
            card.IsSelected = string.Equals(card.Preset.Id, activeId, StringComparison.Ordinal);
    }

    private async Task ReloadListsKeepingSelectionAsync()
    {
        var eyes = await _repository.GetEyePresetsAsync();
        EyePresets.Clear();
        EyeCards.Clear();
        foreach (var e in eyes)
        {
            EyeStyleRegistry.NormalizePreset(e);
            EyePresets.Add(e);
            EyeCards.Add(new EyeCardItemViewModel(e, e.Id == ActiveEyePreset.Id));
        }

        var mascots = await _repository.GetMascotPresetsAsync();
        MascotPresets.Clear();
        foreach (var m in mascots) MascotPresets.Add(m);
    }
}
