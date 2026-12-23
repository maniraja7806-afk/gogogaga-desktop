using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.Services;
using GogoGaga.Windows.Interop;
using GogoGaga.Windows.Services;
using Microsoft.Win32;

namespace GogoGaga.Modules.ViewModels;

public sealed class ProcessRowViewModel
{
    public int Pid { get; init; }
    public string Name { get; init; } = string.Empty;
    public double CpuPercent { get; init; }
    public double MemoryMb { get; init; }
    public double DiskKbps { get; init; }
    public string Status { get; init; } = "Running";
    public bool IsBrowser { get; init; }
    public string? ExecutablePath { get; init; }
    public string MemoryDisplay => $"{MemoryMb:0.0} MB";
    public string CpuDisplay => $"{CpuPercent:0.0}%";
    public string DiskDisplay => $"{DiskKbps:0.0} KB/s";
    public ImageSource? Icon { get; init; }
    public bool IsProtected => SystemMonitorService.IsProtectedSystemProcess(Name, Pid);
}

public sealed record BrowserGroupSummary(string BrowserName, int ProcessCount, double TotalCpuPercent, double TotalMemoryMb, double TotalDiskKbps);

public sealed partial class SystemMonitorDashboardViewModel : ObservableObject, IDisposable
{
    private readonly SystemMonitorService _monitor;
    private readonly WindowsAudioService _audio;
    private readonly ISettingsService _settings;
    private readonly System.Timers.Timer _sampleTimer;

    // Bounded 60-second in-memory rolling ring buffers (max 60 samples)
    private const int MaxHistorySamples = 60;
    private readonly Queue<HistoryGraphPoint> _cpuBuffer = new(MaxHistorySamples);
    private readonly Queue<HistoryGraphPoint> _ramBuffer = new(MaxHistorySamples);
    private readonly Queue<HistoryGraphPoint> _diskBuffer = new(MaxHistorySamples);
    private readonly Queue<HistoryGraphPoint> _netBuffer = new(MaxHistorySamples);
    private readonly Dictionary<string, ImageSource?> _iconCache = new(StringComparer.OrdinalIgnoreCase);

    // Alert cooldown, recovery & hardware capability engine
    private readonly SystemAlertEvaluator _alertEvaluator = new();
    private bool _suppressVolumeWrite;

    public event EventHandler<string>? LiveSystemAlert;
    public event EventHandler<SystemAlertEntry>? SystemAlertRaised;
    public event EventHandler? MetricsUpdated;

    public ObservableCollection<DiskDriveInfoItem> Drives { get; } = new();
    public ObservableCollection<ProcessRowViewModel> TopProcesses { get; } = new();
    public ObservableCollection<BrowserGroupSummary> BrowserGroups { get; } = new();
    public ObservableCollection<SystemAlertEntry> RecentSystemAlerts { get; } = new();
    public IReadOnlyList<string> GraphMetrics { get; } = ["CPU", "Memory", "Disk", "Network"];
    private List<ProcessRowViewModel> _allSampledProcesses = new();

    [ObservableProperty] private string _processSortMode = "CPU"; // CPU, Memory, Disk
    [ObservableProperty] private string _processSearchQuery = string.Empty;
    [ObservableProperty] private ProcessRowViewModel? _selectedProcess;
    [ObservableProperty] private string _browserResourceBanner = "No active browser processes detected.";

    [ObservableProperty] private string _selectedGraphMetric = "CPU";
    [ObservableProperty] private IReadOnlyList<HistoryGraphPoint> _activeGraphPoints = [];
    [ObservableProperty] private double _graphMaxY = 100.0;
    [ObservableProperty] private string _graphUnit = "%";
    [ObservableProperty] private string _graphColorHex = "#38BDF8";
    [ObservableProperty] private string _graphCurrentText = "0%";
    [ObservableProperty] private string _graphMinText = "Min: 0%";
    [ObservableProperty] private string _graphMaxText = "Max: 0%";
    [ObservableProperty] private string _graphAvgText = "Avg: 0%";

    // CPU
    [ObservableProperty] private double _cpuPercent;
    [ObservableProperty] private string _cpuModel = "Detecting...";
    [ObservableProperty] private string _cpuCoreInfo = string.Empty;

    // Memory
    [ObservableProperty] private double _ramPercent;
    [ObservableProperty] private double _ramUsedGb;
    [ObservableProperty] private double _ramAvailableGb;
    [ObservableProperty] private double _ramTotalGb;

    // Disk
    [ObservableProperty] private DiskDriveInfoItem? _selectedDrive;
    [ObservableProperty] private double _diskReadKbps;
    [ObservableProperty] private double _diskWriteKbps;
    [ObservableProperty] private double _selectedDrivePercent;
    [ObservableProperty] private string _selectedDriveCapacityText = string.Empty;

    // Wi-Fi & Network
    [ObservableProperty] private string _wifiSsid = "Checking...";
    [ObservableProperty] private string _wifiStatus = "Disconnected";
    [ObservableProperty] private int _wifiSignalPercent;
    [ObservableProperty] private string _wifiAdapterName = string.Empty;
    [ObservableProperty] private double _networkDownKbps;
    [ObservableProperty] private double _networkUpKbps;

    // Battery
    [ObservableProperty] private bool _hasBattery;
    [ObservableProperty] private bool _isBatteryUnavailable;
    [ObservableProperty] private bool _isBatterySaverOn;
    [ObservableProperty] private bool _isFullyCharged;
    [ObservableProperty] private int _batteryPercent;
    [ObservableProperty] private bool _isCharging;
    [ObservableProperty] private string _batterySummary = "Checking...";
    [ObservableProperty] private string _batteryStateLabel = "Checking";
    [ObservableProperty] private string _batteryIconGlyph = "🔋";

    // Optional GPU & Thermal Telemetry (only displayed when hardware/OS exposes counters)
    [ObservableProperty] private bool _hasGpu;
    [ObservableProperty] private double _gpuPercent;
    [ObservableProperty] private string _gpuDisplay = "Not exposed by hardware";
    [ObservableProperty] private bool _hasTemperature;
    [ObservableProperty] private double _temperatureCelsius;
    [ObservableProperty] private string _temperatureDisplay = "Unavailable";
    [ObservableProperty] private bool _hasGpuTemperature;
    [ObservableProperty] private double _gpuTemperatureCelsius;
    [ObservableProperty] private string _gpuTemperatureDisplay = "Unavailable on this adapter";
    [ObservableProperty] private string _hardwareCapabilityBanner = string.Empty;

    // Volume
    [ObservableProperty] private int _masterVolumePercent;
    [ObservableProperty] private bool _isOutputMuted;
    [ObservableProperty] private string _outputDeviceName = string.Empty;
    [ObservableProperty] private string _inputDeviceSummary = string.Empty;

    // Top Processes
    [ObservableProperty] private bool _sortByCpu = true;
    [ObservableProperty] private string _processActionStatus = string.Empty;
    [ObservableProperty] private string _uptimeText = string.Empty;

    private int _procTickCounter;

    public SystemMonitorDashboardViewModel(
        SystemMonitorService monitor,
        WindowsAudioService audio,
        ISettingsService settings)
    {
        _monitor = monitor;
        _audio = audio;
        _settings = settings;

        _sampleTimer = new System.Timers.Timer(1000);
        _sampleTimer.Elapsed += async (_, _) => await SampleOnceAsync();
        _sampleTimer.Start();
        try { SystemEvents.PowerModeChanged += OnSystemPowerModeChanged; } catch { }
        _ = SampleOnceAsync();
    }

    private void OnSystemPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode is PowerModes.StatusChange or PowerModes.Resume)
        {
            _ = SampleOnceAsync();
        }
    }

    public Task SampleImmediateAsync() => SampleOnceAsync();

    [RelayCommand]
    public void ClearSystemAlerts() => RecentSystemAlerts.Clear();

    partial void OnSelectedGraphMetricChanged(string value) => RefreshGraphBinding();
    partial void OnSelectedDriveChanged(DiskDriveInfoItem? value) => UpdateSelectedDriveText();
    partial void OnSortByCpuChanged(bool value) => _ = RefreshProcessesAsync();
    partial void OnProcessSearchQueryChanged(string value) => ApplyProcessFilter();
    partial void OnProcessSortModeChanged(string value) => _ = RefreshProcessesAsync();

    partial void OnMasterVolumePercentChanged(int value)
    {
        if (!_suppressVolumeWrite)
            _audio.SetMasterVolume(value);
    }

    [RelayCommand]
    public void ToggleMute()
    {
        IsOutputMuted = _audio.ToggleOutputMute();
    }

    [RelayCommand]
    public void SetSamplingIntervalMs(int intervalMs)
    {
        _sampleTimer.Interval = Math.Clamp(intervalMs, 500, 10000);
    }

    public void SelectGraphMetric(string metric)
    {
        SelectedGraphMetric = metric;
    }

    [RelayCommand]
    public void SetProcessSort(string mode)
    {
        ProcessSortMode = mode;
        SortByCpu = !string.Equals(mode, "Memory", StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand]
    public async Task RefreshProcessesAsync()
    {
        var procs = await Task.Run(() => _monitor.SampleTopProcesses(ProcessSortMode, 80));
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            _allSampledProcesses = procs.Select(p =>
            {
                ImageSource? icon = null;
                if (!string.IsNullOrEmpty(p.ExecutablePath) && !_iconCache.TryGetValue(p.ExecutablePath, out icon))
                {
                    icon = DesktopWindowHelper.ExtractFileIcon(p.ExecutablePath);
                    _iconCache[p.ExecutablePath] = icon;
                }
                else if (!string.IsNullOrEmpty(p.ExecutablePath))
                {
                    _iconCache.TryGetValue(p.ExecutablePath, out icon);
                }

                return new ProcessRowViewModel
                {
                    Pid = p.Pid,
                    Name = p.Name,
                    CpuPercent = p.CpuPercent,
                    MemoryMb = p.MemoryMb,
                    DiskKbps = p.DiskKbps,
                    Status = p.Status,
                    IsBrowser = p.IsBrowser,
                    ExecutablePath = p.ExecutablePath,
                    Icon = icon
                };
            }).ToList();

            // Group browser processes (OS process-level metrics; per-tab breakdown requires browser extension/diagnostic integration)
            var groups = _allSampledProcesses
                .Where(p => p.IsBrowser)
                .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => new BrowserGroupSummary(
                    g.Key,
                    g.Count(),
                    Math.Round(g.Sum(x => x.CpuPercent), 1),
                    Math.Round(g.Sum(x => x.MemoryMb), 1),
                    Math.Round(g.Sum(x => x.DiskKbps), 1)))
                .OrderByDescending(b => b.TotalCpuPercent + b.TotalMemoryMb / 100.0)
                .ToList();

            BrowserGroups.Clear();
            foreach (var bg in groups) BrowserGroups.Add(bg);

            BrowserResourceBanner = groups.Count > 0
                ? $"Browsers active: {string.Join(" | ", groups.Select(b => $"{b.BrowserName} ({b.ProcessCount} procs: {b.TotalCpuPercent:0.0}% CPU, {b.TotalMemoryMb:0} MB)"))}"
                : "No major browser processes currently running.";

            ApplyProcessFilter();
        });
    }

    private void ApplyProcessFilter()
    {
        TopProcesses.Clear();
        var filtered = _allSampledProcesses
            .Where(p => string.IsNullOrWhiteSpace(ProcessSearchQuery) ||
                        p.Name.Contains(ProcessSearchQuery, StringComparison.OrdinalIgnoreCase) ||
                        p.Pid.ToString().Contains(ProcessSearchQuery, StringComparison.Ordinal))
            .Take(10); // Top 10 for active sort (CPU / Memory / Disk)
        foreach (var item in filtered)
            TopProcesses.Add(item);
    }

    public (bool Success, string Message) EndProcessConfirmed(ProcessRowViewModel? proc)
    {
        if (proc == null) return (false, "No process selected.");
        var res = SystemMonitorService.TryTerminateProcess(proc.Pid, proc.Name);
        ProcessActionStatus = res.Message;
        _ = RefreshProcessesAsync();
        return res;
    }

    private async Task SampleOnceAsync()
    {
        if (!_settings.Current.SystemMonitorEnabled) return;

        var snap = await Task.Run(() => _monitor.CaptureSnapshot());
        var audio = await Task.Run(() => _audio.GetSnapshot());
        var (hasGpu, gpuPct, hasCpuTemp, cpuTempC, hasGpuTemp, gpuTempC) = (_procTickCounter % 2 == 0)
            ? await Task.Run(SystemMonitorService.SampleOptionalGpuAndThermal)
            : (HasGpu, GpuPercent, HasTemperature, TemperatureCelsius, HasGpuTemperature, GpuTemperatureCelsius);
        var now = DateTime.Now;

        EnqueueBounded(_cpuBuffer, new HistoryGraphPoint(now, snap.CpuPercent, "CPU"));
        EnqueueBounded(_ramBuffer, new HistoryGraphPoint(now, snap.RamPercent, "Memory"));
        EnqueueBounded(_diskBuffer, new HistoryGraphPoint(now, Math.Round((snap.DiskReadKbps + snap.DiskWriteKbps) / 1024.0, 2), "Disk"));
        EnqueueBounded(_netBuffer, new HistoryGraphPoint(now, Math.Round(snap.NetworkDownKbps + snap.NetworkUpKbps, 1), "Network"));

        _procTickCounter++;
        bool refreshProcs = _procTickCounter % 2 == 1;

        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            CpuPercent = Math.Round(snap.CpuPercent, 1);
            CpuModel = snap.CpuModelName;
            CpuCoreInfo = $"{snap.LogicalProcessors} Logical Processors";

            RamPercent = snap.RamPercent;
            RamUsedGb = snap.RamUsedGb;
            RamAvailableGb = snap.RamAvailableGb;
            RamTotalGb = snap.RamTotalGb;

            DiskReadKbps = snap.DiskReadKbps;
            DiskWriteKbps = snap.DiskWriteKbps;

            var prevDriveName = SelectedDrive?.Name;
            bool drivesChanged = Drives.Count != snap.Drives.Count;
            if (!drivesChanged)
            {
                for (int i = 0; i < snap.Drives.Count; i++)
                {
                    if (!string.Equals(Drives[i].Name, snap.Drives[i].Name, StringComparison.OrdinalIgnoreCase) ||
                        Math.Abs(Drives[i].FreeGb - snap.Drives[i].FreeGb) > 0.09)
                    {
                        drivesChanged = true;
                        break;
                    }
                }
            }
            if (drivesChanged)
            {
                Drives.Clear();
                foreach (var d in snap.Drives) Drives.Add(d);
            }
            SelectedDrive = Drives.FirstOrDefault(d => d.Name == prevDriveName) ?? Drives.FirstOrDefault();
            UpdateSelectedDriveText();

            WifiSsid = snap.Wifi.Ssid;
            WifiStatus = snap.Wifi.ConnectionStatus;
            WifiSignalPercent = snap.Wifi.SignalPercent;
            WifiAdapterName = snap.Wifi.AdapterName;
            NetworkDownKbps = snap.NetworkDownKbps;
            NetworkUpKbps = snap.NetworkUpKbps;

            HasBattery = snap.HasBattery;
            IsBatteryUnavailable = snap.IsBatteryUnavailable;
            IsBatterySaverOn = snap.IsBatterySaverOn;
            IsFullyCharged = snap.IsFullyCharged;
            BatteryPercent = snap.BatteryPercent;
            IsCharging = snap.IsCharging;
            BatterySummary = snap.BatteryStatusText;
            BatteryStateLabel = snap.BatteryStateLabel;
            BatteryIconGlyph = !snap.HasBattery ? "🔌"
                : snap.IsBatteryUnavailable ? "❓"
                : snap.IsFullyCharged ? "🔌"
                : snap.IsCharging ? "⚡"
                : snap.BatteryPercent <= 15 ? "🪫"
                : "🔋";

            HasGpu = hasGpu;
            GpuPercent = gpuPct;
            GpuDisplay = hasGpu ? $"{gpuPct:0.0}%" : "Unavailable on this adapter";
            HasTemperature = hasCpuTemp;
            TemperatureCelsius = cpuTempC;
            TemperatureDisplay = hasCpuTemp ? $"{cpuTempC:0.0} °C" : "Unsupported on this hardware";
            HasGpuTemperature = hasGpuTemp;
            GpuTemperatureCelsius = gpuTempC;
            GpuTemperatureDisplay = hasGpuTemp ? $"{gpuTempC:0.0} °C" : "Unsupported by GPU driver";
            HardwareCapabilityBanner =
                $"Battery: {(snap.HasBattery ? (snap.IsBatteryUnavailable ? "Unavailable" : "Native OS") : "Desktop AC")}  •  " +
                $"GPU: {(hasGpu ? "Supported" : "Unsupported")}  •  " +
                $"CPU Temp: {(hasCpuTemp ? "Supported" : "Unsupported")}  •  " +
                $"GPU Temp: {(hasGpuTemp ? "Supported" : "Unsupported")}";

            _suppressVolumeWrite = true;
            MasterVolumePercent = audio.MasterVolumePercent;
            _suppressVolumeWrite = false;
            IsOutputMuted = audio.IsOutputMuted;
            OutputDeviceName = audio.OutputDeviceName;
            InputDeviceSummary = audio.HasInputDevice
                ? $"{audio.InputDeviceName} {(audio.IsInputMuted ? "(Muted)" : "(Active)")}"
                : "No microphone detected";

            UptimeText = $"{(int)snap.Uptime.TotalHours}h {snap.Uptime.Minutes:00}m";
            RefreshGraphBinding();
            EvaluateAlerts(snap, audio, hasGpu, gpuPct, hasCpuTemp, cpuTempC, hasGpuTemp, gpuTempC);
            MetricsUpdated?.Invoke(this, EventArgs.Empty);
        });

        if (refreshProcs)
            await RefreshProcessesAsync();
    }

    private void UpdateSelectedDriveText()
    {
        if (SelectedDrive == null)
        {
            SelectedDrivePercent = 0;
            SelectedDriveCapacityText = "No drive detected";
            return;
        }
        SelectedDrivePercent = SelectedDrive.UsedPercent;
        SelectedDriveCapacityText = $"{SelectedDrive.UsedGb:0.0} / {SelectedDrive.TotalGb:0.0} GB used ({SelectedDrive.FreeGb:0.0} GB free)";
    }

    private void RefreshGraphBinding()
    {
        IReadOnlyList<HistoryGraphPoint> list = SelectedGraphMetric switch
        {
            "Memory" => _ramBuffer.ToList(),
            "Disk" => _diskBuffer.ToList(),
            "Network" => _netBuffer.ToList(),
            _ => _cpuBuffer.ToList()
        };

        ActiveGraphPoints = list;

        (GraphColorHex, GraphUnit, double floorMax) = SelectedGraphMetric switch
        {
            "Memory" => ("#A855F7", "%", 100.0),
            "Disk" => ("#F59E0B", " MB/s", 10.0),
            "Network" => ("#10B981", " KB/s", 256.0),
            _ => ("#38BDF8", "%", 100.0)
        };

        if (list.Count == 0)
        {
            GraphMaxY = floorMax;
            GraphCurrentText = $"0{GraphUnit}";
            GraphMinText = $"Min: 0{GraphUnit}";
            GraphMaxText = $"Max: 0{GraphUnit}";
            GraphAvgText = $"Avg: 0{GraphUnit}";
            return;
        }

        double min = list.Min(p => p.Value);
        double max = list.Max(p => p.Value);
        double avg = list.Average(p => p.Value);
        double cur = list[^1].Value;

        GraphMaxY = SelectedGraphMetric is "CPU" or "Memory"
            ? 100.0
            : Math.Max(floorMax, max * 1.25);

        GraphCurrentText = $"{cur:0.#}{GraphUnit}";
        GraphMinText = $"Min: {min:0.#}{GraphUnit}";
        GraphMaxText = $"Max: {max:0.#}{GraphUnit}";
        GraphAvgText = $"Avg: {avg:0.#}{GraphUnit}";
    }

    private void EvaluateAlerts(
        SystemMetricsSnapshot snap,
        AudioEndpointSnapshot audio,
        bool hasGpu,
        double gpuPct,
        bool hasCpuTemp,
        double cpuTempC,
        bool hasGpuTemp,
        double gpuTempC)
    {
        var p = _settings.Current;
        var procItems = _allSampledProcesses
            .Select(x => new ProcessResourceItem(x.Pid, x.Name, x.CpuPercent, x.MemoryMb, x.DiskKbps, x.Status, x.IsBrowser, x.ExecutablePath))
            .ToList();

        var alerts = _alertEvaluator.Evaluate(
            p, snap, audio, hasGpu, gpuPct, hasCpuTemp, cpuTempC, hasGpuTemp, gpuTempC, procItems, DateTime.UtcNow);

        foreach (var entry in alerts)
        {
            if (entry.Priority < p.GlobalAlertPriority)
                continue;

            RecentSystemAlerts.Insert(0, entry);
            while (RecentSystemAlerts.Count > 40)
            {
                RecentSystemAlerts.RemoveAt(RecentSystemAlerts.Count - 1);
            }

            SystemAlertRaised?.Invoke(this, entry);
            if (p.AlertBehavior == AlertBehaviorMode.NotchAndBanner)
            {
                LiveSystemAlert?.Invoke(this, entry.Message);
            }
        }
    }

    private static void EnqueueBounded(Queue<HistoryGraphPoint> q, HistoryGraphPoint pt)
    {
        if (q.Count >= MaxHistorySamples) q.Dequeue();
        q.Enqueue(pt);
    }

    public void Dispose()
    {
        try { SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged; } catch { }
        _sampleTimer.Dispose();
    }
}
