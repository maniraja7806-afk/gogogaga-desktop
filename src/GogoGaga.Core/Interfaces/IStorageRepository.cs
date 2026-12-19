using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Core.Interfaces;

public interface ISettingsService
{
    CustomizationProfile Current { get; }
    CustomizationProfile LastSaved => Current;
    bool HasActivePreview => false;
    event EventHandler<CustomizationProfile>? ProfileChanged;
    Task LoadAsync();
    Task SaveAsync(CustomizationProfile profile);
    void ApplyLivePreview(CustomizationProfile profile) { }
    void CancelPreview() { }
    Task ResetToDefaultsAsync();
    Task<IReadOnlyList<CustomizationProfile>> GetProfilesAsync();
    Task DeleteProfileAsync(string profileId);
    string ExportProfileJson(CustomizationProfile profile);
    CustomizationProfile? ImportProfileJson(string json);
}

public interface INotificationService
{
    event EventHandler<NotificationRecord>? NotificationAdded;
    Task<IReadOnlyList<NotificationRecord>> GetHistoryAsync(int limit = 100);
    Task PushAsync(string title, string message, NotificationCategory category = NotificationCategory.System);
    Task MarkAllReadAsync();
    Task ClearAsync();
}

public interface IStorageRepository
{
    Task InitializeAsync();
    Task BackupDatabaseAsync(string destinationPath);
    Task RestoreDatabaseAsync(string sourcePath);
    Task PurgeExpiredDataAsync(int retentionDays);

    // Settings & Profiles
    Task<CustomizationProfile?> GetActiveProfileAsync();
    Task<IReadOnlyList<CustomizationProfile>> GetAllProfilesAsync();
    Task UpsertProfileAsync(CustomizationProfile profile, bool setActive = true);
    Task DeleteProfileAsync(string id);

    // Eye & Mascot Presets
    Task<IReadOnlyList<EyePreset>> GetEyePresetsAsync();
    Task UpsertEyePresetAsync(EyePreset preset);
    Task DeleteEyePresetAsync(string id);
    Task<IReadOnlyList<MascotPreset>> GetMascotPresetsAsync();
    Task UpsertMascotPresetAsync(MascotPreset preset);
    Task DeleteMascotPresetAsync(string id);

    // Clipboard
    Task<IReadOnlyList<ClipboardEntry>> GetClipboardEntriesAsync(int limit = 150);
    Task UpsertClipboardEntryAsync(ClipboardEntry entry);
    Task DeleteClipboardEntryAsync(string id);
    Task ClearClipboardAsync(bool keepPinned = true);

    // Notes
    Task<IReadOnlyList<NoteItem>> GetNotesAsync();
    Task UpsertNoteAsync(NoteItem note);
    Task DeleteNoteAsync(string id);

    // Bookmarks & Search Engines
    Task<IReadOnlyList<BookmarkItem>> GetBookmarksAsync();
    Task UpsertBookmarkAsync(BookmarkItem bookmark);
    Task DeleteBookmarkAsync(string id);
    Task<IReadOnlyList<SearchEngineItem>> GetSearchEnginesAsync();
    Task UpsertSearchEngineAsync(SearchEngineItem engine);
    Task DeleteSearchEngineAsync(string id);

    // File Shelf
    Task<IReadOnlyList<FileShelfItem>> GetFileShelfItemsAsync();
    Task UpsertFileShelfItemAsync(FileShelfItem item);
    Task DeleteFileShelfItemAsync(string id);
    Task ClearFileShelfAsync();

    // Calendar & Reminders
    Task<IReadOnlyList<CalendarEventItem>> GetCalendarEventsAsync();
    Task UpsertCalendarEventAsync(CalendarEventItem item);
    Task DeleteCalendarEventAsync(string id);

    // Notifications
    Task<IReadOnlyList<NotificationRecord>> GetNotificationsAsync(int limit = 100);
    Task AddNotificationAsync(NotificationRecord record);
    Task MarkNotificationsReadAsync();
    Task ClearNotificationsAsync();

    // Shortcuts & Recent Apps
    Task<IReadOnlyList<AppShortcutItem>> GetAppShortcutsAsync();
    Task UpsertAppShortcutAsync(AppShortcutItem shortcut);
    Task DeleteAppShortcutAsync(string id);

    // Music Playlists
    Task<IReadOnlyList<MusicPlaylist>> GetPlaylistsAsync();
    Task UpsertPlaylistAsync(MusicPlaylist playlist);
    Task DeletePlaylistAsync(string id);

    // Weather & Currency Cache
    Task<WeatherSnapshot?> GetCachedWeatherAsync(string locationKey);
    Task SaveCachedWeatherAsync(string locationKey, WeatherSnapshot snapshot);
    Task<CachedExchangeRates?> GetCachedExchangeRatesAsync();
    Task SaveCachedExchangeRatesAsync(CachedExchangeRates rates);

    // Conversions, Timers, Transfers, World Clock, Activities
    Task<IReadOnlyList<ConversionHistoryItem>> GetConversionHistoryAsync(int limit = 50);
    Task AddConversionHistoryAsync(ConversionHistoryItem item);
    Task ClearConversionHistoryAsync();

    Task<IReadOnlyList<TimerSessionRecord>> GetTimerSessionsAsync(int limit = 50);
    Task AddTimerSessionAsync(TimerSessionRecord session);

    Task<IReadOnlyList<TransferRecord>> GetTransferHistoryAsync(int limit = 100);
    Task AddTransferRecordAsync(TransferRecord record);

    Task<IReadOnlyList<WorldClockCity>> GetWorldClockCitiesAsync();
    Task UpsertWorldClockCityAsync(WorldClockCity city);
    Task DeleteWorldClockCityAsync(string id);

    Task<IReadOnlyList<ActivityLogEntry>> GetRecentActivitiesAsync(int limit = 50);
    Task AddActivityAsync(ActivityLogEntry entry);

    // Generic key-value setting
    Task<string?> GetSettingAsync(string key);
    Task SetSettingAsync(string key, string value);

    // Focus Radar
    Task<IReadOnlyList<FocusAppUsageRecord>> GetFocusAppUsageAsync(string? dateKey = null);
    Task<IReadOnlyList<FocusAppUsageRecord>> GetFocusAppUsageRangeAsync(string fromDateKey, string toDateKey);
    Task IncrementFocusAppUsageAsync(string dateKey, string appName, int deltaSeconds, AppUsageCategory defaultCategory = AppUsageCategory.Neutral);
    Task SetFocusAppCategoryAsync(string appName, AppUsageCategory category);

    // File Shelf 2.0 metadata
    Task UpdateFileShelfMetadataAsync(string itemId, string collectionName, FileExpirationPolicy policy, DateTime? expiresAtUtc);

    // Notifications (Delete individual + Priority)
    Task DeleteNotificationAsync(string id);
    Task MarkNotificationReadAsync(string id);

    // Paired Devices (Cross-Device Clipboard & Drop)
    Task<IReadOnlyList<PairedDeviceRecord>> GetPairedDevicesAsync();
    Task UpsertPairedDeviceAsync(PairedDeviceRecord device);
    Task DeletePairedDeviceAsync(string id);

    // Desktop Search Exclusions
    Task<IReadOnlyList<string>> GetSearchExcludedFoldersAsync();
    Task AddSearchExcludedFolderAsync(string folderPath);
    Task RemoveSearchExcludedFolderAsync(string folderPath);

    // Backup History
    Task<IReadOnlyList<BackupHistoryItem>> GetBackupHistoryAsync(int limit = 30);
    Task AddBackupHistoryAsync(BackupHistoryItem item);

    // Mini Widgets
    Task<IReadOnlyList<MiniWidgetConfig>> GetMiniWidgetsAsync();
    Task SaveMiniWidgetsAsync(IEnumerable<MiniWidgetConfig> widgets);

    // Per-Monitor Positioning Persistence
    Task<IReadOnlyList<MonitorPositionRecord>> GetMonitorPositionsAsync();
    Task UpsertMonitorPositionAsync(MonitorPositionRecord position);

    // Custom Message Banners
    Task<IReadOnlyList<CustomBannerItem>> GetCustomBannersAsync();
    Task UpsertCustomBannerAsync(CustomBannerItem banner);
    Task DeleteCustomBannerAsync(string id);

    // Module Manager Configurations
    Task<IReadOnlyList<ModuleConfigItem>> GetModuleConfigsAsync();
    Task SaveModuleConfigsAsync(IEnumerable<ModuleConfigItem> modules);

    // Screen Time Daily Totals (Active vs Idle)
    Task<ScreenTimeDailySummary?> GetScreenTimeDailyAsync(string dateKey);
    Task<IReadOnlyList<ScreenTimeDailySummary>> GetScreenTimeRangeAsync(string fromDateKey, string toDateKey);
    Task IncrementScreenTimeDailyAsync(string dateKey, int activeDeltaSeconds, int idleDeltaSeconds);

    // Website Analytics & Revenue Ledger
    Task<IReadOnlyList<AnalyticsLedgerEntry>> GetAnalyticsEntriesAsync(string? kind = null, int limit = 100);
    Task UpsertAnalyticsEntryAsync(AnalyticsLedgerEntry entry);
    Task DeleteAnalyticsEntryAsync(string id);
}
