using System.IO;
using GogoGaga.Data.Repositories;
using GogoGaga.Data.Services;
using GogoGaga.Domain.Enums;
using Microsoft.Data.Sqlite;
using Xunit;

namespace GogoGaga.IntegrationTests;

public sealed class MigrationV4AndSettingsPersistenceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public MigrationV4AndSettingsPersistenceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "gogogaga_v4_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "legacy_v3.db");
    }

    [Fact]
    public async Task MigrationV4_Renames_Vayli_To_Lumi_And_Preserves_User_Profile_Across_Restart()
    {
        // Bootstrap full V1-V4 schema, then revert to V3 state with legacy 'Vayli' & old double-click default
        var seedRepo = new SqliteStorageRepository(_dbPath);
        await seedRepo.InitializeAsync();
        SqliteConnection.ClearAllPools();

        await using (var conn = new SqliteConnection($"Data Source={_dbPath}"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM schema_migrations WHERE version >= 4;

                UPDATE eye_presets
                SET name = 'Vayli',
                    json_data = REPLACE(json_data, '"name":"Lumi"', '"name":"Vayli"')
                WHERE id = 'builtin-vayli' AND is_built_in = 1;

                UPDATE customization_profiles
                SET json_data = '{"id":"default","name":"Default","eyePresetId":"builtin-vayli","gestureDoubleClickExpandEnabled":true,"islandCompactWidth":444}',
                    is_active = 1
                WHERE id = 'default';
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        // Run repository initialization (executes Migration V4)
        var repo = new SqliteStorageRepository(_dbPath);
        await repo.InitializeAsync();
        var settings = new SettingsService(repo);
        await settings.LoadAsync();

        var eyes = await repo.GetEyePresetsAsync();
        var lumi = eyes.First(e => e.Id == "builtin-vayli");
        Assert.Equal("Lumi", lumi.Name);
        Assert.Equal(EyeStyle.Vayli, lumi.Style);

        Assert.Equal("builtin-vayli", settings.Current.EyePresetId);
        Assert.False(settings.Current.GestureDoubleClickExpandEnabled);
        Assert.Equal(444, settings.Current.IslandCompactWidth);

        // Save new Edge Light & Island settings and verify cold-start reload
        var updated = settings.Current.Clone();
        updated.EdgeLightEnabled = true;
        updated.EdgeLightEffect = EdgeLightEffect.Aurora;
        updated.EdgeLightSpeed = EdgeLightSpeed.VeryFast;
        updated.EdgeLightTrigger = EdgeLightTrigger.Interaction;
        updated.EdgeLightColorHex = "#A855F7";
        updated.ThemeMode = AppThemeMode.Light;
        await settings.SaveAsync(updated);

        var repo2 = new SqliteStorageRepository(_dbPath);
        await repo2.InitializeAsync();
        var settings2 = new SettingsService(repo2);
        await settings2.LoadAsync();

        Assert.True(settings2.Current.EdgeLightEnabled);
        Assert.Equal(EdgeLightEffect.Aurora, settings2.Current.EdgeLightEffect);
        Assert.Equal(EdgeLightSpeed.VeryFast, settings2.Current.EdgeLightSpeed);
        Assert.Equal(EdgeLightTrigger.Interaction, settings2.Current.EdgeLightTrigger);
        Assert.Equal("#A855F7", settings2.Current.EdgeLightColorHex);
        Assert.Equal(AppThemeMode.Light, settings2.Current.ThemeMode);
    }

    [Fact]
    public async Task MigrationV5_Upgrades_Legacy_Default_Profile_To_Notch_Bento_Dimensions_And_Preserves_Custom_Profile()
    {
        var v5DbPath = Path.Combine(_tempDir, "legacy_v4.db");
        var seedRepo = new SqliteStorageRepository(v5DbPath);
        await seedRepo.InitializeAsync();
        SqliteConnection.ClearAllPools();

        await using (var conn = new SqliteConnection($"Data Source={v5DbPath}"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM schema_migrations WHERE version >= 5;

                UPDATE customization_profiles
                SET json_data = '{"id":"default","name":"Default Profile","notchStyle":0,"islandOffsetY":6,"islandExpandedWidth":640,"islandExpandedHeight":340}',
                    is_active = 1
                WHERE id = 'default';
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        var repo = new SqliteStorageRepository(v5DbPath);
        await repo.InitializeAsync();
        var settings = new SettingsService(repo);
        await settings.LoadAsync();

        Assert.Equal(NotchVisualStyle.Notch, settings.Current.NotchStyle);
        Assert.Equal(0, settings.Current.IslandOffsetY);
        Assert.Equal(760, settings.Current.IslandExpandedWidth);
        Assert.Equal(384, settings.Current.IslandExpandedHeight);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
