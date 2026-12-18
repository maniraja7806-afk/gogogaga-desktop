using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Modules.Services;

public sealed class NotificationService : INotificationService
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly IActivityBus _activityBus;

    public event EventHandler<NotificationRecord>? NotificationAdded;

    public NotificationService(IStorageRepository repository, ISettingsService settings, IActivityBus activityBus)
    {
        _repository = repository;
        _settings = settings;
        _activityBus = activityBus;
    }

    public Task<IReadOnlyList<NotificationRecord>> GetHistoryAsync(int limit = 100)
        => _repository.GetNotificationsAsync(limit);

    public async Task PushAsync(string title, string message, NotificationCategory category = NotificationCategory.System)
    {
        if (!_settings.Current.NotificationsEnabled) return;

        var record = new NotificationRecord
        {
            Title = title,
            Message = message,
            Category = category,
            IsRead = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _repository.AddNotificationAsync(record);
        await _repository.AddActivityAsync(new ActivityLogEntry
        {
            Area = category.ToString(),
            Description = $"{title}: {message}"
        });

        NotificationAdded?.Invoke(this, record);
        _activityBus.Publish(new AppActivityEvent(category.ToString(), title, MascotExpression.NotificationReaction, 2600));
    }

    public Task MarkAllReadAsync() => _repository.MarkNotificationsReadAsync();
    public Task ClearAsync() => _repository.ClearNotificationsAsync();
}
