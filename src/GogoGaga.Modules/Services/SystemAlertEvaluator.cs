using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.Services;

public sealed record SystemAlertEntry(
    string Id,
    string Key,
    string Category,
    AlertPriority Priority,
    string Title,
    string Message,
    DateTime TimestampLocal,
    bool IsRecovery = false);

public sealed record HardwareTelemetryCapabilities(
    bool HasBattery,
    bool BatteryTelemetryAvailable,
    bool HasGpuCounter,
    bool HasCpuTemperature,
    bool HasGpuTemperature,
    bool HasStorageInfo);

/// <summary>
/// Evaluates real OS/hardware metrics against configurable per-category alert thresholds,
/// maintaining cooldowns, recovery hysteresis, and hardware capability status without fake data.
/// </summary>
public sealed class SystemAlertEvaluator
{
    private readonly Dictionary<string, DateTime> _cooldownsUtc = new(StringComparer.Ordinal);
    private readonly HashSet<string> _activeConditions = new(StringComparer.Ordinal);
    private readonly Queue<DateTime> _networkFlapTimesUtc = new();
    private readonly HashSet<string> _knownDrives = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _unresponsiveApps = new(StringComparer.OrdinalIgnoreCase);

    private bool? _prevNetConnected;
    private bool? _prevWifiConnected;
    private bool? _prevCharging;
    private bool? _prevPowerSaver;
    private bool? _prevMuted;
    private string? _prevOutputDevice;
    private bool _drivesInitialized;

    public TimeSpan DefaultCooldown { get; set; } = TimeSpan.FromSeconds(60);

    public IReadOnlyList<SystemAlertEntry> Evaluate(
        CustomizationProfile profile,
        SystemMetricsSnapshot snap,
        AudioEndpointSnapshot audio,
        bool hasGpu,
        double gpuPercent,
        bool hasCpuTemp,
        double cpuTempC,
        bool hasGpuTemp,
        double gpuTempC,
        IReadOnlyList<ProcessResourceItem>? sampledProcesses,
        DateTime utcNow)
    {
        var fired = new List<SystemAlertEntry>();

        // 1. SYSTEM ALERTS
        if (profile.AlertHighCpuEnabled)
        {
            EvaluateThresholdWithRecovery(
                fired, "HighCpu", "System", AlertPriority.High,
                snap.CpuPercent >= profile.AlertHighCpuThreshold,
                snap.CpuPercent <= Math.Max(15, profile.AlertHighCpuThreshold - 15),
                "High CPU Usage", $"CPU at {snap.CpuPercent:0}% (threshold {profile.AlertHighCpuThreshold:0}%)",
                profile.AlertResourceRecoveryEnabled, $"CPU usage recovered ({snap.CpuPercent:0}%)",
                utcNow);
        }

        if (profile.AlertHighRamEnabled)
        {
            EvaluateThresholdWithRecovery(
                fired, "HighRam", "System", AlertPriority.High,
                snap.RamPercent >= profile.AlertHighRamThreshold,
                snap.RamPercent <= Math.Max(20, profile.AlertHighRamThreshold - 12),
                "High Memory Usage", $"RAM at {snap.RamPercent:0}% ({snap.RamUsedGb:0.1}/{snap.RamTotalGb:0.1} GB)",
                profile.AlertResourceRecoveryEnabled, $"Memory usage recovered ({snap.RamPercent:0}%)",
                utcNow);
        }

        if (profile.AlertSystemPerformanceWarningEnabled)
        {
            bool sustainedPressure = snap.CpuPercent >= 85 && snap.RamPercent >= 85;
            bool recovered = snap.CpuPercent <= 68 && snap.RamPercent <= 75;
            EvaluateThresholdWithRecovery(
                fired, "SysPerf", "System", AlertPriority.Critical,
                sustainedPressure, recovered,
                "System Performance Warning", $"Combined load high (CPU {snap.CpuPercent:0}% • RAM {snap.RamPercent:0}%)",
                profile.AlertResourceRecoveryEnabled, "System performance pressure returned to normal",
                utcNow);
        }

        if (hasCpuTemp && profile.AlertCpuTempEnabled)
        {
            EvaluateThresholdWithRecovery(
                fired, "CpuTemp", "System", AlertPriority.Critical,
                cpuTempC >= profile.AlertCpuTempThresholdC,
                cpuTempC <= profile.AlertCpuTempThresholdC - 8,
                "High CPU Temperature", $"Thermal zone at {cpuTempC:0.0} °C",
                profile.AlertResourceRecoveryEnabled, $"Temperature cooled down ({cpuTempC:0.0} °C)",
                utcNow);
        }

        if (hasGpu && profile.AlertHighGpuEnabled)
        {
            EvaluateThresholdWithRecovery(
                fired, "HighGpu", "System", AlertPriority.High,
                gpuPercent >= profile.AlertHighGpuThreshold,
                gpuPercent <= Math.Max(15, profile.AlertHighGpuThreshold - 15),
                "High GPU Usage", $"GPU engine at {gpuPercent:0}%",
                profile.AlertResourceRecoveryEnabled, $"GPU usage recovered ({gpuPercent:0}%)",
                utcNow);
        }

        if (hasGpuTemp && profile.AlertGpuTempEnabled)
        {
            EvaluateThresholdWithRecovery(
                fired, "GpuTemp", "System", AlertPriority.Critical,
                gpuTempC >= profile.AlertGpuTempThresholdC,
                gpuTempC <= profile.AlertGpuTempThresholdC - 8,
                "High GPU Temperature", $"GPU temperature at {gpuTempC:0.0} °C",
                profile.AlertResourceRecoveryEnabled, $"GPU temperature normalized ({gpuTempC:0.0} °C)",
                utcNow);
        }

        // 2. BATTERY ALERTS (only when real battery telemetry is present & valid)
        if (snap.HasBattery && !snap.IsBatteryUnavailable)
        {
            if (profile.AlertBatteryCriticalEnabled && !snap.IsCharging && snap.BatteryPercent <= profile.AlertBatteryCriticalThreshold)
            {
                TryAddCooldown(fired, "BatCritical", "Battery", AlertPriority.Critical,
                    "Critical Battery", $"Battery critically low: {snap.BatteryPercent}%", utcNow);
            }
            else if (profile.AlertBatteryLowEnabled && !snap.IsCharging && snap.BatteryPercent <= profile.AlertBatteryLowThreshold)
            {
                TryAddCooldown(fired, "BatLow", "Battery", AlertPriority.High,
                    "Low Battery", $"Battery low: {snap.BatteryPercent}%", utcNow);
            }

            if (profile.AlertChargingStartedEnabled && _prevCharging == false && snap.IsCharging)
            {
                TryAddCooldown(fired, "ChargingStart", "Battery", AlertPriority.Normal,
                    "Charging Started", $"Charger connected ({snap.BatteryPercent}%)", utcNow);
            }

            if (profile.AlertChargerDisconnectedEnabled && _prevCharging == true && !snap.IsCharging)
            {
                TryAddCooldown(fired, "ChargerUnplugged", "Battery", AlertPriority.Normal,
                    "Charger Disconnected", $"On battery power ({snap.BatteryPercent}%)", utcNow);
            }

            if ((profile.AlertBatteryFullEnabled || profile.AlertChargingCompletedEnabled) && snap.IsFullyCharged)
            {
                if (!_activeConditions.Contains("BatFull"))
                {
                    _activeConditions.Add("BatFull");
                    TryAddCooldown(fired, "BatFull", "Battery", AlertPriority.Low,
                        "Battery Fully Charged", $"Battery charged to {snap.BatteryPercent}%", utcNow);
                }
            }
            else if (snap.BatteryPercent < 96)
            {
                _activeConditions.Remove("BatFull");
            }

            if (profile.AlertPowerSaverEnabled && _prevPowerSaver == false && snap.IsBatterySaverOn)
            {
                TryAddCooldown(fired, "PowerSaver", "Battery", AlertPriority.Normal,
                    "Power Saver Enabled", "Windows Battery Saver mode turned on", utcNow);
            }

            _prevCharging = snap.IsCharging;
            _prevPowerSaver = snap.IsBatterySaverOn;
        }
        else
        {
            _prevCharging = null;
            _prevPowerSaver = null;
        }

        // 3. STORAGE ALERTS
        var sysDrive = snap.Drives.FirstOrDefault();
        if (sysDrive != null)
        {
            if (profile.AlertDiskCriticalEnabled && sysDrive.FreeGb <= profile.AlertDiskCriticalThresholdGb)
            {
                TryAddCooldown(fired, "DiskCritical", "Storage", AlertPriority.Critical,
                    "Disk Critically Full", $"{sysDrive.Name} has only {sysDrive.FreeGb:0.1} GB free", utcNow);
            }
            else if (profile.AlertLowDiskEnabled && sysDrive.FreeGb <= profile.AlertLowDiskThresholdGb)
            {
                TryAddCooldown(fired, "DiskLow", "Storage", AlertPriority.High,
                    "Disk Almost Full", $"{sysDrive.Name} low space: {sysDrive.FreeGb:0.1} GB free", utcNow);
            }
        }

        var currentDriveNames = snap.Drives.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (_drivesInitialized && profile.AlertStorageDisconnectedEnabled)
        {
            foreach (var removed in _knownDrives.Where(d => !currentDriveNames.Contains(d)).ToList())
            {
                TryAddCooldown(fired, $"DriveRemoved:{removed}", "Storage", AlertPriority.Normal,
                    "Storage Disconnected", $"Drive {removed} was disconnected", utcNow);
            }
        }
        _knownDrives.Clear();
        foreach (var d in currentDriveNames) _knownDrives.Add(d);
        _drivesInitialized = true;

        // 4. NETWORK ALERTS
        bool netConnected = !string.Equals(snap.Wifi.ConnectionStatus, "Disconnected", StringComparison.OrdinalIgnoreCase);
        bool wifiConnected = string.Equals(snap.Wifi.ConnectionStatus, "Connected", StringComparison.OrdinalIgnoreCase);

        if (_prevNetConnected.HasValue && _prevNetConnected.Value != netConnected)
        {
            _networkFlapTimesUtc.Enqueue(utcNow);
            while (_networkFlapTimesUtc.Count > 0 && (utcNow - _networkFlapTimesUtc.Peek()) > TimeSpan.FromMinutes(3))
            {
                _networkFlapTimesUtc.Dequeue();
            }

            if (profile.AlertNetworkUnstableEnabled && _networkFlapTimesUtc.Count >= 3)
            {
                TryAddCooldown(fired, "NetUnstable", "Network", AlertPriority.High,
                    "Network Unstable", "Network connection dropped and reconnected repeatedly", utcNow);
            }
        }

        if (profile.AlertNetworkDisconnectedEnabled && _prevNetConnected == true && !netConnected)
        {
            TryAddCooldown(fired, "NetDown", "Network", AlertPriority.High,
                "Wi-Fi / Network Disconnected", "No active network adapter connected", utcNow);
        }
        else if (profile.AlertInternetRestoredEnabled && _prevNetConnected == false && netConnected)
        {
            TryAddCooldown(fired, "NetRestored", "Network", AlertPriority.Normal,
                "Internet Connection Restored", $"Connected via {snap.Wifi.Ssid}", utcNow);
        }

        if (profile.AlertWifiReconnectedEnabled && _prevWifiConnected == false && wifiConnected)
        {
            TryAddCooldown(fired, "WifiReconnected", "Network", AlertPriority.Normal,
                "Wi-Fi Reconnected", $"Connected to {snap.Wifi.Ssid} ({snap.Wifi.SignalPercent}%)", utcNow);
        }

        if (profile.AlertNetworkSpeedLowEnabled && netConnected && snap.NetworkDownKbps > 0.1 && snap.NetworkDownKbps < profile.AlertNetworkSpeedMinKbps)
        {
            TryAddCooldown(fired, "NetSpeedLow", "Network", AlertPriority.Low,
                "Slow Network Speed", $"Download {snap.NetworkDownKbps:0.0} KB/s (< {profile.AlertNetworkSpeedMinKbps:0} KB/s)", utcNow);
        }

        _prevNetConnected = netConnected;
        _prevWifiConnected = wifiConnected;

        // 5. AUDIO ALERTS
        if (profile.AlertVolumeMutedEnabled && _prevMuted == false && audio.IsOutputMuted)
        {
            TryAddCooldown(fired, "VolMuted", "Audio", AlertPriority.Low,
                "Volume Muted", "Master audio output muted", utcNow);
        }
        else if (profile.AlertVolumeUnmutedEnabled && _prevMuted == true && !audio.IsOutputMuted)
        {
            TryAddCooldown(fired, "VolUnmuted", "Audio", AlertPriority.Low,
                "Volume Unmuted", $"Audio unmuted ({audio.MasterVolumePercent}%)", utcNow);
        }

        if (profile.AlertVolumeAboveEnabled && !audio.IsOutputMuted && audio.MasterVolumePercent >= profile.AlertVolumeAboveThreshold)
        {
            TryAddCooldown(fired, "VolHigh", "Audio", AlertPriority.Normal,
                "High Volume", $"Volume at {audio.MasterVolumePercent}% (threshold {profile.AlertVolumeAboveThreshold}%)", utcNow);
        }

        if (profile.AlertAudioDeviceChangedEnabled
            && !string.IsNullOrWhiteSpace(_prevOutputDevice)
            && !string.IsNullOrWhiteSpace(audio.OutputDeviceName)
            && !string.Equals(_prevOutputDevice, audio.OutputDeviceName, StringComparison.OrdinalIgnoreCase))
        {
            TryAddCooldown(fired, "AudioDeviceChanged", "Audio", AlertPriority.Normal,
                "Audio Output Changed", $"Switched to {audio.OutputDeviceName}", utcNow);
        }

        _prevMuted = audio.IsOutputMuted;
        _prevOutputDevice = audio.OutputDeviceName;

        // 6. APPLICATION ALERTS (Process.Responding state transitions)
        if (sampledProcesses != null)
        {
            var currentlyHung = sampledProcesses
                .Where(p => string.Equals(p.Status, "Not Responding", StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (profile.AlertAppNotRespondingEnabled)
            {
                foreach (var app in currentlyHung)
                {
                    if (_unresponsiveApps.Add(app))
                    {
                        TryAddCooldown(fired, $"AppHung:{app}", "Application", AlertPriority.High,
                            "Application Not Responding", $"{app} stopped responding", utcNow);
                    }
                }
            }

            foreach (var prevApp in _unresponsiveApps.ToList())
            {
                if (!currentlyHung.Contains(prevApp))
                {
                    _unresponsiveApps.Remove(prevApp);
                    if (profile.AlertAppRecoveredEnabled)
                    {
                        TryAddCooldown(fired, $"AppRecovered:{prevApp}", "Application", AlertPriority.Normal,
                            "Application Recovered", $"{prevApp} is responding normally again", utcNow, isRecovery: true);
                    }
                }
            }
        }

        return fired;
    }

    private void EvaluateThresholdWithRecovery(
        List<SystemAlertEntry> fired,
        string key,
        string category,
        AlertPriority priority,
        bool isTriggered,
        bool isRecovered,
        string title,
        string message,
        bool notifyRecovery,
        string recoveryMessage,
        DateTime utcNow)
    {
        if (isTriggered)
        {
            _activeConditions.Add(key);
            TryAddCooldown(fired, key, category, priority, title, message, utcNow);
        }
        else if (isRecovered && _activeConditions.Remove(key) && notifyRecovery)
        {
            TryAddCooldown(fired, $"{key}:Rec", category, AlertPriority.Low, $"{title} Recovered", recoveryMessage, utcNow, isRecovery: true);
        }
    }

    private void TryAddCooldown(
        List<SystemAlertEntry> fired,
        string key,
        string category,
        AlertPriority priority,
        string title,
        string message,
        DateTime utcNow,
        bool isRecovery = false)
    {
        if (_cooldownsUtc.TryGetValue(key, out var lastUtc) && (utcNow - lastUtc) < DefaultCooldown)
            return;

        _cooldownsUtc[key] = utcNow;
        fired.Add(new SystemAlertEntry(Guid.NewGuid().ToString("N")[..8], key, category, priority, title, message, utcNow.ToLocalTime(), isRecovery));
    }
}
