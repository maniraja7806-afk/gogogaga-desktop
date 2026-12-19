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
    private readonly WindowsSystemMediaService? _systemMedia;
    private readonly ISettingsService? _settings;
    private readonly INotificationService? _notifications;
    private readonly IActivityBus? _activityBus;
    private readonly System.Timers.Timer _seekTimer;

    private string _lastExternalTrackKey = string.Empty;
    private bool _lastExternalPlaying;
    private string _lastExternalSource = string.Empty;
    private byte[]? _cachedArtBytes;

    public ObservableCollection<MusicTrackItem> Queue { get; } = new();
    public ObservableCollection<MusicPlaylist> Playlists { get; } = new();
    public ObservableCollection<SystemMediaSessionDescriptor> ExternalSessions { get; } = new();
    public IReadOnlyList<MediaControlMode> MediaModes { get; } = Enum.GetValues<MediaControlMode>();

    [ObservableProperty] private MediaControlMode _selectedMediaMode = MediaControlMode.ExternalSystemMedia;
    [ObservableProperty] private SystemMediaSessionDescriptor? _selectedExternalSession;
    [ObservableProperty] private bool _isExternalSessionActive;
    [ObservableProperty] private string _sourceAppName = "Local Player";
    [ObservableProperty] private string _albumTitle = string.Empty;
    [ObservableProperty] private string _trackTitle = "No Track Loaded";
    [ObservableProperty] private string _trackArtist = "Play music in any app or add local files";
    [ObservableProperty] private ImageSource? _albumArt;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _canPlayPause = true;
    [ObservableProperty] private bool _canNext = true;
    [ObservableProperty] private bool _canPrevious = true;
    [ObservableProperty] private bool _canSeek = true;
    [ObservableProperty] private double _volume = 0.75;
    [ObservableProperty] private double _positionSeconds;
    [ObservableProperty] private double _durationSeconds = 1;
    [ObservableProperty] private string _elapsedText = "00:00";
    [ObservableProperty] private string _durationText = "00:00";
    [ObservableProperty] private string _timeDisplay = "00:00 / 00:00";
    [ObservableProperty] private bool _shuffleEnabled;
    [ObservableProperty] private RepeatMode _repeatMode = RepeatMode.All;
    [ObservableProperty] private string _newPlaylistName = string.Empty;
    [ObservableProperty] private string _mediaStatusNote = string.Empty;

    public MusicPlayerViewModel(MusicPlayerService player, IStorageRepository repository)
        : this(player, repository, null, null, null, null)
    {
    }

    public MusicPlayerViewModel(
        MusicPlayerService player,
        IStorageRepository repository,
        WindowsSystemMediaService? systemMedia,
        ISettingsService? settings,
        INotificationService? notifications,
        IActivityBus? activityBus)
    {
        _player = player;
        _repository = repository;
        _systemMedia = systemMedia;
        _settings = settings;
        _notifications = notifications;
        _activityBus = activityBus;

        if (_settings != null)
            _selectedMediaMode = _settings.Current.MediaMode;

        _player.PlaybackStateChanged += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(SyncActiveSource);

        if (_systemMedia != null)
        {
            _systemMedia.MediaChanged += (_, snap) =>
                System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => OnExternalMediaChanged(snap));
            _systemMedia.SessionsUpdated += (_, list) =>
                System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => SyncExternalSessionsList(list));
        }

        _seekTimer = new System.Timers.Timer(500);
        _seekTimer.Elapsed += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(UpdateSeekDisplay);
        _seekTimer.Start();
    }

    public async Task LoadAsync()
    {
        var pls = await _repository.GetPlaylistsAsync();
        Playlists.Clear();
        foreach (var p in pls) Playlists.Add(p);
        if (_systemMedia != null)
        {
            await _systemMedia.StartAsync();
            SyncExternalSessionsList(_systemMedia.Sessions);
        }
        SyncActiveSource();
    }

    partial void OnVolumeChanged(double value) => _player.Volume = value;
    partial void OnShuffleEnabledChanged(bool value) => _player.ShuffleEnabled = value;
    partial void OnRepeatModeChanged(RepeatMode value) => _player.RepeatMode = value;

    partial void OnSelectedMediaModeChanged(MediaControlMode value)
    {
        if (_settings != null && _settings.Current.MediaMode != value)
        {
            var prof = _settings.Current.Clone();
            prof.MediaMode = value;
            _ = _settings.SaveAsync(prof);
        }
        SyncActiveSource();
    }

    partial void OnSelectedExternalSessionChanged(SystemMediaSessionDescriptor? value)
    {
        if (value == null || _systemMedia == null) return;
        if (!string.Equals(_systemMedia.CurrentSnapshot.SourceAppId, value.SourceAppId, StringComparison.OrdinalIgnoreCase))
        {
            _ = _systemMedia.SelectSessionAsync(value.SourceAppId);
        }
    }

    [RelayCommand]
    public void SwitchMediaMode(MediaControlMode mode)
    {
        SelectedMediaMode = mode;
    }

    public void AddAndPlayFiles(IEnumerable<string> paths, bool replaceQueue = false)
    {
        // Explicit user local playback switches to Internal mode without interfering with external sessions
        SelectedMediaMode = MediaControlMode.InternalPlayer;
        if (replaceQueue) _player.SetQueue(paths, 0);
        else _player.AddTracks(paths);
        SyncActiveSource();
    }

    [RelayCommand]
    public async Task PlayPauseAsync()
    {
        if (UseExternalMedia)
        {
            if (_systemMedia != null && await _systemMedia.TryTogglePlayPauseAsync())
                MediaStatusNote = string.Empty;
            else
                MediaStatusNote = "External media player did not accept command.";
            return;
        }
        _player.TogglePlayPause();
    }

    public void PlayPause() => _ = PlayPauseAsync();

    [RelayCommand]
    public async Task NextAsync()
    {
        if (UseExternalMedia)
        {
            if (_systemMedia == null || !CanNext || !await _systemMedia.TryNextAsync())
                MediaStatusNote = "Next track is not supported by this session.";
            else
                MediaStatusNote = string.Empty;
            return;
        }
        _player.Next();
    }

    public void Next() => _ = NextAsync();

    [RelayCommand]
    public async Task PreviousAsync()
    {
        if (UseExternalMedia)
        {
            if (_systemMedia == null || !CanPrevious || !await _systemMedia.TryPreviousAsync())
                MediaStatusNote = "Previous track is not supported by this session.";
            else
                MediaStatusNote = string.Empty;
            return;
        }
        _player.Previous();
    }

    public void Previous() => _ = PreviousAsync();

    [RelayCommand]
    public void Stop()
    {
        if (UseExternalMedia)
        {
            _ = _systemMedia?.TryPauseAsync();
            return;
        }
        _player.Stop();
    }

    [RelayCommand]
    public void PlayTrack(MusicTrackItem? track)
    {
        if (track == null) return;
        SelectedMediaMode = MediaControlMode.InternalPlayer;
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

    public async void SeekToSeconds(double seconds)
    {
        if (UseExternalMedia)
        {
            if (_systemMedia != null && CanSeek)
                await _systemMedia.TrySeekAsync(TimeSpan.FromSeconds(Math.Max(0, seconds)));
            return;
        }
        _player.Seek(TimeSpan.FromSeconds(seconds));
    }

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
        SelectedMediaMode = MediaControlMode.InternalPlayer;
        _player.SetQueue(playlist.TrackPaths, 0);
        SyncActiveSource();
    }

    private bool UseExternalMedia =>
        SelectedMediaMode == MediaControlMode.ExternalSystemMedia
        && !_player.IsPlaying
        && (_systemMedia?.CurrentSnapshot.HasSession ?? false);

    private void SyncExternalSessionsList(IReadOnlyList<SystemMediaSessionDescriptor> list)
    {
        ExternalSessions.Clear();
        foreach (var d in list) ExternalSessions.Add(d);

        if (_systemMedia != null)
        {
            SelectedExternalSession = ExternalSessions.FirstOrDefault(s =>
                string.Equals(s.SourceAppId, _systemMedia.CurrentSnapshot.SourceAppId, StringComparison.OrdinalIgnoreCase));
        }
    }

    private void OnExternalMediaChanged(SystemMediaSnapshot snap)
    {
        SyncActiveSource();

        if (SelectedMediaMode != MediaControlMode.ExternalSystemMedia || _player.IsPlaying)
            return;

        var p = _settings?.Current;
        string trackKey = snap.HasSession ? $"{snap.SourceAppName}|{snap.Title}|{snap.Artist}" : string.Empty;

        if (snap.HasSession && _notifications != null && p is { IntegrationMusicEnabled: true })
        {
            if (!string.IsNullOrWhiteSpace(_lastExternalSource) && _lastExternalSource != snap.SourceAppName && snap.IsPlaying)
            {
                _ = PushMusicNotificationAsync(snap.SourceAppName, "Media session switched", $"{snap.Title} ({snap.SourceAppName})");
            }
            else if (snap.IsPlaying && !_lastExternalPlaying && p.NotifyMusicStarted)
            {
                _ = PushMusicNotificationAsync(snap.SourceAppName, "Music started", FormatTrackLine(snap));
            }
            else if (!snap.IsPlaying && _lastExternalPlaying && p.NotifyMusicPaused)
            {
                _ = PushMusicNotificationAsync(snap.SourceAppName, "Music paused", FormatTrackLine(snap));
            }
            else if (snap.IsPlaying && trackKey != _lastExternalTrackKey && !string.IsNullOrEmpty(_lastExternalTrackKey) && p.NotifyMusicTrackChanged)
            {
                _ = PushMusicNotificationAsync(snap.SourceAppName, "Now Playing", FormatTrackLine(snap));
            }
        }

        _lastExternalTrackKey = trackKey;
        _lastExternalPlaying = snap.IsPlaying;
        _lastExternalSource = snap.HasSession ? snap.SourceAppName : string.Empty;

        if (snap.HasSession && snap.IsPlaying)
        {
            _activityBus?.Publish(new AppActivityEvent(snap.SourceAppName, $"{snap.Title}", MascotExpression.MusicListening, 2200));
        }
    }

    private async Task PushMusicNotificationAsync(string sourceApp, string title, string message)
    {
        if (_notifications is SmartNotificationService smart)
            await smart.PushDetailedAsync(sourceApp, title, message, NotificationCategory.Music);
        else if (_notifications != null)
            await _notifications.PushAsync(title, message, NotificationCategory.Music);
    }

    private static string FormatTrackLine(SystemMediaSnapshot s)
        => string.IsNullOrWhiteSpace(s.Artist) ? s.Title : $"{s.Title} — {s.Artist}";

    private void SyncActiveSource()
    {
        Queue.Clear();
        foreach (var t in _player.Queue) Queue.Add(t);

        if (UseExternalMedia && _systemMedia != null)
        {
            var ext = _systemMedia.CurrentSnapshot;
            IsExternalSessionActive = true;
            SourceAppName = string.IsNullOrWhiteSpace(ext.SourceAppName) ? "Windows Media" : ext.SourceAppName;
            AlbumTitle = ext.AlbumTitle;
            TrackTitle = string.IsNullOrWhiteSpace(ext.Title) ? "External Media" : ext.Title;
            TrackArtist = string.IsNullOrWhiteSpace(ext.Artist) ? SourceAppName : ext.Artist;
            IsPlaying = ext.IsPlaying;
            CanPlayPause = ext.CanPlay || ext.CanPause;
            CanNext = ext.CanNext;
            CanPrevious = ext.CanPrevious;
            CanSeek = ext.CanSeek;
            SetCachedAlbumArt(ext.ThumbnailBytes);
            UpdateSeekDisplay();
            return;
        }

        IsExternalSessionActive = false;
        SourceAppName = "GogoGaga Player";
        var cur = _player.CurrentTrack;
        AlbumTitle = cur?.Album ?? string.Empty;
        TrackTitle = cur?.Title ?? "No Track Loaded";
        TrackArtist = cur?.Artist ?? "Play music in any app or add local files";
        IsPlaying = _player.IsPlaying;
        CanPlayPause = Queue.Count > 0;
        CanNext = Queue.Count > 1;
        CanPrevious = Queue.Count > 1;
        CanSeek = cur != null;
        SetCachedAlbumArt(cur?.AlbumArtBytes);
        UpdateSeekDisplay();
    }

    private void SetCachedAlbumArt(byte[]? bytes)
    {
        if (bytes is not { Length: > 0 })
        {
            _cachedArtBytes = null;
            AlbumArt = null;
            return;
        }
        if (_cachedArtBytes != null && _cachedArtBytes.Length == bytes.Length && _cachedArtBytes.AsSpan().SequenceEqual(bytes))
            return;

        _cachedArtBytes = bytes;
        try { AlbumArt = QrCodeUtility.BytesToBitmapImage(bytes); }
        catch { AlbumArt = null; }
    }

    private void UpdateSeekDisplay()
    {
        TimeSpan pos;
        TimeSpan dur;

        if (UseExternalMedia && _systemMedia != null)
        {
            var ext = _systemMedia.CurrentSnapshot;
            dur = ext.Duration;
            pos = ext.GetExtrapolatedPosition(DateTimeOffset.UtcNow);
        }
        else
        {
            pos = _player.Position;
            dur = _player.Duration;
        }

        PositionSeconds = pos.TotalSeconds;
        DurationSeconds = Math.Max(1, dur.TotalSeconds);
        ElapsedText = FormatDuration(pos);
        DurationText = FormatDuration(dur);
        TimeDisplay = $"{ElapsedText} / {DurationText}";
    }

    private static string FormatDuration(TimeSpan ts)
        => ts.TotalHours >= 1 ? $"{(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}" : $"{ts.Minutes:00}:{ts.Seconds:00}";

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
