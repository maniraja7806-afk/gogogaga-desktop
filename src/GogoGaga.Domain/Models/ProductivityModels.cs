using GogoGaga.Domain.Enums;

namespace GogoGaga.Domain.Models;

public sealed class ClipboardEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ClipboardEntryType EntryType { get; set; } = ClipboardEntryType.Text;
    public string Content { get; set; } = string.Empty;
    public string PreviewText { get; set; } = string.Empty;
    public string? ImagePath { get; set; }
    public string Category { get; set; } = "General";
    public bool IsPinned { get; set; }
    public string ContentHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class NoteItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "Untitled Note";
    public string Content { get; set; } = string.Empty;
    public bool IsChecklist { get; set; }
    public string ChecklistJson { get; set; } = "[]";
    public string Category { get; set; } = "Personal";
    public string ColorHex { get; set; } = "#1E293B";
    public bool IsPinned { get; set; }
    public DateTime? ReminderAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ChecklistRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = string.Empty;
    public bool IsChecked { get; set; }
}

public sealed class BookmarkItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Folder { get; set; } = "General";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class SearchEngineItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string UrlTemplate { get; set; } = string.Empty;
    public string Keyword { get; set; } = string.Empty;
    public bool IsBuiltIn { get; set; }
}

public sealed class FileShelfItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string CollectionName { get; set; } = "Default";
    public FileExpirationPolicy ExpirationPolicy { get; set; } = FileExpirationPolicy.Never;
    public DateTime? ExpiresAtUtc { get; set; }
    public bool IsMissing { get; set; }
    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class CalendarEventItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime StartTimeLocal { get; set; } = DateTime.Now;
    public DateTime EndTimeLocal { get; set; } = DateTime.Now.AddHours(1);
    public ReminderRecurrence Recurrence { get; set; } = ReminderRecurrence.None;
    public int ReminderMinutesBefore { get; set; } = 10;
    public bool ReminderFired { get; set; }
    public string CategoryColorHex { get; set; } = "#6366F1";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class NotificationRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string SourceApp { get; set; } = "GogoGaga";
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationCategory Category { get; set; } = NotificationCategory.System;
    public bool IsPriority { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AppShortcutItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public string WorkingDirectory { get; set; } = string.Empty;
    public string Category { get; set; } = "Apps";
    public bool IsFavorite { get; set; }
    public int LaunchCount { get; set; }
    public DateTime? LastLaunchedAtUtc { get; set; }
}

public sealed class MusicTrackItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FilePath { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = "Unknown Artist";
    public string Album { get; set; } = "Unknown Album";
    public TimeSpan Duration { get; set; }
    public byte[]? AlbumArtBytes { get; set; }
}

public sealed class MusicPlaylist
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "My Playlist";
    public List<string> TrackPaths { get; set; } = new();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ConversionHistoryItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Category { get; set; } = string.Empty;
    public string FromUnit { get; set; } = string.Empty;
    public string ToUnit { get; set; } = string.Empty;
    public double InputValue { get; set; }
    public double OutputValue { get; set; }
    public bool IsLiveRate { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class CachedExchangeRates
{
    public string BaseCurrency { get; set; } = "USD";
    public Dictionary<string, double> Rates { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public DateTime FetchedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsLive { get; set; }
}

public sealed class WeatherSnapshot
{
    public string LocationName { get; set; } = "Bengaluru";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double TemperatureC { get; set; }
    public double ApparentTemperatureC { get; set; }
    public double HumidityPercent { get; set; }
    public double WindSpeedKmh { get; set; }
    public double UvIndex { get; set; }
    public int WeatherCode { get; set; }
    public string ConditionLabel { get; set; } = "Clear";
    public bool IsCached { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public List<WeatherHourlyPoint> Hourly { get; set; } = new();
    public List<WeatherDailyPoint> Daily { get; set; } = new();
}

public sealed class WeatherHourlyPoint
{
    public DateTime TimeLocal { get; set; }
    public double TemperatureC { get; set; }
    public int WeatherCode { get; set; }
    public string Condition { get; set; } = string.Empty;
}

public sealed class WeatherDailyPoint
{
    public DateTime DateLocal { get; set; }
    public double MinTempC { get; set; }
    public double MaxTempC { get; set; }
    public int WeatherCode { get; set; }
    public string Condition { get; set; } = string.Empty;
}

public sealed class TimerSessionRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Mode { get; set; } = "Pomodoro";
    public string Label { get; set; } = "Focus Session";
    public int DurationSeconds { get; set; }
    public bool Completed { get; set; }
    public DateTime CompletedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class TransferRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public TransferDirection Direction { get; set; }
    public TransferStatus Status { get; set; }
    public string PeerInfo { get; set; } = string.Empty;
    public string LocalPath { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class WorldClockCity
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string DisplayName { get; set; } = string.Empty;
    public string TimeZoneId { get; set; } = TimeZoneInfo.Utc.Id;
}

public sealed class ActivityLogEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Area { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed record HistoryGraphPoint(DateTime TimestampLocal, double Value, string Label);

public sealed class FocusAppUsageRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string DateKey { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public string AppName { get; set; } = string.Empty;
    public AppUsageCategory Category { get; set; } = AppUsageCategory.Neutral;
    public int TotalSeconds { get; set; }
    public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
}

public sealed class PairedDeviceRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string DeviceName { get; set; } = "Mobile Device";
    public string TokenHash { get; set; } = string.Empty;
    public bool AllowClipboardSync { get; set; }
    public DateTime PairedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; } = DateTime.UtcNow.AddDays(7);
}

public sealed class BackupHistoryItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FilePath { get; set; } = string.Empty;
    public string Scope { get; set; } = "Full";
    public long FileSizeBytes { get; set; }
    public bool Verified { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class MiniWidgetConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public MiniWidgetType WidgetType { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }
    public string SizeMode { get; set; } = "Compact"; // Compact or Expanded
}
