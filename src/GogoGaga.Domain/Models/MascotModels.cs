using GogoGaga.Domain.Enums;

namespace GogoGaga.Domain.Models;

public sealed class EyePreset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Lumi";
    public string Description { get; set; } = "Two vertical rounded pill-shaped eyes with a minimalist appearance.";
    public EyeStyle Style { get; set; } = EyeStyle.Vayli;
    public CustomEyeShape CustomShape { get; set; } = CustomEyeShape.Auto;
    public double EyeWidth { get; set; } = 22.0;
    public double EyeHeight { get; set; } = 36.0;
    public double EyeSpacing { get; set; } = 18.0;
    public double IrisSizeRatio { get; set; } = 0.62;
    public double PupilSizeRatio { get; set; } = 0.52;
    public string IrisColorHex { get; set; } = "#38BDF8";
    public string IrisSecondaryColorHex { get; set; } = "#818CF8";
    public string PupilColorHex { get; set; } = "#0F172A";
    public string ScleraColorHex { get; set; } = "#F8FAFC";
    public string GlowColorHex { get; set; } = "#38BDF8";
    public double GlowIntensity { get; set; } = 0.35;
    public double EyeBrightness { get; set; } = 1.0;
    public string BorderColorHex { get; set; } = "#6366F1";
    public double BorderThickness { get; set; } = 1.4;
    public double HighlightOpacity { get; set; } = 0.90;
    public double ReflectionIntensity { get; set; } = 0.45;
    public double AnimationSpeed { get; set; } = 1.0;
    public double BlinkFrequencySeconds { get; set; } = 4.2;
    public bool CursorTrackingEnabled { get; set; } = true;
    public double CursorSensitivity { get; set; } = 1.0;
    public bool IdleGazeEnabled { get; set; } = true;
    public bool IsBuiltIn { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public EyePreset Clone() => (EyePreset)MemberwiseClone();
}

public sealed class MascotPreset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Gogo Classic";
    public MascotSkin Skin { get; set; } = MascotSkin.Futuristic;
    public double MascotSize { get; set; } = 1.0;
    public string BodyColorHex { get; set; } = "#1E293B";
    public string BodySecondaryColorHex { get; set; } = "#0F172A";
    public string AccentColorHex { get; set; } = "#6366F1";
    public string EyePresetId { get; set; } = "builtin-vayli";
    public MascotExpression DefaultExpression { get; set; } = MascotExpression.Neutral;
    public MascotPersonality Personality { get; set; } = MascotPersonality.Curious;
    public bool IsBuiltIn { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public MascotPreset Clone() => (MascotPreset)MemberwiseClone();
}

public sealed class CustomizationProfile
{
    public const double EyeModeCompactWidth = 118.0;
    public const double EyeModeCompactHeight = 36.0;
    public const double FixedCompactWidth = 196.0;
    public const double FixedCompactHeight = 38.0;
    public const double FixedCompactCornerRadius = 18.0;

    public string Id { get; set; } = "default";
    public string Name { get; set; } = "Default Profile";
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.Dark;
    public string AccentColorHex { get; set; } = "#8585FF";
    public CompactNotchMode CompactNotchMode { get; set; } = CompactNotchMode.HorizontalStatus;
    public double VerticalNotchWidth { get; set; } = FixedCompactWidth;
    public double VerticalNotchHeight { get; set; } = FixedCompactHeight;
    public double VerticalNotchCornerRadius { get; set; } = FixedCompactCornerRadius;
    public double IslandCompactWidth { get; set; } = FixedCompactWidth;
    public double IslandCompactHeight { get; set; } = FixedCompactHeight;
    public double IslandExpandedWidth { get; set; } = 760;
    public double IslandExpandedHeight { get; set; } = 384;
    public double IslandCornerRadius { get; set; } = FixedCompactCornerRadius;
    public double IslandTransparency { get; set; } = 0.90;
    public double IslandOffsetX { get; set; } = 0;
    public double IslandOffsetY { get; set; } = 0;
    public int MonitorIndex { get; set; } = 0;
    public bool AlwaysOnTop { get; set; } = true;
    public bool AutoCollapse { get; set; } = true;
    public int AutoCollapseDelayMs { get; set; } = 1200;
    public int HoverDelayMs { get; set; } = 220;
    public bool ExpandOnHover { get; set; } = true;
    public bool ShowNotch { get; set; } = true;
    public double NotchScale { get; set; } = 1.0;
    public NotchShapePreset NotchShape { get; set; } = NotchShapePreset.Default;
    public NotchRestingLayout RestingLayout { get; set; } = NotchRestingLayout.EyesOnly;
    public NotchOpenTrigger OpenTrigger { get; set; } = NotchOpenTrigger.Hover;
    public DisplaySelectionMode DisplayMode { get; set; } = DisplaySelectionMode.Primary;
    public NotchVisibilityMode VisibilityMode { get; set; } = NotchVisibilityMode.Always;
    public NotchVisualStyle NotchStyle { get; set; } = NotchVisualStyle.Notch;

    // Edge Light Customization
    public bool EdgeLightEnabled { get; set; } = false;
    public EdgeLightEffect EdgeLightEffect { get; set; } = EdgeLightEffect.Comet;
    public string EdgeLightColorHex { get; set; } = "#38BDF8";
    public double EdgeLightIntensity { get; set; } = 0.75;
    public EdgeLightSpeed EdgeLightSpeed { get; set; } = EdgeLightSpeed.Normal;
    public EdgeLightTrigger EdgeLightTrigger { get; set; } = EdgeLightTrigger.Always;

    // Island Monitoring & Alerts
    public IslandMonitorLayout IslandMonitorLayout { get; set; } = IslandMonitorLayout.CpuRam;
    public string IslandMonitorCustomCsv { get; set; } = "CPU,RAM,WiFi";
    public bool AlertHighCpuEnabled { get; set; } = true;
    public double AlertHighCpuThreshold { get; set; } = 90.0;
    public bool AlertHighRamEnabled { get; set; } = true;
    public double AlertHighRamThreshold { get; set; } = 88.0;
    public bool AlertLowDiskEnabled { get; set; } = true;
    public double AlertLowDiskThresholdGb { get; set; } = 10.0;
    public bool AlertNetworkDisconnectedEnabled { get; set; } = true;
    public bool AlertBatteryLowEnabled { get; set; } = true;
    public int AlertBatteryLowThreshold { get; set; } = 20;
    public bool AlertChargingStartedEnabled { get; set; } = true;
    public bool AlertVolumeMutedEnabled { get; set; } = false;

    // Expanded System Alert Menu Categories, Thresholds, Priority & Behaviour
    public bool AlertCpuTempEnabled { get; set; } = true;
    public double AlertCpuTempThresholdC { get; set; } = 85.0;
    public bool AlertHighGpuEnabled { get; set; } = true;
    public double AlertHighGpuThreshold { get; set; } = 90.0;
    public bool AlertGpuTempEnabled { get; set; } = true;
    public double AlertGpuTempThresholdC { get; set; } = 83.0;
    public bool AlertSystemPerformanceWarningEnabled { get; set; } = true;
    public bool AlertResourceRecoveryEnabled { get; set; } = true;

    public bool AlertBatteryCriticalEnabled { get; set; } = true;
    public int AlertBatteryCriticalThreshold { get; set; } = 10;
    public bool AlertBatteryFullEnabled { get; set; } = true;
    public bool AlertChargerDisconnectedEnabled { get; set; } = true;
    public bool AlertPowerSaverEnabled { get; set; } = true;
    public bool AlertChargingCompletedEnabled { get; set; } = true;

    public bool AlertDiskCriticalEnabled { get; set; } = true;
    public double AlertDiskCriticalThresholdGb { get; set; } = 4.0;
    public bool AlertStorageDisconnectedEnabled { get; set; } = true;

    public bool AlertInternetRestoredEnabled { get; set; } = true;
    public bool AlertWifiReconnectedEnabled { get; set; } = true;
    public bool AlertNetworkSpeedLowEnabled { get; set; } = false;
    public double AlertNetworkSpeedMinKbps { get; set; } = 256.0;
    public bool AlertNetworkUnstableEnabled { get; set; } = true;

    public bool AlertVolumeAboveEnabled { get; set; } = false;
    public int AlertVolumeAboveThreshold { get; set; } = 85;
    public bool AlertVolumeUnmutedEnabled { get; set; } = false;
    public bool AlertAudioDeviceChangedEnabled { get; set; } = true;

    public bool AlertAppNotRespondingEnabled { get; set; } = true;
    public bool AlertAppRecoveredEnabled { get; set; } = true;
    public bool AlertAppNotificationsBridgeEnabled { get; set; } = true;

    public AlertPriority GlobalAlertPriority { get; set; } = AlertPriority.Normal;
    public AlertBehaviorMode AlertBehavior { get; set; } = AlertBehaviorMode.NotchAndBanner;
    public bool ShowAlertsInExpandedNotch { get; set; } = true;

    // Compact Display Content Mode (Eye Mode vs System Status Mode) & Status Options
    public CompactDisplayContentMode CompactDisplayMode { get; set; } = CompactDisplayContentMode.MascotEyes;
    public bool StatusShowClock { get; set; } = true;
    public bool StatusShowBattery { get; set; } = true;
    public bool StatusShowChargingIndicator { get; set; } = true;

    // Customizable Expanded Notch Navigation Bar (ordered, deduplicated route IDs)
    public string NotchNavItemsCsv { get; set; } = "Clipboard,Notes,Focus,System,Alerts,Settings";
    public static IReadOnlyList<string> DefaultNotchNavItems => ["Clipboard", "Notes", "Focus", "System", "Alerts", "Settings"];
    public static IReadOnlyList<string> AllAvailableNotchNavItems => ["Clipboard", "Notes", "Focus", "System", "Alerts", "Music", "FileShelf", "Weather", "Settings"];

    public string CompactWidgetsCsv { get; set; } = "Mascot,Time,Weather,Music,Timer,Transfer";
    public string MascotPresetId { get; set; } = "mascot-futuristic";
    public string EyePresetId { get; set; } = "builtin-vayli";
    public bool EyesEnabled { get; set; } = true;
    public bool EyeOnlyMode { get; set; } = true;
    public string GlobalHotkey { get; set; } = "Ctrl+Alt+G";
    public string CommandPaletteHotkey { get; set; } = "Ctrl+Space";
    public bool StartWithWindows { get; set; } = false;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsBuiltIn => Id is "default" or "profile-study" or "profile-gaming" or "profile-work" or "profile-relax" or "profile-presentation";

    // Companion Reactions & Personality
    public MascotPersonality MascotPersonality { get; set; } = MascotPersonality.Curious;
    public double MascotReactionFrequency { get; set; } = 1.0;
    public bool MascotReactionSoundEnabled { get; set; } = false;
    public bool ReactOnMusic { get; set; } = true;
    public bool ReactOnIdle { get; set; } = true;
    public bool ReactOnNotifications { get; set; } = true;
    public bool ReactOnSearch { get; set; } = true;
    public bool ReactOnFileTransfer { get; set; } = true;
    public bool ReactOnCursorApproach { get; set; } = true;
    public bool ReactOnSystemWarning { get; set; } = true;

    // Focus Radar & Privacy Consent
    public bool FocusTrackingConsentGranted { get; set; } = false;
    public int FocusDailyGoalMinutes { get; set; } = 120;
    public bool FocusSuppressNotifications { get; set; } = false;

    // Notifications & Do Not Disturb
    public bool DoNotDisturb { get; set; } = false;
    public bool NotificationSoundEnabled { get; set; } = true;
    public string NotificationSoundName { get; set; } = "SystemAsterisk";

    // Dynamic Island Integrations & Gestures
    public bool IntegrationMusicEnabled { get; set; } = true;
    public bool IntegrationDownloadsEnabled { get; set; } = true;
    public bool IntegrationFileTransferEnabled { get; set; } = true;
    public bool IntegrationTimerEnabled { get; set; } = true;
    public bool IntegrationBatteryEnabled { get; set; } = true;
    public bool IntegrationNotificationsEnabled { get; set; } = true;
    public bool IntegrationScreenCaptureEnabled { get; set; } = true;

    public bool GestureTopEdgeRevealEnabled { get; set; } = true;
    public bool GestureDoubleClickExpandEnabled { get; set; } = false;
    public bool GestureVolumeScrollEnabled { get; set; } = true;
    public bool GestureDragFileOpenShelfEnabled { get; set; } = true;
    public bool GestureHoldQuickActionsEnabled { get; set; } = true;
    public bool GestureMoveAwayCollapseEnabled { get; set; } = true;

    // Power & Cross-Device Clipboard
    public PowerOptimizationMode PowerMode { get; set; } = PowerOptimizationMode.Balanced;
    public bool AutoBatteryOptimization { get; set; } = true;
    public bool CrossDeviceClipboardConsent { get; set; } = false;
    public bool ScheduledProfileSwitchingEnabled { get; set; } = false;
    public bool ScheduledBackupEnabled { get; set; } = false;
    public string BackupDirectory { get; set; } = string.Empty;
    public bool MonitorCpuEnabled { get; set; } = true;
    public bool MonitorMemoryEnabled { get; set; } = true;
    public bool MonitorDiskEnabled { get; set; } = true;
    public bool MonitorWifiEnabled { get; set; } = true;
    public bool MonitorBatteryEnabled { get; set; } = true;
    public bool MonitorVolumeEnabled { get; set; } = true;
    public bool ClipboardMonitoringEnabled { get; set; } = true;
    public bool ExcludeSensitiveClipboard { get; set; } = true;
    public int ClipboardHistoryLimit { get; set; } = 150;
    public bool SystemMonitorEnabled { get; set; } = true;
    public int SystemMonitorIntervalMs { get; set; } = 2000;
    public bool NotificationsEnabled { get; set; } = true;
    public string WeatherLocation { get; set; } = "Bengaluru";
    public string WeatherProviderUrl { get; set; } = "https://api.open-meteo.com/v1/forecast";
    public string WeatherApiKey { get; set; } = string.Empty;
    public bool UseCelsius { get; set; } = true;
    public bool Use24HourClock { get; set; } = false;
    public bool VoiceTypingConsentGranted { get; set; } = false;
    public int DataRetentionDays { get; set; } = 90;
    public string EnabledToolsCsv { get; set; } = "All";

    // Free Horizontal & Multi-Monitor Positioning
    public string SelectedMonitorId { get; set; } = string.Empty;
    public double HorizontalPositionPercent { get; set; } = 50.0;
    public double? SavedHorizontalX { get; set; }
    public bool DragToPositionEnabled { get; set; } = true;
    public bool SnapToPositionEnabled { get; set; } = true;
    public SnapStrength SnapStrength { get; set; } = SnapStrength.Normal;
    public double SnapThresholdPx { get; set; } = 22.0;
    public bool IsPositionLocked { get; set; } = false;

    // Advanced Natural Eye Tracking Studio Settings
    public EyeMovementPreset EyeTrackingPreset { get; set; } = EyeMovementPreset.Natural;
    public double EyeTrackingSpeed { get; set; } = 1.0;
    public double EyeSmoothness { get; set; } = 0.72;
    public double SaccadeIntensity { get; set; } = 0.85;
    public double AnticipationStrength { get; set; } = 0.25;
    public double MicroMovementIntensity { get; set; } = 0.35;
    public double IdleGazeFrequency { get; set; } = 1.0;
    public bool BlinkEnabled { get; set; } = true;
    public double BlinkDurationMs { get; set; } = 165.0;
    public double DoubleBlinkProbability { get; set; } = 0.18;
    public double ConvergenceStrength { get; set; } = 0.78;
    public double PupilMovementRange { get; set; } = 1.0;
    public double NaturalMovementIntensity { get; set; } = 0.85;
    public int CursorPollIntervalMs { get; set; } = 16;

    // Minimalist UI, Motion & Dashboard Customization
    public bool ReducedMotion { get; set; } = false;
    public bool ShowMusicWidgetWhenIdle { get; set; } = false;
    public string QuickAccessRoutesCsv { get; set; } = "System Monitor,Clipboard,File Shelf,GogoGaga Drop,Notes,Calendar,Music Player,Settings";

    // System-Wide Media, Smart Clipboard & Notification Centre Preferences
    public MediaControlMode MediaMode { get; set; } = MediaControlMode.ExternalSystemMedia;
    public bool NotifyClipboardEnabled { get; set; } = true;
    public bool NotifyClipboardShowTextPreview { get; set; } = true;
    public bool NotifyClipboardShowImageThumbnail { get; set; } = true;
    public bool NotifyMusicStarted { get; set; } = true;
    public bool NotifyMusicPaused { get; set; } = false;
    public bool NotifyMusicTrackChanged { get; set; } = true;
    public bool NotifyFileTransferEnabled { get; set; } = true;
    public bool NotifyProductivityEnabled { get; set; } = true;
    public bool NotifyDesktopBatteryEnabled { get; set; } = true;
    public int NotificationToastDurationSeconds { get; set; } = 2;
    public double NotificationDurationSeconds { get; set; } = 2.0;
    public bool QuietHoursEnabled { get; set; } = false;
    public int QuietHoursStartHour { get; set; } = 22;
    public int QuietHoursEndHour { get; set; } = 7;

    // Screen Time Idle Detection, Game Mode, AI Coding Monitor & Analytics Connectors
    public bool ScreenTimeIncludeIdleDetection { get; set; } = true;
    public int ScreenTimeIdleThresholdSeconds { get; set; } = 120;
    public bool GameModeEnabled { get; set; } = false;
    public bool GameModeClickThrough { get; set; } = true;
    public bool AiCodingMonitorEnabled { get; set; } = false;
    public string AnalyticsEndpointUrl { get; set; } = string.Empty;
    public string AnalyticsApiKey { get; set; } = string.Empty;
    public string RevenueEndpointUrl { get; set; } = string.Empty;
    public string RevenueApiKey { get; set; } = string.Empty;

    // Reference-Accurate Mascot Oval, Eyes & Upper Bubbles Colour/Lighting Customization
    public MascotAppearanceConfig MascotAppearance { get; set; } = MascotAppearanceConfig.CreateOriginalIceBlue();
    public List<MascotColorPreset> SavedAppearancePresets { get; set; } = new(MascotAppearancePresets.CreateDefaultReferencePresets());

    public void EnsureMascotAppearanceInitialized()
    {
        MascotAppearance ??= MascotAppearanceConfig.CreateOriginalIceBlue();
        if (SavedAppearancePresets == null || SavedAppearancePresets.Count == 0)
        {
            SavedAppearancePresets = MascotAppearancePresets.CreateDefaultReferencePresets()
                .Select(p => p.Clone())
                .ToList();
        }

        if (string.IsNullOrWhiteSpace(NotchNavItemsCsv))
        {
            NotchNavItemsCsv = string.Join(",", DefaultNotchNavItems);
        }

        CompactDisplayMode = EyeOnlyMode
            ? CompactDisplayContentMode.MascotEyes
            : CompactDisplayContentMode.SystemStatus;
    }

    public IReadOnlyList<string> GetNormalizedNotchNavItems()
    {
        var allowed = AllAvailableNotchNavItems.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in (NotchNavItemsCsv ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var canonical = AllAvailableNotchNavItems.FirstOrDefault(a => string.Equals(a, raw, StringComparison.OrdinalIgnoreCase));
            if (canonical != null && allowed.Contains(canonical) && seen.Add(canonical))
            {
                list.Add(canonical);
            }
        }

        return list.Count > 0 ? list : DefaultNotchNavItems.ToList();
    }

    public void RestoreDefaultAlertSettings()
    {
        AlertHighCpuEnabled = true;
        AlertHighCpuThreshold = 90.0;
        AlertHighRamEnabled = true;
        AlertHighRamThreshold = 88.0;
        AlertLowDiskEnabled = true;
        AlertLowDiskThresholdGb = 10.0;
        AlertNetworkDisconnectedEnabled = true;
        AlertBatteryLowEnabled = true;
        AlertBatteryLowThreshold = 20;
        AlertChargingStartedEnabled = true;
        AlertVolumeMutedEnabled = false;

        AlertCpuTempEnabled = true;
        AlertCpuTempThresholdC = 85.0;
        AlertHighGpuEnabled = true;
        AlertHighGpuThreshold = 90.0;
        AlertGpuTempEnabled = true;
        AlertGpuTempThresholdC = 83.0;
        AlertSystemPerformanceWarningEnabled = true;
        AlertResourceRecoveryEnabled = true;

        AlertBatteryCriticalEnabled = true;
        AlertBatteryCriticalThreshold = 10;
        AlertBatteryFullEnabled = true;
        AlertChargerDisconnectedEnabled = true;
        AlertPowerSaverEnabled = true;
        AlertChargingCompletedEnabled = true;

        AlertDiskCriticalEnabled = true;
        AlertDiskCriticalThresholdGb = 4.0;
        AlertStorageDisconnectedEnabled = true;

        AlertInternetRestoredEnabled = true;
        AlertWifiReconnectedEnabled = true;
        AlertNetworkSpeedLowEnabled = false;
        AlertNetworkSpeedMinKbps = 256.0;
        AlertNetworkUnstableEnabled = true;

        AlertVolumeAboveEnabled = false;
        AlertVolumeAboveThreshold = 85;
        AlertVolumeUnmutedEnabled = false;
        AlertAudioDeviceChangedEnabled = true;

        AlertAppNotRespondingEnabled = true;
        AlertAppRecoveredEnabled = true;
        AlertAppNotificationsBridgeEnabled = true;

        GlobalAlertPriority = AlertPriority.Normal;
        AlertBehavior = AlertBehaviorMode.NotchAndBanner;
        ShowAlertsInExpandedNotch = true;
    }

    /// <summary>
    /// Enforces fixed compact horizontal notch dimensions so legacy settings or UI state cannot enlarge it.
    /// </summary>
    public void EnforceFixedCompactDimensions()
    {
        CompactNotchMode = CompactNotchMode.HorizontalStatus;
        IslandCompactWidth = FixedCompactWidth;
        IslandCompactHeight = FixedCompactHeight;
        IslandCornerRadius = FixedCompactCornerRadius;
        VerticalNotchWidth = FixedCompactWidth;
        VerticalNotchHeight = FixedCompactHeight;
        VerticalNotchCornerRadius = FixedCompactCornerRadius;
        NotchScale = 1.0;
    }

    public CustomizationProfile Clone()
    {
        var copy = (CustomizationProfile)MemberwiseClone();
        copy.MascotAppearance = (MascotAppearance ?? MascotAppearanceConfig.CreateOriginalIceBlue()).Clone();
        copy.SavedAppearancePresets = (SavedAppearancePresets ?? new List<MascotColorPreset>())
            .Select(p => p.Clone())
            .ToList();
        return copy;
    }
}

public sealed class CustomBannerItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "Focus Mode";
    public string Message { get; set; } = "Focus mode is active.";
    public MessageBannerPosition Position { get; set; } = MessageBannerPosition.BelowNotch;
    public int DurationSeconds { get; set; } = 5;
    public string AccentColorHex { get; set; } = "#8585FF";
    public MessageBannerStyle Style { get; set; } = MessageBannerStyle.Accent;
    public bool IsPinned { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ModuleConfigItem
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Category { get; set; } = "Productivity";
    public bool IsEnabled { get; set; } = true;
    public bool ShowInNotch { get; set; } = false;
    public bool IsPinnedFavorite { get; set; } = false;
    public int SortOrder { get; set; }
}

public sealed class ScreenTimeDailySummary
{
    public string DateKey { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public int ActiveSeconds { get; set; }
    public int IdleSeconds { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AnalyticsLedgerEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Kind { get; set; } = "Website"; // Website or Revenue
    public string SourceName { get; set; } = "Manual";
    public string MetricLabel { get; set; } = string.Empty;
    public double NumericValue { get; set; }
    public double SecondaryValue { get; set; }
    public string RecordedDateLocal { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class MonitorPositionRecord
{
    public string MonitorId { get; set; } = string.Empty;
    public double BoundsX { get; set; }
    public double BoundsY { get; set; }
    public double BoundsWidth { get; set; }
    public double BoundsHeight { get; set; }
    public int ResolutionWidth { get; set; }
    public int ResolutionHeight { get; set; }
    public double DpiScale { get; set; } = 1.0;
    public double HorizontalX { get; set; }
    public double VerticalY { get; set; } = 10.0;
    public double HorizontalPercent { get; set; } = 50.0;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
