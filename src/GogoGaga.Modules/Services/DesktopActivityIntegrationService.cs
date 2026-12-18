using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.FileTransfer.Services;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.Services;

public sealed class DesktopActivityIntegrationService : IDisposable
{
    private readonly ISettingsService _settings;
    private readonly IActivityBus _activityBus;
    private readonly INotificationService _notifications;
    private readonly MusicPlayerViewModel _musicVm;
    private readonly TimerProductivityViewModel _timerVm;
    private readonly GogoDropServer _dropServer;
    private readonly SystemMonitorDashboardViewModel _sysMonVm;
    private readonly CaptureAndSystemViewModel _captureVm;
    private FileSystemWatcher? _downloadsWatcher;
    private DateTime _lastDownloadEventUtc = DateTime.MinValue;
    private bool _wasRecording;

    public string DownloadsWatchPath { get; }

    public DesktopActivityIntegrationService(
        ISettingsService settings,
        IActivityBus activityBus,
        INotificationService notifications,
        MusicPlayerViewModel musicVm,
        TimerProductivityViewModel timerVm,
        GogoDropServer dropServer,
        SystemMonitorDashboardViewModel sysMonVm,
        CaptureAndSystemViewModel captureVm)
    {
        _settings = settings;
        _activityBus = activityBus;
        _notifications = notifications;
        _musicVm = musicVm;
        _timerVm = timerVm;
        _dropServer = dropServer;
        _sysMonVm = sysMonVm;
        _captureVm = captureVm;

        DownloadsWatchPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");

        InitializeDownloadsWatcher();
        _captureVm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(CaptureAndSystemViewModel.IsRecording))
            {
                if (_captureVm.IsRecording && !_wasRecording && _settings.Current.IntegrationScreenCaptureEnabled)
                {
                    _wasRecording = true;
                    _activityBus.Publish(new AppActivityEvent("Capture", "Screen recording started", MascotExpression.Focused, 2200));
                }
                else if (!_captureVm.IsRecording && _wasRecording && _settings.Current.IntegrationScreenCaptureEnabled)
                {
                    _wasRecording = false;
                    _activityBus.Publish(new AppActivityEvent("Capture", "Screen recording saved", MascotExpression.Happy, 2400));
                }
            }
        };
    }

    private void InitializeDownloadsWatcher()
    {
        try
        {
            if (!Directory.Exists(DownloadsWatchPath)) return;
            _downloadsWatcher = new FileSystemWatcher(DownloadsWatchPath)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size,
                IncludeSubdirectories = false,
                EnableRaisingEvents = true
            };
            _downloadsWatcher.Created += OnDownloadActivity;
            _downloadsWatcher.Renamed += OnDownloadRenamed;
        }
        catch { }
    }

    private void OnDownloadActivity(object sender, FileSystemEventArgs e)
    {
        if (!_settings.Current.IntegrationDownloadsEnabled) return;
        if ((DateTime.UtcNow - _lastDownloadEventUtc).TotalSeconds < 2.0) return;

        var name = e.Name ?? string.Empty;
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (ext is ".crdownload" or ".part" or ".tmp")
        {
            _lastDownloadEventUtc = DateTime.UtcNow;
            _activityBus.Publish(new AppActivityEvent("Downloads", $"Downloading {name}", MascotExpression.Downloading, 3500));
        }
    }

    private void OnDownloadRenamed(object sender, RenamedEventArgs e)
    {
        if (!_settings.Current.IntegrationDownloadsEnabled) return;
        var oldName = e.OldName ?? string.Empty;
        var name = e.Name ?? string.Empty;
        var oldExt = Path.GetExtension(oldName).ToLowerInvariant();
        var newExt = Path.GetExtension(name).ToLowerInvariant();
        if (oldExt is ".crdownload" or ".part" or ".tmp" && newExt is not (".crdownload" or ".part" or ".tmp"))
        {
            _activityBus.Publish(new AppActivityEvent("Downloads", $"Downloaded: {name}", MascotExpression.Happy, 3200));
            _ = _notifications.PushAsync("Download Complete", name, NotificationCategory.Download);
        }
    }

    public string GetActiveTransfersSummary()
    {
        if (!_dropServer.IsRunning) return "Drop: Off";
        var active = _dropServer.ActiveTransfers.Count(t => t.Status == TransferStatus.InProgress);
        var done = _dropServer.ActiveTransfers.Count(t => t.Status == TransferStatus.Completed);
        if (active > 0)
        {
            var cur = _dropServer.ActiveTransfers.FirstOrDefault(t => t.Status == TransferStatus.InProgress);
            return cur != null
                ? $"Transfer: {cur.ProgressPercent:0}% ({active} active)"
                : $"Transferring {active} file(s)";
        }
        return done > 0 ? $"Drop Active ({done} done)" : "Drop Ready (QR)";
    }

    public void CancelAllActiveTransfers()
    {
        foreach (var t in _dropServer.ActiveTransfers.Where(x => x.Status == TransferStatus.InProgress))
            _dropServer.CancelTransfer(t.Id);
    }

    public void TriggerTestDownloadEvent()
    {
        if (_settings.Current.IntegrationDownloadsEnabled)
            _activityBus.Publish(new AppActivityEvent("Downloads", "Download check complete", MascotExpression.Downloading, 2600));
    }

    public void Dispose()
    {
        if (_downloadsWatcher != null)
        {
            _downloadsWatcher.EnableRaisingEvents = false;
            _downloadsWatcher.Dispose();
        }
    }
}

public sealed partial class DesktopIntegrationsViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly DesktopActivityIntegrationService _integration;
    private readonly MusicPlayerViewModel _musicVm;
    private readonly TimerProductivityViewModel _timerVm;
    private readonly GogoDropServer _dropServer;

    [ObservableProperty] private bool _musicEnabled;
    [ObservableProperty] private bool _downloadsEnabled;
    [ObservableProperty] private bool _fileTransferEnabled;
    [ObservableProperty] private bool _timerEnabled;
    [ObservableProperty] private bool _batteryEnabled;
    [ObservableProperty] private bool _notificationsEnabled;
    [ObservableProperty] private bool _screenCaptureEnabled;
    [ObservableProperty] private string _statusSummary = string.Empty;

    public string WatchedDownloadsPath => _integration.DownloadsWatchPath;

    public DesktopIntegrationsViewModel(
        ISettingsService settings,
        DesktopActivityIntegrationService integration,
        MusicPlayerViewModel musicVm,
        TimerProductivityViewModel timerVm,
        GogoDropServer dropServer)
    {
        _settings = settings;
        _integration = integration;
        _musicVm = musicVm;
        _timerVm = timerVm;
        _dropServer = dropServer;
        LoadFromProfile();
    }

    public void LoadFromProfile()
    {
        var p = _settings.Current;
        MusicEnabled = p.IntegrationMusicEnabled;
        DownloadsEnabled = p.IntegrationDownloadsEnabled;
        FileTransferEnabled = p.IntegrationFileTransferEnabled;
        TimerEnabled = p.IntegrationTimerEnabled;
        BatteryEnabled = p.IntegrationBatteryEnabled;
        NotificationsEnabled = p.IntegrationNotificationsEnabled;
        ScreenCaptureEnabled = p.IntegrationScreenCaptureEnabled;
        RefreshStatusSummary();
    }

    public void RefreshStatusSummary()
    {
        StatusSummary = $"Music: {(_musicVm.IsPlaying ? _musicVm.TrackTitle : "Idle")} | " +
                        $"Timer: {(_timerVm.IsRunning ? _timerVm.DisplayTime : "Stopped")} | " +
                        $"{_integration.GetActiveTransfersSummary()}";
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        var p = _settings.Current.Clone();
        p.IntegrationMusicEnabled = MusicEnabled;
        p.IntegrationDownloadsEnabled = DownloadsEnabled;
        p.IntegrationFileTransferEnabled = FileTransferEnabled;
        p.IntegrationTimerEnabled = TimerEnabled;
        p.IntegrationBatteryEnabled = BatteryEnabled;
        p.IntegrationNotificationsEnabled = NotificationsEnabled;
        p.IntegrationScreenCaptureEnabled = ScreenCaptureEnabled;
        await _settings.SaveAsync(p);
        RefreshStatusSummary();
    }

    [RelayCommand]
    public void TestDownloadPulse() => _integration.TriggerTestDownloadEvent();
}
