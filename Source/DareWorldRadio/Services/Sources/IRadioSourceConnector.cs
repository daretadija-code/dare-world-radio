// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Text.Json;
using DareWorldRadio.Models;
using Microsoft.Data.Sqlite;

namespace DareWorldRadio.Services.Sources;

public enum SourceAccessMode
{
    DirectPublicCatalog,
    PublicHtmlDirectory,
    MetadataOnlyApiRequired,
    PartnerApiKeyRequired
}

public enum SourceImportStateKind
{
    Idle,
    Running,
    Paused,
    Completed,
    MetadataOnly,
    RequiresApiKey,
    Failed
}

public sealed record RadioSourceDescriptor(
    string SourceId,
    int OrderIndex,
    string DisplayName,
    string RequestedUrl,
    string CanonicalUrl,
    SourceAccessMode AccessMode,
    bool RequiresApiKey,
    string RobotsPolicySummary,
    string ApiDocumentationNote);

public sealed record SourceStationCandidate(
    string SourceId,
    string SourceName,
    string ExternalId,
    string Name,
    string StreamUrl,
    string Homepage,
    string Favicon,
    string Tags,
    string Country,
    string CountryCode,
    string Continent,
    string City,
    string Language,
    string Codec,
    int Bitrate,
    bool IsHls,
    string SourcePageUrl);

public sealed class SourceImportProgress
{
    public string SourceId { get; init; } = string.Empty;
    public string SourceName { get; init; } = string.Empty;
    public string StatusMessage { get; init; } = string.Empty;
    public int Discovered { get; init; }
    public int Processed { get; init; }
    public int VerifiedWorking { get; init; }
    public int VerifiedUnstable { get; init; }
    public int VerifiedFailed { get; init; }
    public int Duplicates { get; init; }
    public int BackupsAdded { get; init; }
    public int Added { get; init; }
    public string ResumeCursor { get; init; } = string.Empty;
}

public sealed class SourceImportRecord
{
    public string SourceId { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
    public string SourceName { get; set; } = string.Empty;
    public string RequestedUrl { get; set; } = string.Empty;
    public string CanonicalUrl { get; set; } = string.Empty;
    public SourceAccessMode AccessMode { get; set; }
    public bool RequiresApiKey { get; set; }
    public SourceImportStateKind State { get; set; } = SourceImportStateKind.Idle;
    public string ResumeCursor { get; set; } = string.Empty;
    public int DiscoveredCount { get; set; }
    public int WithStreamCount { get; set; }
    public int VerifiedWorkingCount { get; set; }
    public int VerifiedUnstableCount { get; set; }
    public int VerifiedFailedCount { get; set; }
    public int DuplicateCount { get; set; }
    public int BackupEnrichedCount { get; set; }
    public int AddedCount { get; set; }
    public string LastError { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string ApiDocumentationNote { get; set; } = string.Empty;
    public string UpdatedAtUtc { get; set; } = string.Empty;

    public string AccessibleLabel =>
        $"{OrderIndex}. {SourceName}: {State}, discovered {DiscoveredCount}, working {VerifiedWorkingCount}, added {AddedCount}, backups {BackupEnrichedCount}, duplicates {DuplicateCount}";
}

public interface IRadioSourceConnector
{
    RadioSourceDescriptor Descriptor { get; }

    /// <summary>
    /// Collects station candidates starting from <paramref name="resumeCursor"/> (or from the beginning when empty).
    /// Respects robots.txt, rate limits, and never bypasses authentication, encryption, or access controls.
    /// </summary>
    Task<SourceCollectionResult> CollectAsync(
        string? resumeCursor,
        string? apiKey,
        int maxItems,
        IProgress<SourceImportProgress>? progress = null,
        CancellationToken ct = default);
}

public sealed record SourceCollectionResult(
    IReadOnlyList<SourceStationCandidate> Candidates,
    string NextResumeCursor,
    bool IsComplete,
    int TotalDiscovered,
    string Note,
    SourceImportStateKind ResultingState);

/// <summary>
/// Persists per-source import tracking, counts, errors, and resume checkpoints in a dedicated
/// sidecar SQLite database (source_import_tracker.db) so the main station database schema is never altered or locked.
/// </summary>
public sealed class MultiSourceImportTracker
{
    private readonly string _connectionString;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public string DatabasePath { get; }

    public MultiSourceImportTracker(AppPaths paths)
    {
        paths.EnsureDirectoriesExist();
        DatabasePath = System.IO.Path.Combine(paths.DatabaseDirectory, "source_import_tracker.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();
    }

    public void EnsureInitialized(IReadOnlyList<RadioSourceDescriptor> descriptors)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS source_import_state (
                source_id TEXT PRIMARY KEY,
                order_index INTEGER NOT NULL DEFAULT 0,
                source_name TEXT NOT NULL,
                requested_url TEXT NOT NULL DEFAULT '',
                canonical_url TEXT NOT NULL DEFAULT '',
                access_mode TEXT NOT NULL DEFAULT '',
                requires_api_key INTEGER NOT NULL DEFAULT 0,
                state TEXT NOT NULL DEFAULT 'Idle',
                resume_cursor TEXT NOT NULL DEFAULT '',
                discovered_count INTEGER NOT NULL DEFAULT 0,
                with_stream_count INTEGER NOT NULL DEFAULT 0,
                verified_working_count INTEGER NOT NULL DEFAULT 0,
                verified_unstable_count INTEGER NOT NULL DEFAULT 0,
                verified_failed_count INTEGER NOT NULL DEFAULT 0,
                duplicate_count INTEGER NOT NULL DEFAULT 0,
                backup_enriched_count INTEGER NOT NULL DEFAULT 0,
                added_count INTEGER NOT NULL DEFAULT 0,
                last_error TEXT NOT NULL DEFAULT '',
                notes TEXT NOT NULL DEFAULT '',
                api_documentation_note TEXT NOT NULL DEFAULT '',
                updated_at_utc TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS processed_items (
                source_id TEXT NOT NULL,
                item_key TEXT NOT NULL,
                outcome TEXT NOT NULL DEFAULT '',
                processed_at_utc TEXT NOT NULL,
                PRIMARY KEY (source_id, item_key)
            );
            """;
        cmd.ExecuteNonQuery();

        var now = DateTime.UtcNow.ToString("O");
        foreach (var d in descriptors)
        {
            using var up = conn.CreateCommand();
            up.CommandText = """
                INSERT OR IGNORE INTO source_import_state (
                    source_id, order_index, source_name, requested_url, canonical_url,
                    access_mode, requires_api_key, state, notes, api_documentation_note, updated_at_utc
                ) VALUES ($id, $ord, $name, $req, $can, $mode, $reqKey, $state, $notes, $doc, $now);
                """;
            up.Parameters.AddWithValue("$id", d.SourceId);
            up.Parameters.AddWithValue("$ord", d.OrderIndex);
            up.Parameters.AddWithValue("$name", d.DisplayName);
            up.Parameters.AddWithValue("$req", d.RequestedUrl);
            up.Parameters.AddWithValue("$can", d.CanonicalUrl);
            up.Parameters.AddWithValue("$mode", d.AccessMode.ToString());
            up.Parameters.AddWithValue("$reqKey", d.RequiresApiKey ? 1 : 0);
            up.Parameters.AddWithValue("$state", d.RequiresApiKey ? SourceImportStateKind.RequiresApiKey.ToString() : SourceImportStateKind.Idle.ToString());
            up.Parameters.AddWithValue("$notes", d.RobotsPolicySummary);
            up.Parameters.AddWithValue("$doc", d.ApiDocumentationNote);
            up.Parameters.AddWithValue("$now", now);
            up.ExecuteNonQuery();
        }
    }

    public async Task<IReadOnlyList<SourceImportRecord>> GetAllRecordsAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            return await Task.Run(() =>
            {
                var list = new List<SourceImportRecord>();
                using var conn = new SqliteConnection(_connectionString);
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM source_import_state ORDER BY order_index ASC, source_name ASC;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    Enum.TryParse<SourceAccessMode>(r.GetString(r.GetOrdinal("access_mode")), true, out var mode);
                    Enum.TryParse<SourceImportStateKind>(r.GetString(r.GetOrdinal("state")), true, out var state);
                    list.Add(new SourceImportRecord
                    {
                        SourceId = r.GetString(r.GetOrdinal("source_id")),
                        OrderIndex = r.GetInt32(r.GetOrdinal("order_index")),
                        SourceName = r.GetString(r.GetOrdinal("source_name")),
                        RequestedUrl = r.GetString(r.GetOrdinal("requested_url")),
                        CanonicalUrl = r.GetString(r.GetOrdinal("canonical_url")),
                        AccessMode = mode,
                        RequiresApiKey = r.GetInt32(r.GetOrdinal("requires_api_key")) != 0,
                        State = state,
                        ResumeCursor = r.GetString(r.GetOrdinal("resume_cursor")),
                        DiscoveredCount = r.GetInt32(r.GetOrdinal("discovered_count")),
                        WithStreamCount = r.GetInt32(r.GetOrdinal("with_stream_count")),
                        VerifiedWorkingCount = r.GetInt32(r.GetOrdinal("verified_working_count")),
                        VerifiedUnstableCount = r.GetInt32(r.GetOrdinal("verified_unstable_count")),
                        VerifiedFailedCount = r.GetInt32(r.GetOrdinal("verified_failed_count")),
                        DuplicateCount = r.GetInt32(r.GetOrdinal("duplicate_count")),
                        BackupEnrichedCount = r.GetInt32(r.GetOrdinal("backup_enriched_count")),
                        AddedCount = r.GetInt32(r.GetOrdinal("added_count")),
                        LastError = r.GetString(r.GetOrdinal("last_error")),
                        Notes = r.GetString(r.GetOrdinal("notes")),
                        ApiDocumentationNote = r.GetString(r.GetOrdinal("api_documentation_note")),
                        UpdatedAtUtc = r.GetString(r.GetOrdinal("updated_at_utc"))
                    });
                }
                return (IReadOnlyList<SourceImportRecord>)list;
            }, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task SaveRecordAsync(SourceImportRecord rec, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await Task.Run(() =>
            {
                using var conn = new SqliteConnection(_connectionString);
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT OR REPLACE INTO source_import_state (
                        source_id, order_index, source_name, requested_url, canonical_url,
                        access_mode, requires_api_key, state, resume_cursor,
                        discovered_count, with_stream_count, verified_working_count, verified_unstable_count,
                        verified_failed_count, duplicate_count, backup_enriched_count, added_count,
                        last_error, notes, api_documentation_note, updated_at_utc
                    ) VALUES (
                        $id, $ord, $name, $req, $can,
                        $mode, $reqKey, $state, $cursor,
                        $disc, $ws, $vw, $vu,
                        $vf, $dup, $bak, $add,
                        $err, $notes, $doc, $now
                    );
                    """;
                cmd.Parameters.AddWithValue("$id", rec.SourceId);
                cmd.Parameters.AddWithValue("$ord", rec.OrderIndex);
                cmd.Parameters.AddWithValue("$name", rec.SourceName);
                cmd.Parameters.AddWithValue("$req", rec.RequestedUrl);
                cmd.Parameters.AddWithValue("$can", rec.CanonicalUrl);
                cmd.Parameters.AddWithValue("$mode", rec.AccessMode.ToString());
                cmd.Parameters.AddWithValue("$reqKey", rec.RequiresApiKey ? 1 : 0);
                cmd.Parameters.AddWithValue("$state", rec.State.ToString());
                cmd.Parameters.AddWithValue("$cursor", rec.ResumeCursor ?? string.Empty);
                cmd.Parameters.AddWithValue("$disc", rec.DiscoveredCount);
                cmd.Parameters.AddWithValue("$ws", rec.WithStreamCount);
                cmd.Parameters.AddWithValue("$vw", rec.VerifiedWorkingCount);
                cmd.Parameters.AddWithValue("$vu", rec.VerifiedUnstableCount);
                cmd.Parameters.AddWithValue("$vf", rec.VerifiedFailedCount);
                cmd.Parameters.AddWithValue("$dup", rec.DuplicateCount);
                cmd.Parameters.AddWithValue("$bak", rec.BackupEnrichedCount);
                cmd.Parameters.AddWithValue("$add", rec.AddedCount);
                cmd.Parameters.AddWithValue("$err", rec.LastError ?? string.Empty);
                cmd.Parameters.AddWithValue("$notes", rec.Notes ?? string.Empty);
                cmd.Parameters.AddWithValue("$doc", rec.ApiDocumentationNote ?? string.Empty);
                cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
                cmd.ExecuteNonQuery();
            }, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<bool> IsItemProcessedAsync(string sourceId, string itemKey, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM processed_items WHERE source_id = $sid AND item_key = $key LIMIT 1;";
            cmd.Parameters.AddWithValue("$sid", sourceId);
            cmd.Parameters.AddWithValue("$key", itemKey);
            return cmd.ExecuteScalar() is not null;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task MarkItemProcessedAsync(string sourceId, string itemKey, string outcome, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO processed_items (source_id, item_key, outcome, processed_at_utc) VALUES ($sid, $key, $out, $now);";
            cmd.Parameters.AddWithValue("$sid", sourceId);
            cmd.Parameters.AddWithValue("$key", itemKey);
            cmd.Parameters.AddWithValue("$out", outcome);
            cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            cmd.ExecuteNonQuery();
        }
        finally
        {
            _lock.Release();
        }
    }

    public static string SerializeSummaryReport(IReadOnlyList<SourceImportRecord> records) =>
        JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true });
}
