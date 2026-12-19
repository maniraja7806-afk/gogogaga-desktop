using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Windows.Interop;

namespace GogoGaga.Modules.Services;

public sealed class FocusTrackingService : IDisposable
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly System.Timers.Timer _timer;
    private const int IntervalSeconds = 5;

    public string CurrentActiveApp { get; private set; } = "Desktop";
    public bool IsPaused { get; private set; }
    public bool IsUserCurrentlyIdle { get; private set; }
    public int CurrentIdleSeconds { get; private set; }

    public event EventHandler? UsageUpdated;

    public FocusTrackingService(IStorageRepository repository, ISettingsService settings)
    {
        _repository = repository;
        _settings = settings;
        _timer = new System.Timers.Timer(IntervalSeconds * 1000.0);
        _timer.Elapsed += async (_, _) => await TickAsync();
        _timer.Start();
    }

    public void Pause() => IsPaused = true;
    public void Resume() => IsPaused = false;

    private async Task TickAsync()
    {
        if (!_settings.Current.FocusTrackingConsentGranted || IsPaused) return;

        var todayKey = DateTime.Today.ToString("yyyy-MM-dd");
        int idleSecs = DesktopWindowHelper.GetUserIdleSeconds();
        CurrentIdleSeconds = idleSecs;

        bool treatIdle = _settings.Current.ScreenTimeIncludeIdleDetection
            && idleSecs >= Math.Clamp(_settings.Current.ScreenTimeIdleThresholdSeconds, 30, 1800);
        IsUserCurrentlyIdle = treatIdle;

        if (treatIdle)
        {
            await _repository.IncrementScreenTimeDailyAsync(todayKey, activeDeltaSeconds: 0, idleDeltaSeconds: IntervalSeconds);
            UsageUpdated?.Invoke(this, EventArgs.Empty);
            return;
        }

        await _repository.IncrementScreenTimeDailyAsync(todayKey, activeDeltaSeconds: IntervalSeconds, idleDeltaSeconds: 0);

        var procName = DesktopWindowHelper.GetForegroundProcessName();
        if (!string.IsNullOrWhiteSpace(procName))
        {
            CurrentActiveApp = procName;
            await _repository.IncrementFocusAppUsageAsync(todayKey, procName, IntervalSeconds, AppUsageCategory.Neutral);
        }

        UsageUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => _timer.Dispose();
}
