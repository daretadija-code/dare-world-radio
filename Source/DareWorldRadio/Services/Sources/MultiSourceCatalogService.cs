// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Net.Http;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services.Sources;

/// <summary>
/// Coordinates all nine requested external radio sources through dedicated connectors,
/// tracks import state and resume checkpoints in a separate sidecar database,
/// verifies every new stream's real audio frames, performs strict deduplication preserving
/// alternative backup stream URLs, and only appends new verified stations without modifying
/// or deleting existing stations.
/// </summary>
public sealed class MultiSourceCatalogService : IDisposable
{
    private readonly HttpClient _http;
    private readonly DatabaseService _db;
    private readonly LogService _log;
    private readonly MultiSourceImportTracker _tracker;
    private readonly IReadOnlyList<IRadioSourceConnector> _connectors;

    public IReadOnlyList<IRadioSourceConnector> Connectors => _connectors;
    public MultiSourceImportTracker Tracker => _tracker;

    public MultiSourceCatalogService(AppPaths paths, DatabaseService db, LogService log)
    {
        _db = db;
        _log = log;
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate | System.Net.DecompressionMethods.Brotli,
            PooledConnectionLifetime = TimeSpan.FromMinutes(3),
            ConnectTimeout = TimeSpan.FromSeconds(10),
            MaxConnectionsPerServer = 6
        };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(25) };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"DareWorldRadio/{LicenseContentProvider.AppVersion} (+https://github.com/daretadija-code/dare-world-radio)");

        _connectors =
        [
            new RadiokoConnector(_http),
            new StreamitterConnector(_http),
            new OpenRadioConnector(_http),
            new OnlineRadioBoxConnector(_http),
            new MyTunerRadioConnector(),
            new WebRadioGuideConnector(_http),
            new RadaRadioConnector(_http),
            new BalkanRadio24Connector(_http),
            new RadioBalkanUzivoConnector(_http)
        ];

        _tracker = new MultiSourceImportTracker(paths);
        _tracker.EnsureInitialized(_connectors.Select(c => c.Descriptor).ToList());
    }

    public Task<IReadOnlyList<SourceImportRecord>> GetImportOverviewAsync(CancellationToken ct = default) =>
        _tracker.GetAllRecordsAsync(ct);

    /// <summary>
    /// Runs or resumes import for a single source in the background without blocking the UI thread.
    /// Streams are verified with deep audio-frame inspection before insertion. Existing stations are never deleted.
    /// </summary>
    public async Task<SourceImportRecord> RunSourceImportAsync(
        string sourceId,
        string? apiKey = null,
        int maxItems = 250,
        bool resume = true,
        IProgress<SourceImportProgress>? progress = null,
        CancellationToken ct = default)
    {
        var connector = _connectors.FirstOrDefault(c => c.Descriptor.SourceId.Equals(sourceId, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Unknown source id: {sourceId}", nameof(sourceId));

        var allRecords = await _tracker.GetAllRecordsAsync(ct);
        var record = allRecords.First(r => r.SourceId.Equals(connector.Descriptor.SourceId, StringComparison.OrdinalIgnoreCase));
        record.State = SourceImportStateKind.Running;
        record.LastError = string.Empty;
        await _tracker.SaveRecordAsync(record, ct);

        try
        {
            var cursor = resume ? record.ResumeCursor : string.Empty;
            var result = await connector.CollectAsync(cursor, apiKey, maxItems, progress, ct);
            record.DiscoveredCount = Math.Max(record.DiscoveredCount, result.TotalDiscovered);
            record.WithStreamCount += result.Candidates.Count;
            record.ResumeCursor = result.NextResumeCursor;
            record.Notes = result.Note;

            if (result.Candidates.Count > 0)
            {
                await VerifyDeduplicateAndAppendAsync(connector.Descriptor, record, result.Candidates, progress, ct);
            }

            record.State = result.ResultingState;
            await _tracker.SaveRecordAsync(record, ct);
            return record;
        }
        catch (OperationCanceledException)
        {
            record.State = SourceImportStateKind.Paused;
            record.Notes = "Import paused by user; resume continues from saved checkpoint.";
            await _tracker.SaveRecordAsync(record, CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            record.State = SourceImportStateKind.Failed;
            record.LastError = ex.Message;
            _log.Warn($"Multi-source import failed for {connector.Descriptor.DisplayName}.", ex);
            await _tracker.SaveRecordAsync(record, CancellationToken.None);
            return record;
        }
    }

    private async Task VerifyDeduplicateAndAppendAsync(
        RadioSourceDescriptor descriptor,
        SourceImportRecord record,
        IReadOnlyList<SourceStationCandidate> candidates,
        IProgress<SourceImportProgress>? progress,
        CancellationToken ct)
    {
        var existingAll = await _db.GetAllStationsDedupSnapshotAsync(ct);
        var urlIndex = new Dictionary<string, RadioStation>(StringComparer.OrdinalIgnoreCase);
        var nameCountryIndex = new Dictionary<string, RadioStation>(StringComparer.OrdinalIgnoreCase);

        foreach (var st in existingAll)
        {
            AddUrlKeys(urlIndex, st);
            var ncKey = BuildNameLocationKey(st.Name, st.CountryCode, st.City);
            if (!string.IsNullOrEmpty(ncKey)) nameCountryIndex.TryAdd(ncKey, st);
        }

        var toVerify = new List<RadioStation>();
        var matchedForBackup = new List<(RadioStation Existing, string AltUrl)>();

        foreach (var cand in candidates)
        {
            var urlKey = RadioBrowserApiService.NormalizeStreamUrlKey(cand.StreamUrl);
            if (string.IsNullOrEmpty(urlKey)) continue;
            if (await _tracker.IsItemProcessedAsync(descriptor.SourceId, urlKey, ct))
            {
                record.DuplicateCount++;
                continue;
            }

            if (urlIndex.ContainsKey(urlKey))
            {
                record.DuplicateCount++;
                await _tracker.MarkItemProcessedAsync(descriptor.SourceId, urlKey, "duplicate_url", ct);
                continue;
            }

            var ncKey = BuildNameLocationKey(cand.Name, cand.CountryCode, cand.City);
            if (!string.IsNullOrEmpty(ncKey) && nameCountryIndex.TryGetValue(ncKey, out var existing))
            {
                matchedForBackup.Add((existing, cand.StreamUrl));
                record.DuplicateCount++;
                await _tracker.MarkItemProcessedAsync(descriptor.SourceId, urlKey, "backup_candidate", ct);
                continue;
            }

            var station = new RadioStation
            {
                StationUuid = $"ms-{descriptor.SourceId}-{Math.Abs(urlKey.GetHashCode()):x8}-{Guid.NewGuid().ToString("N")[..6]}",
                Name = cand.Name,
                Url = cand.StreamUrl,
                UrlResolved = cand.StreamUrl,
                Homepage = cand.Homepage,
                Favicon = cand.Favicon,
                Tags = cand.Tags,
                Country = cand.Country,
                CountryCode = cand.CountryCode,
                Continent = string.IsNullOrWhiteSpace(cand.Continent) || cand.Continent == ContinentMapper.Other
                    ? ContinentMapper.ResolveContinent(cand.CountryCode, cand.Country)
                    : cand.Continent,
                City = cand.City,
                Language = cand.Language,
                Codec = cand.Codec,
                Bitrate = cand.Bitrate,
                IsHls = cand.IsHls,
                Source = descriptor.CanonicalUrl,
                Sources = descriptor.SourceId,
                AddedAtUtc = DateTime.UtcNow.ToString("O"),
                LastCheckOk = false
            };
            toVerify.Add(station);
        }

        using var auditor = new StreamCatalogAuditService();
        var toInsert = new List<RadioStation>();
        if (toVerify.Count > 0)
        {
            var report = await auditor.AuditStationsAsync(
                toVerify,
                maxConcurrency: 8,
                progress: new Progress<(int Done, int Total)>(p =>
                {
                    progress?.Report(new SourceImportProgress
                    {
                        SourceId = descriptor.SourceId,
                        SourceName = descriptor.DisplayName,
                        Discovered = record.DiscoveredCount,
                        Processed = p.Done,
                        VerifiedWorking = record.VerifiedWorkingCount,
                        Added = record.AddedCount,
                        StatusMessage = $"{descriptor.DisplayName}: verifying {p.Done}/{p.Total}"
                    });
                }),
                ct);

            var byUuid = toVerify.ToDictionary(s => s.StationUuid, StringComparer.OrdinalIgnoreCase);
            foreach (var entry in report.Entries)
            {
                var st = byUuid[entry.StationUuid];
                var urlKey = RadioBrowserApiService.NormalizeStreamUrlKey(st.EffectiveStreamUrl);
                if (entry.Category is StreamAuditCategory.ValidStream or StreamAuditCategory.AlternativeStreamFound)
                {
                    record.VerifiedWorkingCount++;
                    st.LastCheckOk = true;
                    st.HealthStatus = "working";
                    st.StreamHealthCategory = entry.CategoryLabelSr;
                    if (!string.IsNullOrWhiteSpace(entry.DetectedCodec)) st.Codec = entry.DetectedCodec;
                    if (entry.DetectedBitrateKbps > 0) st.Bitrate = entry.DetectedBitrateKbps;
                    st.SampleRate = entry.DetectedSampleRateHz;
                    st.Channels = entry.DetectedChannels;
                    st.LastCheckedUtc = entry.CheckedAtUtc.ToString("O");
                    toInsert.Add(st);
                    await _tracker.MarkItemProcessedAsync(descriptor.SourceId, urlKey, "added_working", ct);
                }
                else if (entry.Category == StreamAuditCategory.UnstableStream)
                {
                    record.VerifiedUnstableCount++;
                    st.LastCheckOk = true;
                    st.HealthStatus = "needs_review";
                    st.StreamHealthCategory = entry.CategoryLabelSr;
                    st.LastCheckedUtc = entry.CheckedAtUtc.ToString("O");
                    await _tracker.MarkItemProcessedAsync(descriptor.SourceId, urlKey, "unstable_review", ct);
                }
                else
                {
                    record.VerifiedFailedCount++;
                    await _tracker.MarkItemProcessedAsync(descriptor.SourceId, urlKey, "failed_check", ct);
                }
            }
        }

        // Strict append-only insert for verified working new stations
        if (toInsert.Count > 0)
        {
            var added = await _db.UpsertNewStationsAsync(toInsert, ct);
            record.AddedCount += added;
        }

        // Enrich empty backup slots on existing matching stations without modifying their primary stream
        if (matchedForBackup.Count > 0)
        {
            var backupAdded = await _db.EnrichBackupUrlsOnlyAsync(matchedForBackup, ct);
            record.BackupEnrichedCount += backupAdded;
        }
    }

    private static void AddUrlKeys(Dictionary<string, RadioStation> index, RadioStation st)
    {
        foreach (var raw in new[] { st.Url, st.UrlResolved, st.BackupUrl1, st.BackupUrl2 })
        {
            var k = RadioBrowserApiService.NormalizeStreamUrlKey(raw);
            if (!string.IsNullOrEmpty(k)) index.TryAdd(k, st);
        }
    }

    private static string BuildNameLocationKey(string name, string countryCode, string city)
    {
        var n = CountryLocalizationService.NormalizeSearchFieldText(name);
        if (string.IsNullOrEmpty(n)) return string.Empty;
        var cc = countryCode?.Trim().ToUpperInvariant() ?? "";
        var c = CountryLocalizationService.NormalizeSearchFieldText(city);
        return $"{n}|{cc}|{c}";
    }

    public void Dispose() => _http.Dispose();
}
