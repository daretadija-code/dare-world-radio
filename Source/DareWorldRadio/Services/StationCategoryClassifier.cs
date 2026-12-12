// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

/// <summary>
/// Classifies radio stations into structured listener categories:
/// National, Local, News, Music, Sports, and Entertainment.
/// </summary>
public static class StationCategoryClassifier
{
    public const string National = "national";
    public const string Local = "local";
    public const string News = "news";
    public const string Music = "music";
    public const string Sports = "sports";
    public const string Entertainment = "entertainment";
    public const string RecentlyAdded = "recently_added";
    public const string ExYu = "exyu";
    public const string Diaspora = "diaspora";

    public static readonly string[] OrderedCategories =
    [
        ExYu,
        Diaspora,
        RecentlyAdded,
        National,
        Local,
        News,
        Music,
        Sports,
        Entertainment
    ];

    private static readonly string[] DiasporaMarkers =
    [
        "dijaspora", "diaspora", "ex-yu", "exyu", "balkan", "narodna", "sevdah", "izvorna",
        "krajiska", "starogradska", "zabavna", "yugo", "jugo", "srpski", "srpska", "bosanski",
        "bosanska", "hrvatski", "hrvatska", "makedonski", "slovenija", "beograd", "sarajevo", "zagreb"
    ];

    private static readonly HashSet<string> XyuCodes = new(["RS", "ME", "BA", "SI", "MK", "HR"], StringComparer.OrdinalIgnoreCase);

    private static readonly string[] NationalNameMarkers =
    [
        "radio beograd", "rts ", "rts-", "beograd 1", "beograd 2", "beograd 202", "radio novi sad",
        "hrvatski radio", "hrt ", "hrt-", "bhrt", "bh radio", "radio federacije", "rtrs",
        "radio crne gore", "rtcg", "makedonsko radio", "mrt ", "radio slovenija", "rtv slovenija", "val 202",
        "deutschlandfunk", "dlf ", "wdr ", "ndr ", "swr ", "mdr ", "rbb ", "br-klassik", "bayern 1", "bayern 2", "bayern 3",
        "orf ", "oe1", "oe3", "hitradio o3", "fm4", "srf ", "rsi rete", "rts la 1", "rts espace",
        "radio france", "france inter", "france info", "france culture", "france musique", "france bleu", "rfi ",
        "rai radio", "bbc radio", "bbc world", "npr ", "cbc radio", "abc radio", "abc classic", "triple j", "sbs radio"
    ];

    private static readonly string[] NationalTagMarkers =
    [
        "national", "public radio", "state radio", "public broadcaster", "nacionalni", "drzavni", "javni servis"
    ];

    private static readonly string[] LocalTagMarkers =
    [
        "local", "regional", "community", "city", "lokalni", "lokalna", "gradski", "regionalni", "campus", "college"
    ];

    private static readonly string[] NewsMarkers =
    [
        "news", "info", "information", "talk", "politics", "vesti", "informativ", "aktuel", "aktuell",
        "nachrichten", "actualite", "journal", "noticias", "notizie", "novosti", "public affairs", "business", "weather"
    ];

    private static readonly string[] SportsMarkers =
    [
        "sport", "sports", "football", "soccer", "basketball", "tennis", "fudbal", "kosarka", "rukomet",
        "espn", "talksport", "rmc sport", "radio marca", "motorsport", "hockey", "baseball", "cricket"
    ];

    private static readonly string[] EntertainmentMarkers =
    [
        "entertainment", "comedy", "variety", "culture", "lifestyle", "party", "fun", "show", "zabav",
        "humor", "cabaret", "top 40", "top40", "hits", "chart", "chill", "lounge", "retro", "club", "festival", "podcast"
    ];

    private static readonly string[] MusicMarkers =
    [
        "music", "muzika", "musik", "musique", "musica", "pop", "rock", "folk", "jazz", "classical", "klasika",
        "dance", "electronic", "techno", "house", "trance", "metal", "blues", "country", "hiphop", "hip-hop",
        "rap", "rnb", "soul", "funk", "reggae", "indie", "alternative", "oldies", "60s", "70s", "80s", "90s", "00s",
        "ambient", "narodna", "zabavna", "ex-yu", "exyu", "balkan", "sevdah", "tambura", "schlager", "chanson",
        "disco", "latin", "salsa", "acoustic", "piano", "instrumental", "soundtrack", "hits", "top 40", "world music"
    ];

    public static string Classify(RadioStation station)
    {
        return Classify(station.Name, station.Tags, station.City, station.CountryCode);
    }

    public static string Classify(string? name, string? tags, string? city, string? countryCode)
    {
        var categories = new List<string>(4);
        var normName = CountryLocalizationService.NormalizeSearchText(name ?? string.Empty);
        var normTags = CountryLocalizationService.NormalizeSearchText(tags ?? string.Empty);
        var combined = $"{normName} {normTags}";

        var isNational = MatchesAny(normName, NationalNameMarkers) || MatchesAny(normTags, NationalTagMarkers);
        if (isNational)
        {
            categories.Add(National);
        }

        var isLocal = MatchesAny(normTags, LocalTagMarkers) ||
                      (!isNational && !string.IsNullOrWhiteSpace(city));
        if (isLocal)
        {
            categories.Add(Local);
        }

        if (MatchesAny(combined, NewsMarkers))
        {
            categories.Add(News);
        }

        if (MatchesAny(combined, SportsMarkers))
        {
            categories.Add(Sports);
        }

        if (MatchesAny(combined, EntertainmentMarkers))
        {
            categories.Add(Entertainment);
        }

        if (MatchesAny(combined, MusicMarkers) ||
            (!categories.Contains(News) && !categories.Contains(Sports)))
        {
            categories.Add(Music);
        }

        var cc = (countryCode ?? string.Empty).Trim().ToUpperInvariant();
        if (XyuCodes.Contains(cc))
        {
            categories.Add(ExYu);
        }
        else if (MatchesAny(combined, DiasporaMarkers))
        {
            categories.Add(Diaspora);
            if (combined.Contains("exyu", StringComparison.Ordinal) ||
                combined.Contains("ex-yu", StringComparison.Ordinal) ||
                combined.Contains("balkan", StringComparison.Ordinal))
            {
                categories.Add(ExYu);
            }
        }

        return string.Join(",", categories.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    public static string GetLocalizationKey(string categoryKey) => categoryKey.ToLowerInvariant() switch
    {
        ExYu => "Cat_ExYu",
        Diaspora => "Cat_Diaspora",
        RecentlyAdded => "Cat_RecentlyAdded",
        National => "Cat_National",
        Local => "Cat_Local",
        News => "Cat_News",
        Music => "Cat_Music",
        Sports => "Cat_Sports",
        Entertainment => "Cat_Entertainment",
        _ => "Filter_All"
    };

    private static bool MatchesAny(string normalizedText, string[] markers)
    {
        if (string.IsNullOrWhiteSpace(normalizedText)) return false;
        foreach (var marker in markers)
        {
            if (normalizedText.Contains(marker, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}
