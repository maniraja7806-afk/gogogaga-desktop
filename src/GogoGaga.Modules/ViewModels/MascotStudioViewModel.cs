using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Data.Seed;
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

    [ObservableProperty] private EyePreset _activeEyePreset = new();
    [ObservableProperty] private MascotPreset _activeMascotPreset = new();
    [ObservableProperty] private MascotExpression _previewExpression = MascotExpression.Neutral;
    [ObservableProperty] private MascotPersonality _selectedPersonality = MascotPersonality.Curious;
    [ObservableProperty] private bool _eyesEnabled = true;
    [ObservableProperty] private string _newPresetName = string.Empty;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public event EventHandler? ActivePresetVisualChanged;

    public MascotStudioViewModel(IStorageRepository repository, ISettingsService settings, IActivityBus activityBus)
    {
        _repository = repository;
        _settings = settings;
        _activityBus = activityBus;
    }

    public async Task LoadAsync()
    {
        EyesEnabled = _settings.Current.EyesEnabled;

        var eyes = await _repository.GetEyePresetsAsync();
        EyePresets.Clear();
        EyeCards.Clear();
        foreach (var e in eyes)
        {
            EyePresets.Add(e);
            EyeCards.Add(new EyeCardItemViewModel(e, e.Id == _settings.Current.EyePresetId));
        }

        var mascots = await _repository.GetMascotPresetsAsync();
        MascotPresets.Clear();
        foreach (var m in mascots) MascotPresets.Add(m);

        var selectedEye = EyePresets.FirstOrDefault(e => e.Id == _settings.Current.EyePresetId)
            ?? EyePresets.FirstOrDefault() ?? new EyePreset();
        var selectedMascot = MascotPresets.FirstOrDefault(m => m.Id == _settings.Current.MascotPresetId)
            ?? MascotPresets.FirstOrDefault() ?? new MascotPreset();

        ActiveEyePreset = selectedEye.Clone();
        ActiveMascotPreset = selectedMascot.Clone();
        PreviewExpression = ActiveMascotPreset.DefaultExpression;
        SelectedPersonality = _settings.Current.MascotPersonality;
        UpdateCardSelectionFlags(ActiveEyePreset.Id);
        NotifyVisualChanged();
    }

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

        await ReloadListsKeepingSelectionAsync();
        NotifyVisualChanged();
        StatusMessage = "Restored default eye design (Vayli) and mascot settings.";
    }

    public string ExportActivePresetJson()
        => JsonSerializer.Serialize(new { Eye = ActiveEyePreset, Mascot = ActiveMascotPreset },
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
            EyePresets.Add(e);
            EyeCards.Add(new EyeCardItemViewModel(e, e.Id == ActiveEyePreset.Id));
        }

        var mascots = await _repository.GetMascotPresetsAsync();
        MascotPresets.Clear();
        foreach (var m in mascots) MascotPresets.Add(m);
    }
}
