using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Configuration;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Models;
using Microsoft.Data.Sqlite;

namespace GogoGaga.Modules.Services;

public sealed class SelectiveBackupBundle
{
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public List<CustomizationProfile> Profiles { get; set; } = new();
    public List<EyePreset> EyePresets { get; set; } = new();
    public List<MascotPreset> MascotPresets { get; set; } = new();
    public List<NoteItem> Notes { get; set; } = new();
    public List<BookmarkItem> Bookmarks { get; set; } = new();
    public List<CalendarEventItem> Reminders { get; set; } = new();
}

public sealed class BackupRestoreService : IDisposable
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly System.Timers.Timer _scheduleTimer;

    public string DefaultBackupDirectory => Path.Combine(AppPaths.DataRoot, "backups");

    public BackupRestoreService(IStorageRepository repository, ISettingsService settings)
    {
        _repository = repository;
        _settings = settings;
        Directory.CreateDirectory(DefaultBackupDirectory);
        _scheduleTimer = new System.Timers.Timer(TimeSpan.FromHours(6).TotalMilliseconds);
        _scheduleTimer.Elapsed += async (_, _) =>
        {
            if (_settings.Current.ScheduledBackupEnabled)
                await CreateFullBackupAsync(GetConfiguredBackupDirectory(), "Scheduled");
        };
        _scheduleTimer.Start();
    }

    public string GetConfiguredBackupDirectory()
    {
        var dir = _settings.Current.BackupDirectory;
        if (string.IsNullOrWhiteSpace(dir)) dir = DefaultBackupDirectory;
        Directory.CreateDirectory(dir);
        return dir;
    }

    public async Task<BackupHistoryItem> CreateFullBackupAsync(string? targetFolder = null, string scope = "Full")
    {
        var dir = string.IsNullOrWhiteSpace(targetFolder) ? GetConfiguredBackupDirectory() : targetFolder;
        Directory.CreateDirectory(dir);

        var filePath = Path.Combine(dir, $"gogogaga-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db");
        await _repository.BackupDatabaseAsync(filePath);
        bool ok = await VerifySqliteBackupAsync(filePath);
        long size = File.Exists(filePath) ? new FileInfo(filePath).Length : 0;

        var rec = new BackupHistoryItem
        {
            FilePath = filePath,
            Scope = scope,
            FileSizeBytes = size,
            Verified = ok,
            CreatedAtUtc = DateTime.UtcNow
        };
        await _repository.AddBackupHistoryAsync(rec);
        return rec;
    }

    public async Task<string> ExportSelectiveJsonAsync(string destinationPath)
    {
        var bundle = new SelectiveBackupBundle
        {
            Profiles = (await _repository.GetAllProfilesAsync()).ToList(),
            EyePresets = (await _repository.GetEyePresetsAsync()).ToList(),
            MascotPresets = (await _repository.GetMascotPresetsAsync()).ToList(),
            Notes = (await _repository.GetNotesAsync()).ToList(),
            Bookmarks = (await _repository.GetBookmarksAsync()).ToList(),
            Reminders = (await _repository.GetCalendarEventsAsync()).ToList()
        };

        var json = JsonSerializer.Serialize(bundle, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(destinationPath, json);

        await _repository.AddBackupHistoryAsync(new BackupHistoryItem
        {
            FilePath = destinationPath,
            Scope = "Selective-JSON",
            FileSizeBytes = new FileInfo(destinationPath).Length,
            Verified = true,
            CreatedAtUtc = DateTime.UtcNow
        });
        return destinationPath;
    }

    public async Task<bool> VerifySqliteBackupAsync(string dbFilePath)
    {
        if (!File.Exists(dbFilePath)) return false;
        try
        {
            await using var conn = new SqliteConnection($"Data Source={dbFilePath};Mode=ReadOnly");
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check;";
            var result = (await cmd.ExecuteScalarAsync())?.ToString();
            return string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public async Task<(bool Success, string RecoveryBackupPath, string Message)> RestoreFullWithRecoverySnapshotAsync(string backupDbPath)
    {
        if (!File.Exists(backupDbPath))
            return (false, string.Empty, "Backup file does not exist.");

        if (!await VerifySqliteBackupAsync(backupDbPath))
            return (false, string.Empty, "Backup verification failed (integrity_check did not return ok).");

        // Always take a recovery snapshot before overwriting live data
        var recoveryDir = Path.Combine(GetConfiguredBackupDirectory(), "recovery");
        Directory.CreateDirectory(recoveryDir);
        var recoveryPath = Path.Combine(recoveryDir, $"pre-restore-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db");
        await _repository.BackupDatabaseAsync(recoveryPath);

        await _repository.RestoreDatabaseAsync(backupDbPath);
        await _settings.LoadAsync();
        return (true, recoveryPath, $"Database restored safely. Recovery snapshot saved to {recoveryPath}.");
    }

    public async Task<string> RestoreSelectiveJsonAsync(
        string jsonFilePath,
        bool restoreProfiles,
        bool restoreMascots,
        bool restoreNotes,
        bool restoreBookmarks,
        bool restoreReminders)
    {
        var json = await File.ReadAllTextAsync(jsonFilePath);
        var bundle = JsonSerializer.Deserialize<SelectiveBackupBundle>(json);
        if (bundle == null) return "Invalid selective backup JSON.";

        await _repository.BackupDatabaseAsync(Path.Combine(GetConfiguredBackupDirectory(), $"pre-selective-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db"));

        int count = 0;
        if (restoreProfiles)
            foreach (var p in bundle.Profiles) { await _repository.UpsertProfileAsync(p, setActive: false); count++; }

        if (restoreMascots)
        {
            foreach (var e in bundle.EyePresets) { await _repository.UpsertEyePresetAsync(e); count++; }
            foreach (var m in bundle.MascotPresets) { await _repository.UpsertMascotPresetAsync(m); count++; }
        }

        if (restoreNotes)
            foreach (var n in bundle.Notes) { await _repository.UpsertNoteAsync(n); count++; }

        if (restoreBookmarks)
            foreach (var b in bundle.Bookmarks) { await _repository.UpsertBookmarkAsync(b); count++; }

        if (restoreReminders)
            foreach (var r in bundle.Reminders) { await _repository.UpsertCalendarEventAsync(r); count++; }

        await _settings.LoadAsync();
        return $"Restored {count} selected item(s) after saving a pre-restore snapshot.";
    }

    public Task<IReadOnlyList<BackupHistoryItem>> GetHistoryAsync()
        => _repository.GetBackupHistoryAsync();

    public void Dispose() => _scheduleTimer.Dispose();
}

public sealed partial class BackupRestoreViewModel : ObservableObject
{
    private readonly BackupRestoreService _service;
    private readonly ISettingsService _settings;

    public ObservableCollection<BackupHistoryItem> History { get; } = new();

    [ObservableProperty] private string _backupDirectory = string.Empty;
    [ObservableProperty] private bool _scheduledBackupEnabled;
    [ObservableProperty] private BackupHistoryItem? _selectedBackup;
    [ObservableProperty] private bool _selectiveProfiles = true;
    [ObservableProperty] private bool _selectiveMascots = true;
    [ObservableProperty] private bool _selectiveNotes = true;
    [ObservableProperty] private bool _selectiveBookmarks = true;
    [ObservableProperty] private bool _selectiveReminders = true;
    [ObservableProperty] private string _statusMessage = "Create verified SQLite or selective JSON backups. Restores automatically create a pre-restore recovery snapshot.";

    public BackupRestoreViewModel(BackupRestoreService service, ISettingsService settings)
    {
        _service = service;
        _settings = settings;
    }

    partial void OnScheduledBackupEnabledChanged(bool value)
    {
        if (_settings.Current.ScheduledBackupEnabled == value) return;
        var p = _settings.Current.Clone();
        p.ScheduledBackupEnabled = value;
        _ = _settings.SaveAsync(p);
    }

    public async Task LoadAsync()
    {
        BackupDirectory = _service.GetConfiguredBackupDirectory();
        ScheduledBackupEnabled = _settings.Current.ScheduledBackupEnabled;
        History.Clear();
        foreach (var h in await _service.GetHistoryAsync())
            History.Add(h);
    }

    public async Task UpdateBackupDirectoryAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        Directory.CreateDirectory(path);
        var p = _settings.Current.Clone();
        p.BackupDirectory = path;
        await _settings.SaveAsync(p);
        BackupDirectory = path;
        StatusMessage = $"Backup folder updated: {path}";
    }

    [RelayCommand]
    public async Task CreateFullBackupAsync()
    {
        var rec = await _service.CreateFullBackupAsync(BackupDirectory, "Manual-Full");
        StatusMessage = $"Created {(rec.Verified ? "verified" : "unverified")} backup: {Path.GetFileName(rec.FilePath)}";
        await LoadAsync();
    }

    [RelayCommand]
    public async Task VerifySelectedAsync()
    {
        if (SelectedBackup == null) return;
        if (SelectedBackup.Scope.Contains("JSON", StringComparison.OrdinalIgnoreCase))
        {
            StatusMessage = File.Exists(SelectedBackup.FilePath) ? "Selective JSON backup file exists." : "Backup file missing on disk.";
            return;
        }
        bool ok = await _service.VerifySqliteBackupAsync(SelectedBackup.FilePath);
        StatusMessage = ok ? $"Verified OK: {SelectedBackup.FilePath}" : $"Integrity check failed: {SelectedBackup.FilePath}";
    }

    public Task<string> ExportSelectiveAsync(string path) => _service.ExportSelectiveJsonAsync(path);

    public async Task<string> RestoreSelectedWithConfirmationAsync(string path)
    {
        if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            var msg = await _service.RestoreSelectiveJsonAsync(path, SelectiveProfiles, SelectiveMascots, SelectiveNotes, SelectiveBookmarks, SelectiveReminders);
            StatusMessage = msg;
            await LoadAsync();
            return msg;
        }

        var (_, _, resultMsg) = await _service.RestoreFullWithRecoverySnapshotAsync(path);
        StatusMessage = resultMsg;
        await LoadAsync();
        return resultMsg;
    }
}
