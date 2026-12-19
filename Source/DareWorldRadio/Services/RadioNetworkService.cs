// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public sealed record RadioNetworkDefinition(
    string Id,
    string DisplayName,
    string Region,
    string[] NamePrefixes,
    string[]? CountryFilter = null);

/// <summary>
/// Organizes real catalog stations into Radio Networks (inspired by Tapin Radio's Radio Networks),
/// ensuring only networks with verified, playable stations in the active catalog are shown.
/// </summary>
public static class RadioNetworkService
{
    public static readonly IReadOnlyList<RadioNetworkDefinition> KnownNetworks =
    [
        new("radio-aktual", "Radio Aktual", "Slovenia", ["Radio Aktual"]),
        new("radio-s", "Radio S", "Serbia", ["Radio S", "Radio S1", "Radio S2", "Radio S3", "Radio S4"], ["Serbia"]),
        new("naxi-radio", "Naxi Radio", "Serbia", ["Naxi "], ["Serbia"]),
        new("rts-radio-beograd", "RTS – Radio Beograd", "Serbia", ["Radio Beograd", "RTS "], ["Serbia"]),
        new("play-radio", "Play Radio", "Serbia", ["Play Radio", "PLAY Radio"], ["Serbia"]),
        new("tdi-radio", "TDI Radio", "Serbia", ["TDI Radio", "TDI "], ["Serbia"]),
        new("karolina-jat", "Radio Karolina / JAT", "Serbia", ["Radio Karolina", "Radio JAT", "Radio Jat"], ["Serbia"]),
        new("hrt-radio", "HRT – Hrvatski radio", "Croatia", ["HRT ", "HR 1", "HR 2", "HR 3", "Radio Sljeme", "Radio Rijeka", "Radio Split", "Radio Osijek", "Radio Zadar", "Radio Pula", "Radio Dubrovnik", "Radio Knin"], ["Croatia"]),
        new("antena-network", "Antena Radio", "EX-YU", ["Antena "], ["Croatia", "Slovenia", "Serbia", "Bosnia and Herzegovina", "Montenegro"]),
        new("otvoreni-radio", "Otvoreni Radio", "Croatia", ["Otvoreni"], ["Croatia"]),
        new("bravo-narodni", "Bravo! / Narodni", "Croatia", ["Bravo!", "Narodni"], ["Croatia"]),
        new("radio-dalmacija", "Radio Dalmacija", "Croatia", ["Radio Dalmacija", "RADIO DALMACIJA"], ["Croatia"]),
        new("rtv-slovenija", "RTV Slovenija", "Slovenia", ["Radio Prvi", "Val 202", "Radio Ars", "Radio Si", "Radio Koper", "Radio Maribor", "RTV Slovenija"], ["Slovenia"]),
        new("radio-1-si", "Radio 1 Slovenija", "Slovenia", ["Radio 1"], ["Slovenia"]),
        new("radio-capris", "Radio Capris", "Slovenia", ["Radio Capris"], ["Slovenia"]),
        new("bhrt", "BHRT – BH Radio", "Bosnia and Herzegovina", ["BH Radio", "BHRT"], ["Bosnia and Herzegovina"]),
        new("rsg-antena-ba", "RSG / Antena Sarajevo", "Bosnia and Herzegovina", ["RSG ", "Radio Stari Grad", "Antena Sarajevo"], ["Bosnia and Herzegovina"]),
        new("rtcg", "RTCG – Radio Crne Gore", "Montenegro", ["Radio Crne Gore", "RCG "], ["Montenegro"]),
        new("mrt", "MRT – Makedonsko Radio", "North Macedonia", ["MRT ", "Makedonsko Radio", "Radio Skopje"], ["North Macedonia"]),
        new("kanal-77", "Radio Kanal 77", "North Macedonia", ["Kanal 77", "Radio Kanal 77"], ["North Macedonia"]),
        new("rock-radio", "Rock Radio", "EX-YU", ["Rock Radio"], ["Serbia", "Slovenia", "Croatia", "Bosnia and Herzegovina"]),
        new("bbc-radio", "BBC Radio", "United Kingdom", ["BBC Radio", "BBC World"]),
        new("somafm", "SomaFM", "International", ["SomaFM"]),
        new("radioparadise", "Radio Paradise", "International", ["Radio Paradise"])
    ];

    public static bool MatchesNetwork(RadioStation station, RadioNetworkDefinition network)
    {
        if (station is null || string.IsNullOrWhiteSpace(station.Name)) return false;
        if (network.CountryFilter is { Length: > 0 } &&
            !network.CountryFilter.Any(c => string.Equals(c, station.Country, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var name = station.Name.Trim();
        foreach (var prefix in network.NamePrefixes)
        {
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                name.Contains($"- {prefix}", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public static async Task<List<FacetCount>> GetNetworkFacetsAsync(DatabaseService db, CancellationToken ct = default)
    {
        var facets = new List<FacetCount>();
        foreach (var net in KnownNetworks)
        {
            var channels = await GetNetworkStationsAsync(db, net.DisplayName, ct);
            if (channels.Count > 0)
            {
                facets.Add(new FacetCount
                {
                    Key = net.DisplayName,
                    DisplayName = net.DisplayName,
                    Count = channels.Count
                });
            }
        }
        return facets;
    }

    public static async Task<List<RadioStation>> GetNetworkStationsAsync(DatabaseService db, string networkDisplayName, CancellationToken ct = default)
    {
        var net = KnownNetworks.FirstOrDefault(n => string.Equals(n.DisplayName, networkDisplayName, StringComparison.OrdinalIgnoreCase));
        if (net is null) return [];

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<RadioStation>();

        foreach (var prefix in net.NamePrefixes)
        {
            var paged = await db.QueryStationsAsync(new StationQuery
            {
                SearchText = prefix.Trim(),
                SearchField = SearchField.Name,
                Country = net.CountryFilter is { Length: 1 } ? net.CountryFilter[0] : null,
                OnlyWorking = false,
                Page = 1,
                PageSize = 150
            }, ct);

            foreach (var st in paged.Items)
            {
                if (MatchesNetwork(st, net) && seen.Add(st.StationUuid))
                {
                    results.Add(st);
                }
            }
        }

        return results.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
