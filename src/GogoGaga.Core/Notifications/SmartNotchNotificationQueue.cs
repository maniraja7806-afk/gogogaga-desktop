using GogoGaga.Domain.Enums;

namespace GogoGaga.Core.Notifications;

public sealed record NotchNotificationItem(
    string Text,
    NotificationCategory Category,
    DateTimeOffset CreatedAtUtc,
    double DurationSeconds);

/// <summary>
/// FIFO priority queue for temporary notch notifications so multiple incoming alerts
/// transition smoothly in sequence without overlapping or flickering back to eyes in between.
/// </summary>
public sealed class SmartNotchNotificationQueue
{
    public const int MaxQueueSize = 12;

    private readonly Queue<NotchNotificationItem> _pending = new();
    private readonly Func<DateTimeOffset> _clock;
    private NotchNotificationItem? _active;
    private DateTimeOffset _activeExpiresAtUtc;

    public SmartNotchNotificationQueue(Func<DateTimeOffset>? clock = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public NotchNotificationItem? Current => _active;
    public int PendingCount => _pending.Count;
    public bool IsShowingNotification => _active is not null;

    /// <summary>
    /// Raised when a notification should be displayed on the notch.
    /// The boolean argument indicates whether another notification was already visible (swap)
    /// or the notch was previously idle showing eyes (enter from eyes).
    /// </summary>
    public event EventHandler<(NotchNotificationItem Item, bool ReplacedPrevious)>? NotificationActivated;

    /// <summary>
    /// Raised when the active notification expires and no queued notifications remain.
    /// </summary>
    public event EventHandler? RestoreEyesRequested;

    public void Enqueue(string text, NotificationCategory category, double durationSeconds = 2.0)
    {
        string normalized = string.IsNullOrWhiteSpace(text) ? "Notification" : text.Trim();
        double clampedDuration = Math.Clamp(durationSeconds, 0.5, 15.0);
        DateTimeOffset now = _clock();

        // Deduplicate immediate back-to-back identical alerts (e.g. duplicate volume/clipboard bursts).
        if (_active is not null && string.Equals(_active.Text, normalized, StringComparison.Ordinal))
        {
            _activeExpiresAtUtc = now.AddSeconds(clampedDuration);
            return;
        }

        if (_pending.Count > 0 && string.Equals(_pending.Last().Text, normalized, StringComparison.Ordinal))
        {
            return;
        }

        var item = new NotchNotificationItem(normalized, category, now, clampedDuration);

        if (_active is null)
        {
            Activate(item, replacedPrevious: false);
            return;
        }

        while (_pending.Count >= MaxQueueSize)
        {
            _pending.Dequeue();
        }

        _pending.Enqueue(item);
    }

    public void Tick()
    {
        if (_active is null)
        {
            return;
        }

        DateTimeOffset now = _clock();
        if (now < _activeExpiresAtUtc)
        {
            return;
        }

        if (_pending.Count > 0)
        {
            NotchNotificationItem next = _pending.Dequeue();
            Activate(next, replacedPrevious: true);
        }
        else
        {
            _active = null;
            _activeExpiresAtUtc = DateTimeOffset.MinValue;
            RestoreEyesRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Clear()
    {
        bool wasActive = _active is not null;
        _pending.Clear();
        _active = null;
        _activeExpiresAtUtc = DateTimeOffset.MinValue;
        if (wasActive)
        {
            RestoreEyesRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Activate(NotchNotificationItem item, bool replacedPrevious)
    {
        _active = item;
        _activeExpiresAtUtc = _clock().AddSeconds(item.DurationSeconds);
        NotificationActivated?.Invoke(this, (item, replacedPrevious));
    }
}
