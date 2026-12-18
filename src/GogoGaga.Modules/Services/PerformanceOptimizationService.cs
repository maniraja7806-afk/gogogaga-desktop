using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.Services;

public sealed class PerformanceOptimizationService : IDisposable
{
    private readonly ISettingsService _settings;
    private readonly SystemMonitorService _sysMon;
    private readonly System.Timers.Timer _powerCheckTimer;

    public PowerOptimizationMode EffectiveMode { get; private set; } = PowerOptimizationMode.Balanced;
    public int EffectiveMascotFps { get; private set; } = 45;
    public int EffectiveMonitorIntervalMs { get; private set; } = 1000;
    public bool AreDecorativeEffectsPaused { get; private set; }
    public bool IsRunningOnBattery { get; private set; }
    public int BatteryPercent { get; private set; } = 100;
    public bool HasBattery { get; private set; }

    public event EventHandler? OptimizationUpdated;

    public PerformanceOptimizationService(ISettingsService settings, SystemMonitorService sysMon)
    {
        _settings = settings;
        _sysMon = sysMon;
        _settings.ProfileChanged += (_, _) => Recalculate();
        _powerCheckTimer = new System.Timers.Timer(15000);
        _powerCheckTimer.Elapsed += (_, _) => Recalculate();
        _powerCheckTimer.Start();
        Recalculate();
    }

    public void Recalculate()
    {
        var snap = _sysMon.CaptureSnapshot();
        HasBattery = snap.HasBattery;
        BatteryPercent = snap.BatteryPercent;
        IsRunningOnBattery = snap.HasBattery && !snap.IsCharging;

        var p = _settings.Current;
        var target = p.PowerMode;
        if (p.AutoBatteryOptimization && IsRunningOnBattery && target != PowerOptimizationMode.BatterySaver)
        {
            target = snap.BatteryPercent <= 25 ? PowerOptimizationMode.BatterySaver : PowerOptimizationMode.Balanced;
        }

        EffectiveMode = target;
        switch (target)
        {
            case PowerOptimizationMode.Performance:
                EffectiveMascotFps = 60;
                EffectiveMonitorIntervalMs = 1000;
                AreDecorativeEffectsPaused = false;
                break;

            case PowerOptimizationMode.BatterySaver:
                EffectiveMascotFps = 20;
                EffectiveMonitorIntervalMs = 4000;
                AreDecorativeEffectsPaused = IsRunningOnBattery;
                break;

            default: // Balanced
                EffectiveMascotFps = IsRunningOnBattery ? 30 : 45;
                EffectiveMonitorIntervalMs = IsRunningOnBattery ? 2000 : 1000;
                AreDecorativeEffectsPaused = false;
                break;
        }

        OptimizationUpdated?.Invoke(this, EventArgs.Empty);
    }

    public double GetMeasuredProcessMemoryMb()
    {
        try
        {
            using var proc = Process.GetCurrentProcess();
            return proc.WorkingSet64 / (1024.0 * 1024.0);
        }
        catch { return 0; }
    }

    public void Dispose() => _powerCheckTimer.Dispose();
}

public sealed partial class BatterySaverViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly PerformanceOptimizationService _optimizer;

    public IReadOnlyList<PowerOptimizationMode> Modes { get; } = Enum.GetValues<PowerOptimizationMode>();

    [ObservableProperty] private PowerOptimizationMode _selectedMode;
    [ObservableProperty] private bool _autoOptimizeOnBattery;
    [ObservableProperty] private string _powerStateText = "Detecting...";
    [ObservableProperty] private string _effectiveModeText = "Balanced";
    [ObservableProperty] private string _mascotFpsText = "45 FPS";
    [ObservableProperty] private string _monitorIntervalText = "1000 ms";
    [ObservableProperty] private string _decorativeEffectsText = "Active";
    [ObservableProperty] private string _memoryFootprintText = "0 MB";

    public BatterySaverViewModel(ISettingsService settings, PerformanceOptimizationService optimizer)
    {
        _settings = settings;
        _optimizer = optimizer;
        _optimizer.OptimizationUpdated += (_, _) =>
            System.Windows.Application.Current?.Dispatcher.InvokeAsync(SyncTelemetry);
        Load();
    }

    public void Load()
    {
        SelectedMode = _settings.Current.PowerMode;
        AutoOptimizeOnBattery = _settings.Current.AutoBatteryOptimization;
        SyncTelemetry();
    }

    private void SyncTelemetry()
    {
        PowerStateText = !_optimizer.HasBattery
            ? "AC Power (Desktop — No Battery)"
            : _optimizer.IsRunningOnBattery
                ? $"On Battery ({_optimizer.BatteryPercent}%)"
                : $"Plugged In / Charging ({_optimizer.BatteryPercent}%)";

        EffectiveModeText = _optimizer.EffectiveMode.ToString();
        MascotFpsText = $"{_optimizer.EffectiveMascotFps} FPS";
        MonitorIntervalText = $"{_optimizer.EffectiveMonitorIntervalMs} ms";
        DecorativeEffectsText = _optimizer.AreDecorativeEffectsPaused ? "Paused (Saving Power)" : "Active";
        MemoryFootprintText = $"{_optimizer.GetMeasuredProcessMemoryMb():F1} MB Working Set";
    }

    partial void OnSelectedModeChanged(PowerOptimizationMode value) => _ = PersistAsync();
    partial void OnAutoOptimizeOnBatteryChanged(bool value) => _ = PersistAsync();

    [RelayCommand]
    public async Task PersistAsync()
    {
        var p = _settings.Current.Clone();
        p.PowerMode = SelectedMode;
        p.AutoBatteryOptimization = AutoOptimizeOnBattery;
        await _settings.SaveAsync(p);
        _optimizer.Recalculate();
        SyncTelemetry();
    }

    [RelayCommand]
    public void RefreshStats()
    {
        _optimizer.Recalculate();
        SyncTelemetry();
    }
}
