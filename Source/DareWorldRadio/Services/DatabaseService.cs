// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Collections.Concurrent;
using System.Data;
using DareWorldRadio.Models;
using Microsoft.Data.Sqlite;

namespace DareWorldRadio.Services;

public sealed class DatabaseService
{
    private readonly AppPaths _paths;
    private readonly string _connectionString;
    private readonly LogService _log;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    // High-speed in-memory caches for facets & stats (automatically invalidated on any DB write)
    private volatile List<FacetCount>? _continentCache;
    private volatile DatabaseStats? _statsCache;
    private readonly ConcurrentDictionary<string, List<(string RawCode, string RawName, string NormalizedCode, int Count)>> _countriesCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, List<(string RawCity, int Count)>> _citiesCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<int, List<FacetCount>> _genresCache = new();
    private readonly ConcurrentDictionary<int, List<FacetCount>> _languagesCache = new();
    private readonly ConcurrentDictionary<bool, List<FacetCount>> _categoriesCache = new();

    public void InvalidateReadCaches()
    {
        _continentCache = null;
        _statsCache = null;
        _countriesCache.Clear();
        _citiesCache.Clear();
        _genresCache.Clear();
        _languagesCache.Clear();
        _categoriesCache.Clear();
    }

    public DatabaseService(AppPaths paths, LogService log)
    {
        _paths = paths;
        _log = log;
        paths.EnsureDirectoriesExist();
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = paths.DatabaseFilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        };
        _connectionString = builder.ToString();
    }

    private SqliteConnection CreateConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA temp_store = MEMORY;
            PRAGMA cache_size = -16000;
            PRAGMA mmap_size = 67108864;
            PRAGMA foreign_keys = ON;
            PRAGMA busy_timeout = 5000;
            """;
        pragma.ExecuteNonQuery();
        return conn;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                // Fast-path fresh install: copy pre-built bundled catalog directly before opening SQLite
                TryCopyBundledDatabaseForFreshInstall();

                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE IF NOT EXISTS stations (
                        station_uuid TEXT PRIMARY KEY,
                        name TEXT NOT NULL,
                        name_lower TEXT NOT NULL,
                        url TEXT NOT NULL,
                        url_resolved TEXT NOT NULL DEFAULT '',
                        homepage TEXT NOT NULL DEFAULT '',
                        favicon TEXT NOT NULL DEFAULT '',
                        tags TEXT NOT NULL DEFAULT '',
                        country TEXT NOT NULL DEFAULT '',
                        country_code TEXT NOT NULL DEFAULT '',
                        continent TEXT NOT NULL DEFAULT 'Other',
                        state TEXT NOT NULL DEFAULT '',
                        city TEXT NOT NULL DEFAULT '',
                        language TEXT NOT NULL DEFAULT '',
                        codec TEXT NOT NULL DEFAULT '',
                        bitrate INTEGER NOT NULL DEFAULT 0,
                        votes INTEGER NOT NULL DEFAULT 0,
                        click_count INTEGER NOT NULL DEFAULT 0,
                        click_trend INTEGER NOT NULL DEFAULT 0,
                        last_check_ok INTEGER NOT NULL DEFAULT 1,
                        last_change_time TEXT NOT NULL DEFAULT '',
                        is_hls INTEGER NOT NULL DEFAULT 0,
                        is_custom INTEGER NOT NULL DEFAULT 0,
                        sync_token TEXT NOT NULL DEFAULT '',
                        search_blob TEXT NOT NULL DEFAULT '',
                        categories TEXT NOT NULL DEFAULT '',
                        source TEXT NOT NULL DEFAULT 'radio-browser.info',
                        added_at_utc TEXT NOT NULL DEFAULT '',
                        name_norm TEXT NOT NULL DEFAULT '',
                        country_norm TEXT NOT NULL DEFAULT '',
                        city_norm TEXT NOT NULL DEFAULT '',
                        tags_norm TEXT NOT NULL DEFAULT '',
                        language_norm TEXT NOT NULL DEFAULT '',
                        description TEXT NOT NULL DEFAULT '',
                        frequency TEXT NOT NULL DEFAULT '',
                        sources TEXT NOT NULL DEFAULT '',
                        last_checked_utc TEXT NOT NULL DEFAULT '',
                        health_status TEXT NOT NULL DEFAULT 'working',
                        backup_url_1 TEXT NOT NULL DEFAULT '',
                        backup_url_2 TEXT NOT NULL DEFAULT '',
                        sample_rate INTEGER NOT NULL DEFAULT 0,
                        channels INTEGER NOT NULL DEFAULT 0,
                        stream_health_category TEXT NOT NULL DEFAULT ''
                    );

                    CREATE INDEX IF NOT EXISTS idx_stations_name_lower ON stations(name_lower);
                    CREATE INDEX IF NOT EXISTS idx_stations_country ON stations(country);
                    CREATE INDEX IF NOT EXISTS idx_stations_country_code ON stations(country_code);
                    CREATE INDEX IF NOT EXISTS idx_stations_continent ON stations(continent);
                    CREATE INDEX IF NOT EXISTS idx_stations_city ON stations(city);
                    CREATE INDEX IF NOT EXISTS idx_stations_language ON stations(language);
                    CREATE INDEX IF NOT EXISTS idx_stations_votes ON stations(votes DESC);
                    CREATE INDEX IF NOT EXISTS idx_stations_clicks ON stations(click_count DESC);
                    CREATE INDEX IF NOT EXISTS idx_stations_changed ON stations(last_change_time DESC);
                    CREATE INDEX IF NOT EXISTS idx_stations_custom ON stations(is_custom);
                    CREATE INDEX IF NOT EXISTS idx_stations_continent_country ON stations(continent, country_code, country);
                    CREATE INDEX IF NOT EXISTS idx_stations_continent_working_votes ON stations(continent, last_check_ok, votes DESC, click_count DESC);
                    CREATE INDEX IF NOT EXISTS idx_stations_countrycode_working_votes ON stations(country_code, last_check_ok, votes DESC, click_count DESC);
                    CREATE INDEX IF NOT EXISTS idx_stations_countrycode_city ON stations(country_code, city);
                    CREATE INDEX IF NOT EXISTS idx_stations_working_votes ON stations(last_check_ok, votes DESC, click_count DESC);

                    CREATE TABLE IF NOT EXISTS favorite_categories (
                        id TEXT PRIMARY KEY,
                        name TEXT NOT NULL UNIQUE,
                        sort_order INTEGER NOT NULL DEFAULT 0
                    );

                    CREATE TABLE IF NOT EXISTS favorites (
                        station_uuid TEXT PRIMARY KEY,
                        category_id TEXT NOT NULL DEFAULT 'default',
                        sort_order INTEGER NOT NULL DEFAULT 0,
                        added_at_utc TEXT NOT NULL,
                        snapshot_name TEXT NOT NULL DEFAULT '',
                        snapshot_url TEXT NOT NULL DEFAULT '',
                        snapshot_country TEXT NOT NULL DEFAULT '',
                        snapshot_city TEXT NOT NULL DEFAULT '',
                        snapshot_tags TEXT NOT NULL DEFAULT '',
                        snapshot_language TEXT NOT NULL DEFAULT '',
                        snapshot_codec TEXT NOT NULL DEFAULT '',
                        snapshot_bitrate INTEGER NOT NULL DEFAULT 0
                    );

                    CREATE INDEX IF NOT EXISTS idx_favorites_sort ON favorites(sort_order ASC);

                    CREATE TABLE IF NOT EXISTS listening_history (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        station_uuid TEXT NOT NULL,
                        station_name TEXT NOT NULL,
                        country TEXT NOT NULL DEFAULT '',
                        city TEXT NOT NULL DEFAULT '',
                        stream_url TEXT NOT NULL,
                        tags TEXT NOT NULL DEFAULT '',
                        codec TEXT NOT NULL DEFAULT '',
                        bitrate INTEGER NOT NULL DEFAULT 0,
                        played_at_utc TEXT NOT NULL
                    );

                    CREATE INDEX IF NOT EXISTS idx_history_played_at ON listening_history(played_at_utc DESC);
                    CREATE INDEX IF NOT EXISTS idx_history_uuid ON listening_history(station_uuid);

                    CREATE TABLE IF NOT EXISTS deleted_favorites_history (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        station_uuid TEXT NOT NULL,
                        category_id TEXT NOT NULL DEFAULT 'default',
                        snapshot_name TEXT NOT NULL DEFAULT '',
                        snapshot_url TEXT NOT NULL DEFAULT '',
                        snapshot_country TEXT NOT NULL DEFAULT '',
                        snapshot_country_code TEXT NOT NULL DEFAULT '',
                        snapshot_city TEXT NOT NULL DEFAULT '',
                        snapshot_tags TEXT NOT NULL DEFAULT '',
                        snapshot_language TEXT NOT NULL DEFAULT '',
                        snapshot_codec TEXT NOT NULL DEFAULT '',
                        snapshot_bitrate INTEGER NOT NULL DEFAULT 0,
                        deleted_at_utc TEXT NOT NULL
                    );

                    CREATE INDEX IF NOT EXISTS idx_deleted_favorites_date ON deleted_favorites_history(deleted_at_utc DESC);

                    CREATE TABLE IF NOT EXISTS app_metadata (
                        key TEXT PRIMARY KEY,
                        value TEXT NOT NULL
                    );

                    INSERT OR IGNORE INTO favorite_categories (id, name, sort_order)
                    VALUES ('default', 'Opšte', 0);
                    """;
                cmd.ExecuteNonQuery();

                // Schema migration for databases created by earlier versions
                EnsureColumnExists(conn, "stations", "search_blob", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "categories", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "source", "TEXT NOT NULL DEFAULT 'radio-browser.info'");
                EnsureColumnExists(conn, "stations", "added_at_utc", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "name_norm", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "country_norm", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "city_norm", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "tags_norm", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "language_norm", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "description", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "frequency", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "sources", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "last_checked_utc", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "health_status", "TEXT NOT NULL DEFAULT 'working'");
                EnsureColumnExists(conn, "stations", "backup_url_1", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "backup_url_2", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "stations", "sample_rate", "INTEGER NOT NULL DEFAULT 0");
                EnsureColumnExists(conn, "stations", "channels", "INTEGER NOT NULL DEFAULT 0");
                EnsureColumnExists(conn, "stations", "stream_health_category", "TEXT NOT NULL DEFAULT ''");
                EnsureColumnExists(conn, "favorites", "snapshot_country_code", "TEXT NOT NULL DEFAULT ''");

                using (var idxCmd = conn.CreateCommand())
                {
                    idxCmd.CommandText = """
                        CREATE INDEX IF NOT EXISTS idx_stations_name_norm ON stations(name_norm);
                        CREATE INDEX IF NOT EXISTS idx_stations_country_norm ON stations(country_norm);
                        CREATE INDEX IF NOT EXISTS idx_stations_city_norm ON stations(city_norm);
                        CREATE INDEX IF NOT EXISTS idx_stations_added_at ON stations(added_at_utc DESC);
                        CREATE INDEX IF NOT EXISTS idx_stations_source ON stations(source);
                        """;
                    idxCmd.ExecuteNonQuery();
                }

                TrySeedOrUpgradeFromBundledDatabase(conn);
                BackfillMissingCategories(conn);
                BackfillNormalizedSearchFields(conn);
                EnsureFts5IndexAndTriggers(conn);
                PurgeExpiredDeletedFavoritesInternal(conn, retentionDays: 30);
                InvalidateReadCaches();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private void TryCopyBundledDatabaseForFreshInstall()
    {
        var bundledPath = _paths.BundledDatabaseFilePath;
        if (string.IsNullOrWhiteSpace(bundledPath) || !System.IO.File.Exists(bundledPath))
            return;

        try
        {
            var targetPath = _paths.DatabaseFilePath;
            if (System.IO.File.Exists(targetPath) && new System.IO.FileInfo(targetPath).Length > 0)
                return;

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(targetPath)!);
            System.IO.File.Copy(bundledPath, targetPath, overwrite: true);
            _log.Info($"Initialized local database from bundled catalog: {bundledPath}");
        }
        catch (Exception ex)
        {
            _log.Warn("Could not copy bundled database for fresh install; falling back to SQLite initialization.", ex);
        }
    }

    private void TrySeedOrUpgradeFromBundledDatabase(SqliteConnection conn)
    {
        var bundledPath = _paths.BundledDatabaseFilePath;
        if (string.IsNullOrWhiteSpace(bundledPath) || !System.IO.File.Exists(bundledPath))
            return;

        try
        {
            if (string.Equals(
                    System.IO.Path.GetFullPath(bundledPath),
                    System.IO.Path.GetFullPath(_paths.DatabaseFilePath),
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // Read bundled database version from the shipped seed database
            string bundledVersion;
            string bundledSyncUtc;
            using (var srcConn = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = bundledPath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString()))
            {
                srcConn.Open();
                using var verCmd = srcConn.CreateCommand();
                verCmd.CommandText = """
                    SELECT
                        COALESCE((SELECT value FROM app_metadata WHERE key = 'bundled_db_version'), ''),
                        COALESCE((SELECT value FROM app_metadata WHERE key = 'last_sync_utc'), '');
                    """;
                using var r = verCmd.ExecuteReader();
                if (!r.Read()) return;
                bundledVersion = r.GetString(0).Trim();
                bundledSyncUtc = r.GetString(1).Trim();
            }

            if (string.IsNullOrWhiteSpace(bundledVersion))
                bundledVersion = LicenseContentProvider.AppVersion;

            int currentStationCount;
            string currentBundledVersion;
            using (var curCmd = conn.CreateCommand())
            {
                curCmd.CommandText = """
                    SELECT
                        (SELECT COUNT(*) FROM stations),
                        COALESCE((SELECT value FROM app_metadata WHERE key = 'bundled_db_version'), '');
                    """;
                using var r = curCmd.ExecuteReader();
                r.Read();
                currentStationCount = r.GetInt32(0);
                currentBundledVersion = r.GetString(1).Trim();
            }

            var needsSeed = currentStationCount == 0;
            var needsUpgrade = !needsSeed &&
                               (string.IsNullOrWhiteSpace(currentBundledVersion) ||
                                UpdateService.IsNewerVersion(currentBundledVersion, bundledVersion));

            if (!needsSeed && !needsUpgrade)
                return;

            using (var attach = conn.CreateCommand())
            {
                attach.CommandText = "ATTACH DATABASE $bundledPath AS bundled_db;";
                attach.Parameters.AddWithValue("$bundledPath", bundledPath);
                attach.ExecuteNonQuery();
            }

            try
            {
                using var tx = conn.BeginTransaction();

                if (needsUpgrade)
                {
                    // Replace obsolete non-custom records while strictly preserving ALL custom stations, favorites, and history
                    using var del = conn.CreateCommand();
                    del.Transaction = tx;
                    del.CommandText = """
                        DELETE FROM stations
                        WHERE is_custom = 0
                          AND station_uuid NOT IN (SELECT station_uuid FROM favorites);
                        """;
                    del.ExecuteNonQuery();
                }

                // Check if bundled_db has 3.8.1 extended columns so older test DBs still upgrade cleanly
                var bundledHasV381Cols = false;
                using (var colChk = conn.CreateCommand())
                {
                    colChk.Transaction = tx;
                    colChk.CommandText = "PRAGMA bundled_db.table_info(stations);";
                    using var colReader = colChk.ExecuteReader();
                    while (colReader.Read())
                    {
                        if (colReader.GetString(1).Equals("backup_url_1", StringComparison.OrdinalIgnoreCase))
                        {
                            bundledHasV381Cols = true;
                            break;
                        }
                    }
                }

                using (var ins = conn.CreateCommand())
                {
                    ins.Transaction = tx;
                    ins.CommandText = bundledHasV381Cols
                        ? """
                            INSERT INTO stations (
                                station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                                tags, country, country_code, continent, state, city, language,
                                codec, bitrate, votes, click_count, click_trend, last_check_ok,
                                last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                                source, added_at_utc, name_norm, city_norm, tags_norm, language_norm,
                                backup_url_1, backup_url_2, sample_rate, channels,
                                last_checked_utc, health_status, stream_health_category
                            )
                            SELECT
                                station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                                tags, country, country_code, continent, state, city, language,
                                codec, bitrate, votes, click_count, click_trend, last_check_ok,
                                last_change_time, is_hls, 0, sync_token, search_blob, categories,
                                source, added_at_utc, name_norm, city_norm, tags_norm, language_norm,
                                COALESCE(backup_url_1, ''), COALESCE(backup_url_2, ''),
                                COALESCE(sample_rate, 0), COALESCE(channels, 0),
                                COALESCE(last_checked_utc, ''), COALESCE(health_status, 'working'),
                                COALESCE(stream_health_category, '')
                            FROM bundled_db.stations
                            WHERE is_custom = 0
                            ON CONFLICT(station_uuid) DO UPDATE SET
                                name = excluded.name,
                                name_lower = excluded.name_lower,
                                url = excluded.url,
                                url_resolved = excluded.url_resolved,
                                homepage = excluded.homepage,
                                favicon = excluded.favicon,
                                tags = excluded.tags,
                                country = excluded.country,
                                country_code = excluded.country_code,
                                continent = excluded.continent,
                                state = excluded.state,
                                city = excluded.city,
                                language = excluded.language,
                                codec = excluded.codec,
                                bitrate = excluded.bitrate,
                                votes = excluded.votes,
                                click_count = excluded.click_count,
                                click_trend = excluded.click_trend,
                                last_check_ok = excluded.last_check_ok,
                                last_change_time = excluded.last_change_time,
                                is_hls = excluded.is_hls,
                                sync_token = excluded.sync_token,
                                search_blob = excluded.search_blob,
                                categories = excluded.categories,
                                source = excluded.source,
                                added_at_utc = excluded.added_at_utc,
                                name_norm = excluded.name_norm,
                                city_norm = excluded.city_norm,
                                tags_norm = excluded.tags_norm,
                                language_norm = excluded.language_norm,
                                backup_url_1 = excluded.backup_url_1,
                                backup_url_2 = excluded.backup_url_2,
                                sample_rate = excluded.sample_rate,
                                channels = excluded.channels,
                                last_checked_utc = excluded.last_checked_utc,
                                health_status = excluded.health_status,
                                stream_health_category = excluded.stream_health_category
                            WHERE stations.is_custom = 0;
                            """
                        : """
                            INSERT INTO stations (
                                station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                                tags, country, country_code, continent, state, city, language,
                                codec, bitrate, votes, click_count, click_trend, last_check_ok,
                                last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                                source, added_at_utc, name_norm, city_norm, tags_norm, language_norm
                            )
                            SELECT
                                station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                                tags, country, country_code, continent, state, city, language,
                                codec, bitrate, votes, click_count, click_trend, last_check_ok,
                                last_change_time, is_hls, 0, sync_token, search_blob, categories,
                                source, added_at_utc, name_norm, city_norm, tags_norm, language_norm
                            FROM bundled_db.stations
                            WHERE is_custom = 0
                            ON CONFLICT(station_uuid) DO UPDATE SET
                                name = excluded.name,
                                name_lower = excluded.name_lower,
                                url = excluded.url,
                                url_resolved = excluded.url_resolved,
                                homepage = excluded.homepage,
                                favicon = excluded.favicon,
                                tags = excluded.tags,
                                country = excluded.country,
                                country_code = excluded.country_code,
                                continent = excluded.continent,
                                state = excluded.state,
                                city = excluded.city,
                                language = excluded.language,
                                codec = excluded.codec,
                                bitrate = excluded.bitrate,
                                votes = excluded.votes,
                                click_count = excluded.click_count,
                                click_trend = excluded.click_trend,
                                last_check_ok = excluded.last_check_ok,
                                last_change_time = excluded.last_change_time,
                                is_hls = excluded.is_hls,
                                sync_token = excluded.sync_token,
                                search_blob = excluded.search_blob,
                                categories = excluded.categories,
                                source = excluded.source,
                                added_at_utc = excluded.added_at_utc,
                                name_norm = excluded.name_norm,
                                city_norm = excluded.city_norm,
                                tags_norm = excluded.tags_norm,
                                language_norm = excluded.language_norm
                            WHERE stations.is_custom = 0;
                            """;
                    ins.ExecuteNonQuery();
                }

                using (var meta = conn.CreateCommand())
                {
                    meta.Transaction = tx;
                    meta.CommandText = """
                        INSERT INTO app_metadata (key, value) VALUES ('bundled_db_version', $ver)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        INSERT INTO app_metadata (key, value) VALUES ('last_sync_utc', $utc)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        """;
                    meta.Parameters.AddWithValue("$ver", bundledVersion);
                    meta.Parameters.AddWithValue("$utc", string.IsNullOrWhiteSpace(bundledSyncUtc) ? DateTime.UtcNow.ToString("O") : bundledSyncUtc);
                    meta.ExecuteNonQuery();
                }

                tx.Commit();
                _log.Info($"Applied bundled radio catalog v{bundledVersion} (mode={(needsSeed ? "seed" : "upgrade")}).");
            }
            finally
            {
                using var detach = conn.CreateCommand();
                detach.CommandText = "DETACH DATABASE bundled_db;";
                try { detach.ExecuteNonQuery(); } catch { }
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Could not seed/upgrade from bundled database.", ex);
        }
    }

    private static void EnsureColumnExists(SqliteConnection conn, string tableName, string columnName, string columnDef)
    {
        using var check = conn.CreateCommand();
        check.CommandText = $"PRAGMA table_info({tableName});";
        var found = false;
        using (var reader = check.ExecuteReader())
        {
            while (reader.Read())
            {
                if (reader.GetString(1).Equals(columnName, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
        }

        if (!found)
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDef};";
            alter.ExecuteNonQuery();
        }
    }

    private static void BackfillMissingCategories(SqliteConnection conn)
    {
        var pending = new List<(string Uuid, string Name, string Tags, string City, string CountryCode)>();
        using (var sel = conn.CreateCommand())
        {
            sel.CommandText = "SELECT station_uuid, name, tags, city, country_code FROM stations WHERE categories = '';";
            using var reader = sel.ExecuteReader();
            while (reader.Read())
            {
                pending.Add((
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4)));
            }
        }

        if (pending.Count == 0) return;

        using var tx = conn.BeginTransaction();
        using var upd = conn.CreateCommand();
        upd.Transaction = tx;
        upd.CommandText = "UPDATE stations SET categories = $cats WHERE station_uuid = $uuid;";
        var pCats = upd.Parameters.Add("$cats", SqliteType.Text);
        var pUuid = upd.Parameters.Add("$uuid", SqliteType.Text);
        foreach (var row in pending)
        {
            pCats.Value = StationCategoryClassifier.Classify(row.Name, row.Tags, row.City, row.CountryCode);
            pUuid.Value = row.Uuid;
            upd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private static void BackfillNormalizedSearchFields(SqliteConnection conn)
    {
        var pending = new List<(string Uuid, string Name, string CountryCode, string Country, string City, string State, string Continent, string Tags, string Language, string Codec)>();
        using (var sel = conn.CreateCommand())
        {
            sel.CommandText = """
                SELECT station_uuid, name, country_code, country, city, state, continent, tags, language, codec
                FROM stations
                WHERE (name <> '' AND name_norm = '')
                   OR (city <> '' AND city_norm = '')
                   OR (country <> '' AND country_norm = '')
                   OR (name <> '' AND search_blob = '');
                """;
            using var reader = sel.ExecuteReader();
            while (reader.Read())
            {
                pending.Add((
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.GetString(6),
                    reader.GetString(7),
                    reader.GetString(8),
                    reader.GetString(9)));
            }
        }

        if (pending.Count == 0) return;

        using var tx = conn.BeginTransaction();
        using var upd = conn.CreateCommand();
        upd.Transaction = tx;
        upd.CommandText = """
            UPDATE stations
            SET name_norm = $nn,
                country_norm = $ctrn,
                city_norm = $cn,
                tags_norm = $tn,
                language_norm = $ln,
                search_blob = $blob
            WHERE station_uuid = $uuid;
            """;
        var pNn = upd.Parameters.Add("$nn", SqliteType.Text);
        var pCtrn = upd.Parameters.Add("$ctrn", SqliteType.Text);
        var pCn = upd.Parameters.Add("$cn", SqliteType.Text);
        var pTn = upd.Parameters.Add("$tn", SqliteType.Text);
        var pLn = upd.Parameters.Add("$ln", SqliteType.Text);
        var pBlob = upd.Parameters.Add("$blob", SqliteType.Text);
        var pUuid = upd.Parameters.Add("$uuid", SqliteType.Text);

        foreach (var row in pending)
        {
            pNn.Value = CountryLocalizationService.NormalizeSearchFieldText(row.Name);
            pCtrn.Value = CountryLocalizationService.NormalizeSearchFieldText(row.Country);
            pCn.Value = CountryLocalizationService.NormalizeSearchFieldText(row.City);
            pTn.Value = CountryLocalizationService.NormalizeSearchFieldText(row.Tags);
            pLn.Value = CountryLocalizationService.NormalizeSearchFieldText(row.Language);
            pBlob.Value = CountryLocalizationService.BuildSearchBlob(
                row.Name, row.CountryCode, row.Country, row.City, row.State, row.Continent, row.Tags, row.Language, row.Codec);
            pUuid.Value = row.Uuid;
            upd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private static void EnsureFts5IndexAndTriggers(SqliteConnection conn)
    {
        try
        {
            string? ftsSql = null;
            using (var chk = conn.CreateCommand())
            {
                chk.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'stations_fts';";
                ftsSql = chk.ExecuteScalar() as string;
            }

            var needsRecreate = string.IsNullOrWhiteSpace(ftsSql) ||
                                !ftsSql.Contains("country_norm", StringComparison.OrdinalIgnoreCase) ||
                                !ftsSql.Contains("search_blob", StringComparison.OrdinalIgnoreCase);

            if (needsRecreate)
            {
                using var createCmd = conn.CreateCommand();
                createCmd.CommandText = """
                    DROP TRIGGER IF EXISTS stations_ai;
                    DROP TRIGGER IF EXISTS stations_ad;
                    DROP TRIGGER IF EXISTS stations_au;
                    DROP TABLE IF EXISTS stations_fts;
                    CREATE VIRTUAL TABLE stations_fts USING fts5(
                        name_norm,
                        country_norm,
                        city_norm,
                        tags_norm,
                        language_norm,
                        search_blob,
                        content='stations',
                        content_rowid='rowid',
                        tokenize='unicode61 remove_diacritics 2'
                    );
                    INSERT INTO stations_fts(stations_fts) VALUES('rebuild');
                    """;
                createCmd.ExecuteNonQuery();
            }
            else
            {
                using var cntCmd = conn.CreateCommand();
                cntCmd.CommandText = """
                    SELECT
                        (SELECT COUNT(*) FROM stations),
                        (SELECT COUNT(*) FROM stations_fts);
                    """;
                using var r = cntCmd.ExecuteReader();
                if (r.Read() && r.GetInt32(0) != r.GetInt32(1))
                {
                    r.Close();
                    using var rebuild = conn.CreateCommand();
                    rebuild.CommandText = "INSERT INTO stations_fts(stations_fts) VALUES('rebuild');";
                    rebuild.ExecuteNonQuery();
                }
            }

            using var trigCmd = conn.CreateCommand();
            trigCmd.CommandText = """
                CREATE TRIGGER IF NOT EXISTS stations_ai AFTER INSERT ON stations BEGIN
                    INSERT INTO stations_fts(rowid, name_norm, country_norm, city_norm, tags_norm, language_norm, search_blob)
                    VALUES (new.rowid, new.name_norm, new.country_norm, new.city_norm, new.tags_norm, new.language_norm, new.search_blob);
                END;
                CREATE TRIGGER IF NOT EXISTS stations_ad AFTER DELETE ON stations BEGIN
                    INSERT INTO stations_fts(stations_fts, rowid, name_norm, country_norm, city_norm, tags_norm, language_norm, search_blob)
                    VALUES ('delete', old.rowid, old.name_norm, old.country_norm, old.city_norm, old.tags_norm, old.language_norm, old.search_blob);
                END;
                CREATE TRIGGER IF NOT EXISTS stations_au AFTER UPDATE OF name_norm, country_norm, city_norm, tags_norm, language_norm, search_blob ON stations BEGIN
                    INSERT INTO stations_fts(stations_fts, rowid, name_norm, country_norm, city_norm, tags_norm, language_norm, search_blob)
                    VALUES ('delete', old.rowid, old.name_norm, old.country_norm, old.city_norm, old.tags_norm, old.language_norm, old.search_blob);
                    INSERT INTO stations_fts(rowid, name_norm, country_norm, city_norm, tags_norm, language_norm, search_blob)
                    VALUES (new.rowid, new.name_norm, new.country_norm, new.city_norm, new.tags_norm, new.language_norm, new.search_blob);
                END;
                """;
            trigCmd.ExecuteNonQuery();
        }
        catch
        {
            // FTS5 is optional acceleration; LIKE fallback works seamlessly if unavailable
        }
    }

    private static readonly Dictionary<string, string[]> LanguageSearchAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["srpski"] = ["serbian", "srpski"],
        ["hrvatski"] = ["croatian", "hrvatski"],
        ["bosanski"] = ["bosnian", "bosanski"],
        ["crnogorski"] = ["montenegrin", "serbian", "crnogorski"],
        ["slovenacki"] = ["slovenian", "slovene", "slovenacki"],
        ["slovenski"] = ["slovenian", "slovene"],
        ["slovenscina"] = ["slovenian", "slovene"],
        ["makedonski"] = ["macedonian", "makedonski"],
        ["albanski"] = ["albanian", "albanski"],
        ["bugarski"] = ["bulgarian", "bugarski"],
        ["rumunski"] = ["romanian", "rumunski"],
        ["grcki"] = ["greek", "grcki"],
        ["madjarski"] = ["hungarian", "madjarski"],
        ["turski"] = ["turkish", "turski"],
        ["engleski"] = ["english", "engleski"],
        ["nemacki"] = ["german", "deutsch", "nemacki"],
        ["njemacki"] = ["german", "deutsch"],
        ["francuski"] = ["french", "francais", "francuski"],
        ["spanski"] = ["spanish", "espanol", "spanski"],
        ["italijanski"] = ["italian", "italiano", "italijanski"],
        ["ruski"] = ["russian", "ruski"],
        ["poljski"] = ["polish", "poljski"],
        ["portugalski"] = ["portuguese", "portugalski"],
        ["arapski"] = ["arabic", "arapski"],
        ["kineski"] = ["chinese", "mandarin", "kineski"],
        ["japanski"] = ["japanese", "japanski"]
    };

    private static IReadOnlyList<string> ExpandLanguageSearchTerms(string normalizedTerm)
    {
        if (string.IsNullOrWhiteSpace(normalizedTerm)) return [];
        if (LanguageSearchAliases.TryGetValue(normalizedTerm, out var aliases))
            return aliases;
        return [normalizedTerm];
    }

    /// <summary>
    /// Generates bounded diacritic/digraph search variants so typing plain 'd' matches 'đ'/'dj'
    /// (e.g. "dorde" -> "djordje", "indija" -> "indjija", "arandelovac" -> "arandjelovac") and vice versa.
    /// </summary>
    public static IReadOnlyList<string> ExpandDiacriticSearchVariants(string normalizedTerm)
    {
        if (string.IsNullOrWhiteSpace(normalizedTerm)) return [];
        var variants = new List<string>(4) { normalizedTerm };

        // dj -> d (for records indexed with plain 'd' when user typed 'đ' or 'dj')
        if (normalizedTerm.Contains("dj", StringComparison.Ordinal))
        {
            var withoutJ = normalizedTerm.Replace("dj", "d", StringComparison.Ordinal);
            if (!variants.Contains(withoutJ))
                variants.Add(withoutJ);
        }

        // d -> dj (for records indexed with 'đ' -> 'dj' when user typed plain 'd' on English keyboard)
        var dIdx = normalizedTerm.IndexOf('d');
        if (dIdx >= 0 && variants.Count < 4)
        {
            var allExpanded = new System.Text.StringBuilder(normalizedTerm.Length + 4);
            var replacedAny = false;
            for (var i = 0; i < normalizedTerm.Length; i++)
            {
                var ch = normalizedTerm[i];
                allExpanded.Append(ch);
                if (ch == 'd' && (i + 1 >= normalizedTerm.Length || normalizedTerm[i + 1] != 'j'))
                {
                    // Expand 'd' before vowels (a,e,i,o,u) or end-of-word, matching Serbian đ positions
                    if (i + 1 < normalizedTerm.Length && "aeiou".IndexOf(normalizedTerm[i + 1]) >= 0)
                    {
                        allExpanded.Append('j');
                        replacedAny = true;
                    }
                }
            }
            if (replacedAny)
            {
                var expandedStr = allExpanded.ToString();
                if (!variants.Contains(expandedStr))
                    variants.Add(expandedStr);
            }

            // Also expand just the first 'd' before a vowel if there are multiple 'd's (e.g. "madarska" -> "madjarska", "dorde")
            if (variants.Count < 4)
            {
                for (var i = 0; i + 1 < normalizedTerm.Length; i++)
                {
                    if (normalizedTerm[i] == 'd' && normalizedTerm[i + 1] != 'j' && "aeiou".IndexOf(normalizedTerm[i + 1]) >= 0)
                    {
                        var single = normalizedTerm.Insert(i + 1, "j");
                        if (!variants.Contains(single))
                            variants.Add(single);
                        break;
                    }
                }
            }
        }

        return variants;
    }

    private static string? TryBuildFts5Query(SearchField field, string[] normalizedTerms)
    {
        if (normalizedTerms.Length == 0) return null;
        string? columnPrefix = field switch
        {
            SearchField.Name => "name_norm:",
            SearchField.Country => "country_norm:",
            SearchField.City => "city_norm:",
            SearchField.Genre => "tags_norm:",
            SearchField.Language => "language_norm:",
            SearchField.All => "search_blob:",
            _ => null
        };
        if (columnPrefix is null) return null;

        var parts = new List<string>(normalizedTerms.Length);
        foreach (var raw in normalizedTerms)
        {
            var clean = new string(raw.Where(char.IsLetterOrDigit).ToArray());
            if (clean.Length < 2) return null;
            if (field == SearchField.Language)
            {
                var expanded = ExpandLanguageSearchTerms(clean);
                if (expanded.Count > 1)
                {
                    parts.Add("(" + string.Join(" OR ", expanded.Select(a => $"{columnPrefix}\"{a}\"*")) + ")");
                    continue;
                }
            }
            var variants = ExpandDiacriticSearchVariants(clean);
            if (variants.Count > 1)
            {
                parts.Add("(" + string.Join(" OR ", variants.Select(v => $"{columnPrefix}\"{v}\"*")) + ")");
            }
            else
            {
                parts.Add($"{columnPrefix}\"{clean}\"*");
            }
        }
        return parts.Count > 0 ? string.Join(" AND ", parts) : null;
    }

    public async Task<DatabaseStats> GetStatsAsync(CancellationToken ct = default)
    {
        var cached = _statsCache;
        if (cached is not null)
        {
            return new DatabaseStats
            {
                TotalStations = cached.TotalStations,
                TotalCountries = cached.TotalCountries,
                TotalCities = cached.TotalCities,
                TotalLanguages = cached.TotalLanguages,
                TotalFavorites = cached.TotalFavorites,
                TotalCustomStations = cached.TotalCustomStations,
                LastSyncUtc = cached.LastSyncUtc
            };
        }

        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            var stats = new DatabaseStats();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = """
                    SELECT
                        (SELECT COUNT(*) FROM stations),
                        (SELECT COUNT(DISTINCT country) FROM stations WHERE country <> ''),
                        (SELECT COUNT(DISTINCT city) FROM stations WHERE city <> ''),
                        (SELECT COUNT(DISTINCT language) FROM stations WHERE language <> ''),
                        (SELECT COUNT(*) FROM favorites),
                        (SELECT COUNT(*) FROM stations WHERE is_custom = 1),
                        (SELECT value FROM app_metadata WHERE key = 'last_sync_utc');
                    """;
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    stats.TotalStations = reader.GetInt32(0);
                    stats.TotalCountries = reader.GetInt32(1);
                    stats.TotalCities = reader.GetInt32(2);
                    stats.TotalLanguages = reader.GetInt32(3);
                    stats.TotalFavorites = reader.GetInt32(4);
                    stats.TotalCustomStations = reader.GetInt32(5);
                    if (!reader.IsDBNull(6) && DateTime.TryParse(reader.GetString(6), null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
                    {
                        stats.LastSyncUtc = dt;
                    }
                }
            }

            _statsCache = stats;
            return stats;
        }, ct);
    }

    public async Task<(int InsertedOrUpdated, int Removed)> SyncRadioBrowserStationsAsync(
        IReadOnlyList<RadioStation> incomingStations,
        CancellationToken ct = default)
    {
        var syncToken = Guid.NewGuid().ToString("N");
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();

                var nowUtc = DateTime.UtcNow.ToString("O");
                var existingUrlToUuid = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                using (var urlCmd = conn.CreateCommand())
                {
                    urlCmd.Transaction = tx;
                    urlCmd.CommandText = "SELECT station_uuid, url, url_resolved FROM stations;";
                    using var r = urlCmd.ExecuteReader();
                    while (r.Read())
                    {
                        var u = r.GetString(0);
                        var eff = !string.IsNullOrWhiteSpace(r.GetString(2)) ? r.GetString(2) : r.GetString(1);
                        var k = RadioBrowserApiService.NormalizeStreamUrlKey(eff);
                        if (!string.IsNullOrEmpty(k)) existingUrlToUuid.TryAdd(k, u);
                    }
                }

                using var upsert = conn.CreateCommand();
                upsert.Transaction = tx;
                upsert.CommandText = """
                    INSERT INTO stations (
                        station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                        tags, country, country_code, continent, state, city, language,
                        codec, bitrate, votes, click_count, click_trend, last_check_ok,
                        last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                        source, added_at_utc, name_norm, city_norm, tags_norm, language_norm
                    ) VALUES (
                        $uuid, $name, $nameLower, $url, $urlResolved, $homepage, $favicon,
                        $tags, $country, $countryCode, $continent, $state, $city, $language,
                        $codec, $bitrate, $votes, $clickCount, $clickTrend, $lastCheckOk,
                        $lastChangeTime, $isHls, 0, $syncToken, $searchBlob, $categories,
                        $source, $addedAt, $nameNorm, $cityNorm, $tagsNorm, $langNorm
                    )
                    ON CONFLICT(station_uuid) DO UPDATE SET
                        name = excluded.name,
                        name_lower = excluded.name_lower,
                        url = excluded.url,
                        url_resolved = excluded.url_resolved,
                        homepage = excluded.homepage,
                        favicon = excluded.favicon,
                        tags = excluded.tags,
                        country = excluded.country,
                        country_code = excluded.country_code,
                        continent = excluded.continent,
                        state = excluded.state,
                        city = excluded.city,
                        language = excluded.language,
                        codec = excluded.codec,
                        bitrate = excluded.bitrate,
                        votes = excluded.votes,
                        click_count = excluded.click_count,
                        click_trend = excluded.click_trend,
                        last_check_ok = excluded.last_check_ok,
                        last_change_time = excluded.last_change_time,
                        is_hls = excluded.is_hls,
                        sync_token = excluded.sync_token,
                        search_blob = excluded.search_blob,
                        categories = excluded.categories,
                        name_norm = excluded.name_norm,
                        city_norm = excluded.city_norm,
                        tags_norm = excluded.tags_norm,
                        language_norm = excluded.language_norm
                    WHERE stations.is_custom = 0;
                    """;

                var pUuid = upsert.Parameters.Add("$uuid", SqliteType.Text);
                var pName = upsert.Parameters.Add("$name", SqliteType.Text);
                var pNameLower = upsert.Parameters.Add("$nameLower", SqliteType.Text);
                var pUrl = upsert.Parameters.Add("$url", SqliteType.Text);
                var pUrlResolved = upsert.Parameters.Add("$urlResolved", SqliteType.Text);
                var pHomepage = upsert.Parameters.Add("$homepage", SqliteType.Text);
                var pFavicon = upsert.Parameters.Add("$favicon", SqliteType.Text);
                var pTags = upsert.Parameters.Add("$tags", SqliteType.Text);
                var pCountry = upsert.Parameters.Add("$country", SqliteType.Text);
                var pCountryCode = upsert.Parameters.Add("$countryCode", SqliteType.Text);
                var pContinent = upsert.Parameters.Add("$continent", SqliteType.Text);
                var pState = upsert.Parameters.Add("$state", SqliteType.Text);
                var pCity = upsert.Parameters.Add("$city", SqliteType.Text);
                var pLanguage = upsert.Parameters.Add("$language", SqliteType.Text);
                var pCodec = upsert.Parameters.Add("$codec", SqliteType.Text);
                var pBitrate = upsert.Parameters.Add("$bitrate", SqliteType.Integer);
                var pVotes = upsert.Parameters.Add("$votes", SqliteType.Integer);
                var pClickCount = upsert.Parameters.Add("$clickCount", SqliteType.Integer);
                var pClickTrend = upsert.Parameters.Add("$clickTrend", SqliteType.Integer);
                var pLastCheckOk = upsert.Parameters.Add("$lastCheckOk", SqliteType.Integer);
                var pLastChangeTime = upsert.Parameters.Add("$lastChangeTime", SqliteType.Text);
                var pIsHls = upsert.Parameters.Add("$isHls", SqliteType.Integer);
                var pSyncToken = upsert.Parameters.Add("$syncToken", SqliteType.Text);
                var pSearchBlob = upsert.Parameters.Add("$searchBlob", SqliteType.Text);
                var pCategories = upsert.Parameters.Add("$categories", SqliteType.Text);
                var pSource = upsert.Parameters.Add("$source", SqliteType.Text);
                var pAddedAt = upsert.Parameters.Add("$addedAt", SqliteType.Text);
                var pNameNorm = upsert.Parameters.Add("$nameNorm", SqliteType.Text);
                var pCityNorm = upsert.Parameters.Add("$cityNorm", SqliteType.Text);
                var pTagsNorm = upsert.Parameters.Add("$tagsNorm", SqliteType.Text);
                var pLangNorm = upsert.Parameters.Add("$langNorm", SqliteType.Text);

                var processed = 0;
                foreach (var s in incomingStations)
                {
                    ct.ThrowIfCancellationRequested();
                    var effUrl = !string.IsNullOrWhiteSpace(s.UrlResolved) ? s.UrlResolved : s.Url;
                    var normUrlKey = RadioBrowserApiService.NormalizeStreamUrlKey(effUrl);
                    if (!string.IsNullOrEmpty(normUrlKey) &&
                        existingUrlToUuid.TryGetValue(normUrlKey, out var ownerUuid) &&
                        !ownerUuid.Equals(s.StationUuid, StringComparison.OrdinalIgnoreCase))
                    {
                        continue; // Prevent re-adding duplicate stream under a different UUID
                    }

                    var cc = CountryLocalizationService.NormalizeCountryCode(s.CountryCode, s.Country);
                    pUuid.Value = s.StationUuid;
                    pName.Value = s.Name;
                    pNameLower.Value = s.Name.ToLowerInvariant();
                    pUrl.Value = s.Url;
                    pUrlResolved.Value = s.UrlResolved;
                    pHomepage.Value = s.Homepage;
                    pFavicon.Value = s.Favicon;
                    pTags.Value = s.Tags;
                    pCountry.Value = s.Country;
                    pCountryCode.Value = cc;
                    pContinent.Value = s.Continent;
                    pState.Value = s.State;
                    pCity.Value = s.City;
                    pLanguage.Value = s.Language;
                    pCodec.Value = s.Codec;
                    pBitrate.Value = s.Bitrate;
                    pVotes.Value = s.Votes;
                    pClickCount.Value = s.ClickCount;
                    pClickTrend.Value = s.ClickTrend;
                    pLastCheckOk.Value = s.LastCheckOk ? 1 : 0;
                    pLastChangeTime.Value = s.LastChangeTime;
                    pIsHls.Value = s.IsHls ? 1 : 0;
                    pSyncToken.Value = syncToken;
                    pSearchBlob.Value = CountryLocalizationService.BuildSearchBlob(
                        s.Name, cc, s.Country, s.City, s.State, s.Continent, s.Tags, s.Language, s.Codec);
                    pCategories.Value = string.IsNullOrWhiteSpace(s.Categories)
                        ? StationCategoryClassifier.Classify(s.Name, s.Tags, s.City, cc)
                        : s.Categories;
                    pSource.Value = string.IsNullOrWhiteSpace(s.Source) ? "radio-browser.info" : s.Source;
                    pAddedAt.Value = string.IsNullOrWhiteSpace(s.AddedAtUtc) ? nowUtc : s.AddedAtUtc;
                    pNameNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Name);
                    pCityNorm.Value = CountryLocalizationService.NormalizeSearchFieldText($"{s.City} {s.State}");
                    pTagsNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Tags);
                    pLangNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Language);
                    upsert.ExecuteNonQuery();
                    if (!string.IsNullOrEmpty(normUrlKey)) existingUrlToUuid[normUrlKey] = s.StationUuid;
                    processed++;
                }

                // Remove obsolete Radio Browser records not present in this full sync (NEVER deletes custom stations, multi-source stations, or favorites!)
                var removed = 0;
                if (incomingStations.Count > 0)
                {
                    using var cleanup = conn.CreateCommand();
                    cleanup.Transaction = tx;
                    cleanup.CommandText = "DELETE FROM stations WHERE is_custom = 0 AND source = 'radio-browser.info' AND sync_token <> $syncToken AND station_uuid NOT IN (SELECT station_uuid FROM favorites);";
                    cleanup.Parameters.AddWithValue("$syncToken", syncToken);
                    removed = cleanup.ExecuteNonQuery();
                }

                using (var meta = conn.CreateCommand())
                {
                    meta.Transaction = tx;
                    meta.CommandText = """
                        INSERT INTO app_metadata (key, value) VALUES ('last_sync_utc', $utc)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        """;
                    meta.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
                    meta.ExecuteNonQuery();
                }

                tx.Commit();
                InvalidateReadCaches();
                _log.Info($"SQLite sync complete: {processed} upserted, {removed} stale removed.");
                return (processed, removed);
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<PagedResult<RadioStation>> QueryStationsAsync(StationQuery query, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            var baseWhereClauses = new List<string>();
            var baseParameters = new List<(string Name, object Value)>();

            if (query.CustomOnly)
            {
                baseWhereClauses.Add("s.is_custom = 1");
            }
            else if (query.OnlyWorking)
            {
                baseWhereClauses.Add("(s.last_check_ok = 1 OR s.is_custom = 1)");
            }

            if (!string.IsNullOrWhiteSpace(query.Category))
            {
                baseWhereClauses.Add("(',' || LOWER(s.categories) || ',') LIKE LOWER($category)");
                baseParameters.Add(("$category", $"%,{query.Category.Trim()},%"));
            }

            if (!string.IsNullOrWhiteSpace(query.Continent))
            {
                baseWhereClauses.Add("s.continent = $continent");
                baseParameters.Add(("$continent", query.Continent.Trim()));
            }

            if (query.CountryCodes is { Count: > 0 })
            {
                var codeParams = new List<string>(query.CountryCodes.Count);
                for (var ci = 0; ci < query.CountryCodes.Count; ci++)
                {
                    var p = $"$ccGroup{ci}";
                    codeParams.Add(p);
                    baseParameters.Add((p, query.CountryCodes[ci].Trim().ToUpperInvariant()));
                }
                baseWhereClauses.Add($"UPPER(s.country_code) IN ({string.Join(", ", codeParams)})");
            }
            else if (!string.IsNullOrWhiteSpace(query.CountryCode))
            {
                baseWhereClauses.Add("UPPER(s.country_code) = UPPER($countryCode)");
                baseParameters.Add(("$countryCode", query.CountryCode.Trim()));
            }
            else if (!string.IsNullOrWhiteSpace(query.Country))
            {
                var inferredCode = CountryLocalizationService.NormalizeCountryCode(null, query.Country);
                if (!string.IsNullOrEmpty(inferredCode))
                {
                    baseWhereClauses.Add("(LOWER(s.country) = LOWER($country) OR UPPER(s.country_code) = UPPER($inferredCc))");
                    baseParameters.Add(("$country", query.Country.Trim()));
                    baseParameters.Add(("$inferredCc", inferredCode));
                }
                else
                {
                    baseWhereClauses.Add("LOWER(s.country) = LOWER($country)");
                    baseParameters.Add(("$country", query.Country.Trim()));
                }
            }

            if (!string.IsNullOrWhiteSpace(query.City))
            {
                var normCityFilter = CountryLocalizationService.NormalizeSearchFieldText(query.City);
                baseWhereClauses.Add("(LOWER(s.city) = LOWER($city) OR s.city_norm = $cityNormFilter OR s.city_norm LIKE $cityNormPrefix)");
                baseParameters.Add(("$city", query.City.Trim()));
                baseParameters.Add(("$cityNormFilter", normCityFilter));
                baseParameters.Add(("$cityNormPrefix", $"{normCityFilter} %"));
            }

            if (!string.IsNullOrWhiteSpace(query.Language))
            {
                var normLangFilter = CountryLocalizationService.NormalizeSearchFieldText(query.Language);
                var langAliases = ExpandLanguageSearchTerms(normLangFilter);
                var langParts = new List<string>(langAliases.Count + 1) { "LOWER(s.language) LIKE LOWER($language)" };
                baseParameters.Add(("$language", $"%{query.Language.Trim()}%"));
                for (var li = 0; li < langAliases.Count; li++)
                {
                    var lp = $"$lf{li}";
                    langParts.Add($"s.language_norm LIKE {lp}");
                    baseParameters.Add((lp, $"%{langAliases[li]}%"));
                }
                baseWhereClauses.Add("(" + string.Join(" OR ", langParts) + ")");
            }

            if (!string.IsNullOrWhiteSpace(query.Genre))
            {
                var normGenreFilter = CountryLocalizationService.NormalizeSearchFieldText(query.Genre);
                baseWhereClauses.Add("(LOWER(s.tags) LIKE LOWER($genre) OR s.tags_norm LIKE $genreNorm)");
                baseParameters.Add(("$genre", $"%{query.Genre.Trim()}%"));
                baseParameters.Add(("$genreNorm", $"%{normGenreFilter}%"));
            }

            var hasSearch = !string.IsNullOrWhiteSpace(query.SearchText);
            var normalizedFullQuery = hasSearch ? CountryLocalizationService.NormalizeSearchFieldText(query.SearchText) : string.Empty;
            var normalizedTerms = hasSearch
                ? normalizedFullQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : [];
            var rawTerms = hasSearch
                ? query.SearchText!.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : [];

            var whereClauses = new List<string>(baseWhereClauses);
            var parameters = new List<(string Name, object Value)>(baseParameters);
            var usedFtsFastPath = false;

            void BuildLikeSearchClauses(List<string> targetWhere, List<(string Name, object Value)> targetParams)
            {
                for (var i = 0; i < rawTerms.Length; i++)
                {
                    var pRaw = $"$q{i}";
                    var pNorm = $"$qn{i}";
                    var normTerm = CountryLocalizationService.NormalizeSearchFieldText(rawTerms[i]);
                    if (string.IsNullOrEmpty(normTerm))
                        normTerm = CountryLocalizationService.NormalizeSearchText(rawTerms[i]);
                    var diacriticVariants = ExpandDiacriticSearchVariants(normTerm);
                    var matchingCodes = CountryLocalizationService.FindMatchingCountryCodes(rawTerms[i]);

                    var subClauses = new List<string>();
                    switch (query.SearchField)
                    {
                        case SearchField.Name:
                            subClauses.Add($"s.name_lower LIKE {pRaw}");
                            subClauses.Add($"s.name_norm LIKE {pNorm}");
                            for (var vIdx = 1; vIdx < diacriticVariants.Count; vIdx++)
                            {
                                var vp = $"$qv{i}_{vIdx}";
                                subClauses.Add($"s.name_norm LIKE {vp}");
                                targetParams.Add((vp, $"%{diacriticVariants[vIdx]}%"));
                            }
                            break;
                        case SearchField.Country:
                            subClauses.Add($"LOWER(s.country) LIKE {pRaw}");
                            subClauses.Add($"LOWER(s.country) LIKE {pNorm}");
                            subClauses.Add($"s.country_norm LIKE {pNorm}");
                            if (matchingCodes.Count > 0)
                            {
                                var codeParams = new List<string>(matchingCodes.Count);
                                for (var cIdx = 0; cIdx < matchingCodes.Count; cIdx++)
                                {
                                    var cp = $"$cc{i}_{cIdx}";
                                    codeParams.Add(cp);
                                    targetParams.Add((cp, matchingCodes[cIdx]));
                                }
                                subClauses.Add($"UPPER(s.country_code) IN ({string.Join(", ", codeParams)})");
                            }
                            break;
                        case SearchField.City:
                            subClauses.Add($"LOWER(s.city) LIKE {pRaw}");
                            subClauses.Add($"s.city_norm LIKE {pNorm}");
                            subClauses.Add($"LOWER(s.state) LIKE {pRaw}");
                            for (var vIdx = 1; vIdx < diacriticVariants.Count; vIdx++)
                            {
                                var vp = $"$qv{i}_{vIdx}";
                                subClauses.Add($"s.city_norm LIKE {vp}");
                                targetParams.Add((vp, $"%{diacriticVariants[vIdx]}%"));
                            }
                            break;
                        case SearchField.Genre:
                            subClauses.Add($"LOWER(s.tags) LIKE {pRaw}");
                            subClauses.Add($"s.tags_norm LIKE {pNorm}");
                            for (var vIdx = 1; vIdx < diacriticVariants.Count; vIdx++)
                            {
                                var vp = $"$qv{i}_{vIdx}";
                                subClauses.Add($"s.tags_norm LIKE {vp}");
                                targetParams.Add((vp, $"%{diacriticVariants[vIdx]}%"));
                            }
                            break;
                        case SearchField.Language:
                            subClauses.Add($"LOWER(s.language) LIKE {pRaw}");
                            var aliases = ExpandLanguageSearchTerms(normTerm);
                            for (var aIdx = 0; aIdx < aliases.Count; aIdx++)
                            {
                                var ap = $"$la{i}_{aIdx}";
                                subClauses.Add($"s.language_norm LIKE {ap}");
                                targetParams.Add((ap, $"%{aliases[aIdx]}%"));
                            }
                            break;
                        default:
                            subClauses.Add($"s.search_blob LIKE {pNorm}");
                            subClauses.Add($"s.name_norm LIKE {pNorm}");
                            subClauses.Add($"s.city_norm LIKE {pNorm}");
                            subClauses.Add($"s.country_norm LIKE {pNorm}");
                            subClauses.Add($"s.name_lower LIKE {pRaw}");
                            for (var vIdx = 1; vIdx < diacriticVariants.Count; vIdx++)
                            {
                                var vp = $"$qv{i}_{vIdx}";
                                subClauses.Add($"s.search_blob LIKE {vp}");
                                subClauses.Add($"s.name_norm LIKE {vp}");
                                subClauses.Add($"s.city_norm LIKE {vp}");
                                targetParams.Add((vp, $"%{diacriticVariants[vIdx]}%"));
                            }
                            if (matchingCodes.Count > 0)
                            {
                                var codeParams = new List<string>(matchingCodes.Count);
                                for (var cIdx = 0; cIdx < matchingCodes.Count; cIdx++)
                                {
                                    var cp = $"$cc{i}_{cIdx}";
                                    codeParams.Add(cp);
                                    targetParams.Add((cp, matchingCodes[cIdx]));
                                }
                                subClauses.Add($"UPPER(s.country_code) IN ({string.Join(", ", codeParams)})");
                            }
                            var langAliasesAll = ExpandLanguageSearchTerms(normTerm);
                            if (langAliasesAll.Count > 1)
                            {
                                for (var aIdx = 0; aIdx < langAliasesAll.Count; aIdx++)
                                {
                                    var ap = $"$la{i}_{aIdx}";
                                    subClauses.Add($"s.language_norm LIKE {ap}");
                                    targetParams.Add((ap, $"%{langAliasesAll[aIdx]}%"));
                                }
                            }
                            break;
                    }

                    targetWhere.Add("(" + string.Join(" OR ", subClauses) + ")");
                    targetParams.Add((pRaw, $"%{rawTerms[i].ToLowerInvariant()}%"));
                    if (query.SearchField != SearchField.Language)
                    {
                        targetParams.Add((pNorm, $"%{normTerm}%"));
                    }
                }
            }

            if (hasSearch)
            {
                var anyCountryAlias = query.SearchField == SearchField.Country ||
                                      (query.SearchField == SearchField.All &&
                                       CountryLocalizationService.FindExactMatchingCountryCodes(query.SearchText!).Count > 0);
                var ftsQuery = anyCountryAlias ? null : TryBuildFts5Query(query.SearchField, normalizedTerms);
                if (!string.IsNullOrEmpty(ftsQuery))
                {
                    var ftsWhere = new List<string>(baseWhereClauses)
                    {
                        "s.rowid IN (SELECT rowid FROM stations_fts WHERE stations_fts MATCH $ftsQuery)"
                    };
                    var ftsParams = new List<(string Name, object Value)>(baseParameters)
                    {
                        ("$ftsQuery", ftsQuery)
                    };
                    try
                    {
                        using var ftsCountCmd = conn.CreateCommand();
                        ftsCountCmd.CommandText = "SELECT COUNT(*) FROM stations s WHERE " + string.Join(" AND ", ftsWhere) + ";";
                        foreach (var (name, val) in ftsParams)
                            ftsCountCmd.Parameters.AddWithValue(name, val);
                        var ftsCount = Convert.ToInt32(ftsCountCmd.ExecuteScalar());
                        if (ftsCount > 0)
                        {
                            whereClauses = ftsWhere;
                            parameters = ftsParams;
                            usedFtsFastPath = true;
                        }
                    }
                    catch
                    {
                        // Gracefully fall back to normalized LIKE query if FTS5 table is missing
                    }
                }

                if (!usedFtsFastPath)
                {
                    BuildLikeSearchClauses(whereClauses, parameters);
                }
            }

            var whereSql = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : string.Empty;

            var orderBy = query.SortBy switch
            {
                StationSortBy.Name => "ORDER BY s.name_lower ASC",
                StationSortBy.Listeners => "ORDER BY s.click_count DESC, s.votes DESC, s.name_lower ASC",
                StationSortBy.RecentlyAdded => "ORDER BY s.added_at_utc DESC, s.last_change_time DESC, s.click_count DESC",
                _ when hasSearch && !string.IsNullOrEmpty(normalizedFullQuery) =>
                    "ORDER BY CASE WHEN s.name_norm = $relExact THEN 0 WHEN s.city_norm = $relExact THEN 1 WHEN s.name_norm LIKE $relPrefix THEN 2 WHEN s.city_norm LIKE $relPrefix THEN 3 WHEN s.name_norm LIKE $relContains THEN 4 WHEN s.city_norm LIKE $relContains THEN 5 ELSE 6 END ASC, s.votes DESC, s.click_count DESC, s.name_lower ASC",
                _ => "ORDER BY s.votes DESC, s.click_count DESC, s.name_lower ASC"
            };

            if (hasSearch && !string.IsNullOrEmpty(normalizedFullQuery) && query.SortBy == StationSortBy.Popularity)
            {
                parameters.Add(("$relExact", normalizedFullQuery));
                parameters.Add(("$relPrefix", $"{normalizedFullQuery}%"));
                parameters.Add(("$relContains", $"%{normalizedFullQuery}%"));
            }

            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 10, 1000);
            var offset = (page - 1) * pageSize;

            int totalCount;
            using (var countCmd = conn.CreateCommand())
            {
                countCmd.CommandText = $"SELECT COUNT(*) FROM stations s {whereSql};";
                foreach (var (name, val) in parameters)
                    if (!name.StartsWith("$rel", StringComparison.Ordinal))
                        countCmd.Parameters.AddWithValue(name, val);
                totalCount = Convert.ToInt32(countCmd.ExecuteScalar());
            }

            var items = new List<RadioStation>(Math.Min(pageSize, totalCount));
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"""
                    SELECT
                        s.station_uuid, s.name, s.url, s.url_resolved, s.homepage, s.favicon,
                        s.tags, s.country, s.country_code, s.continent, s.state, s.city,
                        s.language, s.codec, s.bitrate, s.votes, s.click_count, s.click_trend,
                        s.last_check_ok, s.last_change_time, s.is_hls, s.is_custom,
                        CASE WHEN f.station_uuid IS NOT NULL THEN 1 ELSE 0 END AS is_fav,
                        s.source, s.added_at_utc,
                        s.backup_url_1, s.backup_url_2, s.sample_rate, s.channels,
                        s.last_checked_utc, s.health_status, s.stream_health_category
                    FROM stations s
                    LEFT JOIN favorites f ON f.station_uuid = s.station_uuid
                    {whereSql}
                    {orderBy}
                    LIMIT $limit OFFSET $offset;
                    """;
                foreach (var (name, val) in parameters)
                    cmd.Parameters.AddWithValue(name, val);
                cmd.Parameters.AddWithValue("$limit", pageSize);
                cmd.Parameters.AddWithValue("$offset", offset);

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    items.Add(ReadStation(reader));
                }
            }

            return new PagedResult<RadioStation>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }, ct);
    }

    public async Task<RadioStation?> GetRandomStationAsync(
        StationQuery? scope = null,
        string? excludeUuid = null,
        CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();

            RadioStation? Pick(bool applyScope, bool requireCheckOk, bool applyExclude)
            {
                var where = new List<string> { "(s.url_resolved <> '' OR s.url <> '')" };
                var parameters = new List<(string Name, object Value)>();

                if (requireCheckOk)
                {
                    where.Add("s.last_check_ok = 1");
                }
                if (applyExclude && !string.IsNullOrWhiteSpace(excludeUuid))
                {
                    where.Add("s.station_uuid <> $excludeUuid");
                    parameters.Add(("$excludeUuid", excludeUuid));
                }

                if (applyScope && scope is not null)
                {
                    if (!string.IsNullOrWhiteSpace(scope.Continent))
                    {
                        where.Add("s.continent = $continent");
                        parameters.Add(("$continent", scope.Continent.Trim()));
                    }
                    if (!string.IsNullOrWhiteSpace(scope.CountryCode))
                    {
                        where.Add("UPPER(s.country_code) = UPPER($countryCode)");
                        parameters.Add(("$countryCode", scope.CountryCode.Trim()));
                    }
                    else if (!string.IsNullOrWhiteSpace(scope.Country))
                    {
                        where.Add("LOWER(s.country) = LOWER($country)");
                        parameters.Add(("$country", scope.Country.Trim()));
                    }
                    if (!string.IsNullOrWhiteSpace(scope.Genre))
                    {
                        where.Add("LOWER(s.tags) LIKE LOWER($genre)");
                        parameters.Add(("$genre", $"%{scope.Genre.Trim()}%"));
                    }
                    if (!string.IsNullOrWhiteSpace(scope.Language))
                    {
                        where.Add("LOWER(s.language) LIKE LOWER($language)");
                        parameters.Add(("$language", $"%{scope.Language.Trim()}%"));
                    }
                    if (!string.IsNullOrWhiteSpace(scope.Category))
                    {
                        where.Add("(',' || LOWER(s.categories) || ',') LIKE LOWER($category)");
                        parameters.Add(("$category", $"%,{scope.Category.Trim()},%"));
                    }
                }

                var whereSql = "WHERE " + string.Join(" AND ", where);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"""
                    SELECT
                        s.station_uuid, s.name, s.url, s.url_resolved, s.homepage, s.favicon,
                        s.tags, s.country, s.country_code, s.continent, s.state, s.city,
                        s.language, s.codec, s.bitrate, s.votes, s.click_count, s.click_trend,
                        s.last_check_ok, s.last_change_time, s.is_hls, s.is_custom,
                        CASE WHEN f.station_uuid IS NOT NULL THEN 1 ELSE 0 END AS is_fav,
                        s.backup_url_1, s.backup_url_2, s.sample_rate, s.channels,
                        s.last_checked_utc, s.health_status, s.stream_health_category
                    FROM stations s
                    LEFT JOIN favorites f ON f.station_uuid = s.station_uuid
                    {whereSql}
                    ORDER BY RANDOM()
                    LIMIT 1;
                    """;
                foreach (var (name, val) in parameters)
                    cmd.Parameters.AddWithValue(name, val);

                using var reader = cmd.ExecuteReader();
                return reader.Read() ? ReadStation(reader) : null;
            }

            return Pick(applyScope: true, requireCheckOk: true, applyExclude: true)
                ?? Pick(applyScope: true, requireCheckOk: false, applyExclude: true)
                ?? Pick(applyScope: false, requireCheckOk: true, applyExclude: true)
                ?? Pick(applyScope: false, requireCheckOk: false, applyExclude: false);
        }, ct);
    }

    public async Task<RadioStation?> GetStationByUuidAsync(string uuid, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT
                    s.station_uuid, s.name, s.url, s.url_resolved, s.homepage, s.favicon,
                    s.tags, s.country, s.country_code, s.continent, s.state, s.city,
                    s.language, s.codec, s.bitrate, s.votes, s.click_count, s.click_trend,
                    s.last_check_ok, s.last_change_time, s.is_hls, s.is_custom,
                    CASE WHEN f.station_uuid IS NOT NULL THEN 1 ELSE 0 END AS is_fav,
                    s.backup_url_1, s.backup_url_2, s.sample_rate, s.channels,
                    s.last_checked_utc, s.health_status, s.stream_health_category
                FROM stations s
                LEFT JOIN favorites f ON f.station_uuid = s.station_uuid
                WHERE s.station_uuid = $uuid
                LIMIT 1;
                """;
            cmd.Parameters.AddWithValue("$uuid", uuid);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadStation(reader) : null;
        }, ct);
    }

    public async Task<List<RadioStation>> FindAlternateStreamsAsync(RadioStation current, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var results = new List<RadioStation>();
            if (string.IsNullOrWhiteSpace(current.Name)) return results;

            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT
                    s.station_uuid, s.name, s.url, s.url_resolved, s.homepage, s.favicon,
                    s.tags, s.country, s.country_code, s.continent, s.state, s.city,
                    s.language, s.codec, s.bitrate, s.votes, s.click_count, s.click_trend,
                    s.last_check_ok, s.last_change_time, s.is_hls, s.is_custom,
                    CASE WHEN f.station_uuid IS NOT NULL THEN 1 ELSE 0 END AS is_fav
                FROM stations s
                LEFT JOIN favorites f ON f.station_uuid = s.station_uuid
                WHERE s.station_uuid <> $uuid
                  AND s.url <> $url
                  AND s.url_resolved <> $urlResolved
                  AND (
                      s.name_lower = $nameLower
                      OR (s.homepage <> '' AND s.homepage = $homepage AND LOWER(s.country) = LOWER($country))
                  )
                ORDER BY s.last_check_ok DESC, s.votes DESC, s.bitrate DESC
                LIMIT 5;
                """;
            cmd.Parameters.AddWithValue("$uuid", current.StationUuid);
            cmd.Parameters.AddWithValue("$url", current.Url);
            cmd.Parameters.AddWithValue("$urlResolved", current.UrlResolved);
            cmd.Parameters.AddWithValue("$nameLower", current.Name.Trim().ToLowerInvariant());
            cmd.Parameters.AddWithValue("$homepage", current.Homepage ?? string.Empty);
            cmd.Parameters.AddWithValue("$country", current.Country ?? string.Empty);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                results.Add(ReadStation(reader));
            }
            return results;
        }, ct);
    }

    public async Task<List<FacetCount>> GetContinentCountsAsync(CancellationToken ct = default)
    {
        var cached = _continentCache;
        if (cached is not null)
        {
            return cached.Select(f => new FacetCount { Key = f.Key, DisplayName = f.DisplayName, Count = f.Count }).ToList();
        }

        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT continent, COUNT(*) FROM stations GROUP BY continent;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                map[reader.GetString(0)] = reader.GetInt32(1);
            }

            var list = new List<FacetCount>();
            foreach (var c in ContinentMapper.OrderedContinents)
            {
                list.Add(new FacetCount
                {
                    Key = c,
                    DisplayName = c,
                    Count = map.TryGetValue(c, out var cnt) ? cnt : 0
                });
            }
            _continentCache = list;
            return list.Select(f => new FacetCount { Key = f.Key, DisplayName = f.DisplayName, Count = f.Count }).ToList();
        }, ct);
    }

    public async Task<int> UpsertStationsForCountryAsync(
        string countryCode,
        IReadOnlyList<RadioStation> incomingStations,
        CancellationToken ct = default)
    {
        if (incomingStations.Count == 0) return 0;
        var syncToken = "country-" + Guid.NewGuid().ToString("N");
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();

                var nowUtc = DateTime.UtcNow.ToString("O");
                var existingUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                using (var urlCmd = conn.CreateCommand())
                {
                    urlCmd.Transaction = tx;
                    urlCmd.CommandText = "SELECT station_uuid, url, url_resolved FROM stations;";
                    using var r = urlCmd.ExecuteReader();
                    while (r.Read())
                    {
                        var eff = !string.IsNullOrWhiteSpace(r.GetString(2)) ? r.GetString(2) : r.GetString(1);
                        var k = RadioBrowserApiService.NormalizeStreamUrlKey(eff);
                        if (!string.IsNullOrEmpty(k)) existingUrls.TryAdd(k, r.GetString(0));
                    }
                }

                using var upsert = conn.CreateCommand();
                upsert.Transaction = tx;
                upsert.CommandText = """
                    INSERT INTO stations (
                        station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                        tags, country, country_code, continent, state, city, language,
                        codec, bitrate, votes, click_count, click_trend, last_check_ok,
                        last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                        source, added_at_utc, name_norm, city_norm, tags_norm, language_norm
                    ) VALUES (
                        $uuid, $name, $nameLower, $url, $urlResolved, $homepage, $favicon,
                        $tags, $country, $countryCode, $continent, $state, $city, $language,
                        $codec, $bitrate, $votes, $clickCount, $clickTrend, $lastCheckOk,
                        $lastChangeTime, $isHls, 0, $syncToken, $searchBlob, $categories,
                        $source, $addedAt, $nameNorm, $cityNorm, $tagsNorm, $langNorm
                    )
                    ON CONFLICT(station_uuid) DO UPDATE SET
                        name = excluded.name,
                        name_lower = excluded.name_lower,
                        url = excluded.url,
                        url_resolved = excluded.url_resolved,
                        homepage = excluded.homepage,
                        favicon = excluded.favicon,
                        tags = excluded.tags,
                        country = excluded.country,
                        country_code = excluded.country_code,
                        continent = excluded.continent,
                        state = excluded.state,
                        city = excluded.city,
                        language = excluded.language,
                        codec = excluded.codec,
                        bitrate = excluded.bitrate,
                        votes = excluded.votes,
                        click_count = excluded.click_count,
                        click_trend = excluded.click_trend,
                        last_check_ok = excluded.last_check_ok,
                        last_change_time = excluded.last_change_time,
                        is_hls = excluded.is_hls,
                        sync_token = excluded.sync_token,
                        search_blob = excluded.search_blob,
                        categories = excluded.categories,
                        name_norm = excluded.name_norm,
                        city_norm = excluded.city_norm,
                        tags_norm = excluded.tags_norm,
                        language_norm = excluded.language_norm
                    WHERE stations.is_custom = 0;
                    """;

                var pUuid = upsert.Parameters.Add("$uuid", SqliteType.Text);
                var pName = upsert.Parameters.Add("$name", SqliteType.Text);
                var pNameLower = upsert.Parameters.Add("$nameLower", SqliteType.Text);
                var pUrl = upsert.Parameters.Add("$url", SqliteType.Text);
                var pUrlResolved = upsert.Parameters.Add("$urlResolved", SqliteType.Text);
                var pHomepage = upsert.Parameters.Add("$homepage", SqliteType.Text);
                var pFavicon = upsert.Parameters.Add("$favicon", SqliteType.Text);
                var pTags = upsert.Parameters.Add("$tags", SqliteType.Text);
                var pCountry = upsert.Parameters.Add("$country", SqliteType.Text);
                var pCountryCode = upsert.Parameters.Add("$countryCode", SqliteType.Text);
                var pContinent = upsert.Parameters.Add("$continent", SqliteType.Text);
                var pState = upsert.Parameters.Add("$state", SqliteType.Text);
                var pCity = upsert.Parameters.Add("$city", SqliteType.Text);
                var pLanguage = upsert.Parameters.Add("$language", SqliteType.Text);
                var pCodec = upsert.Parameters.Add("$codec", SqliteType.Text);
                var pBitrate = upsert.Parameters.Add("$bitrate", SqliteType.Integer);
                var pVotes = upsert.Parameters.Add("$votes", SqliteType.Integer);
                var pClickCount = upsert.Parameters.Add("$clickCount", SqliteType.Integer);
                var pClickTrend = upsert.Parameters.Add("$clickTrend", SqliteType.Integer);
                var pLastCheckOk = upsert.Parameters.Add("$lastCheckOk", SqliteType.Integer);
                var pLastChangeTime = upsert.Parameters.Add("$lastChangeTime", SqliteType.Text);
                var pIsHls = upsert.Parameters.Add("$isHls", SqliteType.Integer);
                var pSyncToken = upsert.Parameters.Add("$syncToken", SqliteType.Text);
                var pSearchBlob = upsert.Parameters.Add("$searchBlob", SqliteType.Text);
                var pCategories = upsert.Parameters.Add("$categories", SqliteType.Text);
                var pSource = upsert.Parameters.Add("$source", SqliteType.Text);
                var pAddedAt = upsert.Parameters.Add("$addedAt", SqliteType.Text);
                var pNameNorm = upsert.Parameters.Add("$nameNorm", SqliteType.Text);
                var pCityNorm = upsert.Parameters.Add("$cityNorm", SqliteType.Text);
                var pTagsNorm = upsert.Parameters.Add("$tagsNorm", SqliteType.Text);
                var pLangNorm = upsert.Parameters.Add("$langNorm", SqliteType.Text);

                var count = 0;
                foreach (var s in incomingStations)
                {
                    ct.ThrowIfCancellationRequested();
                    var effUrl = !string.IsNullOrWhiteSpace(s.UrlResolved) ? s.UrlResolved : s.Url;
                    var normUrl = RadioBrowserApiService.NormalizeStreamUrlKey(effUrl);
                    if (!string.IsNullOrEmpty(normUrl) &&
                        existingUrls.TryGetValue(normUrl, out var ownerUuid) &&
                        !ownerUuid.Equals(s.StationUuid, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var cc = CountryLocalizationService.NormalizeCountryCode(
                        string.IsNullOrWhiteSpace(s.CountryCode) ? countryCode : s.CountryCode,
                        s.Country);
                    pUuid.Value = s.StationUuid;
                    pName.Value = s.Name;
                    pNameLower.Value = s.Name.ToLowerInvariant();
                    pUrl.Value = s.Url;
                    pUrlResolved.Value = s.UrlResolved;
                    pHomepage.Value = s.Homepage;
                    pFavicon.Value = s.Favicon;
                    pTags.Value = s.Tags;
                    pCountry.Value = s.Country;
                    pCountryCode.Value = cc;
                    pContinent.Value = s.Continent;
                    pState.Value = s.State;
                    pCity.Value = s.City;
                    pLanguage.Value = s.Language;
                    pCodec.Value = s.Codec;
                    pBitrate.Value = s.Bitrate;
                    pVotes.Value = s.Votes;
                    pClickCount.Value = s.ClickCount;
                    pClickTrend.Value = s.ClickTrend;
                    pLastCheckOk.Value = s.LastCheckOk ? 1 : 0;
                    pLastChangeTime.Value = s.LastChangeTime;
                    pIsHls.Value = s.IsHls ? 1 : 0;
                    pSyncToken.Value = syncToken;
                    pSearchBlob.Value = CountryLocalizationService.BuildSearchBlob(
                        s.Name, cc, s.Country, s.City, s.State, s.Continent, s.Tags, s.Language, s.Codec);
                    pCategories.Value = string.IsNullOrWhiteSpace(s.Categories)
                        ? StationCategoryClassifier.Classify(s.Name, s.Tags, s.City, cc)
                        : s.Categories;
                    pSource.Value = string.IsNullOrWhiteSpace(s.Source) ? "radio-browser.info" : s.Source;
                    pAddedAt.Value = string.IsNullOrWhiteSpace(s.AddedAtUtc) ? nowUtc : s.AddedAtUtc;
                    pNameNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Name);
                    pCityNorm.Value = CountryLocalizationService.NormalizeSearchFieldText($"{s.City} {s.State}");
                    pTagsNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Tags);
                    pLangNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Language);
                    upsert.ExecuteNonQuery();
                    if (!string.IsNullOrEmpty(normUrl)) existingUrls[normUrl] = s.StationUuid;
                    count++;
                }

                tx.Commit();
                InvalidateReadCaches();
                return count;
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<List<FacetCount>> GetCountriesAsync(string? continent = null, CancellationToken ct = default)
    {
        var cacheKey = string.IsNullOrWhiteSpace(continent) ? "__ALL__" : continent.Trim();
        if (!_countriesCache.TryGetValue(cacheKey, out var rawRows))
        {
            rawRows = await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                if (string.IsNullOrWhiteSpace(continent))
                {
                    cmd.CommandText = """
                        SELECT
                            CASE WHEN country_code <> '' THEN UPPER(country_code) ELSE '' END AS cc,
                            MAX(country) AS sample_name,
                            COUNT(*) AS cnt
                        FROM stations
                        WHERE country <> '' OR country_code <> ''
                        GROUP BY CASE WHEN country_code <> '' THEN UPPER(country_code) ELSE LOWER(country) END
                        ORDER BY cnt DESC, sample_name ASC;
                        """;
                }
                else
                {
                    cmd.CommandText = """
                        SELECT
                            CASE WHEN country_code <> '' THEN UPPER(country_code) ELSE '' END AS cc,
                            MAX(country) AS sample_name,
                            COUNT(*) AS cnt
                        FROM stations
                        WHERE continent = $continent AND (country <> '' OR country_code <> '')
                        GROUP BY CASE WHEN country_code <> '' THEN UPPER(country_code) ELSE LOWER(country) END
                        ORDER BY cnt DESC, sample_name ASC;
                        """;
                    cmd.Parameters.AddWithValue("$continent", continent.Trim());
                }

                var rows = new List<(string RawCode, string RawName, string NormalizedCode, int Count)>();
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var cc = reader.GetString(0);
                    var rawName = reader.GetString(1);
                    var cnt = reader.GetInt32(2);
                    var normalizedCc = CountryLocalizationService.NormalizeCountryCode(cc, rawName);
                    rows.Add((cc, rawName, normalizedCc, cnt));
                }
                return rows;
            }, ct);

            _countriesCache[cacheKey] = rawRows;
        }

        // Localize on-the-fly from cached rows (sub-millisecond, always matches active UI language!)
        var list = new List<FacetCount>(rawRows.Count);
        foreach (var (_, rawName, normalizedCc, cnt) in rawRows)
        {
            var localizedName = CountryLocalizationService.GetLocalizedCountryName(normalizedCc, rawName);
            if (string.IsNullOrWhiteSpace(localizedName)) localizedName = rawName;
            list.Add(new FacetCount
            {
                Key = string.IsNullOrWhiteSpace(rawName) ? localizedName : rawName,
                CountryCode = normalizedCc,
                DisplayName = localizedName,
                Count = cnt
            });
        }
        return list;
    }

    public async Task<List<FacetCount>> GetCitiesAsync(string? country = null, int limit = 2000, string? countryCode = null, CancellationToken ct = default)
    {
        var cacheKey = $"{(countryCode ?? string.Empty).Trim().ToUpperInvariant()}|{(country ?? string.Empty).Trim().ToLowerInvariant()}|{limit}";
        if (!_citiesCache.TryGetValue(cacheKey, out var rawRows))
        {
            rawRows = await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                if (!string.IsNullOrWhiteSpace(countryCode))
                {
                    cmd.CommandText = """
                        SELECT city, COUNT(*) AS cnt
                        FROM stations
                        WHERE city <> '' AND UPPER(country_code) = UPPER($countryCode)
                        GROUP BY city
                        ORDER BY cnt DESC, city ASC
                        LIMIT $limit;
                        """;
                    cmd.Parameters.AddWithValue("$countryCode", countryCode.Trim());
                }
                else if (string.IsNullOrWhiteSpace(country))
                {
                    cmd.CommandText = """
                        SELECT city, COUNT(*) AS cnt
                        FROM stations
                        WHERE city <> ''
                        GROUP BY city
                        ORDER BY cnt DESC, city ASC
                        LIMIT $limit;
                        """;
                }
                else
                {
                    cmd.CommandText = """
                        SELECT city, COUNT(*) AS cnt
                        FROM stations
                        WHERE city <> '' AND LOWER(country) = LOWER($country)
                        GROUP BY city
                        ORDER BY cnt DESC, city ASC
                        LIMIT $limit;
                        """;
                    cmd.Parameters.AddWithValue("$country", country);
                }
                cmd.Parameters.AddWithValue("$limit", limit);

                var rows = new List<(string RawCity, int Count)>();
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    rows.Add((reader.GetString(0), reader.GetInt32(1)));
                }
                return rows;
            }, ct);

            _citiesCache[cacheKey] = rawRows;
        }

        var merged = new Dictionary<string, (string BestKey, string DisplayName, int Count)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (rawCity, cnt) in rawRows)
        {
            var display = CountryLocalizationService.GetLocalizedCityName(rawCity);
            var normKey = CountryLocalizationService.NormalizeSearchFieldText(display);
            if (string.IsNullOrWhiteSpace(normKey)) continue;
            if (merged.TryGetValue(normKey, out var existing))
            {
                // Prefer display name containing diacritics or higher station count
                var preferNew = display.Any(c => c > 127) && !existing.DisplayName.Any(c => c > 127);
                merged[normKey] = (
                    preferNew ? rawCity : existing.BestKey,
                    preferNew ? display : existing.DisplayName,
                    existing.Count + cnt);
            }
            else
            {
                merged[normKey] = (rawCity, display, cnt);
            }
        }

        return merged.Values
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new FacetCount
            {
                Key = x.BestKey,
                DisplayName = x.DisplayName,
                Count = x.Count
            })
            .ToList();
    }

    public async Task<List<FacetCount>> GetLanguagesAsync(int limit = 250, CancellationToken ct = default)
    {
        if (_languagesCache.TryGetValue(limit, out var cached))
            return cached.Select(x => new FacetCount { Key = x.Key, DisplayName = x.DisplayName, Count = x.Count }).ToList();

        var result = await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT language FROM stations WHERE language <> '';";

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var raw = reader.GetString(0);
                foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (part.Length < 2 || part.Length > 40) continue;
                    var normalized = char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant();
                    counts[normalized] = counts.TryGetValue(normalized, out var c) ? c + 1 : 1;
                }
            }

            return counts
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
                .Select(kv => new FacetCount { Key = kv.Key, DisplayName = kv.Key, Count = kv.Value })
                .ToList();
        }, ct);

        _languagesCache[limit] = result;
        return result.Select(x => new FacetCount { Key = x.Key, DisplayName = x.DisplayName, Count = x.Count }).ToList();
    }

    public async Task<List<FacetCount>> GetGenresAsync(int limit = 300, CancellationToken ct = default)
    {
        if (_genresCache.TryGetValue(limit, out var cached))
            return cached.Select(x => new FacetCount { Key = x.Key, DisplayName = x.DisplayName, Count = x.Count }).ToList();

        var result = await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT tags FROM stations WHERE tags <> '';";

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var raw = reader.GetString(0);
                foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (part.Length < 2 || part.Length > 36) continue;
                    var normalized = char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant();
                    counts[normalized] = counts.TryGetValue(normalized, out var c) ? c + 1 : 1;
                }
            }

            return counts
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
                .Select(kv => new FacetCount { Key = kv.Key, DisplayName = kv.Key, Count = kv.Value })
                .ToList();
        }, ct);

        _genresCache[limit] = result;
        return result.Select(x => new FacetCount { Key = x.Key, DisplayName = x.DisplayName, Count = x.Count }).ToList();
    }

    // ==================== FAVORITES & CATEGORIES ====================

    public async Task<List<FavoriteCategory>> GetFavoriteCategoriesAsync(CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT c.id, c.name, c.sort_order, COUNT(f.station_uuid) AS cnt
                FROM favorite_categories c
                LEFT JOIN favorites f ON f.category_id = c.id
                GROUP BY c.id, c.name, c.sort_order
                ORDER BY c.sort_order ASC, c.name ASC;
                """;
            var list = new List<FavoriteCategory>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new FavoriteCategory
                {
                    Id = reader.GetString(0),
                    Name = reader.GetString(1),
                    SortOrder = reader.GetInt32(2),
                    StationCount = reader.GetInt32(3)
                });
            }
            return list;
        }, ct);
    }

    public async Task<FavoriteCategory> AddFavoriteCategoryAsync(string name, CancellationToken ct = default)
    {
        var clean = name.Trim();
        if (string.IsNullOrWhiteSpace(clean)) throw new ArgumentException("Category name cannot be empty.");

        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                var id = Guid.NewGuid().ToString("N");
                int nextOrder;
                using (var maxCmd = conn.CreateCommand())
                {
                    maxCmd.CommandText = "SELECT COALESCE(MAX(sort_order), 0) + 1 FROM favorite_categories;";
                    nextOrder = Convert.ToInt32(maxCmd.ExecuteScalar());
                }

                using var cmd = conn.CreateCommand();
                cmd.CommandText = "INSERT INTO favorite_categories (id, name, sort_order) VALUES ($id, $name, $order);";
                cmd.Parameters.AddWithValue("$id", id);
                cmd.Parameters.AddWithValue("$name", clean);
                cmd.Parameters.AddWithValue("$order", nextOrder);
                cmd.ExecuteNonQuery();

                return new FavoriteCategory { Id = id, Name = clean, SortOrder = nextOrder, StationCount = 0 };
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Ensures a favorite category with a specific stable ID exists (used during Windows <-> Android Cloud Sync).
    /// </summary>
    public async Task UpsertFavoriteCategoryAsync(FavoriteCategory category, CancellationToken ct = default)
    {
        if (category is null || string.IsNullOrWhiteSpace(category.Id) || string.IsNullOrWhiteSpace(category.Name))
            return;

        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO favorite_categories (id, name, sort_order)
                    VALUES ($id, $name, $order)
                    ON CONFLICT(id) DO UPDATE SET
                        name = CASE WHEN excluded.id = 'default' THEN favorite_categories.name ELSE excluded.name END,
                        sort_order = excluded.sort_order;
                    """;
                cmd.Parameters.AddWithValue("$id", category.Id.Trim());
                cmd.Parameters.AddWithValue("$name", category.Name.Trim());
                cmd.Parameters.AddWithValue("$order", Math.Max(0, category.SortOrder));
                cmd.ExecuteNonQuery();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<Dictionary<string, string>> GetFavoriteTimestampsAsync(CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT station_uuid, added_at_utc FROM favorites;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var uuid = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                var ts = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                if (!string.IsNullOrWhiteSpace(uuid))
                    map[uuid] = ts;
            }
            return map;
        }, ct);
    }

    public async Task<(bool IsOk, string Detail, int Stations, int Countries, int Cities)> VerifyIntegrityAsync(CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            string check = "unknown";
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA quick_check;";
                check = Convert.ToString(cmd.ExecuteScalar()) ?? "unknown";
            }
            int stations = 0, countries = 0, cities = 0;
            using (var c2 = conn.CreateCommand())
            {
                c2.CommandText = """
                    SELECT
                        (SELECT COUNT(*) FROM stations),
                        (SELECT COUNT(DISTINCT country) FROM stations WHERE TRIM(country) <> ''),
                        (SELECT COUNT(DISTINCT city) FROM stations WHERE TRIM(city) <> '');
                    """;
                using var r = c2.ExecuteReader();
                if (r.Read())
                {
                    stations = r.IsDBNull(0) ? 0 : r.GetInt32(0);
                    countries = r.IsDBNull(1) ? 0 : r.GetInt32(1);
                    cities = r.IsDBNull(2) ? 0 : r.GetInt32(2);
                }
            }
            var ok = string.Equals(check, "ok", StringComparison.OrdinalIgnoreCase);
            return (ok, check, stations, countries, cities);
        }, ct);
    }

    public async Task RenameFavoriteCategoryAsync(string categoryId, string newName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(newName)) return;
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "UPDATE favorite_categories SET name = $name WHERE id = $id;";
                cmd.Parameters.AddWithValue("$name", newName.Trim());
                cmd.Parameters.AddWithValue("$id", categoryId);
                cmd.ExecuteNonQuery();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task DeleteFavoriteCategoryAsync(string categoryId, CancellationToken ct = default)
    {
        if (categoryId == "default") return;
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();
                using (var move = conn.CreateCommand())
                {
                    move.Transaction = tx;
                    move.CommandText = "UPDATE favorites SET category_id = 'default' WHERE category_id = $id;";
                    move.Parameters.AddWithValue("$id", categoryId);
                    move.ExecuteNonQuery();
                }
                using (var del = conn.CreateCommand())
                {
                    del.Transaction = tx;
                    del.CommandText = "DELETE FROM favorite_categories WHERE id = $id;";
                    del.Parameters.AddWithValue("$id", categoryId);
                    del.ExecuteNonQuery();
                }
                tx.Commit();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public Task<List<RadioStation>> GetFavoritesAsync(string? categoryId = null, CancellationToken ct = default)
        => GetFavoritesAsync(categoryId, FavoriteSortMode.Manual, ct);

    public async Task<List<RadioStation>> GetFavoritesAsync(string? categoryId, FavoriteSortMode sortMode, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            var filter = string.IsNullOrWhiteSpace(categoryId) ? string.Empty : "WHERE f.category_id = $catId";
            var orderSql = sortMode switch
            {
                FavoriteSortMode.AddedNewestFirst => "ORDER BY f.added_at_utc DESC, f.sort_order ASC",
                FavoriteSortMode.AddedOldestFirst => "ORDER BY f.added_at_utc ASC, f.sort_order ASC",
                _ => "ORDER BY f.sort_order ASC, f.added_at_utc ASC"
            };
            cmd.CommandText = $"""
                SELECT
                    f.station_uuid,
                    COALESCE(s.name, f.snapshot_name) AS name,
                    COALESCE(s.url, f.snapshot_url) AS url,
                    COALESCE(s.url_resolved, f.snapshot_url) AS url_resolved,
                    COALESCE(s.homepage, '') AS homepage,
                    COALESCE(s.favicon, '') AS favicon,
                    COALESCE(s.tags, f.snapshot_tags) AS tags,
                    COALESCE(s.country, f.snapshot_country) AS country,
                    COALESCE(NULLIF(s.country_code, ''), f.snapshot_country_code, '') AS country_code,
                    COALESCE(s.continent, 'Other') AS continent,
                    COALESCE(s.state, '') AS state,
                    COALESCE(s.city, f.snapshot_city) AS city,
                    COALESCE(s.language, f.snapshot_language) AS language,
                    COALESCE(s.codec, f.snapshot_codec) AS codec,
                    COALESCE(s.bitrate, f.snapshot_bitrate) AS bitrate,
                    COALESCE(s.votes, 0) AS votes,
                    COALESCE(s.click_count, 0) AS click_count,
                    COALESCE(s.click_trend, 0) AS click_trend,
                    COALESCE(s.last_check_ok, 1) AS last_check_ok,
                    COALESCE(s.last_change_time, '') AS last_change_time,
                    COALESCE(s.is_hls, 0) AS is_hls,
                    COALESCE(s.is_custom, 0) AS is_custom,
                    1 AS is_fav,
                    f.sort_order,
                    f.category_id,
                    COALESCE(c.name, 'Opšte') AS cat_name,
                    COALESCE(s.backup_url_1, '') AS backup_url_1,
                    COALESCE(s.backup_url_2, '') AS backup_url_2,
                    COALESCE(s.sample_rate, 0) AS sample_rate,
                    COALESCE(s.channels, 0) AS channels,
                    COALESCE(s.last_checked_utc, '') AS last_checked_utc,
                    COALESCE(s.health_status, 'working') AS health_status,
                    COALESCE(s.stream_health_category, '') AS stream_health_category,
                    CASE WHEN s.station_uuid IS NULL THEN 1 ELSE 0 END AS is_missing_from_catalog
                FROM favorites f
                LEFT JOIN stations s ON s.station_uuid = f.station_uuid
                LEFT JOIN favorite_categories c ON c.id = f.category_id
                {filter}
                {orderSql};
                """;
            if (!string.IsNullOrWhiteSpace(categoryId))
                cmd.Parameters.AddWithValue("$catId", categoryId);

            var list = new List<RadioStation>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var st = ReadStation(reader);
                st.FavoriteSortOrder = reader.GetInt32(23);
                st.FavoriteCategoryId = reader.GetString(24);
                st.FavoriteCategoryName = reader.GetString(25);
                st.IsMissingFromCatalog = reader.FieldCount > 33 && !reader.IsDBNull(33) && reader.GetInt32(33) == 1;
                list.Add(st);
            }

            if (sortMode is FavoriteSortMode.NameAsc or FavoriteSortMode.NameDesc)
            {
                var comparer = StringComparer.Create(
                    System.Globalization.CultureInfo.GetCultureInfo("sr-Latn-RS"),
                    ignoreCase: true);
                list.Sort((a, b) =>
                {
                    var cmp = comparer.Compare(a.Name ?? string.Empty, b.Name ?? string.Empty);
                    return sortMode == FavoriteSortMode.NameAsc ? cmp : -cmp;
                });
            }

            return list;
        }, ct);
    }

    /// <summary>
    /// Synchronizes stored favorite URL and metadata snapshots against the active central catalog
    /// by stable <c>station_uuid</c>. Never deletes any favorite even when a station is missing from
    /// the central catalog; reports both healed URLs and preserved missing favorites.
    /// </summary>
    public async Task<(int UpdatedUrlsCount, int MissingFromCatalogCount)> ReconcileFavoritesWithCatalogAsync(CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();
                var result = ReconcileFavoritesWithCatalogInternal(conn, tx);
                tx.Commit();
                return result;
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static (int UpdatedUrlsCount, int MissingFromCatalogCount) ReconcileFavoritesWithCatalogInternal(
        SqliteConnection conn,
        SqliteTransaction tx)
    {
        int updatedUrls = 0;
        using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            upd.CommandText = """
                UPDATE favorites
                SET
                    snapshot_name = COALESCE((SELECT s.name FROM stations s WHERE s.station_uuid = favorites.station_uuid), snapshot_name),
                    snapshot_url = COALESCE(
                        (SELECT CASE WHEN TRIM(COALESCE(s.url_resolved, '')) <> '' THEN s.url_resolved ELSE s.url END
                         FROM stations s WHERE s.station_uuid = favorites.station_uuid),
                        snapshot_url),
                    snapshot_country = COALESCE((SELECT s.country FROM stations s WHERE s.station_uuid = favorites.station_uuid), snapshot_country),
                    snapshot_country_code = COALESCE((SELECT NULLIF(s.country_code, '') FROM stations s WHERE s.station_uuid = favorites.station_uuid), snapshot_country_code),
                    snapshot_city = COALESCE((SELECT s.city FROM stations s WHERE s.station_uuid = favorites.station_uuid), snapshot_city),
                    snapshot_tags = COALESCE((SELECT s.tags FROM stations s WHERE s.station_uuid = favorites.station_uuid), snapshot_tags),
                    snapshot_language = COALESCE((SELECT s.language FROM stations s WHERE s.station_uuid = favorites.station_uuid), snapshot_language),
                    snapshot_codec = COALESCE((SELECT s.codec FROM stations s WHERE s.station_uuid = favorites.station_uuid), snapshot_codec),
                    snapshot_bitrate = COALESCE((SELECT s.bitrate FROM stations s WHERE s.station_uuid = favorites.station_uuid), snapshot_bitrate)
                WHERE EXISTS (
                    SELECT 1 FROM stations s
                    WHERE s.station_uuid = favorites.station_uuid
                      AND (
                          LOWER(TRIM(COALESCE(favorites.snapshot_url, ''))) <> LOWER(TRIM(CASE WHEN TRIM(COALESCE(s.url_resolved, '')) <> '' THEN s.url_resolved ELSE s.url END))
                          OR COALESCE(favorites.snapshot_name, '') <> COALESCE(s.name, '')
                          OR COALESCE(favorites.snapshot_city, '') <> COALESCE(s.city, '')
                          OR COALESCE(favorites.snapshot_country, '') <> COALESCE(s.country, '')
                      )
                );
                """;
            updatedUrls = upd.ExecuteNonQuery();
        }

        int missingCount = 0;
        using (var miss = conn.CreateCommand())
        {
            miss.Transaction = tx;
            miss.CommandText = """
                SELECT COUNT(*)
                FROM favorites f
                LEFT JOIN stations s ON s.station_uuid = f.station_uuid
                WHERE s.station_uuid IS NULL;
                """;
            missingCount = Convert.ToInt32(miss.ExecuteScalar());
        }

        return (updatedUrls, missingCount);
    }

    public async Task<int> ClearAllFavoritesAsync(CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();

                var uuids = new List<string>();
                using (var sel = conn.CreateCommand())
                {
                    sel.Transaction = tx;
                    sel.CommandText = "SELECT station_uuid FROM favorites;";
                    using var r = sel.ExecuteReader();
                    while (r.Read())
                        uuids.Add(r.GetString(0));
                }

                if (uuids.Count == 0)
                {
                    tx.Commit();
                    return 0;
                }

                using (var archiveCmd = conn.CreateCommand())
                {
                    archiveCmd.Transaction = tx;
                    archiveCmd.CommandText = """
                        INSERT INTO deleted_favorites_history (
                            station_uuid, category_id, snapshot_name, snapshot_url, snapshot_country,
                            snapshot_country_code, snapshot_city, snapshot_tags, snapshot_language,
                            snapshot_codec, snapshot_bitrate, deleted_at_utc
                        )
                        SELECT
                            f.station_uuid,
                            f.category_id,
                            COALESCE(NULLIF(s.name, ''), f.snapshot_name),
                            COALESCE(NULLIF(s.url_resolved, ''), NULLIF(s.url, ''), f.snapshot_url),
                            COALESCE(NULLIF(s.country, ''), f.snapshot_country),
                            COALESCE(NULLIF(s.country_code, ''), f.snapshot_country_code, ''),
                            COALESCE(NULLIF(s.city, ''), f.snapshot_city),
                            COALESCE(NULLIF(s.tags, ''), f.snapshot_tags),
                            COALESCE(NULLIF(s.language, ''), f.snapshot_language),
                            COALESCE(NULLIF(s.codec, ''), f.snapshot_codec),
                            COALESCE(s.bitrate, f.snapshot_bitrate, 0),
                            $deletedUtc
                        FROM favorites f
                        LEFT JOIN stations s ON s.station_uuid = f.station_uuid;
                        """;
                    archiveCmd.Parameters.AddWithValue("$deletedUtc", DateTime.UtcNow.ToString("O"));
                    try { archiveCmd.ExecuteNonQuery(); } catch { }
                }

                int removed;
                using (var del = conn.CreateCommand())
                {
                    del.Transaction = tx;
                    del.CommandText = "DELETE FROM favorites;";
                    removed = del.ExecuteNonQuery();
                }

                tx.Commit();
                _statsCache = null;
                return removed;
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Adds multiple stations to favorites in a single atomic transaction, deduplicating by UUID and
    /// normalized stream URL while preserving existing favorites and their order.
    /// </summary>
    public async Task<int> BulkAddFavoritesAsync(
        IReadOnlyList<RadioStation> stations,
        string categoryId = "default",
        CancellationToken ct = default)
    {
        if (stations.Count == 0) return 0;

        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();

                var existingUuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var existingUrlKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var sel = conn.CreateCommand())
                {
                    sel.Transaction = tx;
                    sel.CommandText = "SELECT f.station_uuid, f.snapshot_url, COALESCE(s.url_resolved, s.url, '') FROM favorites f LEFT JOIN stations s ON s.station_uuid = f.station_uuid;";
                    using var r = sel.ExecuteReader();
                    while (r.Read())
                    {
                        existingUuids.Add(r.GetString(0));
                        var k1 = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(1));
                        var k2 = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(2));
                        if (!string.IsNullOrEmpty(k1)) existingUrlKeys.Add(k1);
                        if (!string.IsNullOrEmpty(k2)) existingUrlKeys.Add(k2);
                    }
                }

                var toInsert = new List<RadioStation>(stations.Count);
                foreach (var st in stations)
                {
                    if (st is null || string.IsNullOrWhiteSpace(st.StationUuid)) continue;
                    if (existingUuids.Contains(st.StationUuid)) continue;
                    var urlKey = RadioBrowserApiService.NormalizeStreamUrlKey(st.EffectiveStreamUrl);
                    if (!string.IsNullOrEmpty(urlKey) && existingUrlKeys.Contains(urlKey)) continue;

                    existingUuids.Add(st.StationUuid);
                    if (!string.IsNullOrEmpty(urlKey)) existingUrlKeys.Add(urlKey);
                    toInsert.Add(st);
                }

                if (toInsert.Count == 0)
                {
                    tx.Commit();
                    return 0;
                }

                // Shift existing favorites down by toInsert.Count so newly added appear cleanly at the top
                using (var shiftCmd = conn.CreateCommand())
                {
                    shiftCmd.Transaction = tx;
                    shiftCmd.CommandText = "UPDATE favorites SET sort_order = sort_order + $delta;";
                    shiftCmd.Parameters.AddWithValue("$delta", toInsert.Count);
                    shiftCmd.ExecuteNonQuery();
                }

                var cleanCat = string.IsNullOrWhiteSpace(categoryId) ? "default" : categoryId;
                var baseTime = DateTime.UtcNow;
                using var ins = conn.CreateCommand();
                ins.Transaction = tx;
                ins.CommandText = """
                    INSERT INTO favorites (
                        station_uuid, category_id, sort_order, added_at_utc,
                        snapshot_name, snapshot_url, snapshot_country, snapshot_country_code, snapshot_city,
                        snapshot_tags, snapshot_language, snapshot_codec, snapshot_bitrate
                    ) VALUES (
                        $uuid, $catId, $order, $utc,
                        $name, $url, $country, $cc, $city,
                        $tags, $lang, $codec, $bitrate
                    )
                    ON CONFLICT(station_uuid) DO NOTHING;
                    """;
                var pUuid = ins.Parameters.Add("$uuid", SqliteType.Text);
                var pCat = ins.Parameters.Add("$catId", SqliteType.Text);
                var pOrder = ins.Parameters.Add("$order", SqliteType.Integer);
                var pUtc = ins.Parameters.Add("$utc", SqliteType.Text);
                var pName = ins.Parameters.Add("$name", SqliteType.Text);
                var pUrl = ins.Parameters.Add("$url", SqliteType.Text);
                var pCountry = ins.Parameters.Add("$country", SqliteType.Text);
                var pCc = ins.Parameters.Add("$cc", SqliteType.Text);
                var pCity = ins.Parameters.Add("$city", SqliteType.Text);
                var pTags = ins.Parameters.Add("$tags", SqliteType.Text);
                var pLang = ins.Parameters.Add("$lang", SqliteType.Text);
                var pCodec = ins.Parameters.Add("$codec", SqliteType.Text);
                var pBitrate = ins.Parameters.Add("$bitrate", SqliteType.Integer);

                var inserted = 0;
                for (var i = 0; i < toInsert.Count; i++)
                {
                    var s = toInsert[i];
                    pUuid.Value = s.StationUuid;
                    pCat.Value = cleanCat;
                    pOrder.Value = i;
                    pUtc.Value = baseTime.AddMilliseconds(toInsert.Count - i).ToString("O");
                    pName.Value = s.Name ?? string.Empty;
                    pUrl.Value = s.EffectiveStreamUrl ?? string.Empty;
                    pCountry.Value = s.Country ?? string.Empty;
                    pCc.Value = s.CountryCode ?? string.Empty;
                    pCity.Value = s.City ?? string.Empty;
                    pTags.Value = s.Tags ?? string.Empty;
                    pLang.Value = s.Language ?? string.Empty;
                    pCodec.Value = s.Codec ?? string.Empty;
                    pBitrate.Value = s.Bitrate;
                    inserted += ins.ExecuteNonQuery();
                }

                tx.Commit();
                _statsCache = null;
                return inserted;
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Archives and removes multiple favorites in a single atomic transaction (30-day recovery preserved).
    /// </summary>
    public async Task<int> BulkRemoveFavoritesAsync(
        IReadOnlyList<RadioStation> stations,
        CancellationToken ct = default)
    {
        if (stations.Count == 0) return 0;

        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();

                var targetUuids = new HashSet<string>(
                    stations.Where(s => s is not null && !string.IsNullOrWhiteSpace(s.StationUuid))
                            .Select(s => s.StationUuid),
                    StringComparer.OrdinalIgnoreCase);
                var targetUrlKeys = new HashSet<string>(
                    stations.Where(s => s is not null)
                            .Select(s => RadioBrowserApiService.NormalizeStreamUrlKey(s.EffectiveStreamUrl))
                            .Where(k => !string.IsNullOrEmpty(k)),
                    StringComparer.OrdinalIgnoreCase);

                var matchedUuids = new List<string>();
                using (var sel = conn.CreateCommand())
                {
                    sel.Transaction = tx;
                    sel.CommandText = "SELECT f.station_uuid, f.snapshot_url, COALESCE(s.url_resolved, s.url, '') FROM favorites f LEFT JOIN stations s ON s.station_uuid = f.station_uuid;";
                    using var r = sel.ExecuteReader();
                    while (r.Read())
                    {
                        var u = r.GetString(0);
                        var k1 = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(1));
                        var k2 = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(2));
                        if (targetUuids.Contains(u) ||
                            (!string.IsNullOrEmpty(k1) && targetUrlKeys.Contains(k1)) ||
                            (!string.IsNullOrEmpty(k2) && targetUrlKeys.Contains(k2)))
                        {
                            matchedUuids.Add(u);
                        }
                    }
                }

                if (matchedUuids.Count == 0)
                {
                    tx.Commit();
                    return 0;
                }

                var nowUtc = DateTime.UtcNow.ToString("O");
                using var archiveCmd = conn.CreateCommand();
                archiveCmd.Transaction = tx;
                archiveCmd.CommandText = """
                    INSERT INTO deleted_favorites_history (
                        station_uuid, category_id, snapshot_name, snapshot_url, snapshot_country,
                        snapshot_country_code, snapshot_city, snapshot_tags, snapshot_language,
                        snapshot_codec, snapshot_bitrate, deleted_at_utc
                    )
                    SELECT
                        f.station_uuid,
                        f.category_id,
                        COALESCE(NULLIF(s.name, ''), f.snapshot_name),
                        COALESCE(NULLIF(s.url_resolved, ''), NULLIF(s.url, ''), f.snapshot_url),
                        COALESCE(NULLIF(s.country, ''), f.snapshot_country),
                        COALESCE(NULLIF(s.country_code, ''), f.snapshot_country_code, ''),
                        COALESCE(NULLIF(s.city, ''), f.snapshot_city),
                        COALESCE(NULLIF(s.tags, ''), f.snapshot_tags),
                        COALESCE(NULLIF(s.language, ''), f.snapshot_language),
                        COALESCE(NULLIF(s.codec, ''), f.snapshot_codec),
                        COALESCE(s.bitrate, f.snapshot_bitrate, 0),
                        $deletedUtc
                    FROM favorites f
                    LEFT JOIN stations s ON s.station_uuid = f.station_uuid
                    WHERE f.station_uuid = $uuid;
                    """;
                var pArchUuid = archiveCmd.Parameters.Add("$uuid", SqliteType.Text);
                archiveCmd.Parameters.AddWithValue("$deletedUtc", nowUtc);

                using var delCmd = conn.CreateCommand();
                delCmd.Transaction = tx;
                delCmd.CommandText = "DELETE FROM favorites WHERE station_uuid = $uuid;";
                var pDelUuid = delCmd.Parameters.Add("$uuid", SqliteType.Text);

                var removed = 0;
                foreach (var u in matchedUuids)
                {
                    pArchUuid.Value = u;
                    try { archiveCmd.ExecuteNonQuery(); } catch { }
                    pDelUuid.Value = u;
                    removed += delCmd.ExecuteNonQuery();
                }

                tx.Commit();
                _statsCache = null;
                return removed;
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<bool> IsFavoriteAsync(string stationUuid, string? streamUrl = null, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            if (!string.IsNullOrWhiteSpace(stationUuid))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT 1 FROM favorites WHERE station_uuid = $uuid LIMIT 1;";
                cmd.Parameters.AddWithValue("$uuid", stationUuid);
                if (cmd.ExecuteScalar() is not null)
                    return true;
            }

            var normTarget = RadioBrowserApiService.NormalizeStreamUrlKey(streamUrl ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(normTarget))
            {
                using var urlCmd = conn.CreateCommand();
                urlCmd.CommandText = "SELECT f.snapshot_url, COALESCE(s.url_resolved, s.url, '') FROM favorites f LEFT JOIN stations s ON s.station_uuid = f.station_uuid;";
                using var r = urlCmd.ExecuteReader();
                while (r.Read())
                {
                    var snapKey = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(0));
                    var stKey = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(1));
                    if (string.Equals(snapKey, normTarget, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(stKey, normTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }, ct);
    }

    public async Task AddFavoriteAsync(RadioStation station, string categoryId = "default", CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();

                // Deduplicate by normalized stream URL so the same station under another UUID is never duplicated
                var normUrl = RadioBrowserApiService.NormalizeStreamUrlKey(station.EffectiveStreamUrl);
                if (!string.IsNullOrWhiteSpace(normUrl))
                {
                    using var dupCmd = conn.CreateCommand();
                    dupCmd.CommandText = "SELECT f.station_uuid, f.snapshot_url, COALESCE(s.url_resolved, s.url, '') FROM favorites f LEFT JOIN stations s ON s.station_uuid = f.station_uuid;";
                    string? existingUuid = null;
                    using (var r = dupCmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var u = r.GetString(0);
                            if (u.Equals(station.StationUuid, StringComparison.OrdinalIgnoreCase))
                            {
                                existingUuid = u;
                                break;
                            }
                            var snapKey = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(1));
                            var stKey = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(2));
                            if (string.Equals(snapKey, normUrl, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(stKey, normUrl, StringComparison.OrdinalIgnoreCase))
                            {
                                existingUuid = u;
                                break;
                            }
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(existingUuid) &&
                        !existingUuid.Equals(station.StationUuid, StringComparison.OrdinalIgnoreCase))
                    {
                        // Re-bind favorite to the currently selected station UUID and move it to the top
                        // so users always see their newly saved station immediately in Favorites under its current name.
                        using (var shiftCmd = conn.CreateCommand())
                        {
                            shiftCmd.CommandText = "UPDATE favorites SET sort_order = sort_order + 1;";
                            shiftCmd.ExecuteNonQuery();
                        }
                        using var upd = conn.CreateCommand();
                        upd.CommandText = """
                            UPDATE favorites SET
                                station_uuid = $newUuid,
                                category_id = $catId,
                                sort_order = 0,
                                added_at_utc = $addedAt,
                                snapshot_name = $name,
                                snapshot_url = $url,
                                snapshot_country = $country,
                                snapshot_country_code = $cc,
                                snapshot_city = $city,
                                snapshot_tags = $tags,
                                snapshot_language = $lang,
                                snapshot_codec = $codec,
                                snapshot_bitrate = $bitrate
                            WHERE station_uuid = $existingUuid;
                            """;
                        upd.Parameters.AddWithValue("$newUuid", station.StationUuid);
                        upd.Parameters.AddWithValue("$catId", string.IsNullOrWhiteSpace(categoryId) ? "default" : categoryId);
                        upd.Parameters.AddWithValue("$addedAt", DateTime.UtcNow.ToString("O"));
                        upd.Parameters.AddWithValue("$name", station.Name ?? string.Empty);
                        upd.Parameters.AddWithValue("$url", station.EffectiveStreamUrl ?? string.Empty);
                        upd.Parameters.AddWithValue("$country", station.Country ?? string.Empty);
                        upd.Parameters.AddWithValue("$cc", station.CountryCode ?? string.Empty);
                        upd.Parameters.AddWithValue("$city", station.City ?? string.Empty);
                        upd.Parameters.AddWithValue("$tags", station.Tags ?? string.Empty);
                        upd.Parameters.AddWithValue("$lang", station.Language ?? string.Empty);
                        upd.Parameters.AddWithValue("$codec", station.Codec ?? string.Empty);
                        upd.Parameters.AddWithValue("$bitrate", station.Bitrate);
                        upd.Parameters.AddWithValue("$existingUuid", existingUuid);
                        upd.ExecuteNonQuery();
                        _statsCache = null;
                        return;
                    }
                }

                // Place newly added favorites at the TOP of the list (sort_order = 0)
                using (var shiftCmd = conn.CreateCommand())
                {
                    shiftCmd.CommandText = "UPDATE favorites SET sort_order = sort_order + 1;";
                    shiftCmd.ExecuteNonQuery();
                }

                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO favorites (
                        station_uuid, category_id, sort_order, added_at_utc,
                        snapshot_name, snapshot_url, snapshot_country, snapshot_country_code, snapshot_city,
                        snapshot_tags, snapshot_language, snapshot_codec, snapshot_bitrate
                    ) VALUES (
                        $uuid, $catId, 0, $utc,
                        $name, $url, $country, $cc, $city,
                        $tags, $lang, $codec, $bitrate
                    )
                    ON CONFLICT(station_uuid) DO UPDATE SET
                        category_id = excluded.category_id,
                        sort_order = 0,
                        snapshot_name = excluded.snapshot_name,
                        snapshot_url = excluded.snapshot_url,
                        snapshot_country_code = excluded.snapshot_country_code;
                    """;
                cmd.Parameters.AddWithValue("$uuid", station.StationUuid);
                cmd.Parameters.AddWithValue("$catId", string.IsNullOrWhiteSpace(categoryId) ? "default" : categoryId);
                cmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
                cmd.Parameters.AddWithValue("$name", station.Name);
                cmd.Parameters.AddWithValue("$url", station.EffectiveStreamUrl);
                cmd.Parameters.AddWithValue("$country", station.Country);
                cmd.Parameters.AddWithValue("$cc", station.CountryCode ?? string.Empty);
                cmd.Parameters.AddWithValue("$city", station.City);
                cmd.Parameters.AddWithValue("$tags", station.Tags);
                cmd.Parameters.AddWithValue("$lang", station.Language);
                cmd.Parameters.AddWithValue("$codec", station.Codec);
                cmd.Parameters.AddWithValue("$bitrate", station.Bitrate);
                cmd.ExecuteNonQuery();
                _statsCache = null;
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task RemoveFavoriteAsync(string stationUuid, string? streamUrl = null, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                ArchiveFavoriteBeforeDeleteInternal(conn, stationUuid);
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM favorites WHERE station_uuid = $uuid;";
                    cmd.Parameters.AddWithValue("$uuid", stationUuid);
                    cmd.ExecuteNonQuery();
                }

                var normUrl = RadioBrowserApiService.NormalizeStreamUrlKey(streamUrl ?? string.Empty);
                if (!string.IsNullOrWhiteSpace(normUrl))
                {
                    var matchingUuids = new List<string>();
                    using (var findCmd = conn.CreateCommand())
                    {
                        findCmd.CommandText = "SELECT f.station_uuid, f.snapshot_url, COALESCE(s.url_resolved, s.url, '') FROM favorites f LEFT JOIN stations s ON s.station_uuid = f.station_uuid;";
                        using var r = findCmd.ExecuteReader();
                        while (r.Read())
                        {
                            var snapKey = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(1));
                            var stKey = RadioBrowserApiService.NormalizeStreamUrlKey(r.GetString(2));
                            if (string.Equals(snapKey, normUrl, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(stKey, normUrl, StringComparison.OrdinalIgnoreCase))
                            {
                                matchingUuids.Add(r.GetString(0));
                            }
                        }
                    }
                    foreach (var u in matchingUuids)
                    {
                        ArchiveFavoriteBeforeDeleteInternal(conn, u);
                        using var delCmd = conn.CreateCommand();
                        delCmd.CommandText = "DELETE FROM favorites WHERE station_uuid = $uuid;";
                        delCmd.Parameters.AddWithValue("$uuid", u);
                        delCmd.ExecuteNonQuery();
                    }
                }

                _statsCache = null;
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static void ArchiveFavoriteBeforeDeleteInternal(SqliteConnection conn, string stationUuid)
    {
        if (string.IsNullOrWhiteSpace(stationUuid)) return;
        try
        {
            using var archiveCmd = conn.CreateCommand();
            archiveCmd.CommandText = """
                INSERT INTO deleted_favorites_history (
                    station_uuid, category_id, snapshot_name, snapshot_url, snapshot_country,
                    snapshot_country_code, snapshot_city, snapshot_tags, snapshot_language,
                    snapshot_codec, snapshot_bitrate, deleted_at_utc
                )
                SELECT
                    f.station_uuid,
                    f.category_id,
                    COALESCE(NULLIF(s.name, ''), f.snapshot_name),
                    COALESCE(NULLIF(s.url_resolved, ''), NULLIF(s.url, ''), f.snapshot_url),
                    COALESCE(NULLIF(s.country, ''), f.snapshot_country),
                    COALESCE(NULLIF(s.country_code, ''), f.snapshot_country_code, ''),
                    COALESCE(NULLIF(s.city, ''), f.snapshot_city),
                    COALESCE(NULLIF(s.tags, ''), f.snapshot_tags),
                    COALESCE(NULLIF(s.language, ''), f.snapshot_language),
                    COALESCE(NULLIF(s.codec, ''), f.snapshot_codec),
                    COALESCE(s.bitrate, f.snapshot_bitrate, 0),
                    $deletedUtc
                FROM favorites f
                LEFT JOIN stations s ON s.station_uuid = f.station_uuid
                WHERE f.station_uuid = $uuid;
                """;
            archiveCmd.Parameters.AddWithValue("$uuid", stationUuid);
            archiveCmd.Parameters.AddWithValue("$deletedUtc", DateTime.UtcNow.ToString("O"));
            archiveCmd.ExecuteNonQuery();
        }
        catch
        {
            // Never block favorite removal on history archive failure
        }
    }

    private static int PurgeExpiredDeletedFavoritesInternal(SqliteConnection conn, int retentionDays = 30)
    {
        try
        {
            var cutoffUtc = DateTime.UtcNow.AddDays(-Math.Max(1, retentionDays)).ToString("O");
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM deleted_favorites_history WHERE deleted_at_utc < $cutoff;";
            cmd.Parameters.AddWithValue("$cutoff", cutoffUtc);
            return cmd.ExecuteNonQuery();
        }
        catch
        {
            return 0;
        }
    }

    public async Task<int> PurgeExpiredDeletedFavoritesAsync(int retentionDays = 30, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                return PurgeExpiredDeletedFavoritesInternal(conn, retentionDays);
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<List<DeletedFavoriteEntry>> GetDeletedFavoritesHistoryAsync(int limit = 100, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            PurgeExpiredDeletedFavoritesInternal(conn, retentionDays: 30);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT id, station_uuid, category_id, snapshot_name, snapshot_url, snapshot_country,
                       snapshot_country_code, snapshot_city, snapshot_tags, snapshot_language,
                       snapshot_codec, snapshot_bitrate, deleted_at_utc
                FROM deleted_favorites_history
                ORDER BY deleted_at_utc DESC
                LIMIT $limit;
                """;
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 500));
            var list = new List<DeletedFavoriteEntry>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                DateTime.TryParse(r.GetString(12), null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt);
                list.Add(new DeletedFavoriteEntry
                {
                    Id = r.GetInt64(0),
                    StationUuid = r.GetString(1),
                    CategoryId = r.GetString(2),
                    Name = r.GetString(3),
                    StreamUrl = r.GetString(4),
                    Country = r.GetString(5),
                    CountryCode = r.GetString(6),
                    City = r.GetString(7),
                    Tags = r.GetString(8),
                    Language = r.GetString(9),
                    Codec = r.GetString(10),
                    Bitrate = r.GetInt32(11),
                    DeletedAtUtc = dt
                });
            }
            return list;
        }, ct);
    }

    public async Task<RadioStation?> RestoreDeletedFavoriteAsync(long historyId, CancellationToken ct = default)
    {
        DeletedFavoriteEntry? entry = null;
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var sel = conn.CreateCommand();
                sel.CommandText = """
                    SELECT id, station_uuid, category_id, snapshot_name, snapshot_url, snapshot_country,
                           snapshot_country_code, snapshot_city, snapshot_tags, snapshot_language,
                           snapshot_codec, snapshot_bitrate, deleted_at_utc
                    FROM deleted_favorites_history WHERE id = $id LIMIT 1;
                    """;
                sel.Parameters.AddWithValue("$id", historyId);
                using (var r = sel.ExecuteReader())
                {
                    if (r.Read())
                    {
                        entry = new DeletedFavoriteEntry
                        {
                            Id = r.GetInt64(0),
                            StationUuid = r.GetString(1),
                            CategoryId = r.GetString(2),
                            Name = r.GetString(3),
                            StreamUrl = r.GetString(4),
                            Country = r.GetString(5),
                            CountryCode = r.GetString(6),
                            City = r.GetString(7),
                            Tags = r.GetString(8),
                            Language = r.GetString(9),
                            Codec = r.GetString(10),
                            Bitrate = r.GetInt32(11)
                        };
                    }
                }
                if (entry is not null)
                {
                    using var del = conn.CreateCommand();
                    del.CommandText = "DELETE FROM deleted_favorites_history WHERE id = $id;";
                    del.Parameters.AddWithValue("$id", historyId);
                    del.ExecuteNonQuery();
                }
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }

        if (entry is null) return null;

        var station = new RadioStation
        {
            StationUuid = entry.StationUuid,
            Name = entry.Name,
            Url = entry.StreamUrl,
            UrlResolved = entry.StreamUrl,
            Country = entry.Country,
            CountryCode = entry.CountryCode,
            City = entry.City,
            Tags = entry.Tags,
            Language = entry.Language,
            Codec = entry.Codec,
            Bitrate = entry.Bitrate,
            IsFavorite = true
        };
        await AddFavoriteAsync(station, string.IsNullOrWhiteSpace(entry.CategoryId) ? "default" : entry.CategoryId, ct);
        return station;
    }

    public async Task PermanentlyDeleteFavoriteHistoryAsync(long historyId, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var del = conn.CreateCommand();
                del.CommandText = "DELETE FROM deleted_favorites_history WHERE id = $id;";
                del.Parameters.AddWithValue("$id", historyId);
                del.ExecuteNonQuery();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<RadioStation?> FindStationByNormalizedUrlAsync(string normalizedUrlKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(normalizedUrlKey)) return null;
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT s.station_uuid, s.name, s.url, s.url_resolved, s.homepage, s.favicon, s.tags,
                       s.country, s.country_code, s.continent, s.state, s.city, s.language, s.codec,
                       s.bitrate, s.votes, s.click_count, s.click_trend, s.last_check_ok,
                       s.last_change_time, s.is_hls, s.is_custom,
                       CASE WHEN f.station_uuid IS NOT NULL THEN 1 ELSE 0 END AS is_fav
                FROM stations s
                LEFT JOIN favorites f ON f.station_uuid = s.station_uuid
                WHERE LOWER(TRIM(s.url)) LIKE $like OR LOWER(TRIM(s.url_resolved)) LIKE $like
                LIMIT 20;
                """;
            var hostPart = normalizedUrlKey.Length > 48 ? normalizedUrlKey[..48] : normalizedUrlKey;
            cmd.Parameters.AddWithValue("$like", $"%{hostPart}%");
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var st = ReadStation(r);
                if (string.Equals(RadioBrowserApiService.NormalizeStreamUrlKey(st.Url), normalizedUrlKey, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(RadioBrowserApiService.NormalizeStreamUrlKey(st.UrlResolved), normalizedUrlKey, StringComparison.OrdinalIgnoreCase))
                {
                    return st;
                }
            }
            return null;
        }, ct);
    }

    public async Task UpdateFavoriteCategoryAsync(string stationUuid, string categoryId, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "UPDATE favorites SET category_id = $catId WHERE station_uuid = $uuid;";
                cmd.Parameters.AddWithValue("$catId", string.IsNullOrWhiteSpace(categoryId) ? "default" : categoryId);
                cmd.Parameters.AddWithValue("$uuid", stationUuid);
                cmd.ExecuteNonQuery();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task ReorderFavoritesAsync(IReadOnlyList<string> orderedUuids, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = "UPDATE favorites SET sort_order = $order WHERE station_uuid = $uuid;";
                var pOrder = cmd.Parameters.Add("$order", SqliteType.Integer);
                var pUuid = cmd.Parameters.Add("$uuid", SqliteType.Text);
                for (var i = 0; i < orderedUuids.Count; i++)
                {
                    pOrder.Value = i;
                    pUuid.Value = orderedUuids[i];
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    // ==================== CUSTOM STATIONS (MOJE RADIO-STANICE) ====================

    public async Task SaveCustomStationAsync(RadioStation station, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(station.StationUuid))
            station.StationUuid = "custom-" + Guid.NewGuid().ToString("N");

        station.IsCustom = true;
        station.UrlResolved = station.Url;
        var resolvedCc = CountryLocalizationService.NormalizeCountryCode(station.CountryCode, station.Country);
        station.CountryCode = resolvedCc;
        station.Continent = ContinentMapper.ResolveContinent(resolvedCc, station.Country);
        station.LastChangeTime = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");

        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO stations (
                        station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                        tags, country, country_code, continent, state, city, language,
                        codec, bitrate, votes, click_count, click_trend, last_check_ok,
                        last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                        source, added_at_utc, name_norm, city_norm, tags_norm, language_norm
                    ) VALUES (
                        $uuid, $name, $nameLower, $url, $urlResolved, $homepage, '',
                        $tags, $country, $countryCode, $continent, $city, $city, $language,
                        $codec, $bitrate, 0, 0, 0, 1,
                        $lastChangeTime, $isHls, 1, 'custom', $searchBlob, $categories,
                        'custom', $addedAt, $nameNorm, $cityNorm, $tagsNorm, $langNorm
                    )
                    ON CONFLICT(station_uuid) DO UPDATE SET
                        name = excluded.name,
                        name_lower = excluded.name_lower,
                        url = excluded.url,
                        url_resolved = excluded.url_resolved,
                        tags = excluded.tags,
                        country = excluded.country,
                        country_code = excluded.country_code,
                        continent = excluded.continent,
                        state = excluded.state,
                        city = excluded.city,
                        language = excluded.language,
                        codec = excluded.codec,
                        bitrate = excluded.bitrate,
                        last_change_time = excluded.last_change_time,
                        is_hls = excluded.is_hls,
                        search_blob = excluded.search_blob,
                        categories = excluded.categories,
                        name_norm = excluded.name_norm,
                        city_norm = excluded.city_norm,
                        tags_norm = excluded.tags_norm,
                        language_norm = excluded.language_norm;
                    """;
                var normalizedCc = CountryLocalizationService.NormalizeCountryCode(station.CountryCode, station.Country);
                var cleanName = station.Name.Trim();
                var cleanCity = station.City?.Trim() ?? string.Empty;
                var cleanTags = station.Tags?.Trim() ?? string.Empty;
                var cleanLang = station.Language?.Trim() ?? string.Empty;
                cmd.Parameters.AddWithValue("$uuid", station.StationUuid);
                cmd.Parameters.AddWithValue("$name", cleanName);
                cmd.Parameters.AddWithValue("$nameLower", cleanName.ToLowerInvariant());
                cmd.Parameters.AddWithValue("$url", station.Url.Trim());
                cmd.Parameters.AddWithValue("$urlResolved", station.Url.Trim());
                cmd.Parameters.AddWithValue("$homepage", station.Homepage?.Trim() ?? string.Empty);
                cmd.Parameters.AddWithValue("$tags", cleanTags);
                cmd.Parameters.AddWithValue("$country", station.Country?.Trim() ?? string.Empty);
                cmd.Parameters.AddWithValue("$countryCode", normalizedCc);
                cmd.Parameters.AddWithValue("$continent", station.Continent);
                cmd.Parameters.AddWithValue("$city", cleanCity);
                cmd.Parameters.AddWithValue("$language", cleanLang);
                cmd.Parameters.AddWithValue("$codec", station.Codec?.Trim() ?? string.Empty);
                cmd.Parameters.AddWithValue("$bitrate", station.Bitrate);
                cmd.Parameters.AddWithValue("$lastChangeTime", station.LastChangeTime);
                cmd.Parameters.AddWithValue("$isHls", station.Url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase) ? 1 : 0);
                cmd.Parameters.AddWithValue("$searchBlob", CountryLocalizationService.BuildSearchBlob(
                    cleanName, normalizedCc, station.Country?.Trim() ?? string.Empty,
                    cleanCity, cleanCity,
                    station.Continent, cleanTags,
                    cleanLang, station.Codec?.Trim() ?? string.Empty));
                cmd.Parameters.AddWithValue("$categories", StationCategoryClassifier.Classify(
                    cleanName, cleanTags, cleanCity, normalizedCc));
                cmd.Parameters.AddWithValue("$addedAt", DateTime.UtcNow.ToString("O"));
                cmd.Parameters.AddWithValue("$nameNorm", CountryLocalizationService.NormalizeSearchFieldText(cleanName));
                cmd.Parameters.AddWithValue("$cityNorm", CountryLocalizationService.NormalizeSearchFieldText(cleanCity));
                cmd.Parameters.AddWithValue("$tagsNorm", CountryLocalizationService.NormalizeSearchFieldText(cleanTags));
                cmd.Parameters.AddWithValue("$langNorm", CountryLocalizationService.NormalizeSearchFieldText(cleanLang));
                cmd.ExecuteNonQuery();
                InvalidateReadCaches();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task DeleteCustomStationAsync(string stationUuid, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM stations WHERE station_uuid = $uuid AND is_custom = 1;";
                cmd.Parameters.AddWithValue("$uuid", stationUuid);
                cmd.ExecuteNonQuery();
                InvalidateReadCaches();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    // ==================== LISTENING HISTORY & RECENTLY PLAYED ====================

    public async Task RecordListeningHistoryAsync(RadioStation station, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO listening_history (
                        station_uuid, station_name, country, city, stream_url, tags, codec, bitrate, played_at_utc
                    ) VALUES (
                        $uuid, $name, $country, $city, $url, $tags, $codec, $bitrate, $utc
                    );
                    """;
                cmd.Parameters.AddWithValue("$uuid", station.StationUuid);
                cmd.Parameters.AddWithValue("$name", station.Name);
                cmd.Parameters.AddWithValue("$country", station.Country);
                cmd.Parameters.AddWithValue("$city", station.City);
                cmd.Parameters.AddWithValue("$url", station.EffectiveStreamUrl);
                cmd.Parameters.AddWithValue("$tags", station.Tags);
                cmd.Parameters.AddWithValue("$codec", station.Codec);
                cmd.Parameters.AddWithValue("$bitrate", station.Bitrate);
                cmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
                cmd.ExecuteNonQuery();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<List<ListeningHistoryEntry>> GetHistoryAsync(int limit = 200, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT id, station_uuid, station_name, country, city, stream_url, tags, codec, bitrate, played_at_utc
                FROM listening_history
                ORDER BY played_at_utc DESC
                LIMIT $limit;
                """;
            cmd.Parameters.AddWithValue("$limit", limit);

            var list = new List<ListeningHistoryEntry>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                DateTime.TryParse(reader.GetString(9), null, System.Globalization.DateTimeStyles.RoundtripKind, out var playedAt);
                list.Add(new ListeningHistoryEntry
                {
                    Id = reader.GetInt64(0),
                    StationUuid = reader.GetString(1),
                    StationName = reader.GetString(2),
                    Country = reader.GetString(3),
                    City = reader.GetString(4),
                    StreamUrl = reader.GetString(5),
                    Tags = reader.GetString(6),
                    Codec = reader.GetString(7),
                    Bitrate = reader.GetInt32(8),
                    PlayedAtUtc = playedAt
                });
            }
            return list;
        }, ct);
    }

    public async Task<List<RadioStation>> GetRecentlyPlayedStationsAsync(int limit = 50, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT
                    h.station_uuid,
                    COALESCE(s.name, h.station_name) AS name,
                    COALESCE(s.url, h.stream_url) AS url,
                    COALESCE(s.url_resolved, h.stream_url) AS url_resolved,
                    COALESCE(s.homepage, '') AS homepage,
                    COALESCE(s.favicon, '') AS favicon,
                    COALESCE(s.tags, h.tags) AS tags,
                    COALESCE(s.country, h.country) AS country,
                    COALESCE(s.country_code, '') AS country_code,
                    COALESCE(s.continent, 'Other') AS continent,
                    COALESCE(s.state, '') AS state,
                    COALESCE(s.city, h.city) AS city,
                    COALESCE(s.language, '') AS language,
                    COALESCE(s.codec, h.codec) AS codec,
                    COALESCE(s.bitrate, h.bitrate) AS bitrate,
                    COALESCE(s.votes, 0) AS votes,
                    COALESCE(s.click_count, 0) AS click_count,
                    COALESCE(s.click_trend, 0) AS click_trend,
                    COALESCE(s.last_check_ok, 1) AS last_check_ok,
                    COALESCE(s.last_change_time, '') AS last_change_time,
                    COALESCE(s.is_hls, 0) AS is_hls,
                    COALESCE(s.is_custom, 0) AS is_custom,
                    CASE WHEN f.station_uuid IS NOT NULL THEN 1 ELSE 0 END AS is_fav,
                    COALESCE(s.backup_url_1, '') AS backup_url_1,
                    COALESCE(s.backup_url_2, '') AS backup_url_2,
                    COALESCE(s.sample_rate, 0) AS sample_rate,
                    COALESCE(s.channels, 0) AS channels,
                    COALESCE(s.last_checked_utc, '') AS last_checked_utc,
                    COALESCE(s.health_status, 'working') AS health_status,
                    COALESCE(s.stream_health_category, '') AS stream_health_category
                FROM (
                    SELECT h1.*
                    FROM listening_history h1
                    INNER JOIN (
                        SELECT station_uuid, MAX(id) AS max_id
                        FROM listening_history
                        GROUP BY station_uuid
                    ) h2 ON h1.id = h2.max_id
                ) h
                LEFT JOIN stations s ON s.station_uuid = h.station_uuid
                LEFT JOIN favorites f ON f.station_uuid = h.station_uuid
                ORDER BY h.played_at_utc DESC
                LIMIT $limit;
                """;
            cmd.Parameters.AddWithValue("$limit", limit);

            var list = new List<RadioStation>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(ReadStation(reader));
            }
            return list;
        }, ct);
    }

    public async Task DeleteHistoryEntryAsync(long id, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM listening_history WHERE id = $id;";
                cmd.Parameters.AddWithValue("$id", id);
                cmd.ExecuteNonQuery();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task ClearHistoryAsync(CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM listening_history;";
                cmd.ExecuteNonQuery();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<List<FacetCount>> GetCategoryCountsAsync(bool onlyWorking = true, CancellationToken ct = default)
    {
        if (_categoriesCache.TryGetValue(onlyWorking, out var cached))
            return cached.Select(x => new FacetCount { Key = x.Key, DisplayName = x.DisplayName, Count = x.Count }).ToList();

        var result = await Task.Run(() =>
        {
            using var conn = CreateConnection();
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var cat in StationCategoryClassifier.OrderedCategories)
                counts[cat] = 0;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = onlyWorking
                ? "SELECT categories FROM stations WHERE categories <> '' AND (last_check_ok = 1 OR is_custom = 1);"
                : "SELECT categories FROM stations WHERE categories <> '';";

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var raw = reader.GetString(0);
                foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (counts.ContainsKey(part))
                        counts[part]++;
                }
            }

            return StationCategoryClassifier.OrderedCategories
                .Select(c => new FacetCount
                {
                    Key = c,
                    DisplayName = c,
                    Count = counts[c]
                })
                .ToList();
        }, ct);

        _categoriesCache[onlyWorking] = result;
        return result.Select(x => new FacetCount { Key = x.Key, DisplayName = x.DisplayName, Count = x.Count }).ToList();
    }

    public async Task<int> UpsertNewStationsAsync(IReadOnlyList<RadioStation> incomingStations, CancellationToken ct = default)
    {
        if (incomingStations.Count == 0) return 0;
        var syncToken = "incremental-" + Guid.NewGuid().ToString("N");
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();

                var nowUtc = DateTime.UtcNow.ToString("O");
                var existingUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                using (var urlCmd = conn.CreateCommand())
                {
                    urlCmd.Transaction = tx;
                    urlCmd.CommandText = "SELECT station_uuid, url, url_resolved FROM stations;";
                    using var r = urlCmd.ExecuteReader();
                    while (r.Read())
                    {
                        var eff = !string.IsNullOrWhiteSpace(r.GetString(2)) ? r.GetString(2) : r.GetString(1);
                        var k = RadioBrowserApiService.NormalizeStreamUrlKey(eff);
                        if (!string.IsNullOrEmpty(k)) existingUrls.TryAdd(k, r.GetString(0));
                    }
                }

                using var upsert = conn.CreateCommand();
                upsert.Transaction = tx;
                upsert.CommandText = """
                    INSERT INTO stations (
                        station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                        tags, country, country_code, continent, state, city, language,
                        codec, bitrate, votes, click_count, click_trend, last_check_ok,
                        last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                        source, added_at_utc, name_norm, city_norm, tags_norm, language_norm
                    ) VALUES (
                        $uuid, $name, $nameLower, $url, $urlResolved, $homepage, $favicon,
                        $tags, $country, $countryCode, $continent, $state, $city, $language,
                        $codec, $bitrate, $votes, $clickCount, $clickTrend, $lastCheckOk,
                        $lastChangeTime, $isHls, 0, $syncToken, $searchBlob, $categories,
                        $source, $addedAt, $nameNorm, $cityNorm, $tagsNorm, $langNorm
                    )
                    ON CONFLICT(station_uuid) DO UPDATE SET
                        name = excluded.name,
                        name_lower = excluded.name_lower,
                        url = excluded.url,
                        url_resolved = excluded.url_resolved,
                        homepage = excluded.homepage,
                        favicon = excluded.favicon,
                        tags = excluded.tags,
                        country = excluded.country,
                        country_code = excluded.country_code,
                        continent = excluded.continent,
                        state = excluded.state,
                        city = excluded.city,
                        language = excluded.language,
                        codec = excluded.codec,
                        bitrate = excluded.bitrate,
                        votes = excluded.votes,
                        click_count = excluded.click_count,
                        click_trend = excluded.click_trend,
                        last_check_ok = excluded.last_check_ok,
                        last_change_time = excluded.last_change_time,
                        is_hls = excluded.is_hls,
                        search_blob = excluded.search_blob,
                        categories = excluded.categories,
                        name_norm = excluded.name_norm,
                        city_norm = excluded.city_norm,
                        tags_norm = excluded.tags_norm,
                        language_norm = excluded.language_norm
                    WHERE stations.is_custom = 0;
                    """;

                var pUuid = upsert.Parameters.Add("$uuid", SqliteType.Text);
                var pName = upsert.Parameters.Add("$name", SqliteType.Text);
                var pNameLower = upsert.Parameters.Add("$nameLower", SqliteType.Text);
                var pUrl = upsert.Parameters.Add("$url", SqliteType.Text);
                var pUrlResolved = upsert.Parameters.Add("$urlResolved", SqliteType.Text);
                var pHomepage = upsert.Parameters.Add("$homepage", SqliteType.Text);
                var pFavicon = upsert.Parameters.Add("$favicon", SqliteType.Text);
                var pTags = upsert.Parameters.Add("$tags", SqliteType.Text);
                var pCountry = upsert.Parameters.Add("$country", SqliteType.Text);
                var pCountryCode = upsert.Parameters.Add("$countryCode", SqliteType.Text);
                var pContinent = upsert.Parameters.Add("$continent", SqliteType.Text);
                var pState = upsert.Parameters.Add("$state", SqliteType.Text);
                var pCity = upsert.Parameters.Add("$city", SqliteType.Text);
                var pLanguage = upsert.Parameters.Add("$language", SqliteType.Text);
                var pCodec = upsert.Parameters.Add("$codec", SqliteType.Text);
                var pBitrate = upsert.Parameters.Add("$bitrate", SqliteType.Integer);
                var pVotes = upsert.Parameters.Add("$votes", SqliteType.Integer);
                var pClickCount = upsert.Parameters.Add("$clickCount", SqliteType.Integer);
                var pClickTrend = upsert.Parameters.Add("$clickTrend", SqliteType.Integer);
                var pLastCheckOk = upsert.Parameters.Add("$lastCheckOk", SqliteType.Integer);
                var pLastChangeTime = upsert.Parameters.Add("$lastChangeTime", SqliteType.Text);
                var pIsHls = upsert.Parameters.Add("$isHls", SqliteType.Integer);
                var pSyncToken = upsert.Parameters.Add("$syncToken", SqliteType.Text);
                var pSearchBlob = upsert.Parameters.Add("$searchBlob", SqliteType.Text);
                var pCategories = upsert.Parameters.Add("$categories", SqliteType.Text);
                var pSource = upsert.Parameters.Add("$source", SqliteType.Text);
                var pAddedAt = upsert.Parameters.Add("$addedAt", SqliteType.Text);
                var pNameNorm = upsert.Parameters.Add("$nameNorm", SqliteType.Text);
                var pCityNorm = upsert.Parameters.Add("$cityNorm", SqliteType.Text);
                var pTagsNorm = upsert.Parameters.Add("$tagsNorm", SqliteType.Text);
                var pLangNorm = upsert.Parameters.Add("$langNorm", SqliteType.Text);

                var count = 0;
                foreach (var s in incomingStations)
                {
                    ct.ThrowIfCancellationRequested();
                    var effUrl = !string.IsNullOrWhiteSpace(s.UrlResolved) ? s.UrlResolved : s.Url;
                    var normUrl = RadioBrowserApiService.NormalizeStreamUrlKey(effUrl);
                    if (!string.IsNullOrEmpty(normUrl) &&
                        existingUrls.TryGetValue(normUrl, out var ownerUuid) &&
                        !ownerUuid.Equals(s.StationUuid, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var cc = CountryLocalizationService.NormalizeCountryCode(s.CountryCode, s.Country);
                    var cats = string.IsNullOrWhiteSpace(s.Categories)
                        ? StationCategoryClassifier.Classify(s.Name, s.Tags, s.City, cc)
                        : s.Categories;
                    if (!cats.Contains(StationCategoryClassifier.RecentlyAdded, StringComparison.OrdinalIgnoreCase))
                    {
                        cats = string.IsNullOrEmpty(cats)
                            ? StationCategoryClassifier.RecentlyAdded
                            : $"{cats},{StationCategoryClassifier.RecentlyAdded}";
                    }

                    pUuid.Value = s.StationUuid;
                    pName.Value = s.Name;
                    pNameLower.Value = s.Name.ToLowerInvariant();
                    pUrl.Value = s.Url;
                    pUrlResolved.Value = s.UrlResolved;
                    pHomepage.Value = s.Homepage;
                    pFavicon.Value = s.Favicon;
                    pTags.Value = s.Tags;
                    pCountry.Value = s.Country;
                    pCountryCode.Value = cc;
                    pContinent.Value = s.Continent;
                    pState.Value = s.State;
                    pCity.Value = s.City;
                    pLanguage.Value = s.Language;
                    pCodec.Value = s.Codec;
                    pBitrate.Value = s.Bitrate;
                    pVotes.Value = s.Votes;
                    pClickCount.Value = s.ClickCount;
                    pClickTrend.Value = s.ClickTrend;
                    pLastCheckOk.Value = s.LastCheckOk ? 1 : 0;
                    pLastChangeTime.Value = s.LastChangeTime;
                    pIsHls.Value = s.IsHls ? 1 : 0;
                    pSyncToken.Value = syncToken;
                    pSearchBlob.Value = CountryLocalizationService.BuildSearchBlob(
                        s.Name, cc, s.Country, s.City, s.State, s.Continent, s.Tags, s.Language, s.Codec);
                    pCategories.Value = cats;
                    pSource.Value = string.IsNullOrWhiteSpace(s.Source) ? "radio-browser.info" : s.Source;
                    pAddedAt.Value = string.IsNullOrWhiteSpace(s.AddedAtUtc) ? nowUtc : s.AddedAtUtc;
                    pNameNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Name);
                    pCityNorm.Value = CountryLocalizationService.NormalizeSearchFieldText($"{s.City} {s.State}");
                    pTagsNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Tags);
                    pLangNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Language);
                    upsert.ExecuteNonQuery();
                    if (!string.IsNullOrEmpty(normUrl)) existingUrls[normUrl] = s.StationUuid;
                    count++;
                }

                tx.Commit();
                InvalidateReadCaches();
                return count;
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task UpdateStationAvailabilityAsync(string stationUuid, bool isWorking, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(stationUuid)) return;
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE stations
                    SET last_check_ok = $ok,
                        last_checked_utc = $utc,
                        health_status = $status
                    WHERE station_uuid = $uuid;
                    """;
                cmd.Parameters.AddWithValue("$ok", isWorking ? 1 : 0);
                cmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
                cmd.Parameters.AddWithValue("$status", isWorking ? "working" : "unreachable");
                cmd.Parameters.AddWithValue("$uuid", stationUuid);
                cmd.ExecuteNonQuery();
                InvalidateReadCaches();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Removes duplicate non-custom stations sharing the same normalized stream URL
    /// (keeping the highest-ranked active copy) and removes inactive/broken non-custom stations.
    /// Favorites and custom stations are always preserved.
    /// </summary>
    public async Task<(int DuplicatesRemoved, int BrokenRemoved)> CleanupDuplicatesAndBrokenStationsAsync(CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();

                var favoriteUuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var favCmd = conn.CreateCommand())
                {
                    favCmd.Transaction = tx;
                    favCmd.CommandText = "SELECT station_uuid FROM favorites;";
                    using var r = favCmd.ExecuteReader();
                    while (r.Read()) favoriteUuids.Add(r.GetString(0));
                }

                var brokenToRemove = new List<string>();
                var duplicatesToRemove = new List<string>();
                var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                using (var sel = conn.CreateCommand())
                {
                    sel.Transaction = tx;
                    sel.CommandText = """
                        SELECT station_uuid, url, url_resolved, last_check_ok, is_custom
                        FROM stations
                        ORDER BY is_custom DESC, last_check_ok DESC, votes DESC, click_count DESC, bitrate DESC;
                        """;
                    using var reader = sel.ExecuteReader();
                    while (reader.Read())
                    {
                        var uuid = reader.GetString(0);
                        var url = reader.GetString(1);
                        var urlResolved = reader.GetString(2);
                        var checkOk = reader.GetInt32(3) == 1;
                        var isCustom = reader.GetInt32(4) == 1;

                        var effectiveUrl = !string.IsNullOrWhiteSpace(urlResolved) ? urlResolved : url;
                        var validUrl = RadioBrowserApiService.IsValidStreamUrl(effectiveUrl);

                        if (!isCustom && (!checkOk || !validUrl))
                        {
                            brokenToRemove.Add(uuid);
                            continue;
                        }

                        var normUrl = RadioBrowserApiService.NormalizeStreamUrlKey(effectiveUrl);
                        if (string.IsNullOrWhiteSpace(normUrl)) continue;

                        if (!seenUrls.Add(normUrl))
                        {
                            if (!isCustom && !favoriteUuids.Contains(uuid))
                            {
                                duplicatesToRemove.Add(uuid);
                            }
                        }
                    }
                }

                using (var del = conn.CreateCommand())
                {
                    del.Transaction = tx;
                    del.CommandText = "DELETE FROM stations WHERE station_uuid = $uuid AND is_custom = 0;";
                    var pUuid = del.Parameters.Add("$uuid", SqliteType.Text);

                    foreach (var uuid in brokenToRemove)
                    {
                        pUuid.Value = uuid;
                        del.ExecuteNonQuery();
                    }
                    foreach (var uuid in duplicatesToRemove)
                    {
                        pUuid.Value = uuid;
                        del.ExecuteNonQuery();
                    }
                }

                tx.Commit();
                InvalidateReadCaches();
                _log.Info($"Database cleanup complete: {duplicatesToRemove.Count} duplicates removed, {brokenToRemove.Count} inactive/broken removed.");
                return (duplicatesToRemove.Count, brokenToRemove.Count);
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Finds the best matching active radio station for a spoken voice command (e.g. "Radio Beograd").
    /// Ranks exact name match > starts-with match > all-words match > popularity.
    /// </summary>
    public async Task<RadioStation?> FindBestStationByVoiceQueryAsync(string voiceQuery, CancellationToken ct = default)
    {
        var normQuery = CountryLocalizationService.NormalizeSearchText(voiceQuery).Trim();
        if (string.IsNullOrWhiteSpace(normQuery)) return null;

        var words = normQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0) return null;

        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            var where = new List<string> { "(s.url_resolved <> '' OR s.url <> '')" };
            var parameters = new List<(string Name, object Value)>();

            for (var i = 0; i < words.Length; i++)
            {
                var p = $"$w{i}";
                where.Add($"(s.name_lower LIKE {p} OR s.search_blob LIKE {p})");
                parameters.Add((p, $"%{words[i]}%"));
            }

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"""
                SELECT
                    s.station_uuid, s.name, s.url, s.url_resolved, s.homepage, s.favicon,
                    s.tags, s.country, s.country_code, s.continent, s.state, s.city,
                    s.language, s.codec, s.bitrate, s.votes, s.click_count, s.click_trend,
                    s.last_check_ok, s.last_change_time, s.is_hls, s.is_custom,
                    CASE WHEN f.station_uuid IS NOT NULL THEN 1 ELSE 0 END AS is_fav,
                    s.backup_url_1, s.backup_url_2, s.sample_rate, s.channels,
                    s.last_checked_utc, s.health_status, s.stream_health_category
                FROM stations s
                LEFT JOIN favorites f ON f.station_uuid = s.station_uuid
                WHERE {string.Join(" AND ", where)}
                ORDER BY s.last_check_ok DESC, s.votes DESC, s.click_count DESC
                LIMIT 60;
                """;
            foreach (var (name, val) in parameters)
                cmd.Parameters.AddWithValue(name, val);

            var candidates = new List<RadioStation>();
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                    candidates.Add(ReadStation(reader));
            }

            if (candidates.Count == 0) return null;

            return candidates
                .OrderByDescending(st =>
                {
                    var normName = CountryLocalizationService.NormalizeSearchText(st.Name).Trim();
                    var score = 0;
                    if (normName.Equals(normQuery, StringComparison.Ordinal)) score += 1000;
                    else if (normName.StartsWith(normQuery, StringComparison.Ordinal)) score += 600;
                    else if (normName.Contains(normQuery, StringComparison.Ordinal)) score += 350;
                    else if (words.All(w => normName.Contains(w, StringComparison.Ordinal))) score += 200;
                    if (st.LastCheckOk) score += 100;
                    if (st.IsFavorite) score += 50;
                    return score;
                })
                .ThenByDescending(st => st.Votes)
                .ThenByDescending(st => st.ClickCount)
                .FirstOrDefault();
        }, ct);
    }

    public async Task ClearCachedRadioBrowserStationsAsync(CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    DELETE FROM stations WHERE is_custom = 0;
                    DELETE FROM app_metadata WHERE key = 'last_sync_utc';
                    VACUUM;
                    """;
                cmd.ExecuteNonQuery();
                InvalidateReadCaches();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task ClearAllLocalDataAsync(CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    DELETE FROM listening_history;
                    DELETE FROM favorites;
                    DELETE FROM favorite_categories WHERE id <> 'default';
                    DELETE FROM stations;
                    DELETE FROM app_metadata;
                    VACUUM;
                    """;
                cmd.ExecuteNonQuery();
                InvalidateReadCaches();
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<string?> GetMetadataValueAsync(string key, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT value FROM app_metadata WHERE key = $key;";
            cmd.Parameters.AddWithValue("$key", key);
            return cmd.ExecuteScalar() as string;
        }, ct);
    }

    /// <summary>
    /// Applies a central curated catalog patch (shared with Android):
    /// upserts curated/fixed stations, removes obsolete duplicate UUIDs (preserving custom stations and favorites),
    /// and stores the applied catalog version/token in app_metadata.
    /// </summary>
    public async Task<(int UpsertedCount, int RemovedCount)> ApplyCuratedCatalogPatchAsync(
        IReadOnlyList<RadioStation> stationsToUpsert,
        IReadOnlyList<string> uuidsToRemove,
        string catalogVersion,
        string catalogToken,
        CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();

                var removed = 0;
                if (uuidsToRemove.Count > 0)
                {
                    using var del = conn.CreateCommand();
                    del.Transaction = tx;
                    del.CommandText = """
                        DELETE FROM stations
                        WHERE station_uuid = $uuid
                          AND is_custom = 0
                          AND station_uuid NOT IN (SELECT station_uuid FROM favorites);
                        """;
                    var pDelUuid = del.Parameters.Add("$uuid", SqliteType.Text);
                    foreach (var rawUuid in uuidsToRemove)
                    {
                        var uuid = rawUuid?.Trim();
                        if (string.IsNullOrWhiteSpace(uuid)) continue;
                        pDelUuid.Value = uuid;
                        removed += del.ExecuteNonQuery();
                    }
                }

                var upserted = 0;
                if (stationsToUpsert.Count > 0)
                {
                    using var upsert = conn.CreateCommand();
                    upsert.Transaction = tx;
                    upsert.CommandText = """
                        INSERT INTO stations (
                            station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                            tags, country, country_code, continent, state, city, language,
                            codec, bitrate, votes, click_count, click_trend, last_check_ok,
                            last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                            source, added_at_utc, name_norm, city_norm, tags_norm, language_norm,
                            backup_url_1, backup_url_2, sample_rate, channels,
                            last_checked_utc, health_status, stream_health_category
                        ) VALUES (
                            $uuid, $name, $nameLower, $url, $urlResolved, $homepage, $favicon,
                            $tags, $country, $countryCode, $continent, $state, $city, $language,
                            $codec, $bitrate, $votes, $clickCount, $clickTrend, 1,
                            $lastChangeTime, $isHls, 0, $syncToken, $searchBlob, $categories,
                            $source, $addedAt, $nameNorm, $cityNorm, $tagsNorm, $langNorm,
                            $backup1, $backup2, $sampleRate, $channels,
                            $lastCheckedUtc, $healthStatus, $healthCategory
                        )
                        ON CONFLICT(station_uuid) DO UPDATE SET
                            name = excluded.name,
                            name_lower = excluded.name_lower,
                            url = excluded.url,
                            url_resolved = excluded.url_resolved,
                            homepage = CASE WHEN excluded.homepage <> '' THEN excluded.homepage ELSE stations.homepage END,
                            tags = CASE WHEN excluded.tags <> '' THEN excluded.tags ELSE stations.tags END,
                            country = excluded.country,
                            country_code = excluded.country_code,
                            continent = excluded.continent,
                            state = excluded.state,
                            city = excluded.city,
                            language = excluded.language,
                            codec = excluded.codec,
                            bitrate = excluded.bitrate,
                            votes = MAX(stations.votes, excluded.votes),
                            last_check_ok = 1,
                            last_change_time = excluded.last_change_time,
                            is_hls = excluded.is_hls,
                            sync_token = excluded.sync_token,
                            search_blob = excluded.search_blob,
                            categories = excluded.categories,
                            source = excluded.source,
                            name_norm = excluded.name_norm,
                            city_norm = excluded.city_norm,
                            tags_norm = excluded.tags_norm,
                            language_norm = excluded.language_norm,
                            backup_url_1 = CASE WHEN excluded.backup_url_1 <> '' THEN excluded.backup_url_1 ELSE stations.backup_url_1 END,
                            backup_url_2 = CASE WHEN excluded.backup_url_2 <> '' THEN excluded.backup_url_2 ELSE stations.backup_url_2 END,
                            sample_rate = CASE WHEN excluded.sample_rate > 0 THEN excluded.sample_rate ELSE stations.sample_rate END,
                            channels = CASE WHEN excluded.channels > 0 THEN excluded.channels ELSE stations.channels END,
                            last_checked_utc = CASE WHEN excluded.last_checked_utc <> '' THEN excluded.last_checked_utc ELSE stations.last_checked_utc END,
                            health_status = CASE WHEN excluded.health_status <> '' THEN excluded.health_status ELSE stations.health_status END,
                            stream_health_category = CASE WHEN excluded.stream_health_category <> '' THEN excluded.stream_health_category ELSE stations.stream_health_category END
                        WHERE stations.is_custom = 0;
                        """;

                    var pUuid = upsert.Parameters.Add("$uuid", SqliteType.Text);
                    var pName = upsert.Parameters.Add("$name", SqliteType.Text);
                    var pNameLower = upsert.Parameters.Add("$nameLower", SqliteType.Text);
                    var pUrl = upsert.Parameters.Add("$url", SqliteType.Text);
                    var pUrlResolved = upsert.Parameters.Add("$urlResolved", SqliteType.Text);
                    var pHomepage = upsert.Parameters.Add("$homepage", SqliteType.Text);
                    var pFavicon = upsert.Parameters.Add("$favicon", SqliteType.Text);
                    var pTags = upsert.Parameters.Add("$tags", SqliteType.Text);
                    var pCountry = upsert.Parameters.Add("$country", SqliteType.Text);
                    var pCountryCode = upsert.Parameters.Add("$countryCode", SqliteType.Text);
                    var pContinent = upsert.Parameters.Add("$continent", SqliteType.Text);
                    var pState = upsert.Parameters.Add("$state", SqliteType.Text);
                    var pCity = upsert.Parameters.Add("$city", SqliteType.Text);
                    var pLanguage = upsert.Parameters.Add("$language", SqliteType.Text);
                    var pCodec = upsert.Parameters.Add("$codec", SqliteType.Text);
                    var pBitrate = upsert.Parameters.Add("$bitrate", SqliteType.Integer);
                    var pVotes = upsert.Parameters.Add("$votes", SqliteType.Integer);
                    var pClickCount = upsert.Parameters.Add("$clickCount", SqliteType.Integer);
                    var pClickTrend = upsert.Parameters.Add("$clickTrend", SqliteType.Integer);
                    var pLastChangeTime = upsert.Parameters.Add("$lastChangeTime", SqliteType.Text);
                    var pIsHls = upsert.Parameters.Add("$isHls", SqliteType.Integer);
                    var pSyncToken = upsert.Parameters.Add("$syncToken", SqliteType.Text);
                    var pSearchBlob = upsert.Parameters.Add("$searchBlob", SqliteType.Text);
                    var pCategories = upsert.Parameters.Add("$categories", SqliteType.Text);
                    var pSource = upsert.Parameters.Add("$source", SqliteType.Text);
                    var pAddedAt = upsert.Parameters.Add("$addedAt", SqliteType.Text);
                    var pNameNorm = upsert.Parameters.Add("$nameNorm", SqliteType.Text);
                    var pCityNorm = upsert.Parameters.Add("$cityNorm", SqliteType.Text);
                    var pTagsNorm = upsert.Parameters.Add("$tagsNorm", SqliteType.Text);
                    var pLangNorm = upsert.Parameters.Add("$langNorm", SqliteType.Text);
                    var pBackup1 = upsert.Parameters.Add("$backup1", SqliteType.Text);
                    var pBackup2 = upsert.Parameters.Add("$backup2", SqliteType.Text);
                    var pSampleRate = upsert.Parameters.Add("$sampleRate", SqliteType.Integer);
                    var pChannels = upsert.Parameters.Add("$channels", SqliteType.Integer);
                    var pLastCheckedUtc = upsert.Parameters.Add("$lastCheckedUtc", SqliteType.Text);
                    var pHealthStatus = upsert.Parameters.Add("$healthStatus", SqliteType.Text);
                    var pHealthCategory = upsert.Parameters.Add("$healthCategory", SqliteType.Text);

                    var nowUtc = DateTime.UtcNow.ToString("O");
                    foreach (var s in stationsToUpsert)
                    {
                        var cc = CountryLocalizationService.NormalizeCountryCode(s.CountryCode, s.Country);
                        pUuid.Value = s.StationUuid;
                        pName.Value = s.Name;
                        pNameLower.Value = s.Name.ToLowerInvariant();
                        pUrl.Value = s.Url;
                        pUrlResolved.Value = s.UrlResolved;
                        pHomepage.Value = s.Homepage;
                        pFavicon.Value = s.Favicon;
                        pTags.Value = s.Tags;
                        pCountry.Value = s.Country;
                        pCountryCode.Value = cc;
                        pContinent.Value = s.Continent;
                        pState.Value = s.State;
                        pCity.Value = s.City;
                        pLanguage.Value = s.Language;
                        pCodec.Value = s.Codec;
                        pBitrate.Value = s.Bitrate;
                        pVotes.Value = s.Votes;
                        pClickCount.Value = s.ClickCount;
                        pClickTrend.Value = s.ClickTrend;
                        pLastChangeTime.Value = string.IsNullOrWhiteSpace(s.LastChangeTime) ? nowUtc : s.LastChangeTime;
                        pIsHls.Value = s.IsHls ? 1 : 0;
                        pSyncToken.Value = string.IsNullOrWhiteSpace(catalogVersion) ? "dare-curated" : $"central-{catalogVersion}";
                        pSearchBlob.Value = CountryLocalizationService.BuildSearchBlob(
                            s.Name, cc, s.Country, s.City, s.State, s.Continent, s.Tags, s.Language, s.Codec);
                        pCategories.Value = string.IsNullOrWhiteSpace(s.Categories)
                            ? StationCategoryClassifier.Classify(s.Name, s.Tags, s.City, cc)
                            : s.Categories;
                        pSource.Value = string.IsNullOrWhiteSpace(s.Source) ? "dare-curated" : s.Source;
                        pAddedAt.Value = string.IsNullOrWhiteSpace(s.AddedAtUtc) ? nowUtc : s.AddedAtUtc;
                        pNameNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Name);
                        pCityNorm.Value = CountryLocalizationService.NormalizeSearchFieldText($"{s.City} {s.State}");
                        pTagsNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Tags);
                        pLangNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Language);
                        pBackup1.Value = s.BackupUrl1 ?? string.Empty;
                        pBackup2.Value = s.BackupUrl2 ?? string.Empty;
                        pSampleRate.Value = s.SampleRate;
                        pChannels.Value = s.Channels;
                        pLastCheckedUtc.Value = s.LastCheckedUtc ?? string.Empty;
                        pHealthStatus.Value = string.IsNullOrWhiteSpace(s.HealthStatus) ? "working" : s.HealthStatus;
                        pHealthCategory.Value = s.StreamHealthCategory ?? string.Empty;
                        upsert.ExecuteNonQuery();
                        upserted++;
                    }
                }

                using (var meta = conn.CreateCommand())
                {
                    meta.Transaction = tx;
                    meta.CommandText = """
                        INSERT INTO app_metadata (key, value) VALUES ('central_curated_version', $ver)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        INSERT INTO app_metadata (key, value) VALUES ('central_curated_token', $tok)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        """;
                    meta.Parameters.AddWithValue("$ver", catalogVersion ?? string.Empty);
                    meta.Parameters.AddWithValue("$tok", catalogToken ?? string.Empty);
                    meta.ExecuteNonQuery();
                }

                tx.Commit();
                InvalidateReadCaches();
                return (upserted, removed);
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Synchronizes the local SQLite database with the full unified JSON radio catalog
    /// shared identically between Windows and Android.
    /// Upserts all stations from the unified catalog, removes stale non-custom, non-favorite
    /// stations that are no longer in the unified catalog, preserves all user favorites,
    /// custom stations, and listening history, and records catalog integrity metadata.
    /// </summary>
    public async Task<(int UpsertedCount, int RemovedCount)> SyncUnifiedCatalogStationsAsync(
        IReadOnlyList<RadioStation> unifiedStations,
        string catalogVersion,
        string jsonSha256,
        string jsonGzSha256,
        string updatedAtUtc,
        CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();

                var syncToken = $"unified-{catalogVersion}-{Guid.NewGuid():N}";
                var upserted = 0;

                using (var upsert = conn.CreateCommand())
                {
                    upsert.Transaction = tx;
                    upsert.CommandText = """
                        INSERT INTO stations (
                            station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                            tags, country, country_code, continent, state, city, language,
                            codec, bitrate, votes, click_count, click_trend, last_check_ok,
                            last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                            source, added_at_utc, name_norm, country_norm, city_norm, tags_norm, language_norm,
                            frequency, health_status, backup_url_1, backup_url_2,
                            sample_rate, channels, stream_health_category
                        ) VALUES (
                            $uuid, $name, $nameLower, $url, $urlResolved, $homepage, $favicon,
                            $tags, $country, $countryCode, $continent, $state, $city, $language,
                            $codec, $bitrate, $votes, $clickCount, $clickTrend, 1,
                            $lastChangeTime, $isHls, 0, $syncToken, $searchBlob, $categories,
                            $source, $addedAt, $nameNorm, $countryNorm, $cityNorm, $tagsNorm, $langNorm,
                            $frequency, $healthStatus, $backup1, $backup2,
                            $sampleRate, $channels, $healthCategory
                        )
                        ON CONFLICT(station_uuid) DO UPDATE SET
                            name = excluded.name,
                            name_lower = excluded.name_lower,
                            url = excluded.url,
                            url_resolved = excluded.url_resolved,
                            homepage = excluded.homepage,
                            favicon = CASE WHEN excluded.favicon <> '' THEN excluded.favicon ELSE stations.favicon END,
                            tags = excluded.tags,
                            country = excluded.country,
                            country_code = excluded.country_code,
                            continent = excluded.continent,
                            state = excluded.state,
                            city = excluded.city,
                            language = excluded.language,
                            codec = excluded.codec,
                            bitrate = excluded.bitrate,
                            votes = excluded.votes,
                            click_count = excluded.click_count,
                            last_check_ok = 1,
                            last_change_time = excluded.last_change_time,
                            is_hls = excluded.is_hls,
                            sync_token = excluded.sync_token,
                            search_blob = excluded.search_blob,
                            categories = excluded.categories,
                            source = excluded.source,
                            name_norm = excluded.name_norm,
                            country_norm = excluded.country_norm,
                            city_norm = excluded.city_norm,
                            tags_norm = excluded.tags_norm,
                            language_norm = excluded.language_norm,
                            frequency = CASE WHEN excluded.frequency <> '' THEN excluded.frequency ELSE stations.frequency END,
                            health_status = excluded.health_status,
                            backup_url_1 = excluded.backup_url_1,
                            backup_url_2 = excluded.backup_url_2,
                            sample_rate = excluded.sample_rate,
                            channels = excluded.channels,
                            stream_health_category = excluded.stream_health_category
                        WHERE stations.is_custom = 0;
                        """;

                    var pUuid = upsert.Parameters.Add("$uuid", SqliteType.Text);
                    var pName = upsert.Parameters.Add("$name", SqliteType.Text);
                    var pNameLower = upsert.Parameters.Add("$nameLower", SqliteType.Text);
                    var pUrl = upsert.Parameters.Add("$url", SqliteType.Text);
                    var pUrlResolved = upsert.Parameters.Add("$urlResolved", SqliteType.Text);
                    var pHomepage = upsert.Parameters.Add("$homepage", SqliteType.Text);
                    var pFavicon = upsert.Parameters.Add("$favicon", SqliteType.Text);
                    var pTags = upsert.Parameters.Add("$tags", SqliteType.Text);
                    var pCountry = upsert.Parameters.Add("$country", SqliteType.Text);
                    var pCountryCode = upsert.Parameters.Add("$countryCode", SqliteType.Text);
                    var pContinent = upsert.Parameters.Add("$continent", SqliteType.Text);
                    var pState = upsert.Parameters.Add("$state", SqliteType.Text);
                    var pCity = upsert.Parameters.Add("$city", SqliteType.Text);
                    var pLanguage = upsert.Parameters.Add("$language", SqliteType.Text);
                    var pCodec = upsert.Parameters.Add("$codec", SqliteType.Text);
                    var pBitrate = upsert.Parameters.Add("$bitrate", SqliteType.Integer);
                    var pVotes = upsert.Parameters.Add("$votes", SqliteType.Integer);
                    var pClickCount = upsert.Parameters.Add("$clickCount", SqliteType.Integer);
                    var pClickTrend = upsert.Parameters.Add("$clickTrend", SqliteType.Integer);
                    var pLastChangeTime = upsert.Parameters.Add("$lastChangeTime", SqliteType.Text);
                    var pIsHls = upsert.Parameters.Add("$isHls", SqliteType.Integer);
                    var pSyncToken = upsert.Parameters.Add("$syncToken", SqliteType.Text);
                    var pSearchBlob = upsert.Parameters.Add("$searchBlob", SqliteType.Text);
                    var pCategories = upsert.Parameters.Add("$categories", SqliteType.Text);
                    var pSource = upsert.Parameters.Add("$source", SqliteType.Text);
                    var pAddedAt = upsert.Parameters.Add("$addedAt", SqliteType.Text);
                    var pNameNorm = upsert.Parameters.Add("$nameNorm", SqliteType.Text);
                    var pCountryNorm = upsert.Parameters.Add("$countryNorm", SqliteType.Text);
                    var pCityNorm = upsert.Parameters.Add("$cityNorm", SqliteType.Text);
                    var pTagsNorm = upsert.Parameters.Add("$tagsNorm", SqliteType.Text);
                    var pLangNorm = upsert.Parameters.Add("$langNorm", SqliteType.Text);
                    var pFrequency = upsert.Parameters.Add("$frequency", SqliteType.Text);
                    var pHealthStatus = upsert.Parameters.Add("$healthStatus", SqliteType.Text);
                    var pBackup1 = upsert.Parameters.Add("$backup1", SqliteType.Text);
                    var pBackup2 = upsert.Parameters.Add("$backup2", SqliteType.Text);
                    var pSampleRate = upsert.Parameters.Add("$sampleRate", SqliteType.Integer);
                    var pChannels = upsert.Parameters.Add("$channels", SqliteType.Integer);
                    var pHealthCategory = upsert.Parameters.Add("$healthCategory", SqliteType.Text);

                    var nowUtc = string.IsNullOrWhiteSpace(updatedAtUtc) ? DateTime.UtcNow.ToString("O") : updatedAtUtc;
                    foreach (var s in unifiedStations)
                    {
                        ct.ThrowIfCancellationRequested();
                        var cc = CountryLocalizationService.NormalizeCountryCode(s.CountryCode, s.Country);
                        pUuid.Value = s.StationUuid;
                        pName.Value = s.Name;
                        pNameLower.Value = s.Name.ToLowerInvariant();
                        pUrl.Value = s.Url;
                        pUrlResolved.Value = s.UrlResolved;
                        pHomepage.Value = s.Homepage ?? string.Empty;
                        pFavicon.Value = s.Favicon ?? string.Empty;
                        pTags.Value = s.Tags ?? string.Empty;
                        pCountry.Value = s.Country ?? string.Empty;
                        pCountryCode.Value = cc;
                        pContinent.Value = string.IsNullOrWhiteSpace(s.Continent) ? "Other" : s.Continent;
                        pState.Value = s.State ?? string.Empty;
                        pCity.Value = s.City ?? string.Empty;
                        pLanguage.Value = s.Language ?? string.Empty;
                        pCodec.Value = s.Codec ?? string.Empty;
                        pBitrate.Value = s.Bitrate;
                        pVotes.Value = s.Votes;
                        pClickCount.Value = s.ClickCount;
                        pClickTrend.Value = s.ClickTrend;
                        pLastChangeTime.Value = string.IsNullOrWhiteSpace(s.LastChangeTime) ? nowUtc : s.LastChangeTime;
                        pIsHls.Value = s.IsHls ? 1 : 0;
                        pSyncToken.Value = syncToken;
                        pSearchBlob.Value = CountryLocalizationService.BuildSearchBlob(
                            s.Name, cc, s.Country ?? string.Empty, s.City ?? string.Empty, s.State ?? string.Empty,
                            s.Continent ?? string.Empty, s.Tags ?? string.Empty, s.Language ?? string.Empty, s.Codec ?? string.Empty);
                        pCategories.Value = string.IsNullOrWhiteSpace(s.Categories)
                            ? StationCategoryClassifier.Classify(s.Name, s.Tags ?? string.Empty, s.City ?? string.Empty, cc)
                            : s.Categories;
                        pSource.Value = string.IsNullOrWhiteSpace(s.Source) ? "dare-unified" : s.Source;
                        pAddedAt.Value = string.IsNullOrWhiteSpace(s.AddedAtUtc) ? nowUtc : s.AddedAtUtc;
                        pNameNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Name);
                        pCountryNorm.Value = CountryLocalizationService.NormalizeSearchFieldText($"{s.Country} {cc}");
                        pCityNorm.Value = CountryLocalizationService.NormalizeSearchFieldText($"{s.City} {s.State}");
                        pTagsNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Tags ?? string.Empty);
                        pLangNorm.Value = CountryLocalizationService.NormalizeSearchFieldText(s.Language ?? string.Empty);
                        pFrequency.Value = s.Frequency ?? string.Empty;
                        pHealthStatus.Value = string.IsNullOrWhiteSpace(s.HealthStatus) ? "working" : s.HealthStatus;
                        pBackup1.Value = s.BackupUrl1 ?? string.Empty;
                        pBackup2.Value = s.BackupUrl2 ?? string.Empty;
                        pSampleRate.Value = s.SampleRate;
                        pChannels.Value = s.Channels;
                        pHealthCategory.Value = s.StreamHealthCategory ?? string.Empty;
                        upsert.ExecuteNonQuery();
                        upserted++;
                    }
                }

                // Prune stale non-custom, non-favorite stations so Windows matches Android's unified catalog identically
                var removed = 0;
                if (upserted > 0)
                {
                    using var prune = conn.CreateCommand();
                    prune.Transaction = tx;
                    prune.CommandText = """
                        DELETE FROM stations
                        WHERE is_custom = 0
                          AND sync_token <> $tok
                          AND station_uuid NOT IN (SELECT station_uuid FROM favorites);
                        """;
                    prune.Parameters.AddWithValue("$tok", syncToken);
                    removed = prune.ExecuteNonQuery();
                }

                using (var meta = conn.CreateCommand())
                {
                    meta.Transaction = tx;
                    meta.CommandText = """
                        INSERT INTO app_metadata (key, value) VALUES ('catalog_version', $ver)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        INSERT INTO app_metadata (key, value) VALUES ('central_catalog_version', $ver)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        INSERT INTO app_metadata (key, value) VALUES ('bundled_db_version', $ver)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        INSERT INTO app_metadata (key, value) VALUES ('catalog_updated_at_utc', $utc)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        INSERT INTO app_metadata (key, value) VALUES ('last_sync_utc', $utc)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        INSERT INTO app_metadata (key, value) VALUES ('unified_catalog_json_sha256', $jsha)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        INSERT INTO app_metadata (key, value) VALUES ('unified_catalog_json_gz_sha256', $gzsha)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        """;
                    meta.Parameters.AddWithValue("$ver", catalogVersion ?? string.Empty);
                    meta.Parameters.AddWithValue("$utc", updatedAtUtc ?? string.Empty);
                    meta.Parameters.AddWithValue("$jsha", jsonSha256 ?? string.Empty);
                    meta.Parameters.AddWithValue("$gzsha", jsonGzSha256 ?? string.Empty);
                    meta.ExecuteNonQuery();
                }

                tx.Commit();
                InvalidateReadCaches();
                return (upserted, removed);
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Returns stations for stream health auditing (optionally filtered to EX-YU countries).
    /// </summary>
    public async Task<List<RadioStation>> GetStationsForAuditAsync(bool exYuOnly = false, int maxCount = 0, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            var where = exYuOnly
                ? "WHERE UPPER(s.country_code) IN ('RS', 'BA', 'ME', 'MK', 'SI', 'HR')"
                : string.Empty;
            var limit = maxCount > 0 ? $"LIMIT {maxCount}" : string.Empty;
            cmd.CommandText = $"""
                SELECT
                    s.station_uuid, s.name, s.url, s.url_resolved, s.homepage, s.favicon,
                    s.tags, s.country, s.country_code, s.continent, s.state, s.city,
                    s.language, s.codec, s.bitrate, s.votes, s.click_count, s.click_trend,
                    s.last_check_ok, s.last_change_time, s.is_hls, s.is_custom,
                    CASE WHEN f.station_uuid IS NOT NULL THEN 1 ELSE 0 END AS is_fav,
                    s.source, s.added_at_utc,
                    s.backup_url_1, s.backup_url_2, s.sample_rate, s.channels,
                    s.last_checked_utc, s.health_status, s.stream_health_category
                FROM stations s
                LEFT JOIN favorites f ON f.station_uuid = s.station_uuid
                {where}
                ORDER BY s.votes DESC, s.click_count DESC, s.name_lower ASC
                {limit};
                """;
            var list = new List<RadioStation>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                ct.ThrowIfCancellationRequested();
                list.Add(ReadStation(reader));
            }
            return list;
        }, ct);
    }

    /// <summary>
    /// Safely upgrades non-custom catalog stations from a verified downloaded SQLite catalog file,
    /// creating a physical backup of the current database first, verifying SQLite integrity + station count,
    /// and automatically rolling back to the backup if any check fails. Favorites and custom stations are preserved.
    /// </summary>
    public async Task<(bool Success, int StationCount, string Message)> ApplyVerifiedCatalogDatabaseWithRollbackAsync(
        string verifiedSourceDbPath,
        string catalogVersion,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(verifiedSourceDbPath) || !System.IO.File.Exists(verifiedSourceDbPath))
            return (false, 0, "Downloaded catalog file does not exist.");

        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                // 1. Validate downloaded catalog file BEFORE touching local DB
                int sourceCount;
                try
                {
                    using var verifyConn = new SqliteConnection(new SqliteConnectionStringBuilder
                    {
                        DataSource = verifiedSourceDbPath,
                        Mode = SqliteOpenMode.ReadOnly
                    }.ToString());
                    verifyConn.Open();
                    using (var ic = verifyConn.CreateCommand())
                    {
                        ic.CommandText = "PRAGMA quick_check;";
                        var checkResult = ic.ExecuteScalar()?.ToString() ?? string.Empty;
                        if (!checkResult.Equals("ok", StringComparison.OrdinalIgnoreCase))
                            return (false, 0, $"Catalog integrity check failed: {checkResult}");
                    }
                    using (var cnt = verifyConn.CreateCommand())
                    {
                        cnt.CommandText = "SELECT COUNT(*) FROM stations;";
                        sourceCount = Convert.ToInt32(cnt.ExecuteScalar());
                    }
                    if (sourceCount < 100)
                        return (false, 0, $"Catalog rejected: station count too low ({sourceCount}).");
                }
                catch (Exception ex)
                {
                    return (false, 0, $"Invalid SQLite catalog file: {ex.Message}");
                }

                // 2. Create physical backup of current database for atomic rollback safety
                var dbPath = _paths.DatabaseFilePath;
                var backupPath = dbPath + ".bak";
                try
                {
                    SqliteConnection.ClearAllPools();
                    if (System.IO.File.Exists(dbPath))
                        System.IO.File.Copy(dbPath, backupPath, overwrite: true);
                }
                catch (Exception ex)
                {
                    _log.Warn("Could not create pre-upgrade catalog backup file.", ex);
                }

                // 3. Apply upgrade transactionally while preserving favorites, history, and custom stations
                try
                {
                    using var conn = CreateConnection();
                    using (var attach = conn.CreateCommand())
                    {
                        attach.CommandText = "ATTACH DATABASE $src AS ota_catalog;";
                        attach.Parameters.AddWithValue("$src", verifiedSourceDbPath);
                        attach.ExecuteNonQuery();
                    }

                    try
                    {
                        using var tx = conn.BeginTransaction();
                        var hasV381 = false;
                        using (var colChk = conn.CreateCommand())
                        {
                            colChk.Transaction = tx;
                            colChk.CommandText = "PRAGMA ota_catalog.table_info(stations);";
                            using var r = colChk.ExecuteReader();
                            while (r.Read())
                            {
                                if (r.GetString(1).Equals("backup_url_1", StringComparison.OrdinalIgnoreCase))
                                {
                                    hasV381 = true;
                                    break;
                                }
                            }
                        }

                        using (var del = conn.CreateCommand())
                        {
                            del.Transaction = tx;
                            del.CommandText = """
                                DELETE FROM stations
                                WHERE is_custom = 0
                                  AND station_uuid NOT IN (SELECT station_uuid FROM favorites);
                                """;
                            del.ExecuteNonQuery();
                        }

                        using (var ins = conn.CreateCommand())
                        {
                            ins.Transaction = tx;
                            ins.CommandText = hasV381
                                ? """
                                    INSERT INTO stations (
                                        station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                                        tags, country, country_code, continent, state, city, language,
                                        codec, bitrate, votes, click_count, click_trend, last_check_ok,
                                        last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                                        source, added_at_utc, name_norm, city_norm, tags_norm, language_norm,
                                        backup_url_1, backup_url_2, sample_rate, channels,
                                        last_checked_utc, health_status, stream_health_category
                                    )
                                    SELECT
                                        station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                                        tags, country, country_code, continent, state, city, language,
                                        codec, bitrate, votes, click_count, click_trend, last_check_ok,
                                        last_change_time, is_hls, 0, sync_token, search_blob, categories,
                                        source, added_at_utc, name_norm, city_norm, tags_norm, language_norm,
                                        COALESCE(backup_url_1, ''), COALESCE(backup_url_2, ''),
                                        COALESCE(sample_rate, 0), COALESCE(channels, 0),
                                        COALESCE(last_checked_utc, ''), COALESCE(health_status, 'working'),
                                        COALESCE(stream_health_category, '')
                                    FROM ota_catalog.stations
                                    WHERE is_custom = 0
                                    ON CONFLICT(station_uuid) DO UPDATE SET
                                        name = excluded.name,
                                        name_lower = excluded.name_lower,
                                        url = excluded.url,
                                        url_resolved = excluded.url_resolved,
                                        homepage = excluded.homepage,
                                        favicon = excluded.favicon,
                                        tags = excluded.tags,
                                        country = excluded.country,
                                        country_code = excluded.country_code,
                                        continent = excluded.continent,
                                        state = excluded.state,
                                        city = excluded.city,
                                        language = excluded.language,
                                        codec = excluded.codec,
                                        bitrate = excluded.bitrate,
                                        votes = excluded.votes,
                                        click_count = excluded.click_count,
                                        click_trend = excluded.click_trend,
                                        last_check_ok = excluded.last_check_ok,
                                        last_change_time = excluded.last_change_time,
                                        is_hls = excluded.is_hls,
                                        sync_token = excluded.sync_token,
                                        search_blob = excluded.search_blob,
                                        categories = excluded.categories,
                                        source = excluded.source,
                                        added_at_utc = excluded.added_at_utc,
                                        name_norm = excluded.name_norm,
                                        city_norm = excluded.city_norm,
                                        tags_norm = excluded.tags_norm,
                                        language_norm = excluded.language_norm,
                                        backup_url_1 = excluded.backup_url_1,
                                        backup_url_2 = excluded.backup_url_2,
                                        sample_rate = excluded.sample_rate,
                                        channels = excluded.channels,
                                        last_checked_utc = excluded.last_checked_utc,
                                        health_status = excluded.health_status,
                                        stream_health_category = excluded.stream_health_category
                                    WHERE stations.is_custom = 0;
                                    """
                                : """
                                    INSERT INTO stations (
                                        station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                                        tags, country, country_code, continent, state, city, language,
                                        codec, bitrate, votes, click_count, click_trend, last_check_ok,
                                        last_change_time, is_hls, is_custom, sync_token, search_blob, categories,
                                        source, added_at_utc, name_norm, city_norm, tags_norm, language_norm
                                    )
                                    SELECT
                                        station_uuid, name, name_lower, url, url_resolved, homepage, favicon,
                                        tags, country, country_code, continent, state, city, language,
                                        codec, bitrate, votes, click_count, click_trend, last_check_ok,
                                        last_change_time, is_hls, 0, sync_token, search_blob, categories,
                                        source, added_at_utc, name_norm, city_norm, tags_norm, language_norm
                                    FROM ota_catalog.stations
                                    WHERE is_custom = 0
                                    ON CONFLICT(station_uuid) DO UPDATE SET
                                        name = excluded.name,
                                        url = excluded.url,
                                        url_resolved = excluded.url_resolved
                                    WHERE stations.is_custom = 0;
                                    """;
                            ins.ExecuteNonQuery();
                        }

                        using (var meta = conn.CreateCommand())
                        {
                            meta.Transaction = tx;
                            meta.CommandText = """
                                INSERT INTO app_metadata (key, value) VALUES ('bundled_db_version', $ver)
                                ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                                INSERT INTO app_metadata (key, value) VALUES ('last_sync_utc', $utc)
                                ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                                """;
                            meta.Parameters.AddWithValue("$ver", catalogVersion ?? string.Empty);
                            meta.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
                            meta.ExecuteNonQuery();
                        }

                        // Self-heal favorite URL & metadata snapshots via stable station_uuid while strictly preserving all favorites
                        ReconcileFavoritesWithCatalogInternal(conn, tx);

                        tx.Commit();
                    }
                    finally
                    {
                        using var detach = conn.CreateCommand();
                        detach.CommandText = "DETACH DATABASE ota_catalog;";
                        try { detach.ExecuteNonQuery(); } catch { }
                    }

                    // Post-commit verification
                    using (var postChk = conn.CreateCommand())
                    {
                        postChk.CommandText = "SELECT COUNT(*) FROM stations;";
                        var postCount = Convert.ToInt32(postChk.ExecuteScalar());
                        if (postCount < 100)
                            throw new InvalidOperationException($"Post-upgrade station count invalid: {postCount}");
                        EnsureFts5IndexAndTriggers(conn);
                        InvalidateReadCaches();
                        return (true, postCount, $"Catalog upgraded to v{catalogVersion} ({postCount} stations).");
                    }
                }
                catch (Exception ex)
                {
                    _log.Error("OTA catalog upgrade failed; rolling back to pre-upgrade backup.", ex);
                    try
                    {
                        SqliteConnection.ClearAllPools();
                        if (System.IO.File.Exists(backupPath))
                            System.IO.File.Copy(backupPath, dbPath, overwrite: true);
                        InvalidateReadCaches();
                    }
                    catch (Exception rollbackEx)
                    {
                        _log.Error("Rollback from backup file encountered an error.", rollbackEx);
                    }
                    return (false, 0, $"Catalog upgrade failed and rolled back safely: {ex.Message}");
                }
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static RadioStation ReadStation(IDataRecord reader)
    {
        var source = "radio-browser.info";
        var addedAt = string.Empty;
        var description = string.Empty;
        var frequency = string.Empty;
        var sources = string.Empty;
        var lastCheckedUtc = string.Empty;
        var healthStatus = "working";
        var backupUrl1 = string.Empty;
        var backupUrl2 = string.Empty;
        var sampleRate = 0;
        var channels = 0;
        var streamHealthCategory = string.Empty;
        for (var i = 23; i < reader.FieldCount; i++)
        {
            var colName = reader.GetName(i);
            if (reader.IsDBNull(i)) continue;
            if (colName.Equals("source", StringComparison.OrdinalIgnoreCase))
                source = reader.GetString(i);
            else if (colName.Equals("added_at_utc", StringComparison.OrdinalIgnoreCase))
                addedAt = reader.GetString(i);
            else if (colName.Equals("description", StringComparison.OrdinalIgnoreCase))
                description = reader.GetString(i);
            else if (colName.Equals("frequency", StringComparison.OrdinalIgnoreCase))
                frequency = reader.GetString(i);
            else if (colName.Equals("sources", StringComparison.OrdinalIgnoreCase))
                sources = reader.GetString(i);
            else if (colName.Equals("last_checked_utc", StringComparison.OrdinalIgnoreCase))
                lastCheckedUtc = reader.GetString(i);
            else if (colName.Equals("health_status", StringComparison.OrdinalIgnoreCase))
                healthStatus = reader.GetString(i);
            else if (colName.Equals("backup_url_1", StringComparison.OrdinalIgnoreCase))
                backupUrl1 = reader.GetString(i);
            else if (colName.Equals("backup_url_2", StringComparison.OrdinalIgnoreCase))
                backupUrl2 = reader.GetString(i);
            else if (colName.Equals("sample_rate", StringComparison.OrdinalIgnoreCase))
                sampleRate = reader.GetInt32(i);
            else if (colName.Equals("channels", StringComparison.OrdinalIgnoreCase))
                channels = reader.GetInt32(i);
            else if (colName.Equals("stream_health_category", StringComparison.OrdinalIgnoreCase))
                streamHealthCategory = reader.GetString(i);
        }

        return new RadioStation
        {
            StationUuid = reader.GetString(0),
            Name = reader.GetString(1),
            Url = reader.GetString(2),
            UrlResolved = reader.GetString(3),
            Homepage = reader.GetString(4),
            Favicon = reader.GetString(5),
            Tags = reader.GetString(6),
            Country = reader.GetString(7),
            CountryCode = reader.GetString(8),
            Continent = reader.GetString(9),
            State = reader.GetString(10),
            City = reader.GetString(11),
            Language = reader.GetString(12),
            Codec = reader.GetString(13),
            Bitrate = reader.GetInt32(14),
            Votes = reader.GetInt32(15),
            ClickCount = reader.GetInt32(16),
            ClickTrend = reader.GetInt32(17),
            LastCheckOk = reader.GetInt32(18) == 1,
            LastChangeTime = reader.GetString(19),
            IsHls = reader.GetInt32(20) == 1,
            IsCustom = reader.GetInt32(21) == 1,
            IsFavorite = reader.GetInt32(22) == 1,
            Source = source,
            AddedAtUtc = addedAt,
            Description = description,
            Frequency = frequency,
            Sources = sources,
            LastCheckedUtc = lastCheckedUtc,
            HealthStatus = healthStatus,
            BackupUrl1 = backupUrl1,
            BackupUrl2 = backupUrl2,
            SampleRate = sampleRate,
            Channels = channels,
            StreamHealthCategory = streamHealthCategory
        };
    }

    public async Task<List<RadioStation>> GetAllStationsDedupSnapshotAsync(CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var list = new List<RadioStation>();
            using var conn = CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT station_uuid, name, country_code, city, url, url_resolved, backup_url_1, backup_url_2 FROM stations;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new RadioStation
                {
                    StationUuid = r.GetString(0),
                    Name = r.GetString(1),
                    CountryCode = r.GetString(2),
                    City = r.GetString(3),
                    Url = r.GetString(4),
                    UrlResolved = r.GetString(5),
                    BackupUrl1 = r.GetString(6),
                    BackupUrl2 = r.GetString(7)
                });
            }
            return list;
        }, ct);
    }

    /// <summary>
    /// Fills ONLY empty backup_url_1 / backup_url_2 slots on existing matching stations.
    /// Never modifies primary url / url_resolved and never deletes any station.
    /// </summary>
    public async Task<int> EnrichBackupUrlsOnlyAsync(
        IReadOnlyList<(RadioStation Existing, string AltUrl)> pairs,
        CancellationToken ct = default)
    {
        if (pairs.Count == 0) return 0;
        await _writeLock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                var updated = 0;
                using var conn = CreateConnection();
                using var tx = conn.BeginTransaction();
                foreach (var (existing, altUrlRaw) in pairs)
                {
                    var altUrl = altUrlRaw?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(altUrl)) continue;
                    var altKey = RadioBrowserApiService.NormalizeStreamUrlKey(altUrl);
                    if (string.IsNullOrEmpty(altKey)) continue;

                    using var sel = conn.CreateCommand();
                    sel.Transaction = tx;
                    sel.CommandText = "SELECT url, url_resolved, backup_url_1, backup_url_2 FROM stations WHERE station_uuid = $uuid;";
                    sel.Parameters.AddWithValue("$uuid", existing.StationUuid);
                    using var r = sel.ExecuteReader();
                    if (!r.Read()) continue;
                    var u = r.GetString(0);
                    var ur = r.GetString(1);
                    var b1 = r.GetString(2);
                    var b2 = r.GetString(3);
                    r.Close();

                    var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var k in new[] { u, ur, b1, b2 }.Select(RadioBrowserApiService.NormalizeStreamUrlKey))
                    {
                        if (!string.IsNullOrEmpty(k)) known.Add(k);
                    }
                    if (!known.Add(altKey)) continue;

                    string? col = string.IsNullOrWhiteSpace(b1) ? "backup_url_1" : (string.IsNullOrWhiteSpace(b2) ? "backup_url_2" : null);
                    if (col is null) continue;

                    using var upd = conn.CreateCommand();
                    upd.Transaction = tx;
                    upd.CommandText = $"UPDATE stations SET {col} = $alt WHERE station_uuid = $uuid;";
                    upd.Parameters.AddWithValue("$alt", altUrl);
                    upd.Parameters.AddWithValue("$uuid", existing.StationUuid);
                    updated += upd.ExecuteNonQuery();
                }
                tx.Commit();
                if (updated > 0) InvalidateReadCaches();
                return updated;
            }, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
