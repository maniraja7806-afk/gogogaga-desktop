using System.Collections.ObjectModel;
using System.Timers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Modules.Services;

public sealed class ProfileManagementService : IDisposable
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly System.Timers.Timer _scheduleTimer;
    private string _lastAutoSwitchedKey = string.Empty;

    public ProfileManagementService(IStorageRepository repository, ISettingsService settings)
    {
        _repository = repository;
        _settings = settings;
        _scheduleTimer = new System.Timers.Timer(60000);
        _scheduleTimer.Elapsed += async (_, _) => await EvaluateScheduleAsync();
        _scheduleTimer.Start();
    }

    public async Task<IReadOnlyList<CustomizationProfile>> GetAllProfilesAsync()
        => await _repository.GetAllProfilesAsync();

    public async Task ActivateProfileAsync(CustomizationProfile profile)
    {
        await _repository.UpsertProfileAsync(profile, setActive: true);
        await _settings.SaveAsync(profile.Clone());
    }

    public async Task<CustomizationProfile> CreateProfileAsync(string name)
    {
        var copy = _settings.Current.Clone();
        copy.Id = "profile-" + Guid.NewGuid().ToString("N")[..8];
        copy.Name = string.IsNullOrWhiteSpace(name) ? "Custom Profile" : name.Trim();
        await _repository.UpsertProfileAsync(copy, setActive: false);
        return copy;
    }

    public async Task<CustomizationProfile> DuplicateProfileAsync(CustomizationProfile source)
    {
        var copy = source.Clone();
        copy.Id = "profile-" + Guid.NewGuid().ToString("N")[..8];
        copy.Name = source.Name + " Copy";
        await _repository.UpsertProfileAsync(copy, setActive: false);
        return copy;
    }

    public async Task RenameProfileAsync(CustomizationProfile profile, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return;
        profile.Name = newName.Trim();
        await _repository.UpsertProfileAsync(profile, setActive: profile.Id == _settings.Current.Id);
        if (profile.Id == _settings.Current.Id)
            await _settings.SaveAsync(profile.Clone());
    }

    public async Task DeleteProfileAsync(CustomizationProfile profile)
    {
        if (profile.Id == "default") return;
        await _repository.DeleteProfileAsync(profile.Id);
        if (_settings.Current.Id == profile.Id)
        {
            var all = await _repository.GetAllProfilesAsync();
            var fallback = all.FirstOrDefault();
            if (fallback != null) await ActivateProfileAsync(fallback);
        }
    }

    private async Task EvaluateScheduleAsync()
    {
        if (!_settings.Current.ScheduledProfileSwitchingEnabled) return;

        var hour = DateTime.Now.Hour;
        string targetId = hour switch
        {
            >= 9 and < 17 => "profile-work",
            >= 17 and < 20 => "profile-study",
            >= 20 => "profile-relax",
            _ => "default"
        };

        var slotKey = $"{DateTime.Today:yyyyMMdd}-{targetId}";
        if (_lastAutoSwitchedKey == slotKey || _settings.Current.Id == targetId) return;

        var all = await _repository.GetAllProfilesAsync();
        var match = all.FirstOrDefault(p => p.Id == targetId);
        if (match != null)
        {
            _lastAutoSwitchedKey = slotKey;
            await ActivateProfileAsync(match);
        }
    }

    public void Dispose() => _scheduleTimer.Dispose();
}

public sealed partial class ProfilesViewModel : ObservableObject
{
    private readonly ProfileManagementService _service;
    private readonly ISettingsService _settings;

    public ObservableCollection<CustomizationProfile> Profiles { get; } = new();
    public IReadOnlyList<NotchVisualStyle> NotchStyles { get; } = Enum.GetValues<NotchVisualStyle>();
    public IReadOnlyList<NotchVisibilityMode> VisibilityModes { get; } = Enum.GetValues<NotchVisibilityMode>();

    [ObservableProperty] private CustomizationProfile? _selectedProfile;
    [ObservableProperty] private string _newProfileName = string.Empty;
    [ObservableProperty] private string _renameInput = string.Empty;
    [ObservableProperty] private bool _scheduledSwitchingEnabled;
    [ObservableProperty] private string _activeProfileId = "default";
    [ObservableProperty] private string _statusMessage = "Switch instantly between Study, Gaming, Work, Relax, Presentation, or custom profiles.";

    public ProfilesViewModel(ProfileManagementService service, ISettingsService settings)
    {
        _service = service;
        _settings = settings;
    }

    partial void OnSelectedProfileChanged(CustomizationProfile? value)
    {
        if (value != null) RenameInput = value.Name;
    }

    partial void OnScheduledSwitchingEnabledChanged(bool value)
    {
        if (_settings.Current.ScheduledProfileSwitchingEnabled == value) return;
        var p = _settings.Current.Clone();
        p.ScheduledProfileSwitchingEnabled = value;
        _ = _settings.SaveAsync(p);
    }

    public async Task LoadAsync()
    {
        ActiveProfileId = _settings.Current.Id;
        ScheduledSwitchingEnabled = _settings.Current.ScheduledProfileSwitchingEnabled;

        var prevId = SelectedProfile?.Id ?? ActiveProfileId;
        Profiles.Clear();
        var list = await _service.GetAllProfilesAsync();
        foreach (var p in list) Profiles.Add(p);

        SelectedProfile = Profiles.FirstOrDefault(p => p.Id == prevId) ?? Profiles.FirstOrDefault();
    }

    [RelayCommand]
    public async Task ActivateSelectedAsync(CustomizationProfile? target)
    {
        var prof = target ?? SelectedProfile;
        if (prof == null) return;
        await _service.ActivateProfileAsync(prof);
        ActiveProfileId = prof.Id;
        StatusMessage = $"Activated profile '{prof.Name}'.";
        await LoadAsync();
    }

    [RelayCommand]
    public async Task CreateAsync()
    {
        var created = await _service.CreateProfileAsync(NewProfileName);
        NewProfileName = string.Empty;
        StatusMessage = $"Created profile '{created.Name}'.";
        await LoadAsync();
        SelectedProfile = Profiles.FirstOrDefault(p => p.Id == created.Id);
    }

    [RelayCommand]
    public async Task DuplicateSelectedAsync()
    {
        if (SelectedProfile == null) return;
        var dup = await _service.DuplicateProfileAsync(SelectedProfile);
        StatusMessage = $"Duplicated '{SelectedProfile.Name}' as '{dup.Name}'.";
        await LoadAsync();
        SelectedProfile = Profiles.FirstOrDefault(p => p.Id == dup.Id);
    }

    [RelayCommand]
    public async Task RenameSelectedAsync()
    {
        if (SelectedProfile == null || string.IsNullOrWhiteSpace(RenameInput)) return;
        await _service.RenameProfileAsync(SelectedProfile, RenameInput);
        StatusMessage = $"Renamed profile to '{RenameInput.Trim()}'.";
        await LoadAsync();
    }

    [RelayCommand]
    public async Task SaveSelectedTweaksAsync()
    {
        if (SelectedProfile == null) return;
        bool isActive = SelectedProfile.Id == _settings.Current.Id;
        await _service.ActivateProfileAsync(SelectedProfile);
        StatusMessage = isActive
            ? $"Updated & applied '{SelectedProfile.Name}'."
            : $"Saved & activated '{SelectedProfile.Name}'.";
        await LoadAsync();
    }

    [RelayCommand]
    public async Task DeleteSelectedAsync()
    {
        if (SelectedProfile == null || SelectedProfile.Id == "default")
        {
            StatusMessage = "Default profile cannot be deleted.";
            return;
        }
        var name = SelectedProfile.Name;
        await _service.DeleteProfileAsync(SelectedProfile);
        StatusMessage = $"Deleted '{name}'.";
        await LoadAsync();
    }
}
