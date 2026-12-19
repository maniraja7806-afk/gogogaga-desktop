using System.IO;
using GogoGaga.Data.Repositories;
using GogoGaga.Data.Services;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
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
        Assert.Equal(CustomizationProfile.FixedCompactWidth, settings.Current.IslandCompactWidth);
        Assert.Equal(CustomizationProfile.FixedCompactHeight, settings.Current.IslandCompactHeight);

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

    [Fact]
    public async Task MigrationV6_Updates_Default_Accent_And_Persists_CompactNotchMode_And_ReducedMotion()
    {
        var v6DbPath = Path.Combine(_tempDir, "legacy_v5.db");
        var seedRepo = new SqliteStorageRepository(v6DbPath);
        await seedRepo.InitializeAsync();
        SqliteConnection.ClearAllPools();

        await using (var conn = new SqliteConnection($"Data Source={v6DbPath}"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM schema_migrations WHERE version >= 6;
                UPDATE customization_profiles
                SET json_data = '{"id":"default","name":"Default","accentColorHex":"#6366F1","notchStyle":1}',
                    is_active = 1
                WHERE id = 'default';
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        var repo = new SqliteStorageRepository(v6DbPath);
        await repo.InitializeAsync();
        var settings = new SettingsService(repo);
        await settings.LoadAsync();

        Assert.Equal("#8585FF", settings.Current.AccentColorHex);
        Assert.Equal(CompactNotchMode.HorizontalStatus, settings.Current.CompactNotchMode);

        var modified = settings.Current.Clone();
        modified.ReducedMotion = true;
        await settings.SaveAsync(modified);

        var repo2 = new SqliteStorageRepository(v6DbPath);
        await repo2.InitializeAsync();
        var settings2 = new SettingsService(repo2);
        await settings2.LoadAsync();

        Assert.Equal(CompactNotchMode.HorizontalStatus, settings2.Current.CompactNotchMode);
        Assert.True(settings2.Current.ReducedMotion);
        Assert.Equal(CustomizationProfile.FixedCompactWidth, settings2.Current.IslandCompactWidth);
    }

    [Fact]
    public async Task MigrationV7_Creates_Companion_Tables_Backup_And_Persists_All_New_Modules()
    {
        var v7DbPath = Path.Combine(_tempDir, "legacy_v6.db");
        var seedRepo = new SqliteStorageRepository(v7DbPath);
        await seedRepo.InitializeAsync();
        SqliteConnection.ClearAllPools();

        await using (var conn = new SqliteConnection($"Data Source={v7DbPath}"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM schema_migrations WHERE version >= 7;";
            await cmd.ExecuteNonQueryAsync();
        }

        var repo = new SqliteStorageRepository(v7DbPath);
        await repo.InitializeAsync();

        Assert.True(File.Exists(v7DbPath + ".pre_v7.bak"));

        var banner = new GogoGaga.Domain.Models.CustomBannerItem
        {
            Title = "Deep Focus",
            Message = "Focus mode is active.",
            DurationSeconds = 7,
            Position = MessageBannerPosition.TopRight,
            Style = MessageBannerStyle.SubtleGlow
        };
        await repo.UpsertCustomBannerAsync(banner);
        var banners = await repo.GetCustomBannersAsync();
        Assert.Contains(banners, b => b.Title == "Deep Focus" && b.Position == MessageBannerPosition.TopRight);

        await repo.SaveModuleConfigsAsync([
            new GogoGaga.Domain.Models.ModuleConfigItem { Id = "System Monitor", DisplayName = "System Monitor", Category = "System", IsEnabled = true, ShowInNotch = true, IsPinnedFavorite = true }
        ]);
        var mods = await repo.GetModuleConfigsAsync();
        Assert.Single(mods);
        Assert.True(mods[0].ShowInNotch);

        await repo.IncrementScreenTimeDailyAsync("2026-12-19", activeDeltaSeconds: 120, idleDeltaSeconds: 30);
        var daily = await repo.GetScreenTimeDailyAsync("2026-12-19");
        Assert.NotNull(daily);
        Assert.Equal(120, daily!.ActiveSeconds);
        Assert.Equal(30, daily.IdleSeconds);

        await repo.UpsertAnalyticsEntryAsync(new GogoGaga.Domain.Models.AnalyticsLedgerEntry
        {
            Kind = "Revenue",
            SourceName = "Manual Ledger",
            MetricLabel = "Sales",
            NumericValue = 199.50,
            SecondaryValue = 4
        });
        var analytics = await repo.GetAnalyticsEntriesAsync("Revenue");
        Assert.Contains(analytics, a => Math.Abs(a.NumericValue - 199.50) < 0.01 && a.SecondaryValue == 4);
    }

    [Fact]
    public async Task MigrationV8_Enforces_Fixed_Compact_Dimensions_And_Preserves_Position_And_Theme()
    {
        var v8DbPath = Path.Combine(_tempDir, "legacy_v7_oversized.db");
        var seedRepo = new SqliteStorageRepository(v8DbPath);
        await seedRepo.InitializeAsync();
        SqliteConnection.ClearAllPools();

        await using (var conn = new SqliteConnection($"Data Source={v8DbPath}"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM schema_migrations WHERE version >= 8;
                UPDATE customization_profiles
                SET json_data = '{"id":"default","name":"Default","themeMode":1,"compactNotchMode":0,"verticalNotchWidth":168,"verticalNotchHeight":390,"islandCompactWidth":480,"islandCompactHeight":64,"islandCornerRadius":30,"notchScale":1.35,"horizontalPositionPercent":78.5,"eyePresetId":"builtin-galaxy"}',
                    is_active = 1
                WHERE id = 'default';
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        var repo = new SqliteStorageRepository(v8DbPath);
        await repo.InitializeAsync();
        var settings = new SettingsService(repo);
        await settings.LoadAsync();

        Assert.Equal(CompactNotchMode.HorizontalStatus, settings.Current.CompactNotchMode);
        Assert.Equal(CustomizationProfile.FixedCompactWidth, settings.Current.IslandCompactWidth);
        Assert.Equal(CustomizationProfile.FixedCompactHeight, settings.Current.IslandCompactHeight);
        Assert.Equal(CustomizationProfile.FixedCompactCornerRadius, settings.Current.IslandCornerRadius);
        Assert.Equal(1.0, settings.Current.NotchScale);
        Assert.Equal(78.5, settings.Current.HorizontalPositionPercent, 2);
        Assert.Equal(AppThemeMode.Light, settings.Current.ThemeMode);
        Assert.Equal("builtin-galaxy", settings.Current.EyePresetId);
    }

    [Fact]
    public async Task MigrationV9_Initializes_Reference_Appearance_And_Persists_Custom_Eye_And_Bubble_Presets_Across_Restart()
    {
        var v9DbPath = Path.Combine(_tempDir, "legacy_v8_no_appearance.db");
        var seedRepo = new SqliteStorageRepository(v9DbPath);
        await seedRepo.InitializeAsync();
        SqliteConnection.ClearAllPools();

        await using (var conn = new SqliteConnection($"Data Source={v9DbPath}"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM schema_migrations WHERE version >= 9;
                UPDATE customization_profiles
                SET json_data = '{"id":"default","name":"Default","themeMode":0,"eyePresetId":"builtin-vayli","horizontalPositionPercent":35.0}',
                    is_active = 1
                WHERE id = 'default';
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        var repo = new SqliteStorageRepository(v9DbPath);
        await repo.InitializeAsync();
        var settings = new SettingsService(repo);
        await settings.LoadAsync();

        Assert.NotNull(settings.Current.MascotAppearance);
        Assert.True(settings.Current.MascotAppearance.UseReferenceMascotDesign);
        Assert.Equal("#0E1627", settings.Current.MascotAppearance.OvalBackgroundColorHex);
        Assert.Equal(35.0, settings.Current.HorizontalPositionPercent, 2);
        Assert.True(settings.Current.SavedAppearancePresets.Count >= 5);

        // Save custom independent left/right colours + glow settings and simulate app restart
        var updated = settings.Current.Clone();
        updated.MascotAppearance.OvalBackgroundColorHex = "#1A1030";
        updated.MascotAppearance.OvalBorderColorHex = "#A855F7";
        updated.MascotAppearance.LinkEyeColors = false;
        updated.MascotAppearance.LeftIrisColorHex = "#22D3EE";
        updated.MascotAppearance.RightIrisColorHex = "#F472B6";
        updated.MascotAppearance.LinkBubbleColors = false;
        updated.MascotAppearance.LeftBubbleBorderColorHex = "#10B981";
        updated.MascotAppearance.RightBubbleBorderColorHex = "#F59E0B";
        updated.MascotAppearance.EyeGlowIntensity = 0.88;
        updated.SavedAppearancePresets.Add(MascotAppearancePresets.BuildPreset(
            "custom-restart-test", "Restart Test", "#1A1030", "#2A184E", "#A855F7", "#22D3EE", "#0284C7", "#E9D5FF", "#090418"));
        await settings.SaveAsync(updated);

        var repoAfterRestart = new SqliteStorageRepository(v9DbPath);
        await repoAfterRestart.InitializeAsync();
        var settingsAfterRestart = new SettingsService(repoAfterRestart);
        await settingsAfterRestart.LoadAsync();

        var loadedApp = settingsAfterRestart.Current.MascotAppearance;
        Assert.Equal("#1A1030", loadedApp.OvalBackgroundColorHex);
        Assert.Equal("#A855F7", loadedApp.OvalBorderColorHex);
        Assert.False(loadedApp.LinkEyeColors);
        Assert.Equal("#22D3EE", loadedApp.LeftIrisColorHex);
        Assert.Equal("#F472B6", loadedApp.EffectiveRightIrisHex);
        Assert.False(loadedApp.LinkBubbleColors);
        Assert.Equal("#10B981", loadedApp.LeftBubbleBorderColorHex);
        Assert.Equal("#F59E0B", loadedApp.EffectiveRightBubbleBorderHex);
        Assert.Equal(0.88, loadedApp.EyeGlowIntensity, 2);
        Assert.Contains(settingsAfterRestart.Current.SavedAppearancePresets, p => p.Name == "Restart Test");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
