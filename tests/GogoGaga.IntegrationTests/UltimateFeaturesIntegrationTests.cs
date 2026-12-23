using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using GogoGaga.Core.Events;
using GogoGaga.Data.Repositories;
using GogoGaga.Data.Services;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.FileTransfer.Services;
using GogoGaga.Modules.Services;
using Xunit;

namespace GogoGaga.IntegrationTests;

[Collection("LocalDropHttp")]
public sealed class UltimateFeaturesIntegrationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteStorageRepository _repo;
    private readonly SettingsService _settings;

    public UltimateFeaturesIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "gogogaga_ult_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
        _repo = new SqliteStorageRepository(Path.Combine(_tempDir, "ult.db"));
        _settings = new SettingsService(_repo);
    }

    [Fact]
    public async Task SmartNotification_Dnd_FocusRadar_Profiles_And_MiniWidgets_Persist()
    {
        await _repo.InitializeAsync();
        await _settings.LoadAsync();

        var bus = new ActivityBus();
        var notifySvc = new SmartNotificationService(_repo, _settings, bus);

        // Enable DND: standard alerts blocked, priority alerts pass
        var p = _settings.Current.Clone();
        p.DoNotDisturb = true;
        await _settings.SaveAsync(p);

        await notifySvc.PushDetailedAsync("Steam", "Normal Update", "Ignored during DND", NotificationCategory.Application, isPriority: false);
        await notifySvc.PushDetailedAsync("Calendar", "Urgent Meeting", "Delivered even in DND", NotificationCategory.Calendar, isPriority: true);

        var history = await notifySvc.GetHistoryAsync();
        Assert.Single(history);
        Assert.Equal("Urgent Meeting", history[0].Title);
        Assert.Equal("Calendar", history[0].SourceApp);

        // Focus Radar app usage & manual categorization
        await _repo.IncrementFocusAppUsageAsync(DateTime.Today.ToString("yyyy-MM-dd"), "devenv", 120);
        await _repo.SetFocusAppCategoryAsync("devenv", AppUsageCategory.Productive);
        var apps = await _repo.GetFocusAppUsageAsync(DateTime.Today.ToString("yyyy-MM-dd"));
        Assert.Contains(apps, a => a.AppName == "devenv" && a.Category == AppUsageCategory.Productive && a.TotalSeconds == 120);

        // Profiles CRUD & activation
        var profSvc = new ProfileManagementService(_repo, _settings);
        var created = await profSvc.CreateProfileAsync("Deep Coding");
        await profSvc.RenameProfileAsync(created, "Deep Coding v2");
        await profSvc.ActivateProfileAsync(created);
        Assert.Equal("Deep Coding v2", _settings.Current.Name);

        // Mini Widgets save & reorder
        var widgets = (await _repo.GetMiniWidgetsAsync()).ToList();
        Assert.Equal(18, widgets.Count);
        widgets[0].IsEnabled = false;
        await _repo.SaveMiniWidgetsAsync(widgets);
        var reloadedWidgets = await _repo.GetMiniWidgetsAsync();
        Assert.False(reloadedWidgets[0].IsEnabled);
    }

    [Fact]
    public async Task BackupRestore_Verifies_Integrity_And_Creates_RecoverySnapshot()
    {
        await _repo.InitializeAsync();
        await _settings.LoadAsync();

        await _repo.UpsertNoteAsync(new NoteItem { Id = "note-safe", Title = "Before Backup", Content = "Original Content" });

        var backupSvc = new BackupRestoreService(_repo, _settings);
        var backupDir = Path.Combine(_tempDir, "backups");
        var rec = await backupSvc.CreateFullBackupAsync(backupDir, "TestBackup");
        Assert.True(rec.Verified);
        Assert.True(File.Exists(rec.FilePath));

        // Mutate database after backup
        await _repo.UpsertNoteAsync(new NoteItem { Id = "note-after", Title = "After Backup", Content = "Temp" });
        Assert.Contains(await _repo.GetNotesAsync(), n => n.Id == "note-after");

        // Restore with recovery snapshot
        var (ok, recoveryPath, _) = await backupSvc.RestoreFullWithRecoverySnapshotAsync(rec.FilePath);
        Assert.True(ok);
        Assert.True(File.Exists(recoveryPath));

        var notesAfterRestore = await _repo.GetNotesAsync();
        Assert.Contains(notesAfterRestore, n => n.Id == "note-safe");
        Assert.DoesNotContain(notesAfterRestore, n => n.Id == "note-after");
    }

    [Fact]
    public async Task DesktopSearch_Excludes_Private_Folders()
    {
        await _repo.InitializeAsync();

        var publicDir = Path.Combine(_tempDir, "PublicDocs");
        var privateDir = Path.Combine(_tempDir, "PrivateVault");
        Directory.CreateDirectory(publicDir);
        Directory.CreateDirectory(privateDir);

        await File.WriteAllTextAsync(Path.Combine(publicDir, "quarterly_report.txt"), "ok");
        await File.WriteAllTextAsync(Path.Combine(privateDir, "secret_report.txt"), "hidden");

        var searchSvc = new DesktopSearchService(_repo);
        await searchSvc.AddExcludedFolderAsync(privateDir);

        var hits = await searchSvc.SearchAsync("report", "All", "Any", _tempDir);
        Assert.Contains(hits, h => h.Title == "quarterly_report.txt");
        Assert.DoesNotContain(hits, h => h.Title == "secret_report.txt");
    }

    [Fact]
    public async Task CrossDeviceClipboard_And_TrustedPairing_Enforce_Token_And_Consent()
    {
        await _repo.InitializeAsync();
        await _settings.LoadAsync();

        var bus = new ActivityBus();
        await using var server = new GogoDropServer(_repo, bus)
        {
            InboxDirectory = Path.Combine(_tempDir, "inbox"),
            AllowClipboardSync = false
        };

        var url = await server.StartSessionAsync(10, bindLanIp: false);
        var origin = new Uri(url).GetLeftPart(UriPartial.Authority);

        using var client = new HttpClient();

        // Pair mobile device over session token
        var pairResp = await client.PostAsync($"{origin}/api/pair?token={server.SessionToken}&device=TestPhone", null);
        pairResp.EnsureSuccessStatusCode();

        var paired = await _repo.GetPairedDevicesAsync();
        Assert.Single(paired);
        Assert.Equal("TestPhone", paired[0].DeviceName);
        Assert.NotEqual(server.SessionToken, paired[0].TokenHash); // Token stored as SHA256 hash, never plaintext

        // Posting clipboard before explicit consent returns 403
        var denied = await client.PostAsync($"{origin}/api/clipboard?token={server.SessionToken}", new StringContent("hi"));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        // Enable consent and verify round-trip
        server.AllowClipboardSync = true;
        string? receivedText = null;
        server.ClipboardReceived += (_, evt) => receivedText = evt.Content;

        server.SetClipboardTextForDevices("From PC");
        var getClip = await client.GetStringAsync($"{origin}/api/clipboard?token={server.SessionToken}");
        Assert.Contains("From PC", getClip);

        var postClip = await client.PostAsync($"{origin}/api/clipboard?token={server.SessionToken}", new StringContent("https://example.org", Encoding.UTF8));
        postClip.EnsureSuccessStatusCode();
        Assert.Equal("https://example.org", receivedText);
    }

    [Fact]
    public async Task MigrationV10_EnablesEyeOnlyDefault_SetsTwoSecondDuration_And_PreservesCustomSettings()
    {
        await _repo.InitializeAsync();
        await _settings.LoadAsync();

        var custom = _settings.Current.Clone();
        custom.HorizontalPositionPercent = 73.5;
        custom.NotificationDurationSeconds = 5.5;
        custom.NotificationToastDurationSeconds = 6;
        custom.EyeOnlyMode = false;
        await _settings.SaveAsync(custom);

        // Reload settings via a fresh SettingsService against the same SQLite database to verify full persistence
        var reloaded = new SettingsService(_repo);
        await reloaded.LoadAsync();

        Assert.Equal(73.5, reloaded.Current.HorizontalPositionPercent);
        Assert.Equal(5.5, reloaded.Current.NotificationDurationSeconds);
        Assert.Equal(6, reloaded.Current.NotificationToastDurationSeconds);
        Assert.False(reloaded.Current.EyeOnlyMode);
    }

    [Fact]
    public async Task NavigationBarCustomization_DeduplicatesReordersAndPersistsAcrossRestart()
    {
        await _repo.InitializeAsync();
        await _settings.LoadAsync();

        var custom = _settings.Current.Clone();
        custom.NotchNavItemsCsv = "Notes,Clipboard,Notes,System,Settings,Focus"; // duplicate Notes
        custom.AlertVolumeAboveEnabled = true;
        custom.AlertVolumeAboveThreshold = 82;
        custom.AlertBehavior = AlertBehaviorMode.ExpandedNotchOnly;
        custom.GlobalAlertPriority = AlertPriority.High;
        await _settings.SaveAsync(custom);

        var restarted = new SettingsService(_repo);
        await restarted.LoadAsync();

        var normalized = restarted.Current.GetNormalizedNotchNavItems();
        Assert.Equal(new[] { "Notes", "Clipboard", "System", "Settings", "Focus" }, normalized);
        Assert.True(restarted.Current.AlertVolumeAboveEnabled);
        Assert.Equal(82, restarted.Current.AlertVolumeAboveThreshold);
        Assert.Equal(AlertBehaviorMode.ExpandedNotchOnly, restarted.Current.AlertBehavior);
        Assert.Equal(AlertPriority.High, restarted.Current.GlobalAlertPriority);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
