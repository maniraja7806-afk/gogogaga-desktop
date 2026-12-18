using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Data.Repositories;
using GogoGaga.Data.Services;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.FileTransfer.Services;
using GogoGaga.Modules.Services;
using Xunit;

namespace GogoGaga.IntegrationTests;

public sealed class SqliteStorageIntegrationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly SqliteStorageRepository _repo;

    public SqliteStorageIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "gogogaga_test_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "test.db");
        _repo = new SqliteStorageRepository(_dbPath);
    }

    [Fact]
    public async Task Migrations_Seed_Defaults_And_Persist_All_Entities()
    {
        await _repo.InitializeAsync();

        var eyes = await _repo.GetEyePresetsAsync();
        Assert.Equal(14, eyes.Count);

        // Verify EyesEnabled, Notch Studio, Visibility, Edge Light, and Island Monitor settings persist across reload
        var profile = await _repo.GetActiveProfileAsync() ?? new CustomizationProfile();
        profile.EyePresetId = "builtin-galaxy";
        profile.EyesEnabled = false;
        profile.NotchShape = NotchShapePreset.Wide;
        profile.VisibilityMode = NotchVisibilityMode.Smart;
        profile.NotchStyle = NotchVisualStyle.Notch;
        profile.EdgeLightEnabled = true;
        profile.EdgeLightEffect = EdgeLightEffect.TwinComets;
        profile.EdgeLightColorHex = "#22D3EE";
        profile.EdgeLightIntensity = 0.85;
        profile.IslandMonitorLayout = IslandMonitorLayout.CpuRamWifi;
        await _repo.UpsertProfileAsync(profile, setActive: true);
        var reloaded = await _repo.GetActiveProfileAsync();
        Assert.NotNull(reloaded);
        Assert.Equal("builtin-galaxy", reloaded!.EyePresetId);
        Assert.False(reloaded.EyesEnabled);
        Assert.Equal(NotchShapePreset.Wide, reloaded.NotchShape);
        Assert.Equal(NotchVisibilityMode.Smart, reloaded.VisibilityMode);
        Assert.Equal(NotchVisualStyle.Notch, reloaded.NotchStyle);
        Assert.True(reloaded.EdgeLightEnabled);
        Assert.Equal(EdgeLightEffect.TwinComets, reloaded.EdgeLightEffect);
        Assert.Equal("#22D3EE", reloaded.EdgeLightColorHex);
        Assert.Equal(IslandMonitorLayout.CpuRamWifi, reloaded.IslandMonitorLayout);

        var mascots = await _repo.GetMascotPresetsAsync();
        Assert.Equal(8, mascots.Count);

        // Clipboard persistence & pin retention
        await _repo.UpsertClipboardEntryAsync(new ClipboardEntry { Id = "c1", Content = "Pinned text", PreviewText = "Pinned text", IsPinned = true, ContentHash = "h1" });
        await _repo.UpsertClipboardEntryAsync(new ClipboardEntry { Id = "c2", Content = "Temp text", PreviewText = "Temp text", IsPinned = false, ContentHash = "h2" });
        await _repo.ClearClipboardAsync(keepPinned: true);
        var clips = await _repo.GetClipboardEntriesAsync();
        Assert.Single(clips);
        Assert.Equal("c1", clips[0].Id);

        // Notes persistence
        var note = new NoteItem { Id = "n1", Title = "Sprint Plan", Content = "Ship GogoGaga", IsChecklist = true, ChecklistJson = "[{\"Text\":\"Tests\",\"IsChecked\":true}]" };
        await _repo.UpsertNoteAsync(note);
        var notes = await _repo.GetNotesAsync();
        Assert.Contains(notes, n => n.Title == "Sprint Plan");

        // File Shelf missing-file detection
        var sampleFile = Path.Combine(_tempDir, "sample.txt");
        await File.WriteAllTextAsync(sampleFile, "hello");
        await _repo.UpsertFileShelfItemAsync(new FileShelfItem { FilePath = sampleFile, FileName = "sample.txt", Extension = ".txt", FileSizeBytes = 5 });
        var shelf1 = await _repo.GetFileShelfItemsAsync();
        Assert.Single(shelf1);
        Assert.False(shelf1[0].IsMissing);

        File.Delete(sampleFile);
        var shelf2 = await _repo.GetFileShelfItemsAsync();
        Assert.True(shelf2[0].IsMissing);

        // Backup & Restore
        var backupPath = Path.Combine(_tempDir, "backup.db");
        await _repo.BackupDatabaseAsync(backupPath);
        Assert.True(File.Exists(backupPath));
        await _repo.DeleteNoteAsync("n1");
        await _repo.RestoreDatabaseAsync(backupPath);
        var restoredNotes = await _repo.GetNotesAsync();
        Assert.Contains(restoredNotes, n => n.Id == "n1");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}

[Collection("LocalDropHttp")]
public sealed class GogoDropServerIntegrationTests : IAsyncLifetime
{
    private readonly string _tempDir;
    private readonly SqliteStorageRepository _repo;
    private readonly GogoDropServer _server;

    public GogoDropServerIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "gogogaga_drop_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
        _repo = new SqliteStorageRepository(Path.Combine(_tempDir, "drop.db"));
        _server = new GogoDropServer(_repo, new ActivityBus())
        {
            InboxDirectory = Path.Combine(_tempDir, "inbox")
        };
    }

    public async Task InitializeAsync() => await _repo.InitializeAsync();

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    [Fact]
    public async Task DropServer_Enforces_Token_And_Transfers_Files_Over_Local_Http()
    {
        var shareUrl = await _server.StartSessionAsync(sessionMinutes: 10, bindLanIp: false);
        Assert.True(_server.IsRunning);
        Assert.NotEmpty(_server.GetSessionQrCodePng());

        var baseUri = new Uri(shareUrl);
        var origin = $"{baseUri.Scheme}://{baseUri.Authority}";
        using var client = new HttpClient();

        // 1. Unauthorized without token
        var unauthResp = await client.GetAsync($"{origin}/api/drop/files");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

        // 2. Upload file with traversal attempt sanitized safely into inbox
        using var form = new MultipartFormDataContent();
        var payload = Encoding.UTF8.GetBytes("Hello GogoGaga Drop!");
        var fileContent = new ByteArrayContent(payload);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(fileContent, "files", "../../evil_attempt.txt");

        var uploadResp = await client.PostAsync($"{origin}/api/drop/upload?token={_server.SessionToken}", form);
        uploadResp.EnsureSuccessStatusCode();

        var expectedInboxFile = Path.Combine(_server.InboxDirectory, "evil_attempt.txt");
        Assert.True(File.Exists(expectedInboxFile));
        Assert.Equal("Hello GogoGaga Drop!", await File.ReadAllTextAsync(expectedInboxFile));

        // 3. Download file shared from PC
        var pcFile = Path.Combine(_tempDir, "shared_from_pc.txt");
        await File.WriteAllTextAsync(pcFile, "From PC to Mobile");
        _server.AddSharedFile(pcFile);
        var sharedId = _server.SharedFiles.First().Id;

        var dlResp = await client.GetAsync($"{origin}/api/drop/download/{sharedId}?token={_server.SessionToken}");
        dlResp.EnsureSuccessStatusCode();
        Assert.Equal("From PC to Mobile", await dlResp.Content.ReadAsStringAsync());

        // 4. Stop sharing immediately
        await _server.StopSessionAsync();
        Assert.False(_server.IsRunning);
    }
}

public sealed class WeatherAndCurrencyIntegrationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteStorageRepository _repo;
    private readonly SettingsService _settings;

    public WeatherAndCurrencyIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "gogogaga_net_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
        _repo = new SqliteStorageRepository(Path.Combine(_tempDir, "net.db"));
        _settings = new SettingsService(_repo);
    }

    [Fact]
    public async Task Weather_And_Currency_Fallback_To_Cached_Values_When_Offline()
    {
        await _repo.InitializeAsync();
        await _settings.LoadAsync();

        await _repo.SaveCachedWeatherAsync("Bengaluru", new WeatherSnapshot
        {
            LocationName = "Bengaluru",
            TemperatureC = 27.5,
            ConditionLabel = "Partly Cloudy",
            UpdatedAtUtc = DateTime.UtcNow.AddMinutes(-15)
        });

        await _repo.SaveCachedExchangeRatesAsync(new CachedExchangeRates
        {
            BaseCurrency = "USD",
            Rates = new Dictionary<string, double> { ["USD"] = 1.0, ["INR"] = 84.2 },
            FetchedAtUtc = DateTime.UtcNow.AddHours(-2)
        });

        using var failingHttp = new HttpClient(new AlwaysFailHandler());
        var weatherSvc = new WeatherService(_repo, _settings, failingHttp);
        var (snap, msg) = await weatherSvc.GetWeatherAsync("Bengaluru");

        Assert.NotNull(snap);
        Assert.True(snap!.IsCached);
        Assert.Equal(27.5, snap.TemperatureC);
        Assert.Contains("cached", msg!, StringComparison.OrdinalIgnoreCase);

        var currencySvc = new CurrencyRateService(_repo, failingHttp);
        var rates = await currencySvc.GetRatesAsync(forceRefresh: true);
        Assert.False(rates.IsLive);
        Assert.Equal(84.2, rates.Rates["INR"]);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    private sealed class AlwaysFailHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("Simulated offline environment");
    }
}
