using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Windows.Interop;
using Microsoft.Win32;

namespace GogoGaga.Modules.Services;

public sealed record ResolvedIslandPlacement(
    MonitorDescriptor Monitor,
    int MonitorIndex,
    double VisibleLeftDip,
    double WindowLeftDip,
    double WindowTopDip,
    double HorizontalPercent,
    bool UsedFallbackPrimaryMonitor);

public sealed record SnapEvaluationResult(
    double VisibleLeftDip,
    double HorizontalPercent,
    string? SnapTargetLabel,
    double? SnapGuideVisibleLeftDip);

public sealed class IslandPositioningService : IDisposable
{
    private readonly ISettingsService _settings;
    private readonly IStorageRepository _repository;
    private readonly List<MonitorPositionRecord> _cachedMonitorPositions = new();
    private readonly System.Timers.Timer _restoreDebounceTimer;
    private string _activeRestoredMonitorId = string.Empty;

    public event EventHandler? PositionPersistenceRequested;
    public event EventHandler? DisplayOrPowerRestored;

    public IslandPositioningService(ISettingsService settings, IStorageRepository repository)
    {
        _settings = settings;
        _repository = repository;
        _restoreDebounceTimer = new System.Timers.Timer(200) { AutoReset = false };
        _restoreDebounceTimer.Elapsed += (_, _) => DisplayOrPowerRestored?.Invoke(this, EventArgs.Empty);

        try
        {
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;
        }
        catch { }
    }

    public IReadOnlyList<MonitorPositionRecord> SavedMonitorPositions => _cachedMonitorPositions;

    public async Task InitializeAsync()
    {
        var saved = await _repository.GetMonitorPositionsAsync();
        _cachedMonitorPositions.Clear();
        _cachedMonitorPositions.AddRange(saved);
    }

    public static (double MinVisibleLeft, double MaxVisibleLeft) ComputeUsableRange(
        double monitorLeftDip,
        double monitorWidthDip,
        double visibleIslandWidthDip)
    {
        double usableSpan = Math.Max(0, monitorWidthDip - visibleIslandWidthDip);
        return (monitorLeftDip, monitorLeftDip + usableSpan);
    }

    public static double ComputeVisibleLeftFromPercent(
        double percent,
        double monitorLeftDip,
        double monitorWidthDip,
        double visibleIslandWidthDip)
    {
        var (minX, maxX) = ComputeUsableRange(monitorLeftDip, monitorWidthDip, visibleIslandWidthDip);
        double t = Math.Clamp(percent, 0.0, 100.0) / 100.0;
        return minX + (maxX - minX) * t;
    }

    public static double ComputePercentFromVisibleLeft(
        double visibleLeftDip,
        double monitorLeftDip,
        double monitorWidthDip,
        double visibleIslandWidthDip)
    {
        var (minX, maxX) = ComputeUsableRange(monitorLeftDip, monitorWidthDip, visibleIslandWidthDip);
        double span = maxX - minX;
        if (span <= 0.01) return 50.0;
        return Math.Clamp((visibleLeftDip - minX) / span * 100.0, 0.0, 100.0);
    }

    public static double ComputePercentFromCenterOffset(
        double offsetXDip,
        double monitorLeftDip,
        double monitorWidthDip,
        double visibleIslandWidthDip)
    {
        double centerLeft = ComputeVisibleLeftFromPercent(50.0, monitorLeftDip, monitorWidthDip, visibleIslandWidthDip);
        return ComputePercentFromVisibleLeft(centerLeft + offsetXDip, monitorLeftDip, monitorWidthDip, visibleIslandWidthDip);
    }

    public static MonitorDescriptor? ResolveMonitorByIndex(IReadOnlyList<MonitorDescriptor> monitors, int monitorIndex)
    {
        if (monitors.Count == 0) return null;
        if (monitorIndex >= 0 && monitorIndex < monitors.Count)
            return monitors[monitorIndex];
        return monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];
    }

    public static SnapEvaluationResult EvaluateSnap(
        double proposedVisibleLeft,
        double monitorLeftDip,
        double monitorWidthDip,
        double visibleIslandWidthDip,
        bool snapEnabled,
        SnapStrength strength,
        double thresholdPx)
    {
        var (minX, maxX) = ComputeUsableRange(monitorLeftDip, monitorWidthDip, visibleIslandWidthDip);
        double clamped = Math.Clamp(proposedVisibleLeft, minX, maxX);

        if (!snapEnabled || strength == SnapStrength.Off)
        {
            double freePct = ComputePercentFromVisibleLeft(clamped, monitorLeftDip, monitorWidthDip, visibleIslandWidthDip);
            return new SnapEvaluationResult(clamped, freePct, null, null);
        }

        double effectiveThreshold = Math.Clamp(thresholdPx, 4.0, 80.0) * strength switch
        {
            SnapStrength.Gentle => 0.65,
            SnapStrength.Magnetic => 1.75,
            _ => 1.0
        };

        double centerX = (minX + maxX) * 0.5;
        if (Math.Abs(clamped - minX) <= effectiveThreshold)
            return new SnapEvaluationResult(minX, 0.0, "Left Edge (0%)", minX);

        if (Math.Abs(clamped - centerX) <= effectiveThreshold)
            return new SnapEvaluationResult(centerX, 50.0, "Centre (50%)", centerX);

        if (Math.Abs(clamped - maxX) <= effectiveThreshold)
            return new SnapEvaluationResult(maxX, 100.0, "Right Edge (100%)", maxX);

        double pct = ComputePercentFromVisibleLeft(clamped, monitorLeftDip, monitorWidthDip, visibleIslandWidthDip);
        return new SnapEvaluationResult(clamped, pct, null, null);
    }

    public ResolvedIslandPlacement ResolvePlacement(
        CustomizationProfile profile,
        IReadOnlyList<MonitorDescriptor> monitors,
        double visibleIslandWidthDip,
        int activeFollowMonitorIndex = 0,
        double shadowMargin = 14.0,
        double? shadowTopMargin = null)
    {
        double topMargin = shadowTopMargin ?? (profile.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line ? 0.0 : shadowMargin);
        if (monitors.Count == 0)
        {
            double left = ComputeVisibleLeftFromPercent(profile.HorizontalPositionPercent, 0, 1920, visibleIslandWidthDip);
            double topOffset = profile.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line ? 0 : profile.IslandOffsetY;
            var fallbackMon = new MonitorDescriptor(0, "PRIMARY", new System.Windows.Rect(0, 0, 1920, 1080), new System.Windows.Rect(0, 0, 1920, 1040), 1.0, true);
            return new ResolvedIslandPlacement(fallbackMon, 0, left, left - shadowMargin, topOffset - topMargin, profile.HorizontalPositionPercent, false);
        }

        int resolvedIdx = 0;
        bool fallbackUsed = false;

        if (profile.DisplayMode is DisplaySelectionMode.FollowActive or DisplaySelectionMode.All)
        {
            resolvedIdx = Math.Clamp(activeFollowMonitorIndex, 0, monitors.Count - 1);
        }
        else if (profile.DisplayMode == DisplaySelectionMode.Secondary && monitors.Count > 1)
        {
            resolvedIdx = 1;
        }
        else if (!string.IsNullOrWhiteSpace(profile.SelectedMonitorId))
        {
            int byId = -1;
            for (int i = 0; i < monitors.Count; i++)
            {
                if (string.Equals(monitors[i].DeviceName, profile.SelectedMonitorId, StringComparison.OrdinalIgnoreCase))
                {
                    byId = i;
                    break;
                }
            }

            if (byId >= 0)
            {
                resolvedIdx = byId;
            }
            else
            {
                // Saved monitor unavailable -> graceful fallback to primary monitor keeping relative %
                resolvedIdx = FindPrimaryMonitorIndex(monitors);
                fallbackUsed = true;
            }
        }
        else
        {
            resolvedIdx = Math.Clamp(profile.MonitorIndex, 0, monitors.Count - 1);
        }

        var mon = monitors[resolvedIdx];
        _activeRestoredMonitorId = mon.DeviceName;

        // If profile uses per-monitor record & matches current display, honor percent (resolution/DPI safe)
        var monRecord = _cachedMonitorPositions.FirstOrDefault(m =>
            string.Equals(m.MonitorId, mon.DeviceName, StringComparison.OrdinalIgnoreCase));

        double targetPct = !fallbackUsed && monRecord != null && string.Equals(profile.SelectedMonitorId, mon.DeviceName, StringComparison.OrdinalIgnoreCase)
            ? profile.HorizontalPositionPercent
            : monRecord != null && !fallbackUsed && string.IsNullOrEmpty(profile.SelectedMonitorId)
                ? monRecord.HorizontalPercent
                : profile.HorizontalPositionPercent;

        double visibleLeft = ComputeVisibleLeftFromPercent(
            targetPct,
            mon.BoundsDip.Left,
            mon.BoundsDip.Width,
            visibleIslandWidthDip);

        // Apply IslandOffsetX directly when HorizontalPositionPercent is at centre default (50%)
        if (Math.Abs(targetPct - 50.0) < 0.01 && Math.Abs(profile.IslandOffsetX) > 0.01)
        {
            var (minX, maxX) = ComputeUsableRange(mon.BoundsDip.Left, mon.BoundsDip.Width, visibleIslandWidthDip);
            visibleLeft = Math.Clamp(visibleLeft + profile.IslandOffsetX, minX, maxX);
            targetPct = ComputePercentFromVisibleLeft(visibleLeft, mon.BoundsDip.Left, mon.BoundsDip.Width, visibleIslandWidthDip);
        }

        double monTop = profile.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line
            ? mon.BoundsDip.Top
            : mon.WorkAreaDip.Top;

        double topOffsetY = profile.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line ? 0 : profile.IslandOffsetY;
        double clampedTop = Math.Clamp(monTop + topOffsetY, mon.BoundsDip.Top, Math.Max(mon.BoundsDip.Top, mon.BoundsDip.Bottom - 60));

        return new ResolvedIslandPlacement(
            mon,
            resolvedIdx,
            visibleLeft,
            visibleLeft - shadowMargin,
            clampedTop - topMargin,
            Math.Clamp(targetPct, 0.0, 100.0),
            fallbackUsed);
    }

    public async Task SaveHorizontalPositionAsync(
        MonitorDescriptor monitor,
        int monitorIndex,
        double horizontalPercent,
        double visibleLeftDip,
        double verticalOffsetY)
    {
        double clampedPct = Math.Clamp(horizontalPercent, 0.0, 100.0);
        var centerVisible = monitor.BoundsDip.Left + Math.Max(0, (monitor.BoundsDip.Width - 200) * 0.5);

        var rec = new MonitorPositionRecord
        {
            MonitorId = monitor.DeviceName,
            BoundsX = monitor.BoundsDip.Left,
            BoundsY = monitor.BoundsDip.Top,
            BoundsWidth = monitor.BoundsDip.Width,
            BoundsHeight = monitor.BoundsDip.Height,
            ResolutionWidth = (int)Math.Round(monitor.BoundsDip.Width * monitor.DpiScale),
            ResolutionHeight = (int)Math.Round(monitor.BoundsDip.Height * monitor.DpiScale),
            DpiScale = monitor.DpiScale,
            HorizontalX = visibleLeftDip,
            VerticalY = verticalOffsetY,
            HorizontalPercent = clampedPct,
            UpdatedAtUtc = DateTime.UtcNow
        };

        int existingIdx = _cachedMonitorPositions.FindIndex(m =>
            string.Equals(m.MonitorId, rec.MonitorId, StringComparison.OrdinalIgnoreCase));
        if (existingIdx >= 0)
            _cachedMonitorPositions[existingIdx] = rec;
        else
            _cachedMonitorPositions.Add(rec);

        await _repository.UpsertMonitorPositionAsync(rec);

        var updated = _settings.Current.Clone();
        updated.SelectedMonitorId = monitor.DeviceName;
        updated.MonitorIndex = monitorIndex;
        updated.HorizontalPositionPercent = clampedPct;
        updated.SavedHorizontalX = visibleLeftDip;
        updated.IslandOffsetX = Math.Round(visibleLeftDip - centerVisible, 1);
        await _settings.SaveAsync(updated);
    }

    private static int FindPrimaryMonitorIndex(IReadOnlyList<MonitorDescriptor> monitors)
    {
        for (int i = 0; i < monitors.Count; i++)
            if (monitors[i].IsPrimary) return i;
        return 0;
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
            PositionPersistenceRequested?.Invoke(this, EventArgs.Empty);
        else if (e.Mode == PowerModes.Resume)
            ScheduleDebouncedRestore();
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock)
            PositionPersistenceRequested?.Invoke(this, EventArgs.Empty);
        else if (e.Reason == SessionSwitchReason.SessionUnlock)
            ScheduleDebouncedRestore();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        // Debounce display/DPI re-enumeration so DWM finishes settling before repositioning
        ScheduleDebouncedRestore();
    }

    private void ScheduleDebouncedRestore()
    {
        try
        {
            _restoreDebounceTimer.Stop();
            _restoreDebounceTimer.Start();
        }
        catch { }
    }

    public void Dispose()
    {
        try
        {
            _restoreDebounceTimer.Stop();
            _restoreDebounceTimer.Dispose();
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
        }
        catch { }
    }
}
