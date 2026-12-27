// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

namespace DareWorldRadio.Models;

public enum NavigationSection
{
    Home,
    AllStations,
    RadioNetworks,
    Countries,
    Continents,
    Cities,
    Genres,
    Languages,
    Categories,
    Popular,
    Favorites,
    RecentlyPlayed,
    MyStations,
    Recordings,
    History,
    WhatsNew,
    Settings,
    Support,
    About,
    License,
    Community
}

public enum RecordingFormat
{
    Mp3,
    Aac,
    Ogg,
    Wav,
    Avi,
    Flac,
    Opus,
    Original
}

public enum RecordingMode
{
    SingleFile,
    SplitByTrack,
    SingleSong
}

public enum MenuLayoutMode
{
    ClassicMenu,
    LegacySidebar
}

public enum MinimizeBehavior
{
    MinimizeToTaskbar,
    MinimizeToTray
}

public enum ProposalEmailClient
{
    DefaultWindows = 0,
    MicrosoftOutlook = 1,
    MozillaThunderbird = 2
}

public enum VolumeBoostLevel
{
    Off = 0,
    Low = 1,
    Medium = 2,
    High = 3
}

public enum TimerEndAction
{
    StopPlayback = 0,
    StopRecording = 1,
    ExitApplication = 2,
    SleepComputer = 3,
    ShutdownComputer = 4
}

public enum ScheduleRecurrence
{
    OneTime = 0,
    Daily = 1,
    Weekly = 2,
    Monthly = 3
}

public enum RecordingStatus
{
    Idle,
    Connecting,
    Probing,
    Recording,
    Paused,
    Reconnecting,
    Stopping,
    Completed,
    Interrupted,
    Error
}

public sealed class RecordingItem
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Format { get; set; } = "MP3";
    public long FileSizeBytes { get; set; }
    public DateTime CreatedLocal { get; set; }

    public string CreatedDisplay => CreatedLocal.ToString("dd.MM.yyyy. HH:mm");

    public string FileSizeDisplay
    {
        get
        {
            if (FileSizeBytes < 1024) return $"{FileSizeBytes} B";
            if (FileSizeBytes < 1024 * 1024) return $"{FileSizeBytes / 1024.0:0.0} KB";
            return $"{FileSizeBytes / (1024.0 * 1024.0):0.00} MB";
        }
    }

    public string AccessibleLabel => $"{DisplayName}, {Format}, {FileSizeDisplay}, {CreatedDisplay}";
    public override string ToString() => AccessibleLabel;
}

public enum SearchField
{
    All,
    Name,
    Country,
    City,
    Genre,
    Language
}

public enum PopularSubMode
{
    MostPopular,
    MostListened,
    RecentlyAdded
}

public enum StationSortBy
{
    Popularity,
    Name,
    Listeners,
    RecentlyAdded
}

public enum PlaybackStatus
{
    Stopped,
    Connecting,
    Buffering,
    Playing,
    Paused,
    Reconnecting,
    Error
}

public enum CloseBehavior
{
    ExitApplication,
    MinimizeToTray,
    AskEveryTime
}

public enum AppTheme
{
    Light,
    Dark,
    Blue,
    Green,
    HighContrast,
    System
}

public enum AutoRefreshInterval
{
    Disabled = 0,
    Daily = 1,
    Every3Days = 3,
    Weekly = 7,
    Every14Days = 14,
    Monthly = 30
}

public sealed class FavoriteCategory
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public int StationCount { get; set; }

    public string DisplayNameWithCount => $"{Name} ({StationCount})";
    public override string ToString() => DisplayNameWithCount;
}

public sealed class ListeningHistoryEntry
{
    public long Id { get; set; }
    public string StationUuid { get; set; } = string.Empty;
    public string StationName { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string Codec { get; set; } = string.Empty;
    public int Bitrate { get; set; }
    public DateTime PlayedAtUtc { get; set; }

    public string LocalTimeDisplay => PlayedAtUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm");

    public string AccessibleLabel => $"{StationName}, {Country}, {LocalTimeDisplay}";
    public override string ToString() => AccessibleLabel;
}

public sealed class FacetCount
{
    public string Key { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int Count { get; set; }

    public string DisplayWithCount => $"{DisplayName} ({Count:N0})";
    public override string ToString() => DisplayWithCount;
}

public sealed class StationQuery
{
    public string? SearchText { get; set; }
    public SearchField SearchField { get; set; } = SearchField.All;
    public string? Continent { get; set; }
    public string? Country { get; set; }
    public string? CountryCode { get; set; }
    public IReadOnlyList<string>? CountryCodes { get; set; }
    public string? City { get; set; }
    public string? Genre { get; set; }
    public string? Language { get; set; }
    public string? Category { get; set; }
    public bool OnlyWorking { get; set; } = true;
    public StationSortBy SortBy { get; set; } = StationSortBy.Popularity;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 250;
    public bool CustomOnly { get; set; }
}

public sealed class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 100;
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));
}

public sealed class DatabaseStats
{
    public int TotalStations { get; set; }
    public int TotalCountries { get; set; }
    public int TotalCities { get; set; }
    public int TotalLanguages { get; set; }
    public int TotalFavorites { get; set; }
    public int TotalCustomStations { get; set; }
    public DateTime? LastSyncUtc { get; set; }
}

public sealed class DeletedFavoriteEntry
{
    public long Id { get; set; }
    public string StationUuid { get; set; } = string.Empty;
    public string CategoryId { get; set; } = "default";
    public string Name { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Codec { get; set; } = string.Empty;
    public int Bitrate { get; set; }
    public DateTime DeletedAtUtc { get; set; }

    public string DeletedAtDisplay => DeletedAtUtc == DateTime.MinValue
        ? "-"
        : DeletedAtUtc.ToLocalTime().ToString("dd.MM.yyyy. HH:mm");

    public string LocationDisplay =>
        !string.IsNullOrWhiteSpace(City) && !string.IsNullOrWhiteSpace(Country)
            ? $"{City}, {Country}"
            : (!string.IsNullOrWhiteSpace(Country) ? Country : City);

    public string AccessibleLabel => $"{Name}, {LocationDisplay}, {DeletedAtDisplay}";
    public override string ToString() => AccessibleLabel;
}
