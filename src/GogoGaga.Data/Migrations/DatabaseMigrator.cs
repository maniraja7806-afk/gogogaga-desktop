using Microsoft.Data.Sqlite;

namespace GogoGaga.Data.Migrations;

public static class DatabaseMigrator
{
    public static async Task MigrateAsync(SqliteConnection connection)
    {
        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;";
            await pragma.ExecuteNonQueryAsync();
        }

        await using (var createMigrations = connection.CreateCommand())
        {
            createMigrations.CommandText = """
                CREATE TABLE IF NOT EXISTS schema_migrations (
                    version INTEGER PRIMARY KEY,
                    applied_at_utc TEXT NOT NULL
                );
                """;
            await createMigrations.ExecuteNonQueryAsync();
        }

        int currentVersion = 0;
        await using (var checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = "SELECT COALESCE(MAX(version), 0) FROM schema_migrations;";
            var obj = await checkCmd.ExecuteScalarAsync();
            if (obj != null && obj != DBNull.Value)
                currentVersion = Convert.ToInt32(obj);
        }

        if (currentVersion < 1)
        {
            await ApplyMigrationV1Async(connection);
        }
        if (currentVersion < 2)
        {
            await ApplyMigrationV2Async(connection);
        }
        if (currentVersion < 3)
        {
            await ApplyMigrationV3Async(connection);
        }
        if (currentVersion < 4)
        {
            await ApplyMigrationV4Async(connection);
        }
        if (currentVersion < 5)
        {
            await ApplyMigrationV5Async(connection);
        }
        if (currentVersion < 6)
        {
            await ApplyMigrationV6Async(connection);
        }
        if (currentVersion < 7)
        {
            await ApplyMigrationV7Async(connection);
        }
        if (currentVersion < 8)
        {
            await ApplyMigrationV8Async(connection);
        }
        if (currentVersion < 9)
        {
            await ApplyMigrationV9Async(connection);
        }
        if (currentVersion < 10)
        {
            await ApplyMigrationV10Async(connection);
        }
        if (currentVersion < 11)
        {
            await ApplyMigrationV11Async(connection);
        }
        if (currentVersion < 12)
        {
            await ApplyMigrationV12Async(connection);
        }
    }

    private static async Task ApplyMigrationV1Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();

        var sql = """
            CREATE TABLE IF NOT EXISTS app_settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS customization_profiles (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                json_data TEXT NOT NULL,
                is_active INTEGER NOT NULL DEFAULT 0,
                updated_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS eye_presets (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                style INTEGER NOT NULL,
                json_data TEXT NOT NULL,
                is_built_in INTEGER NOT NULL DEFAULT 0,
                created_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS mascot_presets (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                skin INTEGER NOT NULL,
                json_data TEXT NOT NULL,
                is_built_in INTEGER NOT NULL DEFAULT 0,
                created_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS clipboard_entries (
                id TEXT PRIMARY KEY,
                entry_type INTEGER NOT NULL,
                content TEXT NOT NULL,
                preview_text TEXT NOT NULL,
                image_path TEXT NULL,
                category TEXT NOT NULL,
                is_pinned INTEGER NOT NULL DEFAULT 0,
                content_hash TEXT NOT NULL,
                created_at_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_clipboard_created ON clipboard_entries(is_pinned DESC, created_at_utc DESC);

            CREATE TABLE IF NOT EXISTS notes (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                content TEXT NOT NULL,
                is_checklist INTEGER NOT NULL DEFAULT 0,
                checklist_json TEXT NOT NULL DEFAULT '[]',
                category TEXT NOT NULL,
                color_hex TEXT NOT NULL,
                is_pinned INTEGER NOT NULL DEFAULT 0,
                reminder_at_utc TEXT NULL,
                created_at_utc TEXT NOT NULL,
                updated_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS bookmarks (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                url TEXT NOT NULL,
                folder TEXT NOT NULL,
                created_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS search_engines (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                url_template TEXT NOT NULL,
                keyword TEXT NOT NULL,
                is_built_in INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS file_shelf_items (
                id TEXT PRIMARY KEY,
                file_path TEXT NOT NULL UNIQUE,
                file_name TEXT NOT NULL,
                extension TEXT NOT NULL,
                file_size_bytes INTEGER NOT NULL,
                added_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS calendar_events (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                description TEXT NOT NULL,
                start_time_local TEXT NOT NULL,
                end_time_local TEXT NOT NULL,
                recurrence INTEGER NOT NULL DEFAULT 0,
                reminder_minutes_before INTEGER NOT NULL DEFAULT 10,
                reminder_fired INTEGER NOT NULL DEFAULT 0,
                category_color_hex TEXT NOT NULL,
                created_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS notifications (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                message TEXT NOT NULL,
                category INTEGER NOT NULL,
                is_read INTEGER NOT NULL DEFAULT 0,
                created_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS app_shortcuts (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                executable_path TEXT NOT NULL,
                arguments TEXT NOT NULL,
                working_directory TEXT NOT NULL,
                category TEXT NOT NULL,
                is_favorite INTEGER NOT NULL DEFAULT 0,
                launch_count INTEGER NOT NULL DEFAULT 0,
                last_launched_at_utc TEXT NULL
            );

            CREATE TABLE IF NOT EXISTS music_playlists (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                track_paths_json TEXT NOT NULL,
                created_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS weather_cache (
                location_key TEXT PRIMARY KEY,
                json_data TEXT NOT NULL,
                updated_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS exchange_rate_cache (
                id TEXT PRIMARY KEY,
                json_data TEXT NOT NULL,
                fetched_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS conversion_history (
                id TEXT PRIMARY KEY,
                category TEXT NOT NULL,
                from_unit TEXT NOT NULL,
                to_unit TEXT NOT NULL,
                input_value REAL NOT NULL,
                output_value REAL NOT NULL,
                is_live_rate INTEGER NOT NULL,
                created_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS timer_sessions (
                id TEXT PRIMARY KEY,
                mode TEXT NOT NULL,
                label TEXT NOT NULL,
                duration_seconds INTEGER NOT NULL,
                completed INTEGER NOT NULL,
                completed_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS transfer_history (
                id TEXT PRIMARY KEY,
                file_name TEXT NOT NULL,
                file_size_bytes INTEGER NOT NULL,
                direction INTEGER NOT NULL,
                status INTEGER NOT NULL,
                peer_info TEXT NOT NULL,
                local_path TEXT NOT NULL,
                error_message TEXT NULL,
                created_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS world_clock_cities (
                id TEXT PRIMARY KEY,
                display_name TEXT NOT NULL,
                time_zone_id TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS recent_activities (
                id TEXT PRIMARY KEY,
                area TEXT NOT NULL,
                description TEXT NOT NULL,
                created_at_utc TEXT NOT NULL
            );

            INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (1, @now);
            """;

        await using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = (SqliteTransaction)tx;
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
            await cmd.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV2Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();

        var sql = """
            CREATE TABLE IF NOT EXISTS focus_app_usage (
                id TEXT PRIMARY KEY,
                date_key TEXT NOT NULL,
                app_name TEXT NOT NULL,
                category INTEGER NOT NULL DEFAULT 0,
                total_seconds INTEGER NOT NULL DEFAULT 0,
                last_seen_utc TEXT NOT NULL,
                UNIQUE(date_key, app_name)
            );
            CREATE INDEX IF NOT EXISTS idx_focus_usage_date ON focus_app_usage(date_key DESC, total_seconds DESC);

            CREATE TABLE IF NOT EXISTS focus_app_categories (
                app_name TEXT PRIMARY KEY,
                category INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS file_shelf_meta (
                item_id TEXT PRIMARY KEY,
                collection_name TEXT NOT NULL DEFAULT 'Default',
                expiration_policy INTEGER NOT NULL DEFAULT 0,
                expires_at_utc TEXT NULL
            );

            CREATE TABLE IF NOT EXISTS notification_meta (
                notification_id TEXT PRIMARY KEY,
                source_app TEXT NOT NULL DEFAULT 'GogoGaga',
                is_priority INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS paired_devices (
                id TEXT PRIMARY KEY,
                device_name TEXT NOT NULL,
                token_hash TEXT NOT NULL,
                allow_clipboard_sync INTEGER NOT NULL DEFAULT 0,
                paired_at_utc TEXT NOT NULL,
                expires_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS search_exclusions (
                folder_path TEXT PRIMARY KEY
            );

            CREATE TABLE IF NOT EXISTS backup_history (
                id TEXT PRIMARY KEY,
                file_path TEXT NOT NULL,
                scope TEXT NOT NULL,
                file_size_bytes INTEGER NOT NULL,
                verified INTEGER NOT NULL DEFAULT 1,
                created_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS mini_widgets (
                id TEXT PRIMARY KEY,
                widget_type INTEGER NOT NULL,
                title TEXT NOT NULL,
                is_enabled INTEGER NOT NULL DEFAULT 1,
                sort_order INTEGER NOT NULL DEFAULT 0,
                size_mode TEXT NOT NULL DEFAULT 'Compact'
            );

            INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (2, @now);
            """;

        await using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = (SqliteTransaction)tx;
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
            await cmd.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV3Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();

        var sql = """
            CREATE TABLE IF NOT EXISTS monitor_positions (
                monitor_id TEXT PRIMARY KEY,
                bounds_x REAL NOT NULL,
                bounds_y REAL NOT NULL,
                bounds_w REAL NOT NULL,
                bounds_h REAL NOT NULL,
                resolution_w INTEGER NOT NULL,
                resolution_h INTEGER NOT NULL,
                dpi_scale REAL NOT NULL DEFAULT 1.0,
                horizontal_x REAL NOT NULL,
                vertical_y REAL NOT NULL DEFAULT 10.0,
                horizontal_percent REAL NOT NULL DEFAULT 50.0,
                updated_at_utc TEXT NOT NULL
            );

            INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (3, @now);
            """;

        await using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = (SqliteTransaction)tx;
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
            await cmd.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV4Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();

        // 1. Rename built-in eye style display name Vayli -> Lumi while preserving internal ID 'builtin-vayli'
        await using (var updateEye = connection.CreateCommand())
        {
            updateEye.Transaction = (SqliteTransaction)tx;
            updateEye.CommandText = """
                UPDATE eye_presets
                SET name = 'Lumi',
                    json_data = REPLACE(json_data, '"name":"Vayli"', '"name":"Lumi"')
                WHERE id = 'builtin-vayli' AND is_built_in = 1;
                """;
            await updateEye.ExecuteNonQueryAsync();
        }

        // 2. Migrate existing profiles from old double-click default to single-click notch expansion
        await using (var updateProfiles = connection.CreateCommand())
        {
            updateProfiles.Transaction = (SqliteTransaction)tx;
            updateProfiles.CommandText = """
                UPDATE customization_profiles
                SET json_data = REPLACE(json_data, '"gestureDoubleClickExpandEnabled":true', '"gestureDoubleClickExpandEnabled":false')
                WHERE json_data LIKE '%"gestureDoubleClickExpandEnabled":true%';
                """;
            await updateProfiles.ExecuteNonQueryAsync();
        }

        await using (var mark = connection.CreateCommand())
        {
            mark.Transaction = (SqliteTransaction)tx;
            mark.CommandText = "INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (4, @now);";
            mark.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
            await mark.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV5Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();

        // Upgrade default profile to flush top-edge Notch style and Bento expanded dimensions
        await using (var updateDefault = connection.CreateCommand())
        {
            updateDefault.Transaction = (SqliteTransaction)tx;
            updateDefault.CommandText = """
                UPDATE customization_profiles
                SET json_data = REPLACE(
                    REPLACE(
                        REPLACE(
                            REPLACE(json_data, '"notchStyle":0', '"notchStyle":1'),
                            '"islandExpandedWidth":640', '"islandExpandedWidth":760'),
                        '"islandExpandedHeight":340', '"islandExpandedHeight":384'),
                    '"islandOffsetY":6', '"islandOffsetY":0')
                WHERE id = 'default';
                """;
            await updateDefault.ExecuteNonQueryAsync();
        }

        await using (var mark = connection.CreateCommand())
        {
            mark.Transaction = (SqliteTransaction)tx;
            mark.CommandText = "INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (5, @now);";
            mark.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
            await mark.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV6Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();

        // Update built-in default profile accent to refined minimalist #8585FF while preserving custom profiles & positions
        await using (var updateDefault = connection.CreateCommand())
        {
            updateDefault.Transaction = (SqliteTransaction)tx;
            updateDefault.CommandText = """
                UPDATE customization_profiles
                SET json_data = REPLACE(json_data, '"accentColorHex":"#6366F1"', '"accentColorHex":"#8585FF"')
                WHERE id = 'default';
                """;
            await updateDefault.ExecuteNonQueryAsync();
        }

        await using (var mark = connection.CreateCommand())
        {
            mark.Transaction = (SqliteTransaction)tx;
            mark.CommandText = "INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (6, @now);";
            mark.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
            await mark.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV7Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();

        var sql = """
            CREATE TABLE IF NOT EXISTS custom_banners (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                message TEXT NOT NULL,
                position INTEGER NOT NULL DEFAULT 1,
                duration_seconds INTEGER NOT NULL DEFAULT 5,
                accent_color_hex TEXT NOT NULL DEFAULT '#8585FF',
                style INTEGER NOT NULL DEFAULT 1,
                is_pinned INTEGER NOT NULL DEFAULT 0,
                updated_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS module_configs (
                id TEXT PRIMARY KEY,
                display_name TEXT NOT NULL,
                category TEXT NOT NULL,
                is_enabled INTEGER NOT NULL DEFAULT 1,
                show_in_notch INTEGER NOT NULL DEFAULT 0,
                is_pinned_favorite INTEGER NOT NULL DEFAULT 0,
                sort_order INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS screen_time_daily (
                date_key TEXT PRIMARY KEY,
                active_seconds INTEGER NOT NULL DEFAULT 0,
                idle_seconds INTEGER NOT NULL DEFAULT 0,
                updated_at_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS analytics_entries (
                id TEXT PRIMARY KEY,
                kind TEXT NOT NULL,
                source_name TEXT NOT NULL,
                metric_label TEXT NOT NULL,
                numeric_value REAL NOT NULL DEFAULT 0,
                secondary_value REAL NOT NULL DEFAULT 0,
                recorded_date_local TEXT NOT NULL,
                updated_at_utc TEXT NOT NULL
            );

            INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (7, @now);
            """;

        await using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = (SqliteTransaction)tx;
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
            await cmd.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV8Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();
        var jsonOpts = new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        };

        // Migrate all existing profiles to fixed compact notch dimensions while preserving positions, monitors, themes, and presets
        var rows = new List<(string Id, string Json)>();
        await using (var select = connection.CreateCommand())
        {
            select.Transaction = (SqliteTransaction)tx;
            select.CommandText = "SELECT id, json_data FROM customization_profiles;";
            await using var reader = await select.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        string now = DateTime.UtcNow.ToString("O");
        foreach (var (id, json) in rows)
        {
            try
            {
                var profile = System.Text.Json.JsonSerializer.Deserialize<Domain.Models.CustomizationProfile>(json, jsonOpts);
                if (profile != null)
                {
                    profile.EnforceFixedCompactDimensions();
                    string updatedJson = System.Text.Json.JsonSerializer.Serialize(profile, jsonOpts);
                    await using var upd = connection.CreateCommand();
                    upd.Transaction = (SqliteTransaction)tx;
                    upd.CommandText = "UPDATE customization_profiles SET json_data = @json, updated_at_utc = @now WHERE id = @id;";
                    upd.Parameters.AddWithValue("@json", updatedJson);
                    upd.Parameters.AddWithValue("@now", now);
                    upd.Parameters.AddWithValue("@id", id);
                    await upd.ExecuteNonQueryAsync();
                }
            }
            catch
            {
                // Keep corrupted custom profile row untouched rather than deleting user data
            }
        }

        await using (var mark = connection.CreateCommand())
        {
            mark.Transaction = (SqliteTransaction)tx;
            mark.CommandText = "INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (8, @now);";
            mark.Parameters.AddWithValue("@now", now);
            await mark.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV9Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();
        var jsonOpts = new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        };

        // Ensure all customization profiles have reference mascot appearance & presets initialized without losing existing user data
        var rows = new List<(string Id, string Json)>();
        await using (var select = connection.CreateCommand())
        {
            select.Transaction = (SqliteTransaction)tx;
            select.CommandText = "SELECT id, json_data FROM customization_profiles;";
            await using var reader = await select.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        string now = DateTime.UtcNow.ToString("O");
        foreach (var (id, json) in rows)
        {
            try
            {
                var profile = System.Text.Json.JsonSerializer.Deserialize<Domain.Models.CustomizationProfile>(json, jsonOpts);
                if (profile != null)
                {
                    profile.EnsureMascotAppearanceInitialized();
                    string updatedJson = System.Text.Json.JsonSerializer.Serialize(profile, jsonOpts);
                    await using var upd = connection.CreateCommand();
                    upd.Transaction = (SqliteTransaction)tx;
                    upd.CommandText = "UPDATE customization_profiles SET json_data = @json, updated_at_utc = @now WHERE id = @id;";
                    upd.Parameters.AddWithValue("@json", updatedJson);
                    upd.Parameters.AddWithValue("@now", now);
                    upd.Parameters.AddWithValue("@id", id);
                    await upd.ExecuteNonQueryAsync();
                }
            }
            catch
            {
            }
        }

        // Refresh built-in Lumi eye preset to circular reference proportions while preserving custom user eye presets
        var refLumi = Seed.BuiltInDefaults.GetDefaultEyePresets().FirstOrDefault(e => e.Id == "builtin-vayli");
        if (refLumi != null)
        {
            string lumiJson = System.Text.Json.JsonSerializer.Serialize(refLumi, jsonOpts);
            await using var updEye = connection.CreateCommand();
            updEye.Transaction = (SqliteTransaction)tx;
            updEye.CommandText = "UPDATE eye_presets SET name = @name, json_data = @json WHERE id = 'builtin-vayli' AND is_built_in = 1;";
            updEye.Parameters.AddWithValue("@name", refLumi.Name);
            updEye.Parameters.AddWithValue("@json", lumiJson);
            await updEye.ExecuteNonQueryAsync();
        }

        await using (var mark = connection.CreateCommand())
        {
            mark.Transaction = (SqliteTransaction)tx;
            mark.CommandText = "INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (9, @now);";
            mark.Parameters.AddWithValue("@now", now);
            await mark.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV10Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();
        var jsonOpts = new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        };

        var rows = new List<(string Id, string Json)>();
        await using (var select = connection.CreateCommand())
        {
            select.Transaction = (SqliteTransaction)tx;
            select.CommandText = "SELECT id, json_data FROM customization_profiles;";
            await using var reader = await select.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        string now = DateTime.UtcNow.ToString("O");
        foreach (var (id, json) in rows)
        {
            try
            {
                var profile = System.Text.Json.JsonSerializer.Deserialize<Domain.Models.CustomizationProfile>(json, jsonOpts);
                if (profile != null)
                {
                    if (string.Equals(id, "default", StringComparison.OrdinalIgnoreCase))
                    {
                        profile.EyeOnlyMode = true;
                        profile.RestingLayout = Domain.Enums.NotchRestingLayout.EyesOnly;
                    }
                    if (profile.NotificationToastDurationSeconds is 4 or <= 0)
                    {
                        profile.NotificationToastDurationSeconds = 2;
                    }
                    if (profile.NotificationDurationSeconds <= 0 || Math.Abs(profile.NotificationDurationSeconds - 4.0) < 0.01)
                    {
                        profile.NotificationDurationSeconds = profile.NotificationToastDurationSeconds > 0
                            ? profile.NotificationToastDurationSeconds
                            : 2.0;
                    }

                    string updatedJson = System.Text.Json.JsonSerializer.Serialize(profile, jsonOpts);
                    await using var upd = connection.CreateCommand();
                    upd.Transaction = (SqliteTransaction)tx;
                    upd.CommandText = "UPDATE customization_profiles SET json_data = @json, updated_at_utc = @now WHERE id = @id;";
                    upd.Parameters.AddWithValue("@json", updatedJson);
                    upd.Parameters.AddWithValue("@now", now);
                    upd.Parameters.AddWithValue("@id", id);
                    await upd.ExecuteNonQueryAsync();
                }
            }
            catch
            {
            }
        }

        await using (var mark = connection.CreateCommand())
        {
            mark.Transaction = (SqliteTransaction)tx;
            mark.CommandText = "INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (10, @now);";
            mark.Parameters.AddWithValue("@now", now);
            await mark.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV11Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();
        var jsonOpts = new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        };

        var rows = new List<(string Id, string Json)>();
        await using (var select = connection.CreateCommand())
        {
            select.Transaction = (SqliteTransaction)tx;
            select.CommandText = "SELECT id, json_data FROM customization_profiles;";
            await using var reader = await select.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        string now = DateTime.UtcNow.ToString("O");
        foreach (var (id, json) in rows)
        {
            try
            {
                var profile = System.Text.Json.JsonSerializer.Deserialize<Domain.Models.CustomizationProfile>(json, jsonOpts);
                if (profile != null)
                {
                    profile.EnsureMascotAppearanceInitialized();
                    if (profile.HoverDelayMs < 180)
                    {
                        profile.HoverDelayMs = 220;
                    }

                    string updatedJson = System.Text.Json.JsonSerializer.Serialize(profile, jsonOpts);
                    await using var upd = connection.CreateCommand();
                    upd.Transaction = (SqliteTransaction)tx;
                    upd.CommandText = "UPDATE customization_profiles SET json_data = @json, updated_at_utc = @now WHERE id = @id;";
                    upd.Parameters.AddWithValue("@json", updatedJson);
                    upd.Parameters.AddWithValue("@now", now);
                    upd.Parameters.AddWithValue("@id", id);
                    await upd.ExecuteNonQueryAsync();
                }
            }
            catch
            {
            }
        }

        await using (var mark = connection.CreateCommand())
        {
            mark.Transaction = (SqliteTransaction)tx;
            mark.CommandText = "INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (11, @now);";
            mark.Parameters.AddWithValue("@now", now);
            await mark.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }

    private static async Task ApplyMigrationV12Async(SqliteConnection connection)
    {
        await using var tx = await connection.BeginTransactionAsync();
        var jsonOpts = new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        };

        var rows = new List<(string Id, string Json)>();
        await using (var select = connection.CreateCommand())
        {
            select.Transaction = (SqliteTransaction)tx;
            select.CommandText = "SELECT id, json_data FROM customization_profiles;";
            await using var reader = await select.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        string now = DateTime.UtcNow.ToString("O");
        foreach (var (id, json) in rows)
        {
            try
            {
                var profile = System.Text.Json.JsonSerializer.Deserialize<Domain.Models.CustomizationProfile>(json, jsonOpts);
                if (profile != null)
                {
                    profile.EnsureMascotAppearanceInitialized();
                    // Preserve silence if user previously selected "None" sound
                    if (string.Equals(profile.NotificationSoundName, "None", StringComparison.OrdinalIgnoreCase))
                    {
                        profile.NotificationSoundEnabled = false;
                        profile.NotificationSoundName = "SystemAsterisk";
                    }

                    // Clean removed QuickAccess routes cleanly without breaking user's kept routes
                    var keptQuick = profile.QuickAccessRoutesCsv
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Where(r => !r.Equals("Links & Search", StringComparison.OrdinalIgnoreCase)
                                    && !r.Equals("Smart Desktop Search", StringComparison.OrdinalIgnoreCase)
                                    && !r.Equals("Capture & System", StringComparison.OrdinalIgnoreCase)
                                    && !r.Equals("Files, Apps & Extras", StringComparison.OrdinalIgnoreCase)
                                    && !r.Equals("Game Mode", StringComparison.OrdinalIgnoreCase)
                                    && !r.Equals("Custom Banners", StringComparison.OrdinalIgnoreCase)
                                    && !r.Equals("Command Palette", StringComparison.OrdinalIgnoreCase)
                                    && !r.Equals("AI Coding Monitor", StringComparison.OrdinalIgnoreCase)
                                    && !r.Equals("Analytics & Revenue", StringComparison.OrdinalIgnoreCase)
                                    && !r.Equals("Settings & Studio", StringComparison.OrdinalIgnoreCase))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    if (keptQuick.Count == 0)
                        keptQuick.AddRange(["System Monitor", "Clipboard", "File Shelf", "GogoGaga Drop", "Notes", "Calendar", "Music Player", "Settings"]);
                    profile.QuickAccessRoutesCsv = string.Join(",", keptQuick);

                    string updatedJson = System.Text.Json.JsonSerializer.Serialize(profile, jsonOpts);
                    await using var upd = connection.CreateCommand();
                    upd.Transaction = (SqliteTransaction)tx;
                    upd.CommandText = "UPDATE customization_profiles SET json_data = @json, updated_at_utc = @now WHERE id = @id;";
                    upd.Parameters.AddWithValue("@json", updatedJson);
                    upd.Parameters.AddWithValue("@now", now);
                    upd.Parameters.AddWithValue("@id", id);
                    await upd.ExecuteNonQueryAsync();
                }
            }
            catch
            {
            }
        }

        await using (var mark = connection.CreateCommand())
        {
            mark.Transaction = (SqliteTransaction)tx;
            mark.CommandText = "INSERT OR IGNORE INTO schema_migrations(version, applied_at_utc) VALUES (12, @now);";
            mark.Parameters.AddWithValue("@now", now);
            await mark.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
    }
}
