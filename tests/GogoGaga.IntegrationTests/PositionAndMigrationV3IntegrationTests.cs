using System.IO;
using System.Windows;
using GogoGaga.Data.Repositories;
using GogoGaga.Data.Services;
using GogoGaga.Domain.Enums;
using GogoGaga.Modules.Services;
using GogoGaga.Windows.Interop;
using Xunit;

namespace GogoGaga.IntegrationTests;

public sealed class PositionAndMigrationV3IntegrationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public PositionAndMigrationV3IntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "gogogaga_pos_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "pos_v3.db");
    }

    [Fact]
    public async Task HorizontalPosition_And_EyeTracking_Persist_Across_Full_Restart()
    {
        var mon2 = new MonitorDescriptor(1, @"\\.\DISPLAY2", new Rect(1920, 0, 2560, 1440), new Rect(1920, 0, 2560, 1400), 1.5, false);

        // Session 1: Move island horizontally, lock it, and configure Expressive eye tracking
        {
            var repo1 = new SqliteStorageRepository(_dbPath);
            await repo1.InitializeAsync();
            var settings1 = new SettingsService(repo1);
            await settings1.LoadAsync();
            using var pos1 = new IslandPositioningService(settings1, repo1);
            await pos1.InitializeAsync();

            var prof = settings1.Current.Clone();
            prof.SnapToPositionEnabled = false;
            prof.SnapStrength = SnapStrength.Gentle;
            prof.IsPositionLocked = true;
            prof.EyeTrackingPreset = EyeMovementPreset.Expressive;
            prof.EyeSmoothness = 0.55;
            prof.ConvergenceStrength = 1.05;
            prof.BlinkDurationMs = 140;
            // Also change theme, eye style, notch style — position must remain untouched
            prof.EyePresetId = "builtin-cyber";
            prof.NotchStyle = NotchVisualStyle.Notch;
            prof.ThemeMode = AppThemeMode.Light;
            await settings1.SaveAsync(prof);

            double targetLeft = IslandPositioningService.ComputeVisibleLeftFromPercent(73.4, mon2.BoundsDip.Left, mon2.BoundsDip.Width, 390);
            await pos1.SaveHorizontalPositionAsync(mon2, 1, 73.4, targetLeft, 12.0);
        }

        // Simulate complete process shutdown & cold start reload from SQLite
        {
            var repo2 = new SqliteStorageRepository(_dbPath);
            await repo2.InitializeAsync();
            var settings2 = new SettingsService(repo2);
            await settings2.LoadAsync();
            using var pos2 = new IslandPositioningService(settings2, repo2);
            await pos2.InitializeAsync();

            Assert.Equal(@"\\.\DISPLAY2", settings2.Current.SelectedMonitorId);
            Assert.Equal(73.4, settings2.Current.HorizontalPositionPercent, 2);
            Assert.True(settings2.Current.IsPositionLocked);
            Assert.False(settings2.Current.SnapToPositionEnabled);
            Assert.Equal(EyeMovementPreset.Expressive, settings2.Current.EyeTrackingPreset);
            Assert.Equal(0.55, settings2.Current.EyeSmoothness, 2);
            Assert.Equal(1.05, settings2.Current.ConvergenceStrength, 2);
            Assert.Equal("builtin-cyber", settings2.Current.EyePresetId);
            Assert.Equal(NotchVisualStyle.Notch, settings2.Current.NotchStyle);

            var monRows = await repo2.GetMonitorPositionsAsync();
            Assert.Single(monRows);
            Assert.Equal(@"\\.\DISPLAY2", monRows[0].MonitorId);
            Assert.Equal(73.4, monRows[0].HorizontalPercent, 2);
            Assert.Equal(1.5, monRows[0].DpiScale, 2);

            var restored = pos2.ResolvePlacement(settings2.Current, [mon2], visibleIslandWidthDip: 390);
            Assert.Equal(73.4, restored.HorizontalPercent, 2);
            Assert.Equal(@"\\.\DISPLAY2", restored.Monitor.DeviceName);
        }
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
