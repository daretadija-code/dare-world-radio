// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using CommunityToolkit.Mvvm.ComponentModel;

namespace DareWorldRadio.Models;

public partial class RadioStation : ObservableObject
{
    public string StationUuid { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string UrlResolved { get; set; } = string.Empty;
    public string Homepage { get; set; } = string.Empty;
    public string Favicon { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;
    public string Continent { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Categories { get; set; } = string.Empty;
    public string Codec { get; set; } = string.Empty;
    public int Bitrate { get; set; }
    public int Votes { get; set; }
    public int ClickCount { get; set; }
    public int ClickTrend { get; set; }
    public bool LastCheckOk { get; set; } = true;
    public string LastChangeTime { get; set; } = string.Empty;
    public bool IsHls { get; set; }
    public bool IsCustom { get; set; }
    public string Source { get; set; } = "radio-browser.info";
    public string AddedAtUtc { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Frequency { get; set; } = string.Empty;
    public string Sources { get; set; } = string.Empty;
    public string LastCheckedUtc { get; set; } = string.Empty;
    public string HealthStatus { get; set; } = "working";
    public string BackupUrl1 { get; set; } = string.Empty;
    public string BackupUrl2 { get; set; } = string.Empty;
    public int SampleRate { get; set; }
    public int Channels { get; set; }
    public string StreamHealthCategory { get; set; } = string.Empty;
    public int FavoriteSortOrder { get; set; }
    public string FavoriteCategoryId { get; set; } = string.Empty;
    public string FavoriteCategoryName { get; set; } = string.Empty;
    /// <summary>
    /// True when this favorited station is no longer present in the central catalog,
    /// yet strictly preserved locally with its saved metadata and URL snapshot.
    /// </summary>
    public bool IsMissingFromCatalog { get; set; }

    [ObservableProperty]
    private bool _isFavorite;

    [ObservableProperty]
    private bool _isChecked;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private string _playbackStatusText = string.Empty;

    public string EffectiveStreamUrl => !string.IsNullOrWhiteSpace(UrlResolved) ? UrlResolved : Url;

    /// <summary>
    /// Returns ordered distinct fallback stream candidates (Original Url, BackupUrl1, BackupUrl2)
    /// excluding empty values so failover proceeds cleanly Primary -> Backup 1 -> Backup 2 without loops.
    /// </summary>
    public IReadOnlyList<(string Url, int SlotIndex)> GetOrderedFallbackUrls()
    {
        var list = new List<(string Url, int SlotIndex)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var primary = EffectiveStreamUrl.Trim();
        if (!string.IsNullOrWhiteSpace(primary)) seen.Add(primary);

        void TryAdd(string? candidate, int slot)
        {
            var trimmed = candidate?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(trimmed) && seen.Add(trimmed))
            {
                list.Add((trimmed, slot));
            }
        }

        TryAdd(Url, 0);
        TryAdd(BackupUrl1, 1);
        TryAdd(BackupUrl2, 2);
        return list;
    }

    public string LocalizedCountry =>
        Services.CountryLocalizationService.GetLocalizedCountryName(CountryCode, Country);

    public string LocalizedCity =>
        Services.CountryLocalizationService.GetLocalizedCityName(City);

    public string DisplayLocation
    {
        get
        {
            var city = LocalizedCity;
            var country = LocalizedCountry;
            if (!string.IsNullOrWhiteSpace(city) && !string.IsNullOrWhiteSpace(country))
                return $"{city}, {country}";
            if (!string.IsNullOrWhiteSpace(country))
                return country;
            if (!string.IsNullOrWhiteSpace(city))
                return city;
            return "-";
        }
    }

    public string DisplayFormat
    {
        get
        {
            var codec = string.IsNullOrWhiteSpace(Codec) ? "STREAM" : Codec.ToUpperInvariant();
            return Bitrate > 0 ? $"{codec} • {Bitrate} kbps" : codec;
        }
    }

    public string DisplayGenre => string.IsNullOrWhiteSpace(Tags) ? "-" : Tags;

    /// <summary>
    /// Accessible description announced by NVDA and JAWS when navigating the station list.
    /// </summary>
    public string AccessibleLabel
    {
        get
        {
            var loc = Services.LocalizationService.Instance;
            var parts = new List<string> { Name };
            var country = LocalizedCountry;
            var city = LocalizedCity;
            if (!string.IsNullOrWhiteSpace(country)) parts.Add(country);
            if (!string.IsNullOrWhiteSpace(city) && !city.Equals(country, StringComparison.OrdinalIgnoreCase)) parts.Add(city);
            if (!string.IsNullOrWhiteSpace(Tags)) parts.Add(Tags);
            if (!string.IsNullOrWhiteSpace(Codec))
                parts.Add(Bitrate > 0 ? $"{Codec} {Bitrate} kbps" : Codec);
            if (IsPlaying)
                parts.Add(string.IsNullOrWhiteSpace(PlaybackStatusText) ? (loc?["Status_Playing"] ?? "Playing") : PlaybackStatusText);
            if (IsFavorite)
                parts.Add(loc?["A11y_FavoriteBadge"] ?? "Favorite");
            if (IsMissingFromCatalog)
                parts.Add(loc?["Fav_MissingFromCatalogBadge"] ?? "Nije više u centralnom katalogu, sačuvano u omiljenima");
            if (IsChecked)
                parts.Add(loc?["A11y_CheckedBadge"] ?? "Selected");
            return string.Join(", ", parts);
        }
    }

    public void RefreshLocalizedProperties()
    {
        OnPropertyChanged(nameof(LocalizedCountry));
        OnPropertyChanged(nameof(LocalizedCity));
        OnPropertyChanged(nameof(DisplayLocation));
        OnPropertyChanged(nameof(AccessibleLabel));
    }

    partial void OnIsFavoriteChanged(bool value) => OnPropertyChanged(nameof(AccessibleLabel));
    partial void OnIsCheckedChanged(bool value) => OnPropertyChanged(nameof(AccessibleLabel));
    partial void OnIsPlayingChanged(bool value) => OnPropertyChanged(nameof(AccessibleLabel));
    partial void OnPlaybackStatusTextChanged(string value) => OnPropertyChanged(nameof(AccessibleLabel));

    public override string ToString() => AccessibleLabel;
}
