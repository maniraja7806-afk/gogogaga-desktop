using System.Text.Json;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain;
using GogoGaga.Domain.Models;

namespace GogoGaga.Data.Services;

public sealed class SettingsService : ISettingsService
{
    private readonly IStorageRepository _repository;
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private CustomizationProfile _saved = new();
    private CustomizationProfile? _preview;

    public CustomizationProfile Current => _preview ?? _saved;
    public CustomizationProfile LastSaved => _saved;
    public bool HasActivePreview => _preview != null;
    public event EventHandler<CustomizationProfile>? ProfileChanged;

    public SettingsService(IStorageRepository repository)
    {
        _repository = repository;
    }

    public async Task LoadAsync()
    {
        var active = await _repository.GetActiveProfileAsync();
        if (active != null)
        {
            active.EyePresetId = EyeStyleRegistry.NormalizePresetId(active.EyePresetId);
            active.EnforceFixedCompactDimensions();
            active.EnsureMascotAppearanceInitialized();
            _saved = active;
        }
        else
        {
            _saved = new CustomizationProfile();
            _saved.EnforceFixedCompactDimensions();
            _saved.EnsureMascotAppearanceInitialized();
            await _repository.UpsertProfileAsync(_saved, setActive: true);
        }

        _preview = null;

        if (_saved.DataRetentionDays > 0)
        {
            await _repository.PurgeExpiredDataAsync(_saved.DataRetentionDays);
        }

        ProfileChanged?.Invoke(this, _saved);
    }

    public void ApplyLivePreview(CustomizationProfile profile)
    {
        _preview = profile.Clone();
        _preview.EyePresetId = EyeStyleRegistry.NormalizePresetId(_preview.EyePresetId);
        _preview.EnforceFixedCompactDimensions();
        _preview.EnsureMascotAppearanceInitialized();
        ProfileChanged?.Invoke(this, _preview);
    }

    public void CancelPreview()
    {
        if (_preview == null) return;
        _preview = null;
        ProfileChanged?.Invoke(this, _saved);
    }

    public async Task SaveAsync(CustomizationProfile profile)
    {
        _preview = null;
        _saved = profile.Clone();
        _saved.EyePresetId = EyeStyleRegistry.NormalizePresetId(_saved.EyePresetId);
        _saved.EnforceFixedCompactDimensions();
        _saved.EnsureMascotAppearanceInitialized();
        await _repository.UpsertProfileAsync(_saved, setActive: true);
        ProfileChanged?.Invoke(this, _saved);
    }

    public async Task ResetToDefaultsAsync()
    {
        var def = new CustomizationProfile { Id = _saved.Id, Name = _saved.Name };
        await SaveAsync(def);
    }

    public Task<IReadOnlyList<CustomizationProfile>> GetProfilesAsync()
        => _repository.GetAllProfilesAsync();

    public Task DeleteProfileAsync(string profileId)
        => _repository.DeleteProfileAsync(profileId);

    public string ExportProfileJson(CustomizationProfile profile)
        => JsonSerializer.Serialize(profile, JsonOpts);

    public CustomizationProfile? ImportProfileJson(string json)
    {
        try
        {
            var imported = JsonSerializer.Deserialize<CustomizationProfile>(json, JsonOpts);
            if (imported != null)
                imported.EyePresetId = EyeStyleRegistry.NormalizePresetId(imported.EyePresetId);
            return imported;
        }
        catch
        {
            return null;
        }
    }
}
