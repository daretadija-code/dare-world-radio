// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

/// <summary>
/// Persists the user's last navigation state (section, continent, country, city, station cursor)
/// strictly using language-independent canonical identifiers so switching UI languages never breaks restoration.
/// Stored locally on the machine — never in OneDrive or other cloud-synced folders.
/// </summary>
public sealed class NavigationState
{
    public NavigationSection LastSection { get; set; } = NavigationSection.Home;
    public string LastContinentId { get; set; } = string.Empty;
    public string LastCountryCode { get; set; } = string.Empty;
    public string LastCountryKey { get; set; } = string.Empty;
    public int LastCountryIndex { get; set; }
    public string LastCityKey { get; set; } = string.Empty;
    public int LastCityIndex { get; set; }
    public string LastPrimaryFacetKey { get; set; } = string.Empty;
    public int LastPrimaryFacetIndex { get; set; }
    public string LastStationUuid { get; set; } = string.Empty;
    public int LastStationIndex { get; set; }
    public int LastPage { get; set; } = 1;

    // Filter bar canonical state (All Stations / Popular views)
    public string FilterContinentId { get; set; } = string.Empty;
    public string FilterCountryCode { get; set; } = string.Empty;
    public string FilterCityKey { get; set; } = string.Empty;
    public DateTime SavedAtUtc { get; set; } = DateTime.UtcNow;

    public NavigationState Clone() => new()
    {
        LastSection = LastSection,
        LastContinentId = LastContinentId,
        LastCountryCode = LastCountryCode,
        LastCountryKey = LastCountryKey,
        LastCountryIndex = LastCountryIndex,
        LastCityKey = LastCityKey,
        LastCityIndex = LastCityIndex,
        LastPrimaryFacetKey = LastPrimaryFacetKey,
        LastPrimaryFacetIndex = LastPrimaryFacetIndex,
        LastStationUuid = LastStationUuid,
        LastStationIndex = LastStationIndex,
        LastPage = Math.Max(1, LastPage),
        FilterContinentId = FilterContinentId,
        FilterCountryCode = FilterCountryCode,
        FilterCityKey = FilterCityKey,
        SavedAtUtc = SavedAtUtc
    };
}

public sealed class NavigationStateService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly AppPaths _paths;
    private readonly LogService _log;
    private readonly object _ioLock = new();

    public string StateFilePath => _paths.NavigationStateFilePath;
    public bool HasSavedState { get; private set; }
    public NavigationState Current { get; private set; } = new();

    public NavigationStateService(AppPaths paths, LogService log)
    {
        _paths = paths;
        _log = log;
        Load();
    }

    public NavigationState Load()
    {
        lock (_ioLock)
        {
            try
            {
                if (File.Exists(StateFilePath))
                {
                    var json = File.ReadAllText(StateFilePath);
                    var loaded = JsonSerializer.Deserialize<NavigationState>(json, JsonOptions);
                    if (loaded is not null)
                    {
                        // Never restore modal dialog sections as the active workspace tab
                        if (loaded.LastSection is NavigationSection.Settings or NavigationSection.Support or NavigationSection.About or NavigationSection.License or NavigationSection.Community)
                        {
                            loaded.LastSection = NavigationSection.Home;
                        }
                        if (loaded.LastPage < 1) loaded.LastPage = 1;
                        Current = loaded;
                        HasSavedState = true;
                        return Current;
                    }
                }
            }
            catch (Exception ex)
            {
                _log.Warn("Could not load local navigation state; using fresh default.", ex);
            }

            Current = new NavigationState();
            HasSavedState = false;
            return Current;
        }
    }

    public void Save(NavigationState state)
    {
        if (state is null) return;
        lock (_ioLock)
        {
            try
            {
                var snapshot = state.Clone();
                snapshot.SavedAtUtc = DateTime.UtcNow;
                if (snapshot.LastSection is NavigationSection.Settings or NavigationSection.Support or NavigationSection.About or NavigationSection.License or NavigationSection.Community)
                {
                    snapshot.LastSection = NavigationSection.Home;
                }

                var dir = Path.GetDirectoryName(StateFilePath);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var json = JsonSerializer.Serialize(snapshot, JsonOptions);
                var tmpPath = StateFilePath + ".tmp";
                File.WriteAllText(tmpPath, json);
                File.Move(tmpPath, StateFilePath, overwrite: true);

                Current = snapshot;
                HasSavedState = true;
            }
            catch (Exception ex)
            {
                _log.Warn("Could not persist local navigation state.", ex);
            }
        }
    }

    public void Clear()
    {
        lock (_ioLock)
        {
            Current = new NavigationState();
            HasSavedState = false;
            try
            {
                if (File.Exists(StateFilePath))
                    File.Delete(StateFilePath);
            }
            catch { }
        }
    }

    /// <summary>
    /// Selects a matching item by canonical predicate, or safely falls back to the nearest available index
    /// if the previously selected country, city, or station is no longer in the list.
    /// </summary>
    public static T? ResolveItemWithNearestFallback<T>(
        IReadOnlyList<T> items,
        Func<T, bool> canonicalMatcher,
        int fallbackIndex) where T : class
    {
        if (items is null || items.Count == 0)
            return null;

        for (var i = 0; i < items.Count; i++)
        {
            if (canonicalMatcher(items[i]))
                return items[i];
        }

        var clamped = Math.Clamp(fallbackIndex, 0, items.Count - 1);
        return items[clamped];
    }
}
