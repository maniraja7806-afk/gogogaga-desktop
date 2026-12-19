using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Configuration;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Core.Utilities;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.Services;
using GogoGaga.Windows.Interop;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.ViewModels;

public sealed partial class DevUtilitiesViewModel : ObservableObject
{
    [ObservableProperty] private string _inputText = string.Empty;
    [ObservableProperty] private string _outputText = string.Empty;
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private string _textStats = "0 chars | 0 words | 0 lines";
    [ObservableProperty] private int _passwordLength = 20;
    [ObservableProperty] private bool _includeSymbols = true;
    [ObservableProperty] private string _hashAlgorithm = "SHA256";
    [ObservableProperty] private string _qrInputText = "https://github.com/maniraja7806-afk/gogogaga-desktop";
    [ObservableProperty] private ImageSource? _qrOutputImage;
    [ObservableProperty] private string _decodedQrText = string.Empty;
    [ObservableProperty] private string _pickedColorHex = "#6366F1";

    public IReadOnlyList<string> HashAlgorithms { get; } = ["MD5", "SHA1", "SHA256", "SHA512"];
    public IReadOnlyList<string> CaseOptions { get; } = ["camelCase", "PascalCase", "snake_case", "kebab-case", "UPPER", "lower", "Title Case"];

    partial void OnInputTextChanged(string value)
    {
        var (chars, _, words, lines) = DeveloperToolsEngine.CountTextStats(value);
        TextStats = $"{chars} chars | {words} words | {lines} lines";
    }

    [RelayCommand]
    public void FormatJson()
    {
        var (ok, outJson, err) = DeveloperToolsEngine.FormatJson(InputText, true);
        OutputText = outJson;
        StatusText = ok ? "Valid JSON formatted." : $"JSON Error: {err}";
    }

    [RelayCommand]
    public void MinifyJson()
    {
        var (ok, outJson, err) = DeveloperToolsEngine.FormatJson(InputText, false);
        OutputText = outJson;
        StatusText = ok ? "Valid JSON minified." : $"JSON Error: {err}";
    }

    [RelayCommand] public void Base64Encode() { OutputText = DeveloperToolsEngine.EncodeBase64(InputText); StatusText = "Base64 encoded."; }

    [RelayCommand]
    public void Base64Decode()
    {
        var (ok, outText, err) = DeveloperToolsEngine.DecodeBase64(InputText);
        OutputText = ok ? outText : string.Empty;
        StatusText = ok ? "Base64 decoded." : $"Decode error: {err}";
    }

    [RelayCommand] public void UrlEncode() { OutputText = DeveloperToolsEngine.UrlEncode(InputText); StatusText = "URL encoded."; }
    [RelayCommand] public void UrlDecode() { OutputText = DeveloperToolsEngine.UrlDecode(InputText); StatusText = "URL decoded."; }
    [RelayCommand] public void GenerateUuid() { OutputText = DeveloperToolsEngine.GenerateUuid(); StatusText = "Generated UUID v4."; }
    [RelayCommand] public void GeneratePassword() { OutputText = DeveloperToolsEngine.GeneratePassword(PasswordLength, true, true, true, IncludeSymbols); StatusText = "Generated cryptographic password."; }
    [RelayCommand] public void ComputeHash() { OutputText = DeveloperToolsEngine.ComputeTextHash(InputText, HashAlgorithm); StatusText = $"{HashAlgorithm} hash computed."; }
    [RelayCommand] public void ConvertCase(string targetCase) { OutputText = DeveloperToolsEngine.ConvertCase(InputText, targetCase); StatusText = $"Converted to {targetCase}."; }

    [RelayCommand]
    public void GenerateQr()
    {
        if (string.IsNullOrWhiteSpace(QrInputText)) return;
        QrOutputImage = QrCodeUtility.GenerateQrBitmapImage(QrInputText);
        StatusText = "QR code generated.";
    }

    public void DecodeQrFromImagePath(string path)
    {
        var text = QrCodeUtility.DecodeQrFromFile(path);
        DecodedQrText = text ?? "No QR code detected in image.";
        StatusText = text != null ? "QR code decoded." : "No QR code found.";
    }

    [RelayCommand]
    public void CopyOutput()
    {
        if (!string.IsNullOrEmpty(OutputText))
            System.Windows.Clipboard.SetText(OutputText);
    }
}

public sealed partial class AppLauncherViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private List<AppShortcutItem> _all = new();

    public ObservableCollection<AppShortcutItem> FilteredApps { get; } = new();

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _newName = string.Empty;
    [ObservableProperty] private string _newPath = string.Empty;

    public AppLauncherViewModel(IStorageRepository repository) => _repository = repository;

    partial void OnSearchQueryChanged(string value) => Filter();

    public async Task LoadAsync()
    {
        var saved = (await _repository.GetAppShortcutsAsync()).ToList();
        var scanned = WindowsControlService.ScanInstalledStartMenuApps();

        var merged = new Dictionary<string, AppShortcutItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in saved) merged[s.Name] = s;
        foreach (var sc in scanned)
        {
            if (!merged.ContainsKey(sc.Name))
                merged[sc.Name] = sc;
        }

        _all = merged.Values
            .OrderByDescending(a => a.IsFavorite)
            .ThenByDescending(a => a.LaunchCount)
            .ThenBy(a => a.Name)
            .ToList();
        Filter();
    }

    private void Filter()
    {
        FilteredApps.Clear();
        foreach (var app in _all.Where(a =>
            string.IsNullOrWhiteSpace(SearchQuery) ||
            a.Name.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase)))
        {
            FilteredApps.Add(app);
        }
    }

    [RelayCommand]
    public async Task LaunchAppAsync(AppShortcutItem? app)
    {
        if (app == null) return;
        if (WindowsControlService.LaunchItem(app.ExecutablePath, app.Arguments, app.WorkingDirectory))
        {
            app.LaunchCount++;
            app.LastLaunchedAtUtc = DateTime.UtcNow;
            await _repository.UpsertAppShortcutAsync(app);
            Filter();
        }
    }

    [RelayCommand]
    public async Task ToggleFavoriteAsync(AppShortcutItem? app)
    {
        if (app == null) return;
        app.IsFavorite = !app.IsFavorite;
        await _repository.UpsertAppShortcutAsync(app);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task AddCustomShortcutAsync()
    {
        if (string.IsNullOrWhiteSpace(NewName) || string.IsNullOrWhiteSpace(NewPath)) return;
        await _repository.UpsertAppShortcutAsync(new AppShortcutItem
        {
            Name = NewName.Trim(),
            ExecutablePath = NewPath.Trim(),
            Category = "Custom",
            IsFavorite = true
        });
        NewName = string.Empty;
        NewPath = string.Empty;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task RemoveShortcutAsync(AppShortcutItem? app)
    {
        if (app == null) return;
        await _repository.DeleteAppShortcutAsync(app.Id);
        await LoadAsync();
    }
}

public sealed partial class WorldClockViewModel : ObservableObject, IDisposable
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly System.Timers.Timer _timer;
    private List<WorldClockCity> _cities = new();

    public ObservableCollection<WorldClockDisplayRow> Clocks { get; } = new();
    public IReadOnlyList<TimeZoneInfo> AllTimeZones { get; } = TimeZoneInfo.GetSystemTimeZones().ToList();

    [ObservableProperty] private TimeZoneInfo? _selectedTimeZone;
    [ObservableProperty] private string _customCityLabel = string.Empty;
    [ObservableProperty] private bool _use24Hour;

    public WorldClockViewModel(IStorageRepository repository, ISettingsService settings)
    {
        _repository = repository;
        _settings = settings;
        _timer = new System.Timers.Timer(1000);
        _timer.Elapsed += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(UpdateTimes);
        _timer.Start();
    }

    public async Task LoadAsync()
    {
        Use24Hour = _settings.Current.Use24HourClock;
        _cities = (await _repository.GetWorldClockCitiesAsync()).ToList();
        UpdateTimes();
    }

    partial void OnUse24HourChanged(bool value)
    {
        if (_settings.Current.Use24HourClock != value)
        {
            var prof = _settings.Current.Clone();
            prof.Use24HourClock = value;
            _ = _settings.SaveAsync(prof);
        }
        UpdateTimes();
    }

    [RelayCommand]
    public async Task AddCityAsync()
    {
        if (SelectedTimeZone == null) return;
        var label = string.IsNullOrWhiteSpace(CustomCityLabel) ? SelectedTimeZone.DisplayName : CustomCityLabel.Trim();
        await _repository.UpsertWorldClockCityAsync(new WorldClockCity
        {
            DisplayName = label,
            TimeZoneId = SelectedTimeZone.Id
        });
        CustomCityLabel = string.Empty;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task RemoveCityAsync(WorldClockDisplayRow? row)
    {
        if (row == null) return;
        await _repository.DeleteWorldClockCityAsync(row.Id);
        await LoadAsync();
    }

    private void UpdateTimes()
    {
        Clocks.Clear();
        var utc = DateTime.UtcNow;
        var fmt = Use24Hour ? "HH:mm:ss" : "hh:mm:ss tt";
        foreach (var c in _cities)
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(c.TimeZoneId);
                var local = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
                Clocks.Add(new WorldClockDisplayRow(c.Id, c.DisplayName, local.ToString(fmt), local.ToString("ddd, MMM dd")));
            }
            catch { }
        }
    }

    public void Dispose() => _timer.Dispose();
}

public sealed record WorldClockDisplayRow(string Id, string City, string TimeText, string DateText);

public sealed partial class ExtraUtilitiesViewModel : ObservableObject
{
    private readonly LocalSpeechService _speech;
    private readonly ISettingsService _settings;

    public ObservableCollection<OpenWindowDescriptor> OpenWindows { get; } = new();

    [ObservableProperty] private string _ttsText = "Hello! I am Gogo, your desktop companion.";
    [ObservableProperty] private int _ttsRate;
    [ObservableProperty] private bool _voiceTypingConsent;
    [ObservableProperty] private bool _isListening;
    [ObservableProperty] private string _voiceTranscript = string.Empty;
    [ObservableProperty] private string _voiceStatus = "Microphone off";
    [ObservableProperty] private string _scratchpadText = string.Empty;
    [ObservableProperty] private string _cleanInput = string.Empty;
    [ObservableProperty] private string _cleanOutput = string.Empty;
    [ObservableProperty] private bool _stripHtml;
    [ObservableProperty] private bool _removeEmptyLines;
    [ObservableProperty] private string _imageMetaPath = string.Empty;
    [ObservableProperty] private string _imageMetaDetails = string.Empty;

    public ExtraUtilitiesViewModel(LocalSpeechService speech, ISettingsService settings)
    {
        _speech = speech;
        _settings = settings;
        _speech.SpeechRecognized += (_, txt) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            VoiceTranscript = string.IsNullOrEmpty(VoiceTranscript) ? txt : $"{VoiceTranscript} {txt}";
        });
        _speech.ListeningStateChanged += (_, listening) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            IsListening = listening;
            VoiceStatus = listening ? "RECORDING (Microphone Active)" : "Microphone off";
        });
    }

    public void Initialize()
    {
        VoiceTypingConsent = _settings.Current.VoiceTypingConsentGranted;
        RefreshOpenWindows();
    }

    partial void OnVoiceTypingConsentChanged(bool value)
    {
        if (!value && IsListening) _speech.StopVoiceTyping();
        var prof = _settings.Current.Clone();
        prof.VoiceTypingConsentGranted = value;
        _ = _settings.SaveAsync(prof);
    }

    [RelayCommand] public void Speak() => _speech.Speak(TtsText, TtsRate);
    [RelayCommand] public void StopSpeaking() => _speech.StopSpeaking();

    [RelayCommand]
    public void ToggleVoiceTyping()
    {
        if (IsListening)
        {
            _speech.StopVoiceTyping();
            return;
        }
        var (ok, err) = _speech.StartVoiceTyping(VoiceTypingConsent);
        VoiceStatus = ok ? "RECORDING (Microphone Active)" : (err ?? "Unavailable");
    }

    [RelayCommand]
    public void CleanTextNow()
    {
        CleanOutput = DeveloperToolsEngine.CleanText(CleanInput, true, StripHtml, true, RemoveEmptyLines);
    }

    [RelayCommand]
    public void RefreshOpenWindows()
    {
        OpenWindows.Clear();
        foreach (var w in DesktopWindowHelper.GetOpenWindows())
            OpenWindows.Add(w);
    }

    [RelayCommand]
    public void SwitchToWindow(OpenWindowDescriptor? win)
    {
        if (win != null) DesktopWindowHelper.ActivateWindow(win.Handle);
    }

    public void InspectImageMetadata(string filePath)
    {
        if (!File.Exists(filePath)) return;
        ImageMetaPath = filePath;
        try
        {
            using var img = System.Drawing.Image.FromFile(filePath);
            var fi = new FileInfo(filePath);
            ImageMetaDetails = $"File: {fi.Name}\nSize: {DeveloperToolsEngine.FormatBytes(fi.Length)}\n" +
                               $"Dimensions: {img.Width} x {img.Height} px\n" +
                               $"DPI: {img.HorizontalResolution:0.#} x {img.VerticalResolution:0.#}\n" +
                               $"Pixel Format: {img.PixelFormat}\nProperty Items: {img.PropertyIdList.Length}";
        }
        catch (Exception ex)
        {
            ImageMetaDetails = $"Unable to read image metadata: {ex.Message}";
        }
    }
}

public sealed partial class CustomizationStudioViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IStorageRepository _repository;
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly FloatingIslandSettingsService _islandSettings;
    private bool _suppressLivePreview;

    public ObservableCollection<CustomizationProfile> Profiles { get; } = new();
    public IReadOnlyList<AppThemeMode> ThemeModes { get; } = Enum.GetValues<AppThemeMode>();
    public IReadOnlyList<CompactNotchMode> CompactNotchModes { get; } = Enum.GetValues<CompactNotchMode>();
    public IReadOnlyList<NotchShapePreset> NotchShapes { get; } = Enum.GetValues<NotchShapePreset>();
    public IReadOnlyList<NotchVisualStyle> NotchStyles { get; } = Enum.GetValues<NotchVisualStyle>();
    public IReadOnlyList<NotchVisibilityMode> VisibilityModes { get; } = Enum.GetValues<NotchVisibilityMode>();
    public IReadOnlyList<EdgeLightEffect> EdgeEffects { get; } = Enum.GetValues<EdgeLightEffect>();
    public IReadOnlyList<EdgeLightSpeed> EdgeSpeeds { get; } = Enum.GetValues<EdgeLightSpeed>();
    public IReadOnlyList<EdgeLightTrigger> EdgeTriggers { get; } = Enum.GetValues<EdgeLightTrigger>();
    public IReadOnlyList<IslandMonitorLayout> MonitorLayouts { get; } = Enum.GetValues<IslandMonitorLayout>();
    public IReadOnlyList<MascotPersonality> Personalities { get; } = Enum.GetValues<MascotPersonality>();
    public IReadOnlyList<MediaControlMode> MediaModes { get; } = Enum.GetValues<MediaControlMode>();
    public IReadOnlyList<MonitorDescriptor> Monitors { get; private set; } = DesktopWindowHelper.GetMonitors();

    [ObservableProperty] private CustomizationProfile _editableProfile = new();
    [ObservableProperty] private bool _hasUnsavedChanges;
    [ObservableProperty] private string _newProfileName = string.Empty;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _accentColorError = string.Empty;
    [ObservableProperty] private string _monitorWarning = string.Empty;

    // Live-previewed Floating Island & Appearance properties
    [ObservableProperty] private CompactNotchMode _compactNotchMode = CompactNotchMode.VerticalMascot;
    [ObservableProperty] private double _verticalNotchWidth = 146;
    [ObservableProperty] private double _verticalNotchHeight = 340;
    [ObservableProperty] private double _verticalNotchCornerRadius = 28;
    [ObservableProperty] private double _compactWidth = 390;
    [ObservableProperty] private double _compactHeight = 48;
    [ObservableProperty] private double _cornerRadius = 24;
    [ObservableProperty] private double _transparency = 0.90;
    [ObservableProperty] private double _offsetX = 0;
    [ObservableProperty] private double _offsetY = 0;
    [ObservableProperty] private int _monitorIndex = 0;
    [ObservableProperty] private MonitorDescriptor? _selectedMonitor;
    [ObservableProperty] private bool _showNotch = true;
    [ObservableProperty] private bool _eyesEnabled = true;
    [ObservableProperty] private bool _alwaysOnTop = true;
    [ObservableProperty] private bool _expandOnHover = true;
    [ObservableProperty] private bool _autoCollapse = true;
    [ObservableProperty] private bool _reducedMotion = false;
    [ObservableProperty] private bool _showMusicWidgetWhenIdle = false;
    [ObservableProperty] private AppThemeMode _themeMode = AppThemeMode.Dark;
    [ObservableProperty] private string _accentColorHex = "#8585FF";
    [ObservableProperty] private string _quickAccessRoutesCsv = "System Monitor,Clipboard,File Shelf,GogoGaga Drop,Notes,Calendar,Music Player,Settings";

    // Compact widget toggles
    [ObservableProperty] private bool _showWidgetMascot = true;
    [ObservableProperty] private bool _showWidgetTime = true;
    [ObservableProperty] private bool _showWidgetWeather = true;
    [ObservableProperty] private bool _showWidgetMusic = true;
    [ObservableProperty] private bool _showWidgetTimer = true;
    [ObservableProperty] private bool _showWidgetTransfer = true;
    [ObservableProperty] private bool _showWidgetSystem = false;

    public CustomizationStudioViewModel(
        ISettingsService settings,
        IStorageRepository repository,
        GlobalHotkeyService hotkeyService,
        FloatingIslandSettingsService? islandSettings = null)
    {
        _settings = settings;
        _repository = repository;
        _hotkeyService = hotkeyService;
        _islandSettings = islandSettings ?? new FloatingIslandSettingsService(settings);
    }

    public async Task LoadAsync()
    {
        Monitors = DesktopWindowHelper.GetMonitors();
        OnPropertyChanged(nameof(Monitors));
        var source = _settings.LastSaved.Clone();
        SyncFromProfile(source);

        var list = await _settings.GetProfilesAsync();
        Profiles.Clear();
        foreach (var p in list) Profiles.Add(p);
        HasUnsavedChanges = false;
        AccentColorError = string.Empty;
    }

    private void SyncFromProfile(CustomizationProfile profile)
    {
        _suppressLivePreview = true;
        try
        {
            EditableProfile = profile.Clone();
            CompactNotchMode = EditableProfile.CompactNotchMode;
            VerticalNotchWidth = EditableProfile.VerticalNotchWidth;
            VerticalNotchHeight = EditableProfile.VerticalNotchHeight;
            VerticalNotchCornerRadius = EditableProfile.VerticalNotchCornerRadius;
            CompactWidth = EditableProfile.IslandCompactWidth;
            CompactHeight = EditableProfile.IslandCompactHeight;
            CornerRadius = EditableProfile.IslandCornerRadius;
            Transparency = EditableProfile.IslandTransparency;
            OffsetX = EditableProfile.IslandOffsetX;
            OffsetY = EditableProfile.IslandOffsetY;

            if (Monitors.Count > 0)
            {
                var matched = Monitors.FirstOrDefault(m =>
                        !string.IsNullOrWhiteSpace(EditableProfile.SelectedMonitorId) &&
                        string.Equals(m.DeviceName, EditableProfile.SelectedMonitorId, StringComparison.OrdinalIgnoreCase))
                    ?? IslandPositioningService.ResolveMonitorByIndex(Monitors, EditableProfile.MonitorIndex);
                SelectedMonitor = matched;
                MonitorIndex = matched?.Index ?? 0;
            }
            else
            {
                MonitorIndex = 0;
                SelectedMonitor = null;
            }

            ShowNotch = EditableProfile.ShowNotch;
            EyesEnabled = EditableProfile.EyesEnabled;
            AlwaysOnTop = EditableProfile.AlwaysOnTop;
            ExpandOnHover = EditableProfile.ExpandOnHover;
            AutoCollapse = EditableProfile.AutoCollapse;
            ReducedMotion = EditableProfile.ReducedMotion;
            ShowMusicWidgetWhenIdle = EditableProfile.ShowMusicWidgetWhenIdle;
            ThemeMode = EditableProfile.ThemeMode;
            AccentColorHex = EditableProfile.AccentColorHex;
            QuickAccessRoutesCsv = EditableProfile.QuickAccessRoutesCsv;
            SyncWidgetFlagsFromCsv(EditableProfile.CompactWidgetsCsv);
        }
        finally
        {
            _suppressLivePreview = false;
        }
    }

    partial void OnCompactNotchModeChanged(CompactNotchMode value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.CompactNotchMode = value;
        TriggerLivePreview();
    }

    partial void OnVerticalNotchWidthChanged(double value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.VerticalNotchWidth = Math.Clamp(value, 110, 220);
        TriggerLivePreview();
    }

    partial void OnVerticalNotchHeightChanged(double value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.VerticalNotchHeight = Math.Clamp(value, 180, 420);
        TriggerLivePreview();
    }

    partial void OnVerticalNotchCornerRadiusChanged(double value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.VerticalNotchCornerRadius = Math.Clamp(value, 12, 48);
        TriggerLivePreview();
    }

    partial void OnShowNotchChanged(bool value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.ShowNotch = value;
        TriggerLivePreview();
    }

    partial void OnReducedMotionChanged(bool value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.ReducedMotion = value;
        TriggerLivePreview();
    }

    partial void OnShowMusicWidgetWhenIdleChanged(bool value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.ShowMusicWidgetWhenIdle = value;
        TriggerLivePreview();
    }

    partial void OnQuickAccessRoutesCsvChanged(string value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.QuickAccessRoutesCsv = value ?? string.Empty;
        TriggerLivePreview();
    }

    [RelayCommand]
    public void SelectAccentSwatch(string hex)
    {
        AccentColorHex = hex;
    }

    partial void OnCompactWidthChanged(double value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.IslandCompactWidth = Math.Clamp(value, 56, 680);
        if (EditableProfile.RestingLayout == NotchRestingLayout.EyesOnly)
            EditableProfile.RestingLayout = NotchRestingLayout.Custom;
        TriggerLivePreview();
    }

    partial void OnCompactHeightChanged(double value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.IslandCompactHeight = Math.Clamp(value, 10, 76);
        TriggerLivePreview();
    }

    partial void OnCornerRadiusChanged(double value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.IslandCornerRadius = Math.Clamp(value, 4, 38);
        TriggerLivePreview();
    }

    partial void OnTransparencyChanged(double value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.IslandTransparency = Math.Clamp(value, 0.45, 1.0);
        TriggerLivePreview();
    }

    partial void OnOffsetXChanged(double value)
    {
        if (_suppressLivePreview) return;
        double clamped = Math.Clamp(value, -500, 500);
        EditableProfile.IslandOffsetX = clamped;
        var mon = SelectedMonitor ?? Monitors.FirstOrDefault();
        double monLeft = mon?.BoundsDip.Left ?? 0;
        double monW = mon?.BoundsDip.Width ?? 1920;
        double visW = Math.Round(EditableProfile.IslandCompactWidth * Math.Clamp(EditableProfile.NotchScale, 0.7, 1.4));
        EditableProfile.HorizontalPositionPercent = IslandPositioningService.ComputePercentFromCenterOffset(
            clamped, monLeft, monW, visW);
        TriggerLivePreview();
    }

    partial void OnOffsetYChanged(double value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.IslandOffsetY = Math.Clamp(value, 0, 120);
        if (EditableProfile.NotchStyle is NotchVisualStyle.Notch or NotchVisualStyle.Line && value > 0)
            EditableProfile.NotchStyle = NotchVisualStyle.Island;
        TriggerLivePreview();
    }

    partial void OnMonitorIndexChanged(int value)
    {
        if (_suppressLivePreview) return;
        Monitors = DesktopWindowHelper.GetMonitors();
        OnPropertyChanged(nameof(Monitors));
        if (Monitors.Count == 0)
        {
            EditableProfile.MonitorIndex = 0;
            MonitorWarning = "No monitors reported; using primary fallback.";
            TriggerLivePreview();
            return;
        }

        if (value < 0 || value >= Monitors.Count)
        {
            var fallback = IslandPositioningService.ResolveMonitorByIndex(Monitors, value);
            MonitorWarning = $"Monitor {value} unavailable. Falling back to Monitor {fallback?.Index ?? 0}.";
            EditableProfile.MonitorIndex = fallback?.Index ?? 0;
            EditableProfile.SelectedMonitorId = fallback?.DeviceName ?? string.Empty;
            _suppressLivePreview = true;
            SelectedMonitor = fallback;
            _suppressLivePreview = false;
        }
        else
        {
            var mon = Monitors[value];
            MonitorWarning = string.Empty;
            EditableProfile.MonitorIndex = mon.Index;
            EditableProfile.SelectedMonitorId = mon.DeviceName;
            _suppressLivePreview = true;
            SelectedMonitor = mon;
            _suppressLivePreview = false;
        }
        TriggerLivePreview();
    }

    partial void OnSelectedMonitorChanged(MonitorDescriptor? value)
    {
        if (_suppressLivePreview || value == null) return;
        MonitorWarning = string.Empty;
        EditableProfile.MonitorIndex = value.Index;
        EditableProfile.SelectedMonitorId = value.DeviceName;
        _suppressLivePreview = true;
        MonitorIndex = value.Index;
        _suppressLivePreview = false;
        TriggerLivePreview();
    }

    partial void OnEyesEnabledChanged(bool value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.EyesEnabled = value;
        TriggerLivePreview();
    }

    partial void OnAlwaysOnTopChanged(bool value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.AlwaysOnTop = value;
        TriggerLivePreview();
    }

    partial void OnExpandOnHoverChanged(bool value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.ExpandOnHover = value;
        EditableProfile.OpenTrigger = value ? NotchOpenTrigger.Hover : NotchOpenTrigger.Click;
        TriggerLivePreview();
    }

    partial void OnAutoCollapseChanged(bool value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.AutoCollapse = value;
        TriggerLivePreview();
    }

    partial void OnThemeModeChanged(AppThemeMode value)
    {
        if (_suppressLivePreview) return;
        EditableProfile.ThemeMode = value;
        TriggerLivePreview();
    }

    partial void OnAccentColorHexChanged(string value)
    {
        if (_suppressLivePreview) return;
        if (IsValidHexColor(value))
        {
            AccentColorError = string.Empty;
            EditableProfile.AccentColorHex = value.Trim();
            TriggerLivePreview();
        }
        else
        {
            AccentColorError = "Enter a valid hex colour (e.g. #6366F1).";
            HasUnsavedChanges = true;
        }
    }

    partial void OnShowWidgetMascotChanged(bool value) => OnWidgetSwitchChanged();
    partial void OnShowWidgetTimeChanged(bool value) => OnWidgetSwitchChanged();
    partial void OnShowWidgetWeatherChanged(bool value) => OnWidgetSwitchChanged();
    partial void OnShowWidgetMusicChanged(bool value) => OnWidgetSwitchChanged();
    partial void OnShowWidgetTimerChanged(bool value) => OnWidgetSwitchChanged();
    partial void OnShowWidgetTransferChanged(bool value) => OnWidgetSwitchChanged();
    partial void OnShowWidgetSystemChanged(bool value) => OnWidgetSwitchChanged();

    private void OnWidgetSwitchChanged()
    {
        if (_suppressLivePreview) return;
        EditableProfile.CompactWidgetsCsv = BuildWidgetCsv();
        if (EditableProfile.RestingLayout == NotchRestingLayout.EyesOnly)
            EditableProfile.RestingLayout = NotchRestingLayout.Custom;
        TriggerLivePreview();
    }

    private void TriggerLivePreview()
    {
        HasUnsavedChanges = true;
        _islandSettings.ApplyLivePreview(EditableProfile);
    }

    public void MarkDirty() => TriggerLivePreview();

    [RelayCommand]
    public Task ApplyOnlyAsync()
    {
        EditableProfile.CompactWidgetsCsv = BuildWidgetCsv();
        _islandSettings.ApplyLivePreview(EditableProfile);
        HasUnsavedChanges = true;
        StatusMessage = "Live preview applied (click Save Changes to persist).";
        return Task.CompletedTask;
    }

    [RelayCommand]
    public async Task CancelAsync()
    {
        _islandSettings.CancelPreview();
        await LoadAsync();
        StatusMessage = "Reverted unsaved changes.";
    }

    [RelayCommand]
    public async Task ApplyAndSaveAsync()
    {
        EditableProfile.CompactWidgetsCsv = BuildWidgetCsv();
        WindowsControlService.SetStartWithWindows(EditableProfile.StartWithWindows);
        _hotkeyService.Register(EditableProfile.GlobalHotkey);
        await _islandSettings.SaveAsync(EditableProfile);
        await LoadAsync();
        HasUnsavedChanges = false;
        StatusMessage = "Configuration saved and applied.";
    }

    [RelayCommand]
    public async Task CreateProfileAsync()
    {
        var name = string.IsNullOrWhiteSpace(NewProfileName) ? $"Profile {Profiles.Count + 1}" : NewProfileName.Trim();
        var copy = EditableProfile.Clone();
        copy.Id = "prof-" + Guid.NewGuid().ToString("N")[..8];
        copy.Name = name;
        copy.CompactWidgetsCsv = BuildWidgetCsv();
        await _settings.SaveAsync(copy);
        NewProfileName = string.Empty;
        await LoadAsync();
        StatusMessage = $"Created profile '{name}'.";
    }

    [RelayCommand]
    public async Task SwitchProfileAsync(CustomizationProfile? profile)
    {
        if (profile == null) return;
        await _settings.SaveAsync(profile);
        await LoadAsync();
        StatusMessage = $"Switched to profile '{profile.Name}'.";
    }

    [RelayCommand]
    public Task ResetDefaultsAsync()
    {
        var def = _islandSettings.CreateDefaultDraft(EditableProfile);
        SyncFromProfile(def);
        _islandSettings.ApplyLivePreview(def);
        HasUnsavedChanges = true;
        StatusMessage = "Reset preview to defaults. Click Save Changes to persist.";
        return Task.CompletedTask;
    }

    private static bool IsValidHexColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return false;
        var t = hex.Trim();
        if (!t.StartsWith('#') || (t.Length != 4 && t.Length != 7 && t.Length != 9))
            return false;
        for (int i = 1; i < t.Length; i++)
        {
            char c = t[i];
            bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!ok) return false;
        }
        return true;
    }

    public string ExportProfileJson() => _settings.ExportProfileJson(EditableProfile);

    public async Task<bool> ImportProfileJsonAsync(string json)
    {
        var imported = _settings.ImportProfileJson(json);
        if (imported == null)
        {
            StatusMessage = "Invalid configuration JSON.";
            return false;
        }
        imported.Id = "imported-" + Guid.NewGuid().ToString("N")[..8];
        await _settings.SaveAsync(imported);
        await LoadAsync();
        StatusMessage = $"Imported profile '{imported.Name}'.";
        return true;
    }

    public Task BackupDbAsync(string path) => _repository.BackupDatabaseAsync(path);
    public Task RestoreDbAsync(string path) => _repository.RestoreDatabaseAsync(path);

    private void SyncWidgetFlagsFromCsv(string csv)
    {
        var set = csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        ShowWidgetMascot = set.Contains("Mascot");
        ShowWidgetTime = set.Contains("Time");
        ShowWidgetWeather = set.Contains("Weather");
        ShowWidgetMusic = set.Contains("Music");
        ShowWidgetTimer = set.Contains("Timer");
        ShowWidgetTransfer = set.Contains("Transfer");
        ShowWidgetSystem = set.Contains("System") || set.Contains("CPU");
    }

    private string BuildWidgetCsv()
    {
        var list = new List<string>();
        if (ShowWidgetMascot) list.Add("Mascot");
        if (ShowWidgetTime) list.Add("Time");
        if (ShowWidgetWeather) list.Add("Weather");
        if (ShowWidgetMusic) list.Add("Music");
        if (ShowWidgetTimer) list.Add("Timer");
        if (ShowWidgetTransfer) list.Add("Transfer");
        if (ShowWidgetSystem) list.Add("System");
        return string.Join(",", list);
    }
}
