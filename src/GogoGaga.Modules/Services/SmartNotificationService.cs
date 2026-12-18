using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Modules.Services;

public sealed class SmartNotificationService : INotificationService
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly IActivityBus _activityBus;

    public event EventHandler<NotificationRecord>? NotificationAdded;

    public SmartNotificationService(IStorageRepository repository, ISettingsService settings, IActivityBus activityBus)
    {
        _repository = repository;
        _settings = settings;
        _activityBus = activityBus;
    }

    public Task<IReadOnlyList<NotificationRecord>> GetHistoryAsync(int limit = 100)
        => _repository.GetNotificationsAsync(limit);

    public async Task PushAsync(string title, string message, NotificationCategory category = NotificationCategory.System)
        => await PushDetailedAsync("GogoGaga", title, message, category, isPriority: false);

    public async Task PushDetailedAsync(
        string sourceApp,
        string title,
        string message,
        NotificationCategory category = NotificationCategory.System,
        bool isPriority = false)
    {
        var p = _settings.Current;
        if (!p.NotificationsEnabled) return;

        // Respect Do Not Disturb unless priority notification
        if (p.DoNotDisturb && !isPriority) return;

        var record = new NotificationRecord
        {
            SourceApp = string.IsNullOrWhiteSpace(sourceApp) ? "GogoGaga" : sourceApp,
            Title = title,
            Message = message,
            Category = category,
            IsPriority = isPriority,
            IsRead = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _repository.AddNotificationAsync(record);
        await _repository.AddActivityAsync(new ActivityLogEntry
        {
            Area = category.ToString(),
            Description = $"[{record.SourceApp}] {title}: {message}"
        });

        PlaySound(p.NotificationSoundName);
        NotificationAdded?.Invoke(this, record);
        _activityBus.Publish(new AppActivityEvent(
            category.ToString(),
            title,
            isPriority ? MascotExpression.Surprised : MascotExpression.NotificationReaction,
            2600));
    }

    private static void PlaySound(string soundName)
    {
        try
        {
            switch (soundName)
            {
                case "None": break;
                case "Exclamation": System.Media.SystemSounds.Exclamation.Play(); break;
                case "Beep": System.Media.SystemSounds.Beep.Play(); break;
                default: System.Media.SystemSounds.Asterisk.Play(); break;
            }
        }
        catch { }
    }

    public Task MarkAllReadAsync() => _repository.MarkNotificationsReadAsync();
    public Task MarkReadAsync(string id) => _repository.MarkNotificationReadAsync(id);
    public Task DeleteAsync(string id) => _repository.DeleteNotificationAsync(id);
    public Task ClearAsync() => _repository.ClearNotificationsAsync();
}

public sealed partial class NotificationsCenterViewModel : ObservableObject
{
    private readonly SmartNotificationService _service;
    private readonly ISettingsService _settings;
    private List<NotificationRecord> _all = new();

    public ObservableCollection<NotificationRecord> FilteredNotifications { get; } = new();
    public IReadOnlyList<string> CategoryFilters { get; } = ["All", "Unread", "Priority", "System", "Applications", "Reminders", "Downloads", "FileTransfer", "Battery", "Performance", "Calendar", "Timer", "Task"];
    public IReadOnlyList<string> SoundOptions { get; } = ["SystemAsterisk", "Exclamation", "Beep", "None"];

    [ObservableProperty] private string _selectedFilter = "All";
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private bool _doNotDisturb;
    [ObservableProperty] private string _selectedSound = "SystemAsterisk";
    [ObservableProperty] private int _unreadCount;

    public NotificationsCenterViewModel(SmartNotificationService service, ISettingsService settings)
    {
        _service = service;
        _settings = settings;
        _service.NotificationAdded += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(LoadAsync);
    }

    partial void OnSelectedFilterChanged(string value) => ApplyFilter();
    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    partial void OnDoNotDisturbChanged(bool value)
    {
        if (_settings.Current.DoNotDisturb == value) return;
        var p = _settings.Current.Clone();
        p.DoNotDisturb = value;
        _ = _settings.SaveAsync(p);
    }

    partial void OnSelectedSoundChanged(string value)
    {
        if (_settings.Current.NotificationSoundName == value) return;
        var p = _settings.Current.Clone();
        p.NotificationSoundName = value;
        _ = _settings.SaveAsync(p);
    }

    public async Task LoadAsync()
    {
        DoNotDisturb = _settings.Current.DoNotDisturb;
        SelectedSound = _settings.Current.NotificationSoundName;
        _all = (await _service.GetHistoryAsync(150)).ToList();
        UnreadCount = _all.Count(n => !n.IsRead);
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        FilteredNotifications.Clear();
        var q = SearchQuery?.Trim() ?? string.Empty;

        foreach (var n in _all)
        {
            bool catOk = SelectedFilter switch
            {
                "All" => true,
                "Unread" => !n.IsRead,
                "Priority" => n.IsPriority,
                "Applications" => !string.Equals(n.SourceApp, "GogoGaga", StringComparison.OrdinalIgnoreCase),
                _ => string.Equals(n.Category.ToString(), SelectedFilter, StringComparison.OrdinalIgnoreCase)
            };
            if (!catOk) continue;

            if (!string.IsNullOrEmpty(q) &&
                !n.Title.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !n.Message.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !n.SourceApp.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;

            FilteredNotifications.Add(n);
        }
    }

    [RelayCommand] public async Task MarkAllReadAsync() { await _service.MarkAllReadAsync(); await LoadAsync(); }
    [RelayCommand] public async Task MarkReadAsync(NotificationRecord? rec) { if (rec != null) { await _service.MarkReadAsync(rec.Id); await LoadAsync(); } }
    [RelayCommand] public async Task DeleteItemAsync(NotificationRecord? rec) { if (rec != null) { await _service.DeleteAsync(rec.Id); await LoadAsync(); } }
    [RelayCommand] public async Task ClearAllAsync() { await _service.ClearAsync(); await LoadAsync(); }
    [RelayCommand] public async Task SendTestNotificationAsync()
        => await _service.PushDetailedAsync("GogoGaga", "Notification Check", "Smart Notification Center is active.", NotificationCategory.System, isPriority: true);
}
