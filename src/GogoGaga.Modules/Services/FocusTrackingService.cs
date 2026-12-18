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
    public event EventHandler? UsageUpdated;

    public FocusTrackingService(IStorageRepository repository, ISettingsService settings)
    {
        _repository = repository;
        _settings = settings;
        _timer = new System.Timers.Timer(IntervalSeconds * 1000.0);
        _timer.Elapsed += async (_, _) => await TickAsync();
        _timer.Start();
    }

    private async Task TickAsync()
    {
        if (!_settings.Current.FocusTrackingConsentGranted) return;

        var procName = DesktopWindowHelper.GetForegroundProcessName();
        if (string.IsNullOrWhiteSpace(procName)) return;

        CurrentActiveApp = procName;
        var todayKey = DateTime.Today.ToString("yyyy-MM-dd");
        await _repository.IncrementFocusAppUsageAsync(todayKey, procName, IntervalSeconds, AppUsageCategory.Neutral);
        UsageUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => _timer.Dispose();
}
