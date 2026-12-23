using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Models;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.ViewModels;

public sealed partial class FileConverterViewModel : ObservableObject
{
    public ObservableCollection<string> QueuedFiles { get; } = new();
    public ObservableCollection<ImageConversionResult> Results { get; } = new();
    public ObservableCollection<string> TargetFormats { get; } = new(ImageConverterService.SupportedTargets);

    [ObservableProperty] private string _selectedTargetFormat = "png";
    [ObservableProperty] private string _outputDirectory = string.Empty;
    [ObservableProperty] private int _jpegQuality = 92;
    [ObservableProperty] private double _progressPercent;
    [ObservableProperty] private bool _isJpegTarget;
    [ObservableProperty] private string _compatibilitySummary = "Images: PNG, JPG, BMP, TIFF, GIF  •  Docs: TXT, MD, HTML, RTF, DOCX  •  Data: CSV, JSON, XML, XLSX";
    [ObservableProperty] private string _statusMessage = "Drop images, documents, or data files to convert safely without overwriting originals.";

    partial void OnSelectedTargetFormatChanged(string value)
        => IsJpegTarget = string.Equals(value, "jpg", StringComparison.OrdinalIgnoreCase);

    public void AddFiles(IEnumerable<string> paths)
    {
        int added = 0;
        foreach (var p in paths.Where(File.Exists))
        {
            if (ImageConverterService.GetSupportedTargetsForSource(p).Count == 0)
            {
                StatusMessage = $"Skipped unsupported format: {Path.GetFileName(p)}";
                continue;
            }
            if (!QueuedFiles.Contains(p, StringComparer.OrdinalIgnoreCase))
            {
                QueuedFiles.Add(p);
                added++;
            }
        }
        RefreshAvailableTargets();
        if (QueuedFiles.Count > 0)
            StatusMessage = $"{QueuedFiles.Count} file(s) ready (+{added} added).";
    }

    [RelayCommand]
    public void RemoveFile(string? path)
    {
        if (path != null && QueuedFiles.Remove(path))
            RefreshAvailableTargets();
    }

    private void RefreshAvailableTargets()
    {
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (QueuedFiles.Count == 0)
        {
            foreach (var t in ImageConverterService.SupportedTargets) targets.Add(t);
            CompatibilitySummary = "Images: PNG, JPG, BMP, TIFF, GIF  •  Docs: TXT, MD, HTML, RTF, DOCX  •  Data: CSV, JSON, XML, XLSX";
        }
        else
        {
            bool first = true;
            foreach (var f in QueuedFiles)
            {
                var supported = ImageConverterService.GetSupportedTargetsForSource(f);
                if (first)
                {
                    foreach (var s in supported) targets.Add(s);
                    first = false;
                }
                else
                {
                    targets.IntersectWith(supported);
                }
            }
            if (targets.Count == 0)
            {
                foreach (var f in QueuedFiles)
                    foreach (var s in ImageConverterService.GetSupportedTargetsForSource(f))
                        targets.Add(s);
                CompatibilitySummary = "Mixed file types queued: incompatible pairs will be reported safely.";
            }
            else
            {
                CompatibilitySummary = $"Compatible targets for queued files: {string.Join(", ", targets.Select(t => t.ToUpperInvariant()))}";
            }
        }

        string prev = SelectedTargetFormat;
        TargetFormats.Clear();
        foreach (var t in ImageConverterService.SupportedTargets.Where(targets.Contains))
            TargetFormats.Add(t);

        SelectedTargetFormat = TargetFormats.Contains(prev)
            ? prev
            : (TargetFormats.FirstOrDefault() ?? "png");
    }

    [RelayCommand]
    public void ClearQueue()
    {
        QueuedFiles.Clear();
        ProgressPercent = 0;
        RefreshAvailableTargets();
        StatusMessage = "Queue cleared.";
    }

    [RelayCommand]
    public async Task ConvertAllAsync()
    {
        if (QueuedFiles.Count == 0)
        {
            StatusMessage = "Add supported files first.";
            return;
        }

        Results.Clear();
        ProgressPercent = 0;
        int total = QueuedFiles.Count;
        int okCount = 0;

        for (int i = 0; i < total; i++)
        {
            string src = QueuedFiles[i];
            var res = await Task.Run(() => ImageConverterService.ConvertFile(src, SelectedTargetFormat, OutputDirectory, JpegQuality));
            Results.Insert(0, res);
            if (res.Success) okCount++;
            ProgressPercent = Math.Round((i + 1) * 100.0 / total, 0);
        }

        StatusMessage = $"Completed: {okCount} / {total} converted to {SelectedTargetFormat.ToUpperInvariant()}.";
    }
}

public sealed partial class AiCodingMonitorViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;

    public ObservableCollection<CodingToolDetectionItem> Tools { get; } = new();
    public ObservableCollection<FocusAppUsageRecord> IdeUsageToday { get; } = new();

    [ObservableProperty] private bool _isMonitorEnabled;
    [ObservableProperty] private string _measuredDevMinutesToday = "0 min";
    [ObservableProperty] private string _statusNote = "All figures come strictly from local process/folder detection and local Focus Radar logs.";

    public AiCodingMonitorViewModel(IStorageRepository repository, ISettingsService settings)
    {
        _repository = repository;
        _settings = settings;
    }

    partial void OnIsMonitorEnabledChanged(bool value)
    {
        if (_settings.Current.AiCodingMonitorEnabled == value) return;
        var prof = _settings.Current.Clone();
        prof.AiCodingMonitorEnabled = value;
        _ = _settings.SaveAsync(prof);
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        IsMonitorEnabled = _settings.Current.AiCodingMonitorEnabled;
        Tools.Clear();
        IdeUsageToday.Clear();

        if (!IsMonitorEnabled)
        {
            MeasuredDevMinutesToday = "Disabled";
            return;
        }

        var items = await Task.Run(AiCodingMonitorService.ProbeLocalTools);
        foreach (var item in items) Tools.Add(item);

        var todayUsage = await _repository.GetFocusAppUsageAsync(DateTime.Today.ToString("yyyy-MM-dd"));
        int secs = 0;
        foreach (var u in todayUsage)
        {
            if (u.AppName is "Code" or "devenv" or "WindowsTerminal" or "powershell" or "pwsh" or "cursor" or "claude" or "codex")
            {
                IdeUsageToday.Add(u);
                secs += u.TotalSeconds;
            }
        }
        MeasuredDevMinutesToday = $"{secs / 60} min";
    }
}

public sealed partial class GameModeViewModel : ObservableObject
{
    private readonly SystemMonitorDashboardViewModel _sysMon;
    private readonly ISettingsService _settings;

    [ObservableProperty] private bool _isGameModeEnabled;
    [ObservableProperty] private bool _isClickThroughEnabled = true;

    public SystemMonitorDashboardViewModel Telemetry => _sysMon;
    public event EventHandler<bool>? OverlayToggleRequested;
    public event EventHandler<bool>? ClickThroughChanged;

    public GameModeViewModel(SystemMonitorDashboardViewModel sysMon, ISettingsService settings)
    {
        _sysMon = sysMon;
        _settings = settings;
        _isGameModeEnabled = settings.Current.GameModeEnabled;
        _isClickThroughEnabled = settings.Current.GameModeClickThrough;
    }

    partial void OnIsGameModeEnabledChanged(bool value)
    {
        if (_settings.Current.GameModeEnabled != value)
        {
            var prof = _settings.Current.Clone();
            prof.GameModeEnabled = value;
            _ = _settings.SaveAsync(prof);
        }
        OverlayToggleRequested?.Invoke(this, value);
    }

    partial void OnIsClickThroughEnabledChanged(bool value)
    {
        if (_settings.Current.GameModeClickThrough != value)
        {
            var prof = _settings.Current.Clone();
            prof.GameModeClickThrough = value;
            _ = _settings.SaveAsync(prof);
        }
        ClickThroughChanged?.Invoke(this, value);
    }

    [RelayCommand]
    public void DisableImmediately() => IsGameModeEnabled = false;
}

public sealed partial class AnalyticsAndRevenueViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public ObservableCollection<AnalyticsLedgerEntry> Entries { get; } = new();
    public IReadOnlyList<string> Kinds { get; } = ["Website", "Revenue"];

    [ObservableProperty] private string _selectedKind = "Website";
    [ObservableProperty] private string _analyticsEndpointUrl = string.Empty;
    [ObservableProperty] private string _analyticsApiKey = string.Empty;
    [ObservableProperty] private string _revenueEndpointUrl = string.Empty;
    [ObservableProperty] private string _revenueApiKey = string.Empty;

    [ObservableProperty] private string _manualSourceName = "Manual Ledger";
    [ObservableProperty] private string _manualMetricLabel = "Visitors";
    [ObservableProperty] private double _manualNumericValue;
    [ObservableProperty] private double _manualSecondaryValue;

    [ObservableProperty] private double _totalWebsiteVisitors;
    [ObservableProperty] private double _totalWebsiteViews;
    [ObservableProperty] private double _totalRevenue;
    [ObservableProperty] private double _totalTransactions;
    [ObservableProperty] private string _sourceStatusText = "Local SQLite Ledger (no API endpoint configured)";

    public AnalyticsAndRevenueViewModel(IStorageRepository repository, ISettingsService settings)
    {
        _repository = repository;
        _settings = settings;
    }

    public async Task LoadAsync()
    {
        AnalyticsEndpointUrl = _settings.Current.AnalyticsEndpointUrl;
        AnalyticsApiKey = _settings.Current.AnalyticsApiKey;
        RevenueEndpointUrl = _settings.Current.RevenueEndpointUrl;
        RevenueApiKey = _settings.Current.RevenueApiKey;

        var rows = await _repository.GetAnalyticsEntriesAsync(null, 200);
        Entries.Clear();
        double vis = 0, views = 0, rev = 0, tx = 0;
        foreach (var r in rows)
        {
            Entries.Add(r);
            if (string.Equals(r.Kind, "Website", StringComparison.OrdinalIgnoreCase))
            {
                vis += r.NumericValue;
                views += r.SecondaryValue;
            }
            else
            {
                rev += r.NumericValue;
                tx += r.SecondaryValue;
            }
        }
        TotalWebsiteVisitors = vis;
        TotalWebsiteViews = views;
        TotalRevenue = Math.Round(rev, 2);
        TotalTransactions = tx;
    }

    [RelayCommand]
    public async Task AddManualEntryAsync()
    {
        var entry = new AnalyticsLedgerEntry
        {
            Kind = SelectedKind,
            SourceName = string.IsNullOrWhiteSpace(ManualSourceName) ? "Manual Ledger" : ManualSourceName.Trim(),
            MetricLabel = string.IsNullOrWhiteSpace(ManualMetricLabel) ? (SelectedKind == "Website" ? "Visitors / Views" : "Revenue / Tx") : ManualMetricLabel.Trim(),
            NumericValue = ManualNumericValue,
            SecondaryValue = ManualSecondaryValue,
            RecordedDateLocal = DateTime.Today.ToString("yyyy-MM-dd")
        };
        await _repository.UpsertAnalyticsEntryAsync(entry);
        await LoadAsync();
        SourceStatusText = $"Added local entry at {DateTime.Now:HH:mm:ss}";
    }

    [RelayCommand]
    public async Task FetchFromConfiguredConnectorAsync()
    {
        var prof = _settings.Current.Clone();
        prof.AnalyticsEndpointUrl = AnalyticsEndpointUrl.Trim();
        prof.AnalyticsApiKey = AnalyticsApiKey.Trim();
        prof.RevenueEndpointUrl = RevenueEndpointUrl.Trim();
        prof.RevenueApiKey = RevenueApiKey.Trim();
        await _settings.SaveAsync(prof);

        string url = SelectedKind == "Website" ? prof.AnalyticsEndpointUrl : prof.RevenueEndpointUrl;
        string apiKey = SelectedKind == "Website" ? prof.AnalyticsApiKey : prof.RevenueApiKey;
        if (string.IsNullOrWhiteSpace(url))
        {
            SourceStatusText = $"No {SelectedKind} endpoint URL configured.";
            return;
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrWhiteSpace(apiKey))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var resp = await Http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            string json = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            double primary = 0, secondary = 0;
            if (SelectedKind == "Website")
            {
                if (root.TryGetProperty("visitors", out var v) && v.TryGetDouble(out var dv)) primary = dv;
                if (root.TryGetProperty("pageViews", out var pv) && pv.TryGetDouble(out var dpv)) secondary = dpv;
            }
            else
            {
                if (root.TryGetProperty("revenue", out var r) && r.TryGetDouble(out var dr)) primary = dr;
                if (root.TryGetProperty("transactions", out var t) && t.TryGetDouble(out var dt)) secondary = dt;
            }

            await _repository.UpsertAnalyticsEntryAsync(new AnalyticsLedgerEntry
            {
                Kind = SelectedKind,
                SourceName = new Uri(url).Host,
                MetricLabel = $"API Sync ({DateTime.Now:HH:mm})",
                NumericValue = primary,
                SecondaryValue = secondary,
                RecordedDateLocal = DateTime.Today.ToString("yyyy-MM-dd")
            });
            await LoadAsync();
            SourceStatusText = $"Synced from {new Uri(url).Host} at {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            SourceStatusText = $"Connector error: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task DeleteEntryAsync(AnalyticsLedgerEntry? item)
    {
        if (item == null) return;
        await _repository.DeleteAnalyticsEntryAsync(item.Id);
        await LoadAsync();
    }
}
