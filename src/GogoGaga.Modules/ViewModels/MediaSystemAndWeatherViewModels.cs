using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Core.Utilities;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.Services;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.ViewModels;

public sealed partial class WeatherViewModel : ObservableObject
{
    private readonly WeatherService _weatherService;
    private readonly ISettingsService _settings;

    [ObservableProperty] private WeatherSnapshot? _currentWeather;
    [ObservableProperty] private string _locationInput = "Bengaluru";
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _temperatureDisplay = "--°";

    public ObservableCollection<WeatherHourlyPoint> HourlyForecast { get; } = new();
    public ObservableCollection<WeatherDailyPoint> DailyForecast { get; } = new();

    public WeatherViewModel(WeatherService weatherService, ISettingsService settings)
    {
        _weatherService = weatherService;
        _settings = settings;
    }

    public async Task LoadAsync()
    {
        LocationInput = _settings.Current.WeatherLocation;
        await RefreshAsync();
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        IsLoading = true;
        StatusMessage = "Updating weather...";

        var prof = _settings.Current.Clone();
        if (!string.IsNullOrWhiteSpace(LocationInput) && prof.WeatherLocation != LocationInput.Trim())
        {
            prof.WeatherLocation = LocationInput.Trim();
            await _settings.SaveAsync(prof);
        }

        var (snap, msg) = await _weatherService.GetWeatherAsync(LocationInput);
        CurrentWeather = snap;
        HourlyForecast.Clear();
        DailyForecast.Clear();

        if (snap != null)
        {
            bool c = _settings.Current.UseCelsius;
            double temp = c ? snap.TemperatureC : snap.TemperatureC * 9.0 / 5.0 + 32.0;
            TemperatureDisplay = $"{Math.Round(temp)}°{(c ? "C" : "F")}";
            foreach (var h in snap.Hourly) HourlyForecast.Add(h);
            foreach (var d in snap.Daily) DailyForecast.Add(d);
            StatusMessage = msg ?? (snap.IsCached
                ? $"Cached • Updated {snap.UpdatedAtUtc.ToLocalTime():HH:mm}"
                : $"Live • Updated {snap.UpdatedAtUtc.ToLocalTime():HH:mm}");
        }
        else
        {
            TemperatureDisplay = "--°";
            StatusMessage = msg ?? "Weather unavailable.";
        }

        IsLoading = false;
    }
}

public sealed partial class ConverterViewModel : ObservableObject
{
    private readonly CurrencyRateService _currencyService;
    private readonly IStorageRepository _repository;
    private CachedExchangeRates? _rates;

    public IReadOnlyList<string> Categories => UnitConverterEngine.Categories;
    public ObservableCollection<string> AvailableUnits { get; } = new();
    public ObservableCollection<ConversionHistoryItem> History { get; } = new();

    [ObservableProperty] private string _selectedCategory = "Length";
    [ObservableProperty] private string _fromUnit = string.Empty;
    [ObservableProperty] private string _toUnit = string.Empty;
    [ObservableProperty] private string _inputText = "1";
    [ObservableProperty] private string _outputText = string.Empty;
    [ObservableProperty] private string _rateInfoText = string.Empty;

    public ConverterViewModel(CurrencyRateService currencyService, IStorageRepository repository)
    {
        _currencyService = currencyService;
        _repository = repository;
    }

    public async Task LoadAsync()
    {
        _rates = await _currencyService.GetRatesAsync(forceRefresh: false);
        PopulateUnitsForCategory(SelectedCategory);
        await LoadHistoryAsync();
        ConvertNow();
    }

    partial void OnSelectedCategoryChanged(string value)
    {
        PopulateUnitsForCategory(value);
        ConvertNow();
    }

    partial void OnFromUnitChanged(string value) => ConvertNow();
    partial void OnToUnitChanged(string value) => ConvertNow();
    partial void OnInputTextChanged(string value) => ConvertNow();

    private void PopulateUnitsForCategory(string category)
    {
        AvailableUnits.Clear();
        var units = UnitConverterEngine.GetUnitsForCategory(category, _rates?.Rates.Keys.ToList());
        foreach (var u in units) AvailableUnits.Add(u);

        if (AvailableUnits.Count >= 2)
        {
            FromUnit = category == "Currency" && AvailableUnits.Contains("USD") ? "USD" : AvailableUnits[0];
            ToUnit = category == "Currency" && AvailableUnits.Contains("INR") ? "INR" : AvailableUnits[1];
        }

        UpdateRateBanner();
    }

    private void UpdateRateBanner()
    {
        if (SelectedCategory == "Currency" && _rates != null)
        {
            var badge = _rates.IsLive ? "LIVE RATES" : "CACHED RATES";
            RateInfoText = $"{badge} • Updated {_rates.FetchedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm}";
        }
        else
        {
            RateInfoText = $"{SelectedCategory} exact conversion";
        }
    }

    public void ConvertNow()
    {
        if (string.IsNullOrWhiteSpace(FromUnit) || string.IsNullOrWhiteSpace(ToUnit)) return;
        if (!double.TryParse(InputText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var val))
        {
            OutputText = "";
            return;
        }

        try
        {
            var res = UnitConverterEngine.Convert(SelectedCategory, FromUnit, ToUnit, val, _rates?.Rates);
            OutputText = UnitConverterEngine.FormatNumber(res);
        }
        catch (Exception ex)
        {
            OutputText = ex.Message;
        }
    }

    [RelayCommand]
    public async Task RefreshRatesAsync()
    {
        _rates = await _currencyService.GetRatesAsync(forceRefresh: true);
        if (SelectedCategory == "Currency") PopulateUnitsForCategory("Currency");
        UpdateRateBanner();
        ConvertNow();
    }

    [RelayCommand]
    public void SwapUnits()
    {
        (FromUnit, ToUnit) = (ToUnit, FromUnit);
    }

    [RelayCommand]
    public void Clear()
    {
        InputText = string.Empty;
        OutputText = string.Empty;
    }

    [RelayCommand]
    public async Task SaveToHistoryAsync()
    {
        if (!double.TryParse(InputText, out var iv) || !double.TryParse(OutputText, out var ov)) return;
        await _repository.AddConversionHistoryAsync(new ConversionHistoryItem
        {
            Category = SelectedCategory,
            FromUnit = FromUnit,
            ToUnit = ToUnit,
            InputValue = iv,
            OutputValue = ov,
            IsLiveRate = SelectedCategory == "Currency" && (_rates?.IsLive ?? false)
        });
        await LoadHistoryAsync();
    }

    private async Task LoadHistoryAsync()
    {
        var items = await _repository.GetConversionHistoryAsync(30);
        History.Clear();
        foreach (var i in items) History.Add(i);
    }
}

public sealed partial class MusicPlayerViewModel : ObservableObject, IDisposable
{
    private readonly MusicPlayerService _player;
    private readonly IStorageRepository _repository;
    private readonly System.Timers.Timer _seekTimer;

    public ObservableCollection<MusicTrackItem> Queue { get; } = new();
    public ObservableCollection<MusicPlaylist> Playlists { get; } = new();

    [ObservableProperty] private string _trackTitle = "No Track Loaded";
    [ObservableProperty] private string _trackArtist = "Select local audio files";
    [ObservableProperty] private ImageSource? _albumArt;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private double _volume = 0.75;
    [ObservableProperty] private double _positionSeconds;
    [ObservableProperty] private double _durationSeconds = 1;
    [ObservableProperty] private string _timeDisplay = "00:00 / 00:00";
    [ObservableProperty] private bool _shuffleEnabled;
    [ObservableProperty] private RepeatMode _repeatMode = RepeatMode.All;
    [ObservableProperty] private string _newPlaylistName = string.Empty;

    public MusicPlayerViewModel(MusicPlayerService player, IStorageRepository repository)
    {
        _player = player;
        _repository = repository;
        _player.PlaybackStateChanged += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(SyncFromPlayer);

        _seekTimer = new System.Timers.Timer(500);
        _seekTimer.Elapsed += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(UpdateSeekDisplay);
        _seekTimer.Start();
    }

    public async Task LoadAsync()
    {
        var pls = await _repository.GetPlaylistsAsync();
        Playlists.Clear();
        foreach (var p in pls) Playlists.Add(p);
        SyncFromPlayer();
    }

    partial void OnVolumeChanged(double value) => _player.Volume = value;
    partial void OnShuffleEnabledChanged(bool value) => _player.ShuffleEnabled = value;
    partial void OnRepeatModeChanged(RepeatMode value) => _player.RepeatMode = value;

    public void AddAndPlayFiles(IEnumerable<string> paths, bool replaceQueue = false)
    {
        if (replaceQueue) _player.SetQueue(paths, 0);
        else _player.AddTracks(paths);
        SyncFromPlayer();
    }

    [RelayCommand] public void PlayPause() => _player.TogglePlayPause();
    [RelayCommand] public void Next() => _player.Next();
    [RelayCommand] public void Previous() => _player.Previous();
    [RelayCommand] public void Stop() => _player.Stop();
    [RelayCommand] public void PlayTrack(MusicTrackItem? track)
    {
        if (track == null) return;
        int idx = Queue.IndexOf(track);
        if (idx >= 0) _player.PlayIndex(idx);
    }

    [RelayCommand]
    public void CycleRepeatMode()
    {
        RepeatMode = RepeatMode switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off
        };
    }

    public void SeekToSeconds(double seconds) => _player.Seek(TimeSpan.FromSeconds(seconds));

    [RelayCommand]
    public async Task SaveQueueAsPlaylistAsync()
    {
        if (Queue.Count == 0) return;
        var name = string.IsNullOrWhiteSpace(NewPlaylistName) ? $"Playlist {Playlists.Count + 1}" : NewPlaylistName.Trim();
        var pl = new MusicPlaylist { Name = name, TrackPaths = Queue.Select(t => t.FilePath).ToList() };
        await _repository.UpsertPlaylistAsync(pl);
        NewPlaylistName = string.Empty;
        await LoadAsync();
    }

    [RelayCommand]
    public void LoadPlaylist(MusicPlaylist? playlist)
    {
        if (playlist == null) return;
        _player.SetQueue(playlist.TrackPaths, 0);
        SyncFromPlayer();
    }

    private void SyncFromPlayer()
    {
        Queue.Clear();
        foreach (var t in _player.Queue) Queue.Add(t);

        var cur = _player.CurrentTrack;
        TrackTitle = cur?.Title ?? "No Track Loaded";
        TrackArtist = cur?.Artist ?? "Add local MP3, WAV, FLAC, or M4A tracks";
        IsPlaying = _player.IsPlaying;
        DurationSeconds = Math.Max(1, _player.Duration.TotalSeconds);

        if (cur?.AlbumArtBytes is { Length: > 0 })
        {
            try { AlbumArt = QrCodeUtility.BytesToBitmapImage(cur.AlbumArtBytes); }
            catch { AlbumArt = null; }
        }
        else
        {
            AlbumArt = null;
        }
        UpdateSeekDisplay();
    }

    private void UpdateSeekDisplay()
    {
        var pos = _player.Position;
        var dur = _player.Duration;
        PositionSeconds = pos.TotalSeconds;
        DurationSeconds = Math.Max(1, dur.TotalSeconds);
        TimeDisplay = $"{pos:mm\\:ss} / {dur:mm\\:ss}";
    }

    public void Dispose() => _seekTimer.Dispose();
}

public sealed partial class CaptureAndSystemViewModel : ObservableObject, IDisposable
{
    private readonly ScreenCaptureAndRecordingService _capture;
    private readonly SystemMonitorService _systemMonitor;
    private readonly ISettingsService _settings;
    private readonly INotificationService _notifications;
    private readonly IActivityBus _activityBus;
    private readonly System.Timers.Timer _pollTimer;
    private readonly System.Timers.Timer _recClockTimer;
    private DateTime _recStartUtc;
    private TimeSpan _recAccumulated;

    [ObservableProperty] private string _lastCapturePath = string.Empty;
    [ObservableProperty] private ImageSource? _lastCapturePreview;
    [ObservableProperty] private string _saveDirectory = Core.Configuration.AppPaths.ScreenshotsDirectory;
    [ObservableProperty] private string _recordingFormat = "mp4";
    [ObservableProperty] private int _recordingFps = 30;
    [ObservableProperty] private bool _isRecording;
    [ObservableProperty] private bool _isRecordingPaused;
    [ObservableProperty] private string _recordingElapsedText = "00:00";

    // System Monitor properties
    [ObservableProperty] private double _cpuPercent;
    [ObservableProperty] private double _ramUsedGb;
    [ObservableProperty] private double _ramTotalGb;
    [ObservableProperty] private double _ramPercent;
    [ObservableProperty] private double _diskPercent;
    [ObservableProperty] private string _diskSummary = string.Empty;
    [ObservableProperty] private string _batterySummary = string.Empty;
    [ObservableProperty] private string _networkSummary = string.Empty;
    [ObservableProperty] private string _uptimeSummary = string.Empty;

    public IReadOnlyList<string> RecordingFormats { get; } = ["mp4", "mkv", "webm"];

    public CaptureAndSystemViewModel(
        ScreenCaptureAndRecordingService capture,
        SystemMonitorService systemMonitor,
        ISettingsService settings,
        INotificationService notifications,
        IActivityBus activityBus)
    {
        _capture = capture;
        _systemMonitor = systemMonitor;
        _settings = settings;
        _notifications = notifications;
        _activityBus = activityBus;

        _pollTimer = new System.Timers.Timer(2000);
        _pollTimer.Elapsed += (_, _) => SampleSystem();
        _pollTimer.Start();

        _recClockTimer = new System.Timers.Timer(500);
        _recClockTimer.Elapsed += (_, _) =>
        {
            if (IsRecording && !IsRecordingPaused)
            {
                var total = _recAccumulated + (DateTime.UtcNow - _recStartUtc);
                System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
                    RecordingElapsedText = $"{(int)total.TotalMinutes:00}:{total.Seconds:00}");
            }
        };
    }

    public void SampleSystem()
    {
        if (!_settings.Current.SystemMonitorEnabled) return;
        var snap = _systemMonitor.CaptureSnapshot();
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            CpuPercent = Math.Round(snap.CpuPercent, 1);
            RamUsedGb = snap.RamUsedGb;
            RamTotalGb = snap.RamTotalGb;
            RamPercent = snap.RamPercent;
            DiskPercent = snap.DiskPercent;
            DiskSummary = $"{snap.DiskUsedGb} / {snap.DiskTotalGb} GB ({snap.DiskPercent}%)";
            BatterySummary = snap.HasBattery
                ? $"{snap.BatteryPercent}% {(snap.IsCharging ? "(Charging)" : "(Battery)")}"
                : "AC Power (Desktop)";
            NetworkSummary = $"↓ {snap.NetworkDownKbps:0.0} KB/s  ↑ {snap.NetworkUpKbps:0.0} KB/s";
            UptimeSummary = $"{(int)snap.Uptime.TotalHours}h {snap.Uptime.Minutes:00}m";
        });
    }

    [RelayCommand]
    public async Task CaptureFullScreenAsync()
    {
        var path = _capture.CaptureFullScreen(SaveDirectory);
        await HandleScreenshotCapturedAsync(path);
    }

    [RelayCommand]
    public async Task CaptureActiveWindowAsync()
    {
        await Task.Delay(250);
        var path = _capture.CaptureActiveWindow(SaveDirectory) ?? _capture.CaptureFullScreen(SaveDirectory);
        await HandleScreenshotCapturedAsync(path);
    }

    public async Task HandleScreenshotCapturedAsync(string path)
    {
        LastCapturePath = path;
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.DecodePixelWidth = 480;
            bi.UriSource = new Uri(path);
            bi.EndInit();
            bi.Freeze();
            LastCapturePreview = bi;
        }
        catch { }
        await _notifications.PushAsync("Screenshot Saved", Path.GetFileName(path), NotificationCategory.Task);
        _activityBus.Publish(new AppActivityEvent("Capture", "Screenshot saved", MascotExpression.Happy, 2000));
    }

    [RelayCommand]
    public void StartRecording()
    {
        if (IsRecording) return;
        if (_capture.StartRecording(null, RecordingFormat, RecordingFps))
        {
            IsRecording = true;
            IsRecordingPaused = false;
            _recAccumulated = TimeSpan.Zero;
            _recStartUtc = DateTime.UtcNow;
            _recClockTimer.Start();
            _activityBus.Publish(new AppActivityEvent("Recorder", "Recording screen", MascotExpression.Focused, 0, IsPersistentState: true));
        }
    }

    [RelayCommand]
    public void PauseResumeRecording()
    {
        if (!IsRecording) return;
        if (IsRecordingPaused)
        {
            if (_capture.ResumeRecording())
            {
                _recStartUtc = DateTime.UtcNow;
                IsRecordingPaused = false;
            }
        }
        else
        {
            if (_capture.PauseRecording())
            {
                _recAccumulated += DateTime.UtcNow - _recStartUtc;
                IsRecordingPaused = true;
            }
        }
    }

    [RelayCommand]
    public async Task StopRecordingAsync()
    {
        if (!IsRecording) return;
        _recClockTimer.Stop();
        IsRecording = false;
        IsRecordingPaused = false;
        var outPath = await _capture.StopRecordingAsync();
        _activityBus.Publish(new AppActivityEvent("Recorder", "Idle", MascotExpression.Neutral, 0, IsPersistentState: true));
        if (!string.IsNullOrEmpty(outPath))
        {
            LastCapturePath = outPath;
            await _notifications.PushAsync("Recording Saved", Path.GetFileName(outPath), NotificationCategory.Task);
        }
    }

    [RelayCommand]
    public void OpenWindowsSettings(string page) => WindowsControlService.OpenWindowsSettings(page);

    public void Dispose()
    {
        _pollTimer.Dispose();
        _recClockTimer.Dispose();
    }
}
