// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public enum AutoSkipDecision
{
    Proceed,
    Disabled,
    Offline,
    AlreadySkipping,
    LimitReached,
    NonSkippableError
}

public sealed record AdjacentNavigationResult(
    RadioStation? TargetStation,
    IReadOnlyList<RadioStation> UpdatedQueue,
    bool IsFavoritesQueue,
    bool SwitchedFromSingleFavoriteToCatalog,
    bool UsedCatalogFallback);

public sealed record AutoSkipCandidateResult(
    RadioStation? TargetStation,
    IReadOnlyList<RadioStation> UpdatedQueue,
    bool IsFavoritesQueue,
    bool UsedCatalogFallback);

/// <summary>
/// Pure, deterministic playback queue navigation & broken-stream auto-skip coordinator.
/// Guarantees that:
/// 1. Favorites queues with >= 2 distinct stations wrap cleanly without ever staying on the same station.
/// 2. A single-favorite queue (e.g., only AVAZ Radio in Favorites) seamlessly transitions to a different
///    station from the main catalog when Next/Previous or Auto-Skip is triggered, instead of replaying itself.
/// 3. Auto-skip detects skippable stream/network failures, guards against infinite loops and offline states,
///    tracks failed station UUIDs in the current skip chain, and falls back to the catalog when all stations
///    in the current queue have failed.
/// </summary>
public static class PlaybackQueueNavigator
{
    public const int DefaultMaxConsecutiveAutoSkips = 10;

    public static bool IsSameStation(RadioStation? a, RadioStation? b)
    {
        if (a is null || b is null) return false;
        if (!string.IsNullOrWhiteSpace(a.StationUuid) && !string.IsNullOrWhiteSpace(b.StationUuid))
        {
            return string.Equals(a.StationUuid, b.StationUuid, StringComparison.OrdinalIgnoreCase);
        }
        return !string.IsNullOrWhiteSpace(a.EffectiveStreamUrl) &&
               string.Equals(a.EffectiveStreamUrl, b.EffectiveStreamUrl, StringComparison.OrdinalIgnoreCase);
    }

    public static List<RadioStation> DeduplicateByUuid(IEnumerable<RadioStation>? source)
    {
        var result = new List<RadioStation>();
        if (source is null) return result;
        var seenUuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var station in source)
        {
            if (station is null) continue;
            var key = !string.IsNullOrWhiteSpace(station.StationUuid)
                ? station.StationUuid.Trim()
                : station.EffectiveStreamUrl.Trim();
            if (string.IsNullOrWhiteSpace(key)) continue;
            if (seenUuids.Add(key))
            {
                result.Add(station);
            }
        }
        return result;
    }

    public static bool IsAutoSkipEligibleError(string? messageKey)
    {
        if (string.IsNullOrWhiteSpace(messageKey)) return true;
        if (string.Equals(messageKey, "Err_NoInternet", StringComparison.OrdinalIgnoreCase)) return false;
        if (string.Equals(messageKey, "Err_AudioEngineInit", StringComparison.OrdinalIgnoreCase)) return false;
        if (messageKey.StartsWith("Rec_Err_", StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    /// <summary>
    /// Resolves the target station for Next (step >= 0) or Previous (step &lt; 0),
    /// handling Favorites (0, 1, or N stations), active queues, and catalog fallback cleanly.
    /// </summary>
    public static AdjacentNavigationResult ResolveAdjacentStation(
        int step,
        RadioStation? currentStation,
        RadioStation? selectedStation,
        bool isPlayingFavoritesQueue,
        bool isInFavoritesSection,
        IReadOnlyList<RadioStation> allFavorites,
        IReadOnlyList<RadioStation> activePlaybackQueue,
        IReadOnlyList<RadioStation> sectionList,
        IReadOnlyList<RadioStation> catalogFallback)
    {
        var normalizedStep = step >= 0 ? +1 : -1;
        var referenceStation = currentStation ?? selectedStation;
        var currentUuid = referenceStation?.StationUuid;
        var currentUrl = referenceStation?.EffectiveStreamUrl;

        var dedupFavs = DeduplicateByUuid(allFavorites);
        var dedupActive = DeduplicateByUuid(activePlaybackQueue);
        var dedupSection = DeduplicateByUuid(sectionList);
        var dedupCatalog = DeduplicateByUuid(catalogFallback);

        var currentInActive = FindStationIndex(dedupActive, currentUuid, currentUrl) >= 0;
        var currentInFavs = FindStationIndex(dedupFavs, currentUuid, currentUrl) >= 0;

        // 1. Unified Favorites queue when there are at least 2 distinct favorites
        //    and we are playing from Favorites (or currently in Favorites without an already-diverged catalog queue).
        if (dedupFavs.Count >= 2 &&
            (isPlayingFavoritesQueue || (isInFavoritesSection && (referenceStation is null || currentInFavs))))
        {
            var target = PickAdjacentDistinct(dedupFavs, normalizedStep, currentUuid, currentUrl);
            if (target is not null)
            {
                return new AdjacentNavigationResult(
                    TargetStation: target,
                    UpdatedQueue: dedupFavs,
                    IsFavoritesQueue: true,
                    SwitchedFromSingleFavoriteToCatalog: false,
                    UsedCatalogFallback: false);
            }
        }

        // 2. Single favorite (e.g., only AVAZ Radio in Favorites):
        //    - If the user already transitioned to a multi-station catalog queue and is still viewing Favorites,
        //      keep stepping through that catalog queue rather than snapping back to the 1 favorite.
        //    - If the user is playing that single favorite (or hasn't transitioned yet), seamlessly
        //      transition to the main catalog and pick a DIFFERENT station.
        var singleFavoritePlaying = dedupFavs.Count == 1 &&
                                    (isPlayingFavoritesQueue || (isInFavoritesSection && (referenceStation is null || currentInFavs)));

        if (singleFavoritePlaying)
        {
            // Prefer catalog fallback (or non-single section list) to move to a different station
            var fallbackSource = BuildCatalogPool(dedupCatalog, dedupActive, dedupSection, currentUuid, currentUrl);
            if (fallbackSource.Count > 0)
            {
                var target = PickAdjacentDistinct(fallbackSource, normalizedStep, currentUuid, currentUrl);
                if (target is not null && !IsSameByUuidOrUrl(target, currentUuid, currentUrl))
                {
                    return new AdjacentNavigationResult(
                        TargetStation: target,
                        UpdatedQueue: fallbackSource,
                        IsFavoritesQueue: false,
                        SwitchedFromSingleFavoriteToCatalog: true,
                        UsedCatalogFallback: true);
                }
            }

            // Only if the entire database genuinely has no other station at all, fall back to the single favorite
            return new AdjacentNavigationResult(
                TargetStation: dedupFavs[0],
                UpdatedQueue: dedupFavs,
                IsFavoritesQueue: true,
                SwitchedFromSingleFavoriteToCatalog: false,
                UsedCatalogFallback: false);
        }

        // 3. Multi-station active playback queue
        if (dedupActive.Count >= 2 && (currentInActive || dedupSection.Count <= 1))
        {
            var target = PickAdjacentDistinct(dedupActive, normalizedStep, currentUuid, currentUrl);
            if (target is not null && !IsSameByUuidOrUrl(target, currentUuid, currentUrl))
            {
                return new AdjacentNavigationResult(
                    TargetStation: target,
                    UpdatedQueue: dedupActive,
                    IsFavoritesQueue: false,
                    SwitchedFromSingleFavoriteToCatalog: false,
                    UsedCatalogFallback: false);
            }
        }

        // 4. Multi-station visible section list
        if (dedupSection.Count >= 2)
        {
            var target = PickAdjacentDistinct(dedupSection, normalizedStep, currentUuid, currentUrl);
            if (target is not null && !IsSameByUuidOrUrl(target, currentUuid, currentUrl))
            {
                return new AdjacentNavigationResult(
                    TargetStation: target,
                    UpdatedQueue: dedupSection,
                    IsFavoritesQueue: false,
                    SwitchedFromSingleFavoriteToCatalog: false,
                    UsedCatalogFallback: false);
            }
        }

        // 5. Fallback to full catalog when active/section list has <= 1 station
        var catalogPool = BuildCatalogPool(dedupCatalog, dedupActive, dedupSection, currentUuid, currentUrl);
        if (catalogPool.Count > 0)
        {
            var target = PickAdjacentDistinct(catalogPool, normalizedStep, currentUuid, currentUrl);
            if (target is not null)
            {
                return new AdjacentNavigationResult(
                    TargetStation: target,
                    UpdatedQueue: catalogPool,
                    IsFavoritesQueue: false,
                    SwitchedFromSingleFavoriteToCatalog: false,
                    UsedCatalogFallback: true);
            }
        }

        var singleFallback = dedupActive.FirstOrDefault() ?? dedupSection.FirstOrDefault() ?? dedupFavs.FirstOrDefault();
        return new AdjacentNavigationResult(
            TargetStation: singleFallback,
            UpdatedQueue: singleFallback is not null ? [singleFallback] : [],
            IsFavoritesQueue: false,
            SwitchedFromSingleFavoriteToCatalog: false,
            UsedCatalogFallback: false);
    }

    private static List<RadioStation> BuildCatalogPool(
        IReadOnlyList<RadioStation> catalog,
        IReadOnlyList<RadioStation> active,
        IReadOnlyList<RadioStation> section,
        string? currentUuid,
        string? currentUrl)
    {
        if (catalog.Count > 0)
        {
            var hasOther = catalog.Any(s => !IsSameByUuidOrUrl(s, currentUuid, currentUrl));
            if (hasOther) return catalog.ToList();
        }
        var combined = DeduplicateByUuid(catalog.Concat(active).Concat(section));
        return combined;
    }

    private static RadioStation? PickAdjacentDistinct(
        IReadOnlyList<RadioStation> list,
        int step,
        string? currentUuid,
        string? currentUrl)
    {
        if (list.Count == 0) return null;
        if (list.Count == 1) return list[0];

        var currentIndex = FindStationIndex(list, currentUuid, currentUrl);
        var startIndex = currentIndex < 0
            ? (step >= 0 ? 0 : list.Count - 1)
            : (currentIndex + step + list.Count) % list.Count;

        for (var offset = 0; offset < list.Count; offset++)
        {
            var idx = (startIndex + (step >= 0 ? offset : -offset) + list.Count * 2) % list.Count;
            var candidate = list[idx];
            if (!IsSameByUuidOrUrl(candidate, currentUuid, currentUrl))
            {
                return candidate;
            }
        }

        return list[startIndex];
    }

    public static int FindStationIndex(IReadOnlyList<RadioStation> list, string? uuid, string? url)
    {
        if (!string.IsNullOrWhiteSpace(uuid))
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].StationUuid, uuid, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        if (!string.IsNullOrWhiteSpace(url))
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].EffectiveStreamUrl, url, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        return -1;
    }

    public static bool IsSameByUuidOrUrl(RadioStation candidate, string? uuid, string? url)
    {
        if (!string.IsNullOrWhiteSpace(uuid) &&
            string.Equals(candidate.StationUuid, uuid, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (!string.IsNullOrWhiteSpace(url) &&
            !string.IsNullOrWhiteSpace(candidate.EffectiveStreamUrl) &&
            string.Equals(candidate.EffectiveStreamUrl, url, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return false;
    }
}

/// <summary>
/// Thread-safe state machine coordinating automatic skipping of broken/unreachable radio stations.
/// Prevents infinite skip loops, respects offline network state, avoids revisiting already-failed
/// stations within the same skip chain, and resets cleanly on successful playback or user action.
/// </summary>
public sealed class AutoSkipCoordinator
{
    private readonly object _lock = new();
    private readonly HashSet<string> _failedStationKeys = new(StringComparer.OrdinalIgnoreCase);
    private int _consecutiveSkipCount;
    private bool _isSkipping;
    private long _generation;

    public int MaxConsecutiveSkips { get; }

    public AutoSkipCoordinator(int maxConsecutiveSkips = PlaybackQueueNavigator.DefaultMaxConsecutiveAutoSkips)
    {
        MaxConsecutiveSkips = Math.Clamp(maxConsecutiveSkips, 1, 50);
    }

    public int ConsecutiveSkipCount
    {
        get { lock (_lock) return _consecutiveSkipCount; }
    }

    public bool IsSkipping
    {
        get { lock (_lock) return _isSkipping; }
    }

    public long Generation
    {
        get { lock (_lock) return _generation; }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _generation++;
            _consecutiveSkipCount = 0;
            _failedStationKeys.Clear();
            _isSkipping = false;
        }
    }

    public bool IsCurrentGeneration(long generation)
    {
        lock (_lock) return _generation == generation;
    }

    public void EndSkipAttempt()
    {
        lock (_lock)
        {
            _isSkipping = false;
        }
    }

    public AutoSkipDecision TryBeginAutoSkip(
        bool autoSkipEnabled,
        bool isNetworkAvailable,
        string? errorMessageKey,
        RadioStation? failedStation)
    {
        if (!autoSkipEnabled) return AutoSkipDecision.Disabled;
        if (!PlaybackQueueNavigator.IsAutoSkipEligibleError(errorMessageKey)) return AutoSkipDecision.NonSkippableError;
        if (!isNetworkAvailable) return AutoSkipDecision.Offline;

        lock (_lock)
        {
            if (_isSkipping) return AutoSkipDecision.AlreadySkipping;
            if (_consecutiveSkipCount >= MaxConsecutiveSkips) return AutoSkipDecision.LimitReached;

            RecordFailedLocked(failedStation);
            _consecutiveSkipCount++;
            _isSkipping = true;
            return AutoSkipDecision.Proceed;
        }
    }

    public AutoSkipCandidateResult SelectNextCandidate(
        RadioStation? failedStation,
        bool isPlayingFavoritesQueue,
        IReadOnlyList<RadioStation> preferredQueue,
        IReadOnlyList<RadioStation> catalogFallback)
    {
        lock (_lock)
        {
            RecordFailedLocked(failedStation);
            var failedUuid = failedStation?.StationUuid;
            var failedUrl = failedStation?.EffectiveStreamUrl;

            var dedupPreferred = PlaybackQueueNavigator.DeduplicateByUuid(preferredQueue);
            var nextFromPreferred = FindNextUntriedLocked(dedupPreferred, failedUuid, failedUrl);
            if (nextFromPreferred is not null)
            {
                return new AutoSkipCandidateResult(
                    TargetStation: nextFromPreferred,
                    UpdatedQueue: dedupPreferred,
                    IsFavoritesQueue: isPlayingFavoritesQueue && dedupPreferred.Count >= 2,
                    UsedCatalogFallback: false);
            }

            var dedupCatalog = PlaybackQueueNavigator.DeduplicateByUuid(catalogFallback);
            var nextFromCatalog = FindNextUntriedLocked(dedupCatalog, failedUuid, failedUrl);
            if (nextFromCatalog is not null)
            {
                return new AutoSkipCandidateResult(
                    TargetStation: nextFromCatalog,
                    UpdatedQueue: dedupCatalog,
                    IsFavoritesQueue: false,
                    UsedCatalogFallback: true);
            }

            return new AutoSkipCandidateResult(
                TargetStation: null,
                UpdatedQueue: dedupPreferred,
                IsFavoritesQueue: isPlayingFavoritesQueue,
                UsedCatalogFallback: false);
        }
    }

    private RadioStation? FindNextUntriedLocked(
        IReadOnlyList<RadioStation> list,
        string? failedUuid,
        string? failedUrl)
    {
        if (list.Count == 0) return null;
        var currentIndex = PlaybackQueueNavigator.FindStationIndex(list, failedUuid, failedUrl);
        var startIndex = currentIndex < 0 ? 0 : (currentIndex + 1) % list.Count;

        for (var i = 0; i < list.Count; i++)
        {
            var candidate = list[(startIndex + i) % list.Count];
            if (!RadioBrowserApiService.IsValidStreamUrl(candidate.EffectiveStreamUrl)) continue;
            if (IsFailedLocked(candidate)) continue;
            return candidate;
        }
        return null;
    }

    private void RecordFailedLocked(RadioStation? station)
    {
        if (station is null) return;
        if (!string.IsNullOrWhiteSpace(station.StationUuid))
            _failedStationKeys.Add($"uuid:{station.StationUuid.Trim()}");
        if (!string.IsNullOrWhiteSpace(station.EffectiveStreamUrl))
            _failedStationKeys.Add($"url:{station.EffectiveStreamUrl.Trim()}");
    }

    private bool IsFailedLocked(RadioStation station)
    {
        if (!string.IsNullOrWhiteSpace(station.StationUuid) &&
            _failedStationKeys.Contains($"uuid:{station.StationUuid.Trim()}"))
            return true;
        if (!string.IsNullOrWhiteSpace(station.EffectiveStreamUrl) &&
            _failedStationKeys.Contains($"url:{station.EffectiveStreamUrl.Trim()}"))
            return true;
        return false;
    }
}
