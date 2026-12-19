using System.Windows;
using GogoGaga.Core.Events;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Mascot.Engine;
using GogoGaga.Mascot.Physics;
using GogoGaga.Modules.Services;
using GogoGaga.Windows.Interop;
using Xunit;

namespace GogoGaga.UnitTests;

public sealed class PositioningAndNaturalEyeTests
{
    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(25.0, 382.5)]
    [InlineData(50.0, 765.0)]
    [InlineData(75.0, 1147.5)]
    [InlineData(100.0, 1530.0)]
    [InlineData(37.5, 573.75)]
    public void HorizontalPosition_Percent_Maps_Accurately_Across_Usable_Range(double percent, double expectedVisibleLeft)
    {
        // 1920 DIP screen, 390 DIP visible island -> usable span = 1530 DIP
        double actual = IslandPositioningService.ComputeVisibleLeftFromPercent(percent, 0, 1920, 390);
        Assert.Equal(expectedVisibleLeft, actual, 2);

        double roundTrip = IslandPositioningService.ComputePercentFromVisibleLeft(actual, 0, 1920, 390);
        Assert.Equal(percent, roundTrip, 2);
    }

    [Fact]
    public void SmartSnapping_Snaps_Edges_And_Centre_And_Supports_FreeMode()
    {
        // Near left edge
        var leftSnap = IslandPositioningService.EvaluateSnap(12.0, 0, 1920, 390, snapEnabled: true, SnapStrength.Normal, 22.0);
        Assert.Equal(0.0, leftSnap.HorizontalPercent, 2);
        Assert.Equal("Left Edge (0%)", leftSnap.SnapTargetLabel);

        // Near centre (765)
        var centerSnap = IslandPositioningService.EvaluateSnap(778.0, 0, 1920, 390, snapEnabled: true, SnapStrength.Normal, 22.0);
        Assert.Equal(50.0, centerSnap.HorizontalPercent, 2);
        Assert.Equal("Centre (50%)", centerSnap.SnapTargetLabel);

        // Near right edge (1530)
        var rightSnap = IslandPositioningService.EvaluateSnap(1515.0, 0, 1920, 390, snapEnabled: true, SnapStrength.Normal, 22.0);
        Assert.Equal(100.0, rightSnap.HorizontalPercent, 2);
        Assert.Equal("Right Edge (100%)", rightSnap.SnapTargetLabel);

        // Free mode (no snap) keeps exact pixel
        var freeMode = IslandPositioningService.EvaluateSnap(12.0, 0, 1920, 390, snapEnabled: false, SnapStrength.Off, 22.0);
        Assert.Null(freeMode.SnapTargetLabel);
        Assert.Equal(12.0, freeMode.VisibleLeftDip, 2);
    }

    [Fact]
    public void MultiMonitor_Falls_Back_To_Primary_Preserving_Relative_Percent_And_Bounds()
    {
        var mon1 = new MonitorDescriptor(0, @"\\.\DISPLAY1", new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), 1.0, true);
        var mon2 = new MonitorDescriptor(1, @"\\.\DISPLAY2", new Rect(1920, 0, 2560, 1440), new Rect(1920, 0, 2560, 1400), 1.25, false);

        var profile = new CustomizationProfile
        {
            SelectedMonitorId = @"\\.\DISPLAY2",
            HorizontalPositionPercent = 82.0,
            DisplayMode = DisplaySelectionMode.Primary
        };

        // Wait: when Display2 is present, resolves to Display2 at 82%
        var repo = new InMemoryDummyPositioningRepo();
        using var svc = new IslandPositioningService(new DummySettings(profile), repo);

        var onMon2 = svc.ResolvePlacement(profile, [mon1, mon2], visibleIslandWidthDip: 390);
        Assert.Equal(@"\\.\DISPLAY2", onMon2.Monitor.DeviceName);
        Assert.False(onMon2.UsedFallbackPrimaryMonitor);
        Assert.InRange(onMon2.VisibleLeftDip, 1920, 1920 + 2560 - 390);

        // When Display2 is disconnected, falls back cleanly to Display1 keeping 82% within visible bounds
        var fallback = svc.ResolvePlacement(profile, [mon1], visibleIslandWidthDip: 390);
        Assert.Equal(@"\\.\DISPLAY1", fallback.Monitor.DeviceName);
        Assert.True(fallback.UsedFallbackPrimaryMonitor);
        Assert.Equal(82.0, fallback.HorizontalPercent, 2);
        Assert.InRange(fallback.VisibleLeftDip, 0, 1920 - 390);
    }

    [Theory]
    [InlineData(0, -1)]   // N
    [InlineData(1, -1)]   // NE
    [InlineData(1, 0)]    // E
    [InlineData(1, 1)]    // SE
    [InlineData(0, 1)]    // S
    [InlineData(-1, 1)]   // SW
    [InlineData(-1, 0)]   // W
    [InlineData(-1, -1)]  // NW
    public void NaturalEyeEngine_Tracks_All_Eight_Directions_Within_Geometry_Bounds(int dirX, int dirY)
    {
        var eng = new NaturalEyeMovementEngine();
        var eye = new EyePreset { Style = EyeStyle.Anime, EyeWidth = 28, EyeHeight = 36, IrisSizeRatio = 0.62 };
        var opts = new NaturalGazeOptions(CursorTrackingEnabled: true, Sensitivity: 1.4, TrackingSpeed: 1.8, Smoothness: 0.4);

        double cursorX = 500 + dirX * 450;
        double cursorY = 300 + dirY * 450;
        for (int i = 0; i < 40; i++)
            eng.Update(0.016, 480, 300, 520, 300, cursorX, cursorY, eye, opts, MascotExpression.Neutral);

        if (dirX > 0) Assert.True(eng.LeftPupilOffsetX > 0.5 && eng.RightPupilOffsetX > 0.5);
        if (dirX < 0) Assert.True(eng.LeftPupilOffsetX < -0.5 && eng.RightPupilOffsetX < -0.5);
        if (dirY > 0) Assert.True(eng.LeftPupilOffsetY > 0.5 && eng.RightPupilOffsetY > 0.5);
        if (dirY < 0) Assert.True(eng.LeftPupilOffsetY < -0.5 && eng.RightPupilOffsetY < -0.5);
    }

    [Fact]
    public void NaturalEyeEngine_Never_Escapes_Geometry_For_All_14_Styles_And_All_Shapes()
    {
        var shapes = Enum.GetValues<CustomEyeShape>();
        var styles = Enum.GetValues<EyeStyle>();
        var eng = new NaturalEyeMovementEngine();
        var opts = new NaturalGazeOptions(Sensitivity: 2.5, TrackingSpeed: 2.5, Smoothness: 0.2, PupilMovementRange: 1.2);

        foreach (var style in styles)
        {
            foreach (var shape in shapes)
            {
                var preset = new EyePreset { Style = style, CustomShape = shape, EyeWidth = 26, EyeHeight = 38, IrisSizeRatio = 0.62 };
                for (int i = 0; i < 20; i++)
                {
                    eng.Update(0.016, 200, 200, 240, 200, 3500, -1800, preset, opts, MascotExpression.Surprised);
                    Assert.True(Math.Abs(eng.LeftPupilOffsetX) <= eng.AllowedRadiusX + 0.05);
                    Assert.True(Math.Abs(eng.LeftPupilOffsetY) <= eng.AllowedRadiusY + 0.05);
                    Assert.True(Math.Abs(eng.RightPupilOffsetX) <= eng.AllowedRadiusX + 0.05);
                    Assert.True(Math.Abs(eng.RightPupilOffsetY) <= eng.AllowedRadiusY + 0.05);
                }
            }
        }
    }

    [Fact]
    public void NaturalEyeEngine_Converges_Near_Cursor_And_Triggers_Saccade_On_Fast_Jump()
    {
        var eng = new NaturalEyeMovementEngine();
        var eye = new EyePreset { EyeWidth = 28, EyeHeight = 34, IrisSizeRatio = 0.58 };
        var opts = new NaturalGazeOptions(ConvergenceStrength: 1.0, SaccadeIntensity: 1.0);

        // Near cursor between/close to eyes -> convergence activates
        eng.Update(0.016, 480, 300, 540, 300, 510, 340, eye, opts, MascotExpression.Curious);
        Assert.True(eng.ConvergenceAmount > 0.5);

        // Fast jump across screen -> detects high velocity / saccade
        eng.Update(0.016, 480, 300, 540, 300, 1850, 820, eye, opts, MascotExpression.Neutral);
        Assert.True(eng.IsSaccading);
    }

    [Fact]
    public void BlinkEngine_Respects_Disabled_Blink_And_Sleepy_Expression()
    {
        var bus = new ActivityBus();
        using var ctrl = new MascotEngineController(bus);
        var eye = new EyePreset { BlinkFrequencySeconds = 1.2 };
        var prof = new CustomizationProfile { BlinkEnabled = false };

        for (int i = 0; i < 120; i++)
            ctrl.Step(0.02, eye, 100, 50, 140, 50, 120, 50, prof);

        Assert.InRange(ctrl.State.BlinkOpenness, 0.95, 1.05);

        ctrl.SetBaseExpression(MascotExpression.Sleepy);
        for (int i = 0; i < 60; i++)
            ctrl.Step(0.02, eye, 100, 50, 140, 50, 120, 50, prof);

        Assert.True(ctrl.State.BlinkOpenness < 0.55);
    }

    private sealed class DummySettings(CustomizationProfile p) : Core.Interfaces.ISettingsService
    {
        public CustomizationProfile Current { get; private set; } = p;
        public event EventHandler<CustomizationProfile>? ProfileChanged { add { } remove { } }
        public Task LoadAsync() => Task.CompletedTask;
        public Task SaveAsync(CustomizationProfile profile) { Current = profile; return Task.CompletedTask; }
        public Task ResetToDefaultsAsync() => Task.CompletedTask;
        public Task<IReadOnlyList<CustomizationProfile>> GetProfilesAsync() => Task.FromResult<IReadOnlyList<CustomizationProfile>>([Current]);
        public Task DeleteProfileAsync(string profileId) => Task.CompletedTask;
        public string ExportProfileJson(CustomizationProfile profile) => "{}";
        public CustomizationProfile? ImportProfileJson(string json) => null;
    }

    private sealed class InMemoryDummyPositioningRepo : Core.Interfaces.IStorageRepository
    {
        public Task<IReadOnlyList<MonitorPositionRecord>> GetMonitorPositionsAsync() => Task.FromResult<IReadOnlyList<MonitorPositionRecord>>([]);
        public Task UpsertMonitorPositionAsync(MonitorPositionRecord position) => Task.CompletedTask;
        public Task InitializeAsync() => Task.CompletedTask;
        public Task BackupDatabaseAsync(string destinationPath) => Task.CompletedTask;
        public Task RestoreDatabaseAsync(string sourcePath) => Task.CompletedTask;
        public Task PurgeExpiredDataAsync(int retentionDays) => Task.CompletedTask;
        public Task<CustomizationProfile?> GetActiveProfileAsync() => Task.FromResult<CustomizationProfile?>(null);
        public Task<IReadOnlyList<CustomizationProfile>> GetAllProfilesAsync() => Task.FromResult<IReadOnlyList<CustomizationProfile>>([]);
        public Task UpsertProfileAsync(CustomizationProfile profile, bool setActive = true) => Task.CompletedTask;
        public Task DeleteProfileAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<EyePreset>> GetEyePresetsAsync() => Task.FromResult<IReadOnlyList<EyePreset>>([]);
        public Task UpsertEyePresetAsync(EyePreset preset) => Task.CompletedTask;
        public Task DeleteEyePresetAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<MascotPreset>> GetMascotPresetsAsync() => Task.FromResult<IReadOnlyList<MascotPreset>>([]);
        public Task UpsertMascotPresetAsync(MascotPreset preset) => Task.CompletedTask;
        public Task DeleteMascotPresetAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<ClipboardEntry>> GetClipboardEntriesAsync(int limit = 150) => Task.FromResult<IReadOnlyList<ClipboardEntry>>([]);
        public Task UpsertClipboardEntryAsync(ClipboardEntry entry) => Task.CompletedTask;
        public Task DeleteClipboardEntryAsync(string id) => Task.CompletedTask;
        public Task ClearClipboardAsync(bool keepPinned = true) => Task.CompletedTask;
        public Task<IReadOnlyList<NoteItem>> GetNotesAsync() => Task.FromResult<IReadOnlyList<NoteItem>>([]);
        public Task UpsertNoteAsync(NoteItem note) => Task.CompletedTask;
        public Task DeleteNoteAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<BookmarkItem>> GetBookmarksAsync() => Task.FromResult<IReadOnlyList<BookmarkItem>>([]);
        public Task UpsertBookmarkAsync(BookmarkItem bookmark) => Task.CompletedTask;
        public Task DeleteBookmarkAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<SearchEngineItem>> GetSearchEnginesAsync() => Task.FromResult<IReadOnlyList<SearchEngineItem>>([]);
        public Task UpsertSearchEngineAsync(SearchEngineItem engine) => Task.CompletedTask;
        public Task DeleteSearchEngineAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<FileShelfItem>> GetFileShelfItemsAsync() => Task.FromResult<IReadOnlyList<FileShelfItem>>([]);
        public Task UpsertFileShelfItemAsync(FileShelfItem item) => Task.CompletedTask;
        public Task DeleteFileShelfItemAsync(string id) => Task.CompletedTask;
        public Task ClearFileShelfAsync() => Task.CompletedTask;
        public Task<IReadOnlyList<CalendarEventItem>> GetCalendarEventsAsync() => Task.FromResult<IReadOnlyList<CalendarEventItem>>([]);
        public Task UpsertCalendarEventAsync(CalendarEventItem item) => Task.CompletedTask;
        public Task DeleteCalendarEventAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<NotificationRecord>> GetNotificationsAsync(int limit = 100) => Task.FromResult<IReadOnlyList<NotificationRecord>>([]);
        public Task AddNotificationAsync(NotificationRecord record) => Task.CompletedTask;
        public Task MarkNotificationsReadAsync() => Task.CompletedTask;
        public Task ClearNotificationsAsync() => Task.CompletedTask;
        public Task<IReadOnlyList<AppShortcutItem>> GetAppShortcutsAsync() => Task.FromResult<IReadOnlyList<AppShortcutItem>>([]);
        public Task UpsertAppShortcutAsync(AppShortcutItem shortcut) => Task.CompletedTask;
        public Task DeleteAppShortcutAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<MusicPlaylist>> GetPlaylistsAsync() => Task.FromResult<IReadOnlyList<MusicPlaylist>>([]);
        public Task UpsertPlaylistAsync(MusicPlaylist playlist) => Task.CompletedTask;
        public Task DeletePlaylistAsync(string id) => Task.CompletedTask;
        public Task<WeatherSnapshot?> GetCachedWeatherAsync(string locationKey) => Task.FromResult<WeatherSnapshot?>(null);
        public Task SaveCachedWeatherAsync(string locationKey, WeatherSnapshot snapshot) => Task.CompletedTask;
        public Task<CachedExchangeRates?> GetCachedExchangeRatesAsync() => Task.FromResult<CachedExchangeRates?>(null);
        public Task SaveCachedExchangeRatesAsync(CachedExchangeRates rates) => Task.CompletedTask;
        public Task<IReadOnlyList<ConversionHistoryItem>> GetConversionHistoryAsync(int limit = 50) => Task.FromResult<IReadOnlyList<ConversionHistoryItem>>([]);
        public Task AddConversionHistoryAsync(ConversionHistoryItem item) => Task.CompletedTask;
        public Task ClearConversionHistoryAsync() => Task.CompletedTask;
        public Task<IReadOnlyList<TimerSessionRecord>> GetTimerSessionsAsync(int limit = 50) => Task.FromResult<IReadOnlyList<TimerSessionRecord>>([]);
        public Task AddTimerSessionAsync(TimerSessionRecord session) => Task.CompletedTask;
        public Task<IReadOnlyList<TransferRecord>> GetTransferHistoryAsync(int limit = 100) => Task.FromResult<IReadOnlyList<TransferRecord>>([]);
        public Task AddTransferRecordAsync(TransferRecord record) => Task.CompletedTask;
        public Task<IReadOnlyList<WorldClockCity>> GetWorldClockCitiesAsync() => Task.FromResult<IReadOnlyList<WorldClockCity>>([]);
        public Task UpsertWorldClockCityAsync(WorldClockCity city) => Task.CompletedTask;
        public Task DeleteWorldClockCityAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<ActivityLogEntry>> GetRecentActivitiesAsync(int limit = 50) => Task.FromResult<IReadOnlyList<ActivityLogEntry>>([]);
        public Task AddActivityAsync(ActivityLogEntry entry) => Task.CompletedTask;
        public Task<string?> GetSettingAsync(string key) => Task.FromResult<string?>(null);
        public Task SetSettingAsync(string key, string value) => Task.CompletedTask;
        public Task<IReadOnlyList<FocusAppUsageRecord>> GetFocusAppUsageAsync(string? dateKey = null) => Task.FromResult<IReadOnlyList<FocusAppUsageRecord>>([]);
        public Task<IReadOnlyList<FocusAppUsageRecord>> GetFocusAppUsageRangeAsync(string fromDateKey, string toDateKey) => Task.FromResult<IReadOnlyList<FocusAppUsageRecord>>([]);
        public Task IncrementFocusAppUsageAsync(string dateKey, string appName, int deltaSeconds, AppUsageCategory defaultCategory = AppUsageCategory.Neutral) => Task.CompletedTask;
        public Task SetFocusAppCategoryAsync(string appName, AppUsageCategory category) => Task.CompletedTask;
        public Task UpdateFileShelfMetadataAsync(string itemId, string collectionName, FileExpirationPolicy policy, DateTime? expiresAtUtc) => Task.CompletedTask;
        public Task DeleteNotificationAsync(string id) => Task.CompletedTask;
        public Task MarkNotificationReadAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<PairedDeviceRecord>> GetPairedDevicesAsync() => Task.FromResult<IReadOnlyList<PairedDeviceRecord>>([]);
        public Task UpsertPairedDeviceAsync(PairedDeviceRecord device) => Task.CompletedTask;
        public Task DeletePairedDeviceAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<string>> GetSearchExcludedFoldersAsync() => Task.FromResult<IReadOnlyList<string>>([]);
        public Task AddSearchExcludedFolderAsync(string folderPath) => Task.CompletedTask;
        public Task RemoveSearchExcludedFolderAsync(string folderPath) => Task.CompletedTask;
        public Task<IReadOnlyList<BackupHistoryItem>> GetBackupHistoryAsync(int limit = 30) => Task.FromResult<IReadOnlyList<BackupHistoryItem>>([]);
        public Task AddBackupHistoryAsync(BackupHistoryItem item) => Task.CompletedTask;
        public Task<IReadOnlyList<MiniWidgetConfig>> GetMiniWidgetsAsync() => Task.FromResult<IReadOnlyList<MiniWidgetConfig>>([]);
        public Task SaveMiniWidgetsAsync(IEnumerable<MiniWidgetConfig> widgets) => Task.CompletedTask;
        public Task<IReadOnlyList<CustomBannerItem>> GetCustomBannersAsync() => Task.FromResult<IReadOnlyList<CustomBannerItem>>([]);
        public Task UpsertCustomBannerAsync(CustomBannerItem banner) => Task.CompletedTask;
        public Task DeleteCustomBannerAsync(string id) => Task.CompletedTask;
        public Task<IReadOnlyList<ModuleConfigItem>> GetModuleConfigsAsync() => Task.FromResult<IReadOnlyList<ModuleConfigItem>>([]);
        public Task SaveModuleConfigsAsync(IEnumerable<ModuleConfigItem> modules) => Task.CompletedTask;
        public Task<ScreenTimeDailySummary?> GetScreenTimeDailyAsync(string dateKey) => Task.FromResult<ScreenTimeDailySummary?>(null);
        public Task<IReadOnlyList<ScreenTimeDailySummary>> GetScreenTimeRangeAsync(string fromDateKey, string toDateKey) => Task.FromResult<IReadOnlyList<ScreenTimeDailySummary>>([]);
        public Task IncrementScreenTimeDailyAsync(string dateKey, int activeDeltaSeconds, int idleDeltaSeconds) => Task.CompletedTask;
        public Task<IReadOnlyList<AnalyticsLedgerEntry>> GetAnalyticsEntriesAsync(string? kind = null, int limit = 100) => Task.FromResult<IReadOnlyList<AnalyticsLedgerEntry>>([]);
        public Task UpsertAnalyticsEntryAsync(AnalyticsLedgerEntry entry) => Task.CompletedTask;
        public Task DeleteAnalyticsEntryAsync(string id) => Task.CompletedTask;
    }
}
