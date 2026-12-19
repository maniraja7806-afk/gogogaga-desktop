using System.Text.Json;
using GogoGaga.Core.Interfaces;
using GogoGaga.Data.Migrations;
using GogoGaga.Data.Seed;
using GogoGaga.Domain;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using Microsoft.Data.Sqlite;

namespace GogoGaga.Data.Repositories;

public sealed class SqliteStorageRepository : IStorageRepository
{
    private readonly string _databasePath;
    private readonly string _connectionString;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public SqliteStorageRepository(string databasePath)
    {
        _databasePath = databasePath;
        var dir = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    private async Task<SqliteConnection> OpenAsync()
    {
        var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();
        return conn;
    }

    public async Task InitializeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            // Safe pre-migration snapshot if existing DB needs schema upgrade
            if (File.Exists(_databasePath) && new FileInfo(_databasePath).Length > 0)
            {
                try
                {
                    await using var preConn = await OpenAsync();
                    await using var checkCmd = preConn.CreateCommand();
                    checkCmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name='schema_migrations';";
                    var exists = await checkCmd.ExecuteScalarAsync();
                    if (exists != null)
                    {
                        checkCmd.CommandText = "SELECT COALESCE(MAX(version), 0) FROM schema_migrations;";
                        int ver = Convert.ToInt32(await checkCmd.ExecuteScalarAsync() ?? 0);
                        if (ver > 0 && ver < 7)
                        {
                            string bakPath = $"{_databasePath}.pre_v7.bak";
                            if (!File.Exists(bakPath))
                            {
                                await using var dst = new SqliteConnection($"Data Source={bakPath}");
                                await dst.OpenAsync();
                                preConn.BackupDatabase(dst);
                            }
                        }
                    }
                }
                catch { }
            }

            await using var conn = await OpenAsync();
            await DatabaseMigrator.MigrateAsync(conn);
            await SeedDefaultsAsync(conn);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SeedDefaultsAsync(SqliteConnection conn)
    {
        // Sync 14 built-in Eye Presets (removing deprecated built-ins if upgrading)
        var builtInEyeIds = BuiltInDefaults.GetDefaultEyePresets().Select(p => $"'{p.Id}'");
        await ExecuteNonQueryAsync(conn,
            $"DELETE FROM eye_presets WHERE is_built_in = 1 AND id NOT IN ({string.Join(",", builtInEyeIds)});");

        foreach (var preset in BuiltInDefaults.GetDefaultEyePresets())
        {
            await ExecuteNonQueryAsync(conn,
                """
                INSERT OR IGNORE INTO eye_presets(id, name, style, json_data, is_built_in, created_at_utc)
                VALUES (@id, @name, @style, @json, @bi, @dt)
                """,
                ("@id", preset.Id),
                ("@name", preset.Name),
                ("@style", (int)preset.Style),
                ("@json", JsonSerializer.Serialize(preset, JsonOpts)),
                ("@bi", 1),
                ("@dt", preset.CreatedAtUtc.ToString("O")));
        }

        // Seed Mascot Presets
        foreach (var mascot in BuiltInDefaults.GetDefaultMascotPresets())
        {
            await ExecuteNonQueryAsync(conn,
                """
                INSERT OR IGNORE INTO mascot_presets(id, name, skin, json_data, is_built_in, created_at_utc)
                VALUES (@id, @name, @skin, @json, @bi, @dt)
                """,
                ("@id", mascot.Id),
                ("@name", mascot.Name),
                ("@skin", (int)mascot.Skin),
                ("@json", JsonSerializer.Serialize(mascot, JsonOpts)),
                ("@bi", 1),
                ("@dt", mascot.CreatedAtUtc.ToString("O")));
        }

        // Seed built-in Personalization Profiles (non-destructive: INSERT OR IGNORE)
        bool anyProfileExists = false;
        await using (var check = conn.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(1) FROM customization_profiles;";
            anyProfileExists = Convert.ToInt64(await check.ExecuteScalarAsync()) > 0;
        }
        foreach (var prof in BuiltInDefaults.GetDefaultPersonalizationProfiles())
        {
            bool makeActive = !anyProfileExists && prof.Id == "default";
            await ExecuteNonQueryAsync(conn,
                """
                INSERT OR IGNORE INTO customization_profiles(id, name, json_data, is_active, updated_at_utc)
                VALUES (@id, @name, @json, @act, @dt)
                """,
                ("@id", prof.Id),
                ("@name", prof.Name),
                ("@json", JsonSerializer.Serialize(prof, JsonOpts)),
                ("@act", makeActive ? 1 : 0),
                ("@dt", DateTime.UtcNow.ToString("O")));
        }

        // Seed Mini Widgets if empty
        await using (var checkMw = conn.CreateCommand())
        {
            checkMw.CommandText = "SELECT COUNT(1) FROM mini_widgets;";
            if (Convert.ToInt64(await checkMw.ExecuteScalarAsync()) == 0)
            {
                foreach (var mw in BuiltInDefaults.GetDefaultMiniWidgets())
                {
                    await ExecuteNonQueryAsync(conn,
                        """
                        INSERT OR IGNORE INTO mini_widgets(id, widget_type, title, is_enabled, sort_order, size_mode)
                        VALUES (@id, @wt, @t, @en, @so, @sm)
                        """,
                        ("@id", mw.Id), ("@wt", (int)mw.WidgetType), ("@t", mw.Title),
                        ("@en", mw.IsEnabled ? 1 : 0), ("@so", mw.SortOrder), ("@sm", mw.SizeMode));
                }
            }
        }

        // Seed Search Engines
        foreach (var se in BuiltInDefaults.GetDefaultSearchEngines())
        {
            await ExecuteNonQueryAsync(conn,
                """
                INSERT OR IGNORE INTO search_engines(id, name, url_template, keyword, is_built_in)
                VALUES (@id, @name, @url, @kw, 1)
                """,
                ("@id", se.Id),
                ("@name", se.Name),
                ("@url", se.UrlTemplate),
                ("@kw", se.Keyword));
        }

        // Seed World Clock Cities if empty
        await using (var checkWc = conn.CreateCommand())
        {
            checkWc.CommandText = "SELECT COUNT(1) FROM world_clock_cities;";
            if (Convert.ToInt64(await checkWc.ExecuteScalarAsync()) == 0)
            {
                foreach (var city in BuiltInDefaults.GetDefaultWorldClockCities())
                {
                    await ExecuteNonQueryAsync(conn,
                        "INSERT OR IGNORE INTO world_clock_cities(id, display_name, time_zone_id) VALUES (@id, @n, @tz)",
                        ("@id", city.Id), ("@n", city.DisplayName), ("@tz", city.TimeZoneId));
                }
            }
        }

        // Seed Welcome Note if notes empty
        await using (var checkNotes = conn.CreateCommand())
        {
            checkNotes.CommandText = "SELECT COUNT(1) FROM notes;";
            if (Convert.ToInt64(await checkNotes.ExecuteScalarAsync()) == 0)
            {
                var note = new NoteItem
                {
                    Id = "welcome-note",
                    Title = "Welcome to GogoGaga",
                    Content = "Tip: Click the floating island to expand, or press Ctrl+Alt+G anytime!\nExplore the Mascot Studio to customize Gogo's eyes and cursor tracking.",
                    Category = "Getting Started",
                    ColorHex = "#312E81",
                    IsPinned = true
                };
                await ExecuteNonQueryAsync(conn,
                    """
                    INSERT INTO notes(id, title, content, is_checklist, checklist_json, category, color_hex, is_pinned, reminder_at_utc, created_at_utc, updated_at_utc)
                    VALUES (@id, @t, @c, 0, '[]', @cat, @col, 1, NULL, @dt, @dt)
                    """,
                    ("@id", note.Id), ("@t", note.Title), ("@c", note.Content),
                    ("@cat", note.Category), ("@col", note.ColorHex), ("@dt", note.CreatedAtUtc.ToString("O")));
            }
        }
    }

    public async Task BackupDatabaseAsync(string destinationPath)
    {
        await _gate.WaitAsync();
        try
        {
            await using var src = await OpenAsync();
            await using var dst = new SqliteConnection($"Data Source={destinationPath}");
            await dst.OpenAsync();
            src.BackupDatabase(dst);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RestoreDatabaseAsync(string sourcePath)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Backup file not found.", sourcePath);

        await _gate.WaitAsync();
        try
        {
            SqliteConnection.ClearAllPools();
            await using var src = new SqliteConnection($"Data Source={sourcePath}");
            await src.OpenAsync();
            await using var dst = await OpenAsync();
            src.BackupDatabase(dst);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task PurgeExpiredDataAsync(int retentionDays)
    {
        if (retentionDays <= 0) return;
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays).ToString("O");

        await _gate.WaitAsync();
        try
        {
            await using var conn = await OpenAsync();
            await ExecuteNonQueryAsync(conn,
                "DELETE FROM clipboard_entries WHERE is_pinned = 0 AND created_at_utc < @cutoff",
                ("@cutoff", cutoff));
            await ExecuteNonQueryAsync(conn,
                "DELETE FROM notifications WHERE created_at_utc < @cutoff",
                ("@cutoff", cutoff));
            await ExecuteNonQueryAsync(conn,
                "DELETE FROM recent_activities WHERE created_at_utc < @cutoff",
                ("@cutoff", cutoff));
        }
        finally
        {
            _gate.Release();
        }
    }

    // Profiles
    public async Task<CustomizationProfile?> GetActiveProfileAsync()
    {
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT json_data FROM customization_profiles ORDER BY is_active DESC, updated_at_utc DESC LIMIT 1;";
        var json = await cmd.ExecuteScalarAsync() as string;
        var profile = json == null ? null : JsonSerializer.Deserialize<CustomizationProfile>(json, JsonOpts);
        if (profile != null)
            profile.EyePresetId = EyeStyleRegistry.NormalizePresetId(profile.EyePresetId);
        return profile;
    }

    public async Task<IReadOnlyList<CustomizationProfile>> GetAllProfilesAsync()
    {
        var list = new List<CustomizationProfile>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT json_data FROM customization_profiles ORDER BY is_active DESC, name ASC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var p = JsonSerializer.Deserialize<CustomizationProfile>(r.GetString(0), JsonOpts);
            if (p != null)
            {
                p.EyePresetId = EyeStyleRegistry.NormalizePresetId(p.EyePresetId);
                list.Add(p);
            }
        }
        return list;
    }

    public async Task UpsertProfileAsync(CustomizationProfile profile, bool setActive = true)
    {
        await _gate.WaitAsync();
        try
        {
            await using var conn = await OpenAsync();
            if (setActive)
            {
                await ExecuteNonQueryAsync(conn, "UPDATE customization_profiles SET is_active = 0;");
            }
            await ExecuteNonQueryAsync(conn,
                """
                INSERT INTO customization_profiles(id, name, json_data, is_active, updated_at_utc)
                VALUES (@id, @name, @json, @active, @dt)
                ON CONFLICT(id) DO UPDATE SET
                    name = excluded.name,
                    json_data = excluded.json_data,
                    is_active = excluded.is_active,
                    updated_at_utc = excluded.updated_at_utc;
                """,
                ("@id", profile.Id),
                ("@name", profile.Name),
                ("@json", JsonSerializer.Serialize(profile, JsonOpts)),
                ("@active", setActive ? 1 : 0),
                ("@dt", DateTime.UtcNow.ToString("O")));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteProfileAsync(string id)
    {
        if (id == "default") return;
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM customization_profiles WHERE id = @id;", ("@id", id));
    }

    // Eye Presets
    public async Task<IReadOnlyList<EyePreset>> GetEyePresetsAsync()
    {
        var list = new List<EyePreset>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT json_data FROM eye_presets ORDER BY is_built_in DESC, name ASC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var p = JsonSerializer.Deserialize<EyePreset>(r.GetString(0), JsonOpts);
            if (p != null) list.Add(EyeStyleRegistry.NormalizePreset(p));
        }
        return list;
    }

    public async Task UpsertEyePresetAsync(EyePreset preset)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO eye_presets(id, name, style, json_data, is_built_in, created_at_utc)
            VALUES (@id, @name, @style, @json, @bi, @dt)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                style = excluded.style,
                json_data = excluded.json_data;
            """,
            ("@id", preset.Id),
            ("@name", preset.Name),
            ("@style", (int)preset.Style),
            ("@json", JsonSerializer.Serialize(preset, JsonOpts)),
            ("@bi", preset.IsBuiltIn ? 1 : 0),
            ("@dt", preset.CreatedAtUtc.ToString("O")));
    }

    public async Task DeleteEyePresetAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM eye_presets WHERE id = @id AND is_built_in = 0;", ("@id", id));
    }

    // Mascot Presets
    public async Task<IReadOnlyList<MascotPreset>> GetMascotPresetsAsync()
    {
        var list = new List<MascotPreset>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT json_data FROM mascot_presets ORDER BY is_built_in DESC, name ASC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var p = JsonSerializer.Deserialize<MascotPreset>(r.GetString(0), JsonOpts);
            if (p != null) list.Add(p);
        }
        return list;
    }

    public async Task UpsertMascotPresetAsync(MascotPreset preset)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO mascot_presets(id, name, skin, json_data, is_built_in, created_at_utc)
            VALUES (@id, @name, @skin, @json, @bi, @dt)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                skin = excluded.skin,
                json_data = excluded.json_data;
            """,
            ("@id", preset.Id),
            ("@name", preset.Name),
            ("@skin", (int)preset.Skin),
            ("@json", JsonSerializer.Serialize(preset, JsonOpts)),
            ("@bi", preset.IsBuiltIn ? 1 : 0),
            ("@dt", preset.CreatedAtUtc.ToString("O")));
    }

    public async Task DeleteMascotPresetAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM mascot_presets WHERE id = @id AND is_built_in = 0;", ("@id", id));
    }

    // Clipboard
    public async Task<IReadOnlyList<ClipboardEntry>> GetClipboardEntriesAsync(int limit = 150)
    {
        var list = new List<ClipboardEntry>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, entry_type, content, preview_text, image_path, category, is_pinned, content_hash, created_at_utc
            FROM clipboard_entries
            ORDER BY is_pinned DESC, created_at_utc DESC
            LIMIT @limit;
            """;
        cmd.Parameters.AddWithValue("@limit", limit);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new ClipboardEntry
            {
                Id = r.GetString(0),
                EntryType = (ClipboardEntryType)r.GetInt32(1),
                Content = r.GetString(2),
                PreviewText = r.GetString(3),
                ImagePath = r.IsDBNull(4) ? null : r.GetString(4),
                Category = r.GetString(5),
                IsPinned = r.GetInt32(6) == 1,
                ContentHash = r.GetString(7),
                CreatedAtUtc = DateTime.Parse(r.GetString(8)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertClipboardEntryAsync(ClipboardEntry entry)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO clipboard_entries(id, entry_type, content, preview_text, image_path, category, is_pinned, content_hash, created_at_utc)
            VALUES (@id, @t, @c, @p, @img, @cat, @pin, @h, @dt)
            ON CONFLICT(id) DO UPDATE SET
                category = excluded.category,
                is_pinned = excluded.is_pinned,
                created_at_utc = excluded.created_at_utc;
            """,
            ("@id", entry.Id),
            ("@t", (int)entry.EntryType),
            ("@c", entry.Content),
            ("@p", entry.PreviewText),
            ("@img", (object?)entry.ImagePath ?? DBNull.Value),
            ("@cat", entry.Category),
            ("@pin", entry.IsPinned ? 1 : 0),
            ("@h", entry.ContentHash),
            ("@dt", entry.CreatedAtUtc.ToString("O")));
    }

    public async Task DeleteClipboardEntryAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM clipboard_entries WHERE id = @id;", ("@id", id));
    }

    public async Task ClearClipboardAsync(bool keepPinned = true)
    {
        await using var conn = await OpenAsync();
        var sql = keepPinned ? "DELETE FROM clipboard_entries WHERE is_pinned = 0;" : "DELETE FROM clipboard_entries;";
        await ExecuteNonQueryAsync(conn, sql);
    }

    // Notes
    public async Task<IReadOnlyList<NoteItem>> GetNotesAsync()
    {
        var list = new List<NoteItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, title, content, is_checklist, checklist_json, category, color_hex, is_pinned, reminder_at_utc, created_at_utc, updated_at_utc
            FROM notes
            ORDER BY is_pinned DESC, updated_at_utc DESC;
            """;
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new NoteItem
            {
                Id = r.GetString(0),
                Title = r.GetString(1),
                Content = r.GetString(2),
                IsChecklist = r.GetInt32(3) == 1,
                ChecklistJson = r.GetString(4),
                Category = r.GetString(5),
                ColorHex = r.GetString(6),
                IsPinned = r.GetInt32(7) == 1,
                ReminderAtUtc = r.IsDBNull(8) ? null : DateTime.Parse(r.GetString(8)).ToUniversalTime(),
                CreatedAtUtc = DateTime.Parse(r.GetString(9)).ToUniversalTime(),
                UpdatedAtUtc = DateTime.Parse(r.GetString(10)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertNoteAsync(NoteItem note)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO notes(id, title, content, is_checklist, checklist_json, category, color_hex, is_pinned, reminder_at_utc, created_at_utc, updated_at_utc)
            VALUES (@id, @t, @c, @ic, @cj, @cat, @col, @pin, @rem, @cdt, @udt)
            ON CONFLICT(id) DO UPDATE SET
                title = excluded.title,
                content = excluded.content,
                is_checklist = excluded.is_checklist,
                checklist_json = excluded.checklist_json,
                category = excluded.category,
                color_hex = excluded.color_hex,
                is_pinned = excluded.is_pinned,
                reminder_at_utc = excluded.reminder_at_utc,
                updated_at_utc = excluded.updated_at_utc;
            """,
            ("@id", note.Id),
            ("@t", note.Title),
            ("@c", note.Content),
            ("@ic", note.IsChecklist ? 1 : 0),
            ("@cj", note.ChecklistJson),
            ("@cat", note.Category),
            ("@col", note.ColorHex),
            ("@pin", note.IsPinned ? 1 : 0),
            ("@rem", (object?)note.ReminderAtUtc?.ToString("O") ?? DBNull.Value),
            ("@cdt", note.CreatedAtUtc.ToString("O")),
            ("@udt", note.UpdatedAtUtc.ToString("O")));
    }

    public async Task DeleteNoteAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM notes WHERE id = @id;", ("@id", id));
    }

    // Bookmarks & Search Engines
    public async Task<IReadOnlyList<BookmarkItem>> GetBookmarksAsync()
    {
        var list = new List<BookmarkItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, title, url, folder, created_at_utc FROM bookmarks ORDER BY folder ASC, title ASC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new BookmarkItem
            {
                Id = r.GetString(0),
                Title = r.GetString(1),
                Url = r.GetString(2),
                Folder = r.GetString(3),
                CreatedAtUtc = DateTime.Parse(r.GetString(4)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertBookmarkAsync(BookmarkItem bookmark)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO bookmarks(id, title, url, folder, created_at_utc)
            VALUES (@id, @t, @u, @f, @dt)
            ON CONFLICT(id) DO UPDATE SET title = excluded.title, url = excluded.url, folder = excluded.folder;
            """,
            ("@id", bookmark.Id), ("@t", bookmark.Title), ("@u", bookmark.Url),
            ("@f", bookmark.Folder), ("@dt", bookmark.CreatedAtUtc.ToString("O")));
    }

    public async Task DeleteBookmarkAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM bookmarks WHERE id = @id;", ("@id", id));
    }

    public async Task<IReadOnlyList<SearchEngineItem>> GetSearchEnginesAsync()
    {
        var list = new List<SearchEngineItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, url_template, keyword, is_built_in FROM search_engines ORDER BY is_built_in DESC, name ASC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new SearchEngineItem
            {
                Id = r.GetString(0),
                Name = r.GetString(1),
                UrlTemplate = r.GetString(2),
                Keyword = r.GetString(3),
                IsBuiltIn = r.GetInt32(4) == 1
            });
        }
        return list;
    }

    public async Task UpsertSearchEngineAsync(SearchEngineItem engine)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO search_engines(id, name, url_template, keyword, is_built_in)
            VALUES (@id, @n, @u, @k, @bi)
            ON CONFLICT(id) DO UPDATE SET name = excluded.name, url_template = excluded.url_template, keyword = excluded.keyword;
            """,
            ("@id", engine.Id), ("@n", engine.Name), ("@u", engine.UrlTemplate),
            ("@k", engine.Keyword), ("@bi", engine.IsBuiltIn ? 1 : 0));
    }

    public async Task DeleteSearchEngineAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM search_engines WHERE id = @id AND is_built_in = 0;", ("@id", id));
    }

    // File Shelf
    public async Task<IReadOnlyList<FileShelfItem>> GetFileShelfItemsAsync()
    {
        var list = new List<FileShelfItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT f.id, f.file_path, f.file_name, f.extension, f.file_size_bytes, f.added_at_utc,
                   COALESCE(m.collection_name, 'Default'), COALESCE(m.expiration_policy, 0), m.expires_at_utc
            FROM file_shelf_items f
            LEFT JOIN file_shelf_meta m ON m.item_id = f.id
            ORDER BY f.added_at_utc DESC;
            """;
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var path = r.GetString(1);
            list.Add(new FileShelfItem
            {
                Id = r.GetString(0),
                FilePath = path,
                FileName = r.GetString(2),
                Extension = r.GetString(3),
                FileSizeBytes = r.GetInt64(4),
                AddedAtUtc = DateTime.Parse(r.GetString(5)).ToUniversalTime(),
                CollectionName = r.GetString(6),
                ExpirationPolicy = (FileExpirationPolicy)r.GetInt32(7),
                ExpiresAtUtc = r.IsDBNull(8) ? null : DateTime.Parse(r.GetString(8)).ToUniversalTime(),
                IsMissing = !File.Exists(path) && !Directory.Exists(path)
            });
        }
        return list;
    }

    public async Task UpsertFileShelfItemAsync(FileShelfItem item)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO file_shelf_items(id, file_path, file_name, extension, file_size_bytes, added_at_utc)
            VALUES (@id, @fp, @fn, @ext, @sz, @dt)
            ON CONFLICT(file_path) DO UPDATE SET
                file_name = excluded.file_name,
                file_size_bytes = excluded.file_size_bytes,
                added_at_utc = excluded.added_at_utc;
            """,
            ("@id", item.Id), ("@fp", item.FilePath), ("@fn", item.FileName),
            ("@ext", item.Extension), ("@sz", item.FileSizeBytes), ("@dt", item.AddedAtUtc.ToString("O")));

        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO file_shelf_meta(item_id, collection_name, expiration_policy, expires_at_utc)
            VALUES (@id, @col, @pol, @exp)
            ON CONFLICT(item_id) DO UPDATE SET
                collection_name = excluded.collection_name,
                expiration_policy = excluded.expiration_policy,
                expires_at_utc = excluded.expires_at_utc;
            """,
            ("@id", item.Id), ("@col", item.CollectionName),
            ("@pol", (int)item.ExpirationPolicy),
            ("@exp", (object?)item.ExpiresAtUtc?.ToString("O") ?? DBNull.Value));
    }

    public async Task UpdateFileShelfMetadataAsync(string itemId, string collectionName, FileExpirationPolicy policy, DateTime? expiresAtUtc)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO file_shelf_meta(item_id, collection_name, expiration_policy, expires_at_utc)
            VALUES (@id, @col, @pol, @exp)
            ON CONFLICT(item_id) DO UPDATE SET
                collection_name = excluded.collection_name,
                expiration_policy = excluded.expiration_policy,
                expires_at_utc = excluded.expires_at_utc;
            """,
            ("@id", itemId), ("@col", collectionName), ("@pol", (int)policy),
            ("@exp", (object?)expiresAtUtc?.ToString("O") ?? DBNull.Value));
    }

    public async Task DeleteFileShelfItemAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM file_shelf_meta WHERE item_id = @id;", ("@id", id));
        await ExecuteNonQueryAsync(conn, "DELETE FROM file_shelf_items WHERE id = @id;", ("@id", id));
    }

    public async Task ClearFileShelfAsync()
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM file_shelf_meta;");
        await ExecuteNonQueryAsync(conn, "DELETE FROM file_shelf_items;");
    }

    // Calendar Events
    public async Task<IReadOnlyList<CalendarEventItem>> GetCalendarEventsAsync()
    {
        var list = new List<CalendarEventItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, title, description, start_time_local, end_time_local, recurrence, reminder_minutes_before, reminder_fired, category_color_hex, created_at_utc
            FROM calendar_events
            ORDER BY start_time_local ASC;
            """;
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new CalendarEventItem
            {
                Id = r.GetString(0),
                Title = r.GetString(1),
                Description = r.GetString(2),
                StartTimeLocal = DateTime.Parse(r.GetString(3)),
                EndTimeLocal = DateTime.Parse(r.GetString(4)),
                Recurrence = (ReminderRecurrence)r.GetInt32(5),
                ReminderMinutesBefore = r.GetInt32(6),
                ReminderFired = r.GetInt32(7) == 1,
                CategoryColorHex = r.GetString(8),
                CreatedAtUtc = DateTime.Parse(r.GetString(9)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertCalendarEventAsync(CalendarEventItem item)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO calendar_events(id, title, description, start_time_local, end_time_local, recurrence, reminder_minutes_before, reminder_fired, category_color_hex, created_at_utc)
            VALUES (@id, @t, @d, @st, @et, @rec, @rmb, @rf, @col, @dt)
            ON CONFLICT(id) DO UPDATE SET
                title = excluded.title,
                description = excluded.description,
                start_time_local = excluded.start_time_local,
                end_time_local = excluded.end_time_local,
                recurrence = excluded.recurrence,
                reminder_minutes_before = excluded.reminder_minutes_before,
                reminder_fired = excluded.reminder_fired,
                category_color_hex = excluded.category_color_hex;
            """,
            ("@id", item.Id), ("@t", item.Title), ("@d", item.Description),
            ("@st", item.StartTimeLocal.ToString("O")), ("@et", item.EndTimeLocal.ToString("O")),
            ("@rec", (int)item.Recurrence), ("@rmb", item.ReminderMinutesBefore),
            ("@rf", item.ReminderFired ? 1 : 0), ("@col", item.CategoryColorHex),
            ("@dt", item.CreatedAtUtc.ToString("O")));
    }

    public async Task DeleteCalendarEventAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM calendar_events WHERE id = @id;", ("@id", id));
    }

    // Notifications
    public async Task<IReadOnlyList<NotificationRecord>> GetNotificationsAsync(int limit = 100)
    {
        var list = new List<NotificationRecord>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT n.id, n.title, n.message, n.category, n.is_read, n.created_at_utc,
                   COALESCE(m.source_app, 'GogoGaga'), COALESCE(m.is_priority, 0)
            FROM notifications n
            LEFT JOIN notification_meta m ON m.notification_id = n.id
            ORDER BY n.created_at_utc DESC LIMIT @lim;
            """;
        cmd.Parameters.AddWithValue("@lim", limit);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new NotificationRecord
            {
                Id = r.GetString(0),
                Title = r.GetString(1),
                Message = r.GetString(2),
                Category = (NotificationCategory)r.GetInt32(3),
                IsRead = r.GetInt32(4) == 1,
                CreatedAtUtc = DateTime.Parse(r.GetString(5)).ToUniversalTime(),
                SourceApp = r.GetString(6),
                IsPriority = r.GetInt32(7) == 1
            });
        }
        return list;
    }

    public async Task AddNotificationAsync(NotificationRecord record)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            "INSERT INTO notifications(id, title, message, category, is_read, created_at_utc) VALUES (@id, @t, @m, @cat, @ir, @dt);",
            ("@id", record.Id), ("@t", record.Title), ("@m", record.Message),
            ("@cat", (int)record.Category), ("@ir", record.IsRead ? 1 : 0),
            ("@dt", record.CreatedAtUtc.ToString("O")));

        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO notification_meta(notification_id, source_app, is_priority) VALUES (@id, @app, @pri)
            ON CONFLICT(notification_id) DO UPDATE SET source_app = excluded.source_app, is_priority = excluded.is_priority;
            """,
            ("@id", record.Id), ("@app", record.SourceApp), ("@pri", record.IsPriority ? 1 : 0));
    }

    public async Task MarkNotificationsReadAsync()
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "UPDATE notifications SET is_read = 1;");
    }

    public async Task MarkNotificationReadAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "UPDATE notifications SET is_read = 1 WHERE id = @id;", ("@id", id));
    }

    public async Task DeleteNotificationAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM notification_meta WHERE notification_id = @id;", ("@id", id));
        await ExecuteNonQueryAsync(conn, "DELETE FROM notifications WHERE id = @id;", ("@id", id));
    }

    public async Task ClearNotificationsAsync()
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM notification_meta;");
        await ExecuteNonQueryAsync(conn, "DELETE FROM notifications;");
    }

    // App Shortcuts
    public async Task<IReadOnlyList<AppShortcutItem>> GetAppShortcutsAsync()
    {
        var list = new List<AppShortcutItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, executable_path, arguments, working_directory, category, is_favorite, launch_count, last_launched_at_utc FROM app_shortcuts ORDER BY is_favorite DESC, launch_count DESC, name ASC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new AppShortcutItem
            {
                Id = r.GetString(0),
                Name = r.GetString(1),
                ExecutablePath = r.GetString(2),
                Arguments = r.GetString(3),
                WorkingDirectory = r.GetString(4),
                Category = r.GetString(5),
                IsFavorite = r.GetInt32(6) == 1,
                LaunchCount = r.GetInt32(7),
                LastLaunchedAtUtc = r.IsDBNull(8) ? null : DateTime.Parse(r.GetString(8)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertAppShortcutAsync(AppShortcutItem shortcut)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO app_shortcuts(id, name, executable_path, arguments, working_directory, category, is_favorite, launch_count, last_launched_at_utc)
            VALUES (@id, @n, @ep, @arg, @wd, @cat, @fav, @lc, @ll)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                executable_path = excluded.executable_path,
                arguments = excluded.arguments,
                working_directory = excluded.working_directory,
                category = excluded.category,
                is_favorite = excluded.is_favorite,
                launch_count = excluded.launch_count,
                last_launched_at_utc = excluded.last_launched_at_utc;
            """,
            ("@id", shortcut.Id), ("@n", shortcut.Name), ("@ep", shortcut.ExecutablePath),
            ("@arg", shortcut.Arguments), ("@wd", shortcut.WorkingDirectory), ("@cat", shortcut.Category),
            ("@fav", shortcut.IsFavorite ? 1 : 0), ("@lc", shortcut.LaunchCount),
            ("@ll", (object?)shortcut.LastLaunchedAtUtc?.ToString("O") ?? DBNull.Value));
    }

    public async Task DeleteAppShortcutAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM app_shortcuts WHERE id = @id;", ("@id", id));
    }

    // Music Playlists
    public async Task<IReadOnlyList<MusicPlaylist>> GetPlaylistsAsync()
    {
        var list = new List<MusicPlaylist>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, track_paths_json, created_at_utc FROM music_playlists ORDER BY created_at_utc DESC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new MusicPlaylist
            {
                Id = r.GetString(0),
                Name = r.GetString(1),
                TrackPaths = JsonSerializer.Deserialize<List<string>>(r.GetString(2), JsonOpts) ?? [],
                CreatedAtUtc = DateTime.Parse(r.GetString(3)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertPlaylistAsync(MusicPlaylist playlist)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO music_playlists(id, name, track_paths_json, created_at_utc)
            VALUES (@id, @n, @tp, @dt)
            ON CONFLICT(id) DO UPDATE SET name = excluded.name, track_paths_json = excluded.track_paths_json;
            """,
            ("@id", playlist.Id), ("@n", playlist.Name),
            ("@tp", JsonSerializer.Serialize(playlist.TrackPaths, JsonOpts)),
            ("@dt", playlist.CreatedAtUtc.ToString("O")));
    }

    public async Task DeletePlaylistAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM music_playlists WHERE id = @id;", ("@id", id));
    }

    // Weather & Currency Cache
    public async Task<WeatherSnapshot?> GetCachedWeatherAsync(string locationKey)
    {
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT json_data FROM weather_cache WHERE location_key = @lk;";
        cmd.Parameters.AddWithValue("@lk", locationKey.ToLowerInvariant());
        var json = await cmd.ExecuteScalarAsync() as string;
        if (json == null) return null;
        var snap = JsonSerializer.Deserialize<WeatherSnapshot>(json, JsonOpts);
        if (snap != null) snap.IsCached = true;
        return snap;
    }

    public async Task SaveCachedWeatherAsync(string locationKey, WeatherSnapshot snapshot)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO weather_cache(location_key, json_data, updated_at_utc)
            VALUES (@lk, @json, @dt)
            ON CONFLICT(location_key) DO UPDATE SET json_data = excluded.json_data, updated_at_utc = excluded.updated_at_utc;
            """,
            ("@lk", locationKey.ToLowerInvariant()),
            ("@json", JsonSerializer.Serialize(snapshot, JsonOpts)),
            ("@dt", DateTime.UtcNow.ToString("O")));
    }

    public async Task<CachedExchangeRates?> GetCachedExchangeRatesAsync()
    {
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT json_data FROM exchange_rate_cache WHERE id = 'latest';";
        var json = await cmd.ExecuteScalarAsync() as string;
        if (json == null) return null;
        var rates = JsonSerializer.Deserialize<CachedExchangeRates>(json, JsonOpts);
        if (rates != null) rates.IsLive = false;
        return rates;
    }

    public async Task SaveCachedExchangeRatesAsync(CachedExchangeRates rates)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO exchange_rate_cache(id, json_data, fetched_at_utc)
            VALUES ('latest', @json, @dt)
            ON CONFLICT(id) DO UPDATE SET json_data = excluded.json_data, fetched_at_utc = excluded.fetched_at_utc;
            """,
            ("@json", JsonSerializer.Serialize(rates, JsonOpts)),
            ("@dt", rates.FetchedAtUtc.ToString("O")));
    }

    // Conversion History
    public async Task<IReadOnlyList<ConversionHistoryItem>> GetConversionHistoryAsync(int limit = 50)
    {
        var list = new List<ConversionHistoryItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, category, from_unit, to_unit, input_value, output_value, is_live_rate, created_at_utc FROM conversion_history ORDER BY created_at_utc DESC LIMIT @lim;";
        cmd.Parameters.AddWithValue("@lim", limit);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new ConversionHistoryItem
            {
                Id = r.GetString(0),
                Category = r.GetString(1),
                FromUnit = r.GetString(2),
                ToUnit = r.GetString(3),
                InputValue = r.GetDouble(4),
                OutputValue = r.GetDouble(5),
                IsLiveRate = r.GetInt32(6) == 1,
                CreatedAtUtc = DateTime.Parse(r.GetString(7)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task AddConversionHistoryAsync(ConversionHistoryItem item)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO conversion_history(id, category, from_unit, to_unit, input_value, output_value, is_live_rate, created_at_utc)
            VALUES (@id, @cat, @f, @t, @iv, @ov, @live, @dt);
            """,
            ("@id", item.Id), ("@cat", item.Category), ("@f", item.FromUnit), ("@t", item.ToUnit),
            ("@iv", item.InputValue), ("@ov", item.OutputValue), ("@live", item.IsLiveRate ? 1 : 0),
            ("@dt", item.CreatedAtUtc.ToString("O")));
    }

    public async Task ClearConversionHistoryAsync()
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM conversion_history;");
    }

    // Timer Sessions
    public async Task<IReadOnlyList<TimerSessionRecord>> GetTimerSessionsAsync(int limit = 50)
    {
        var list = new List<TimerSessionRecord>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, mode, label, duration_seconds, completed, completed_at_utc FROM timer_sessions ORDER BY completed_at_utc DESC LIMIT @lim;";
        cmd.Parameters.AddWithValue("@lim", limit);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new TimerSessionRecord
            {
                Id = r.GetString(0),
                Mode = r.GetString(1),
                Label = r.GetString(2),
                DurationSeconds = r.GetInt32(3),
                Completed = r.GetInt32(4) == 1,
                CompletedAtUtc = DateTime.Parse(r.GetString(5)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task AddTimerSessionAsync(TimerSessionRecord session)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            "INSERT INTO timer_sessions(id, mode, label, duration_seconds, completed, completed_at_utc) VALUES (@id, @m, @l, @ds, @c, @dt);",
            ("@id", session.Id), ("@m", session.Mode), ("@l", session.Label),
            ("@ds", session.DurationSeconds), ("@c", session.Completed ? 1 : 0),
            ("@dt", session.CompletedAtUtc.ToString("O")));
    }

    // Transfer History
    public async Task<IReadOnlyList<TransferRecord>> GetTransferHistoryAsync(int limit = 100)
    {
        var list = new List<TransferRecord>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, file_name, file_size_bytes, direction, status, peer_info, local_path, error_message, created_at_utc FROM transfer_history ORDER BY created_at_utc DESC LIMIT @lim;";
        cmd.Parameters.AddWithValue("@lim", limit);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new TransferRecord
            {
                Id = r.GetString(0),
                FileName = r.GetString(1),
                FileSizeBytes = r.GetInt64(2),
                Direction = (TransferDirection)r.GetInt32(3),
                Status = (TransferStatus)r.GetInt32(4),
                PeerInfo = r.GetString(5),
                LocalPath = r.GetString(6),
                ErrorMessage = r.IsDBNull(7) ? null : r.GetString(7),
                CreatedAtUtc = DateTime.Parse(r.GetString(8)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task AddTransferRecordAsync(TransferRecord record)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO transfer_history(id, file_name, file_size_bytes, direction, status, peer_info, local_path, error_message, created_at_utc)
            VALUES (@id, @fn, @fs, @dir, @st, @pi, @lp, @em, @dt);
            """,
            ("@id", record.Id), ("@fn", record.FileName), ("@fs", record.FileSizeBytes),
            ("@dir", (int)record.Direction), ("@st", (int)record.Status), ("@pi", record.PeerInfo),
            ("@lp", record.LocalPath), ("@em", (object?)record.ErrorMessage ?? DBNull.Value),
            ("@dt", record.CreatedAtUtc.ToString("O")));
    }

    // World Clock
    public async Task<IReadOnlyList<WorldClockCity>> GetWorldClockCitiesAsync()
    {
        var list = new List<WorldClockCity>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, display_name, time_zone_id FROM world_clock_cities;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new WorldClockCity
            {
                Id = r.GetString(0),
                DisplayName = r.GetString(1),
                TimeZoneId = r.GetString(2)
            });
        }
        return list;
    }

    public async Task UpsertWorldClockCityAsync(WorldClockCity city)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO world_clock_cities(id, display_name, time_zone_id) VALUES (@id, @dn, @tz)
            ON CONFLICT(id) DO UPDATE SET display_name = excluded.display_name, time_zone_id = excluded.time_zone_id;
            """,
            ("@id", city.Id), ("@dn", city.DisplayName), ("@tz", city.TimeZoneId));
    }

    public async Task DeleteWorldClockCityAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM world_clock_cities WHERE id = @id;", ("@id", id));
    }

    // Recent Activities
    public async Task<IReadOnlyList<ActivityLogEntry>> GetRecentActivitiesAsync(int limit = 50)
    {
        var list = new List<ActivityLogEntry>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, area, description, created_at_utc FROM recent_activities ORDER BY created_at_utc DESC LIMIT @lim;";
        cmd.Parameters.AddWithValue("@lim", limit);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new ActivityLogEntry
            {
                Id = r.GetString(0),
                Area = r.GetString(1),
                Description = r.GetString(2),
                CreatedAtUtc = DateTime.Parse(r.GetString(3)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task AddActivityAsync(ActivityLogEntry entry)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            "INSERT INTO recent_activities(id, area, description, created_at_utc) VALUES (@id, @a, @d, @dt);",
            ("@id", entry.Id), ("@a", entry.Area), ("@d", entry.Description), ("@dt", entry.CreatedAtUtc.ToString("O")));
    }

    // Generic Settings
    public async Task<string?> GetSettingAsync(string key)
    {
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM app_settings WHERE key = @k;";
        cmd.Parameters.AddWithValue("@k", key);
        return await cmd.ExecuteScalarAsync() as string;
    }

    public async Task SetSettingAsync(string key, string value)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO app_settings(key, value) VALUES (@k, @v)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """,
            ("@k", key), ("@v", value));
    }

    // Focus Radar
    public async Task<IReadOnlyList<FocusAppUsageRecord>> GetFocusAppUsageAsync(string? dateKey = null)
    {
        var key = dateKey ?? DateTime.Today.ToString("yyyy-MM-dd");
        var list = new List<FocusAppUsageRecord>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT u.id, u.date_key, u.app_name, COALESCE(c.category, u.category), u.total_seconds, u.last_seen_utc
            FROM focus_app_usage u
            LEFT JOIN focus_app_categories c ON c.app_name = u.app_name
            WHERE u.date_key = @dk
            ORDER BY u.total_seconds DESC;
            """;
        cmd.Parameters.AddWithValue("@dk", key);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new FocusAppUsageRecord
            {
                Id = r.GetString(0),
                DateKey = r.GetString(1),
                AppName = r.GetString(2),
                Category = (AppUsageCategory)r.GetInt32(3),
                TotalSeconds = r.GetInt32(4),
                LastSeenUtc = DateTime.Parse(r.GetString(5)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task<IReadOnlyList<FocusAppUsageRecord>> GetFocusAppUsageRangeAsync(string fromDateKey, string toDateKey)
    {
        var list = new List<FocusAppUsageRecord>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT u.id, u.date_key, u.app_name, COALESCE(c.category, u.category), u.total_seconds, u.last_seen_utc
            FROM focus_app_usage u
            LEFT JOIN focus_app_categories c ON c.app_name = u.app_name
            WHERE u.date_key >= @from AND u.date_key <= @to
            ORDER BY u.date_key ASC, u.total_seconds DESC;
            """;
        cmd.Parameters.AddWithValue("@from", fromDateKey);
        cmd.Parameters.AddWithValue("@to", toDateKey);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new FocusAppUsageRecord
            {
                Id = r.GetString(0),
                DateKey = r.GetString(1),
                AppName = r.GetString(2),
                Category = (AppUsageCategory)r.GetInt32(3),
                TotalSeconds = r.GetInt32(4),
                LastSeenUtc = DateTime.Parse(r.GetString(5)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task IncrementFocusAppUsageAsync(string dateKey, string appName, int deltaSeconds, AppUsageCategory defaultCategory = AppUsageCategory.Neutral)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO focus_app_usage(id, date_key, app_name, category, total_seconds, last_seen_utc)
            VALUES (@id, @dk, @app, @cat, @sec, @dt)
            ON CONFLICT(date_key, app_name) DO UPDATE SET
                total_seconds = total_seconds + excluded.total_seconds,
                last_seen_utc = excluded.last_seen_utc;
            """,
            ("@id", Guid.NewGuid().ToString("N")),
            ("@dk", dateKey),
            ("@app", appName),
            ("@cat", (int)defaultCategory),
            ("@sec", Math.Max(1, deltaSeconds)),
            ("@dt", DateTime.UtcNow.ToString("O")));
    }

    public async Task SetFocusAppCategoryAsync(string appName, AppUsageCategory category)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO focus_app_categories(app_name, category) VALUES (@app, @cat)
            ON CONFLICT(app_name) DO UPDATE SET category = excluded.category;
            """,
            ("@app", appName), ("@cat", (int)category));
        await ExecuteNonQueryAsync(conn,
            "UPDATE focus_app_usage SET category = @cat WHERE app_name = @app;",
            ("@app", appName), ("@cat", (int)category));
    }

    // Paired Devices
    public async Task<IReadOnlyList<PairedDeviceRecord>> GetPairedDevicesAsync()
    {
        var list = new List<PairedDeviceRecord>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, device_name, token_hash, allow_clipboard_sync, paired_at_utc, expires_at_utc FROM paired_devices ORDER BY paired_at_utc DESC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new PairedDeviceRecord
            {
                Id = r.GetString(0),
                DeviceName = r.GetString(1),
                TokenHash = r.GetString(2),
                AllowClipboardSync = r.GetInt32(3) == 1,
                PairedAtUtc = DateTime.Parse(r.GetString(4)).ToUniversalTime(),
                ExpiresAtUtc = DateTime.Parse(r.GetString(5)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertPairedDeviceAsync(PairedDeviceRecord device)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO paired_devices(id, device_name, token_hash, allow_clipboard_sync, paired_at_utc, expires_at_utc)
            VALUES (@id, @dn, @th, @acs, @pat, @eat)
            ON CONFLICT(id) DO UPDATE SET
                device_name = excluded.device_name,
                token_hash = excluded.token_hash,
                allow_clipboard_sync = excluded.allow_clipboard_sync,
                expires_at_utc = excluded.expires_at_utc;
            """,
            ("@id", device.Id), ("@dn", device.DeviceName), ("@th", device.TokenHash),
            ("@acs", device.AllowClipboardSync ? 1 : 0),
            ("@pat", device.PairedAtUtc.ToString("O")), ("@eat", device.ExpiresAtUtc.ToString("O")));
    }

    public async Task DeletePairedDeviceAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM paired_devices WHERE id = @id;", ("@id", id));
    }

    // Search Exclusions
    public async Task<IReadOnlyList<string>> GetSearchExcludedFoldersAsync()
    {
        var list = new List<string>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT folder_path FROM search_exclusions ORDER BY folder_path ASC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(r.GetString(0));
        return list;
    }

    public async Task AddSearchExcludedFolderAsync(string folderPath)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "INSERT OR IGNORE INTO search_exclusions(folder_path) VALUES (@fp);", ("@fp", folderPath));
    }

    public async Task RemoveSearchExcludedFolderAsync(string folderPath)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM search_exclusions WHERE folder_path = @fp;", ("@fp", folderPath));
    }

    // Backup History
    public async Task<IReadOnlyList<BackupHistoryItem>> GetBackupHistoryAsync(int limit = 30)
    {
        var list = new List<BackupHistoryItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, file_path, scope, file_size_bytes, verified, created_at_utc FROM backup_history ORDER BY created_at_utc DESC LIMIT @lim;";
        cmd.Parameters.AddWithValue("@lim", limit);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new BackupHistoryItem
            {
                Id = r.GetString(0),
                FilePath = r.GetString(1),
                Scope = r.GetString(2),
                FileSizeBytes = r.GetInt64(3),
                Verified = r.GetInt32(4) == 1,
                CreatedAtUtc = DateTime.Parse(r.GetString(5)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task AddBackupHistoryAsync(BackupHistoryItem item)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            "INSERT INTO backup_history(id, file_path, scope, file_size_bytes, verified, created_at_utc) VALUES (@id, @fp, @sc, @sz, @ver, @dt);",
            ("@id", item.Id), ("@fp", item.FilePath), ("@sc", item.Scope),
            ("@sz", item.FileSizeBytes), ("@ver", item.Verified ? 1 : 0),
            ("@dt", item.CreatedAtUtc.ToString("O")));
    }

    // Mini Widgets
    public async Task<IReadOnlyList<MiniWidgetConfig>> GetMiniWidgetsAsync()
    {
        var list = new List<MiniWidgetConfig>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, widget_type, title, is_enabled, sort_order, size_mode FROM mini_widgets ORDER BY sort_order ASC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new MiniWidgetConfig
            {
                Id = r.GetString(0),
                WidgetType = (MiniWidgetType)r.GetInt32(1),
                Title = r.GetString(2),
                IsEnabled = r.GetInt32(3) == 1,
                SortOrder = r.GetInt32(4),
                SizeMode = r.GetString(5)
            });
        }
        return list;
    }

    // Per-Monitor Positioning Persistence
    public async Task<IReadOnlyList<MonitorPositionRecord>> GetMonitorPositionsAsync()
    {
        var list = new List<MonitorPositionRecord>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT monitor_id, bounds_x, bounds_y, bounds_w, bounds_h,
                   resolution_w, resolution_h, dpi_scale,
                   horizontal_x, vertical_y, horizontal_percent, updated_at_utc
            FROM monitor_positions;
            """;
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new MonitorPositionRecord
            {
                MonitorId = r.GetString(0),
                BoundsX = r.GetDouble(1),
                BoundsY = r.GetDouble(2),
                BoundsWidth = r.GetDouble(3),
                BoundsHeight = r.GetDouble(4),
                ResolutionWidth = r.GetInt32(5),
                ResolutionHeight = r.GetInt32(6),
                DpiScale = r.GetDouble(7),
                HorizontalX = r.GetDouble(8),
                VerticalY = r.GetDouble(9),
                HorizontalPercent = r.GetDouble(10),
                UpdatedAtUtc = DateTime.Parse(r.GetString(11)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertMonitorPositionAsync(MonitorPositionRecord position)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO monitor_positions(
                monitor_id, bounds_x, bounds_y, bounds_w, bounds_h,
                resolution_w, resolution_h, dpi_scale,
                horizontal_x, vertical_y, horizontal_percent, updated_at_utc)
            VALUES (@id, @bx, @by, @bw, @bh, @rw, @rh, @dpi, @hx, @vy, @pct, @dt)
            ON CONFLICT(monitor_id) DO UPDATE SET
                bounds_x = excluded.bounds_x,
                bounds_y = excluded.bounds_y,
                bounds_w = excluded.bounds_w,
                bounds_h = excluded.bounds_h,
                resolution_w = excluded.resolution_w,
                resolution_h = excluded.resolution_h,
                dpi_scale = excluded.dpi_scale,
                horizontal_x = excluded.horizontal_x,
                vertical_y = excluded.vertical_y,
                horizontal_percent = excluded.horizontal_percent,
                updated_at_utc = excluded.updated_at_utc;
            """,
            ("@id", position.MonitorId),
            ("@bx", position.BoundsX),
            ("@by", position.BoundsY),
            ("@bw", position.BoundsWidth),
            ("@bh", position.BoundsHeight),
            ("@rw", position.ResolutionWidth),
            ("@rh", position.ResolutionHeight),
            ("@dpi", position.DpiScale),
            ("@hx", position.HorizontalX),
            ("@vy", position.VerticalY),
            ("@pct", position.HorizontalPercent),
            ("@dt", position.UpdatedAtUtc.ToString("O")));
    }

    public async Task SaveMiniWidgetsAsync(IEnumerable<MiniWidgetConfig> widgets)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM mini_widgets;");
        int idx = 0;
        foreach (var w in widgets)
        {
            await ExecuteNonQueryAsync(conn,
                """
                INSERT INTO mini_widgets(id, widget_type, title, is_enabled, sort_order, size_mode)
                VALUES (@id, @wt, @t, @en, @so, @sm);
                """,
                ("@id", w.Id), ("@wt", (int)w.WidgetType), ("@t", w.Title),
                ("@en", w.IsEnabled ? 1 : 0), ("@so", idx++), ("@sm", w.SizeMode));
        }
    }

    // Custom Message Banners
    public async Task<IReadOnlyList<CustomBannerItem>> GetCustomBannersAsync()
    {
        var list = new List<CustomBannerItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, title, message, position, duration_seconds, accent_color_hex, style, is_pinned, updated_at_utc FROM custom_banners ORDER BY is_pinned DESC, updated_at_utc DESC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new CustomBannerItem
            {
                Id = r.GetString(0),
                Title = r.GetString(1),
                Message = r.GetString(2),
                Position = (MessageBannerPosition)r.GetInt32(3),
                DurationSeconds = r.GetInt32(4),
                AccentColorHex = r.GetString(5),
                Style = (MessageBannerStyle)r.GetInt32(6),
                IsPinned = r.GetInt32(7) == 1,
                UpdatedAtUtc = DateTime.Parse(r.GetString(8)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertCustomBannerAsync(CustomBannerItem banner)
    {
        banner.UpdatedAtUtc = DateTime.UtcNow;
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO custom_banners(id, title, message, position, duration_seconds, accent_color_hex, style, is_pinned, updated_at_utc)
            VALUES (@id, @t, @m, @pos, @dur, @acc, @st, @pin, @dt)
            ON CONFLICT(id) DO UPDATE SET
                title = excluded.title,
                message = excluded.message,
                position = excluded.position,
                duration_seconds = excluded.duration_seconds,
                accent_color_hex = excluded.accent_color_hex,
                style = excluded.style,
                is_pinned = excluded.is_pinned,
                updated_at_utc = excluded.updated_at_utc;
            """,
            ("@id", banner.Id), ("@t", banner.Title), ("@m", banner.Message),
            ("@pos", (int)banner.Position), ("@dur", Math.Clamp(banner.DurationSeconds, 1, 60)),
            ("@acc", banner.AccentColorHex), ("@st", (int)banner.Style),
            ("@pin", banner.IsPinned ? 1 : 0), ("@dt", banner.UpdatedAtUtc.ToString("O")));
    }

    public async Task DeleteCustomBannerAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM custom_banners WHERE id = @id;", ("@id", id));
    }

    // Module Manager Configurations
    public async Task<IReadOnlyList<ModuleConfigItem>> GetModuleConfigsAsync()
    {
        var list = new List<ModuleConfigItem>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, display_name, category, is_enabled, show_in_notch, is_pinned_favorite, sort_order FROM module_configs ORDER BY sort_order ASC, display_name ASC;";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new ModuleConfigItem
            {
                Id = r.GetString(0),
                DisplayName = r.GetString(1),
                Category = r.GetString(2),
                IsEnabled = r.GetInt32(3) == 1,
                ShowInNotch = r.GetInt32(4) == 1,
                IsPinnedFavorite = r.GetInt32(5) == 1,
                SortOrder = r.GetInt32(6)
            });
        }
        return list;
    }

    public async Task SaveModuleConfigsAsync(IEnumerable<ModuleConfigItem> modules)
    {
        await using var conn = await OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();
        await using (var del = conn.CreateCommand())
        {
            del.Transaction = (SqliteTransaction)tx;
            del.CommandText = "DELETE FROM module_configs;";
            await del.ExecuteNonQueryAsync();
        }
        int idx = 0;
        foreach (var m in modules)
        {
            await using var cmd = conn.CreateCommand();
            cmd.Transaction = (SqliteTransaction)tx;
            cmd.CommandText = """
                INSERT INTO module_configs(id, display_name, category, is_enabled, show_in_notch, is_pinned_favorite, sort_order)
                VALUES (@id, @dn, @cat, @en, @sn, @pin, @so);
                """;
            cmd.Parameters.AddWithValue("@id", m.Id);
            cmd.Parameters.AddWithValue("@dn", m.DisplayName);
            cmd.Parameters.AddWithValue("@cat", m.Category);
            cmd.Parameters.AddWithValue("@en", m.IsEnabled ? 1 : 0);
            cmd.Parameters.AddWithValue("@sn", m.ShowInNotch ? 1 : 0);
            cmd.Parameters.AddWithValue("@pin", m.IsPinnedFavorite ? 1 : 0);
            cmd.Parameters.AddWithValue("@so", idx++);
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
    }

    // Screen Time Daily Totals
    public async Task<ScreenTimeDailySummary?> GetScreenTimeDailyAsync(string dateKey)
    {
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT date_key, active_seconds, idle_seconds, updated_at_utc FROM screen_time_daily WHERE date_key = @dk LIMIT 1;";
        cmd.Parameters.AddWithValue("@dk", dateKey);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;
        return new ScreenTimeDailySummary
        {
            DateKey = r.GetString(0),
            ActiveSeconds = r.GetInt32(1),
            IdleSeconds = r.GetInt32(2),
            UpdatedAtUtc = DateTime.Parse(r.GetString(3)).ToUniversalTime()
        };
    }

    public async Task<IReadOnlyList<ScreenTimeDailySummary>> GetScreenTimeRangeAsync(string fromDateKey, string toDateKey)
    {
        var list = new List<ScreenTimeDailySummary>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT date_key, active_seconds, idle_seconds, updated_at_utc FROM screen_time_daily WHERE date_key >= @from AND date_key <= @to ORDER BY date_key ASC;";
        cmd.Parameters.AddWithValue("@from", fromDateKey);
        cmd.Parameters.AddWithValue("@to", toDateKey);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new ScreenTimeDailySummary
            {
                DateKey = r.GetString(0),
                ActiveSeconds = r.GetInt32(1),
                IdleSeconds = r.GetInt32(2),
                UpdatedAtUtc = DateTime.Parse(r.GetString(3)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task IncrementScreenTimeDailyAsync(string dateKey, int activeDeltaSeconds, int idleDeltaSeconds)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO screen_time_daily(date_key, active_seconds, idle_seconds, updated_at_utc)
            VALUES (@dk, @act, @idl, @dt)
            ON CONFLICT(date_key) DO UPDATE SET
                active_seconds = active_seconds + excluded.active_seconds,
                idle_seconds = idle_seconds + excluded.idle_seconds,
                updated_at_utc = excluded.updated_at_utc;
            """,
            ("@dk", dateKey), ("@act", Math.Max(0, activeDeltaSeconds)),
            ("@idl", Math.Max(0, idleDeltaSeconds)), ("@dt", DateTime.UtcNow.ToString("O")));
    }

    // Website Analytics & Revenue Ledger
    public async Task<IReadOnlyList<AnalyticsLedgerEntry>> GetAnalyticsEntriesAsync(string? kind = null, int limit = 100)
    {
        var list = new List<AnalyticsLedgerEntry>();
        await using var conn = await OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = string.IsNullOrWhiteSpace(kind)
            ? "SELECT id, kind, source_name, metric_label, numeric_value, secondary_value, recorded_date_local, updated_at_utc FROM analytics_entries ORDER BY recorded_date_local DESC, updated_at_utc DESC LIMIT @lim;"
            : "SELECT id, kind, source_name, metric_label, numeric_value, secondary_value, recorded_date_local, updated_at_utc FROM analytics_entries WHERE kind = @k ORDER BY recorded_date_local DESC, updated_at_utc DESC LIMIT @lim;";
        if (!string.IsNullOrWhiteSpace(kind)) cmd.Parameters.AddWithValue("@k", kind);
        cmd.Parameters.AddWithValue("@lim", limit);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new AnalyticsLedgerEntry
            {
                Id = r.GetString(0),
                Kind = r.GetString(1),
                SourceName = r.GetString(2),
                MetricLabel = r.GetString(3),
                NumericValue = r.GetDouble(4),
                SecondaryValue = r.GetDouble(5),
                RecordedDateLocal = r.GetString(6),
                UpdatedAtUtc = DateTime.Parse(r.GetString(7)).ToUniversalTime()
            });
        }
        return list;
    }

    public async Task UpsertAnalyticsEntryAsync(AnalyticsLedgerEntry entry)
    {
        entry.UpdatedAtUtc = DateTime.UtcNow;
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn,
            """
            INSERT INTO analytics_entries(id, kind, source_name, metric_label, numeric_value, secondary_value, recorded_date_local, updated_at_utc)
            VALUES (@id, @k, @src, @lbl, @v1, @v2, @rd, @dt)
            ON CONFLICT(id) DO UPDATE SET
                kind = excluded.kind,
                source_name = excluded.source_name,
                metric_label = excluded.metric_label,
                numeric_value = excluded.numeric_value,
                secondary_value = excluded.secondary_value,
                recorded_date_local = excluded.recorded_date_local,
                updated_at_utc = excluded.updated_at_utc;
            """,
            ("@id", entry.Id), ("@k", entry.Kind), ("@src", entry.SourceName),
            ("@lbl", entry.MetricLabel), ("@v1", entry.NumericValue),
            ("@v2", entry.SecondaryValue), ("@rd", entry.RecordedDateLocal),
            ("@dt", entry.UpdatedAtUtc.ToString("O")));
    }

    public async Task DeleteAnalyticsEntryAsync(string id)
    {
        await using var conn = await OpenAsync();
        await ExecuteNonQueryAsync(conn, "DELETE FROM analytics_entries WHERE id = @id;", ("@id", id));
    }

    private static async Task ExecuteNonQueryAsync(SqliteConnection conn, string sql, params (string Name, object Value)[] parameters)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, val) in parameters)
            cmd.Parameters.AddWithValue(name, val);
        await cmd.ExecuteNonQueryAsync();
    }
}
