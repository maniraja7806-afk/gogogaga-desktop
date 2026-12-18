using System.Text.Json;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Models;

namespace GogoGaga.Data.Services;

public sealed class SettingsService : ISettingsService
{
    private readonly IStorageRepository _repository;
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public CustomizationProfile Current { get; private set; } = new();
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
            Current = active;
        }
        else
        {
            Current = new CustomizationProfile();
            await _repository.UpsertProfileAsync(Current, setActive: true);
        }

        if (Current.DataRetentionDays > 0)
        {
            await _repository.PurgeExpiredDataAsync(Current.DataRetentionDays);
        }

        ProfileChanged?.Invoke(this, Current);
    }

    public async Task SaveAsync(CustomizationProfile profile)
    {
        Current = profile.Clone();
        await _repository.UpsertProfileAsync(Current, setActive: true);
        ProfileChanged?.Invoke(this, Current);
    }

    public async Task ResetToDefaultsAsync()
    {
        var def = new CustomizationProfile { Id = Current.Id, Name = Current.Name };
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
            return JsonSerializer.Deserialize<CustomizationProfile>(json, JsonOpts);
        }
        catch
        {
            return null;
        }
    }
}
