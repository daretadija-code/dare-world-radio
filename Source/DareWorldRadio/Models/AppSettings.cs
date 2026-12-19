// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

namespace DareWorldRadio.Models;

public sealed class ShortcutActionNames
{
    public const string FocusSearch = "FocusSearch";
    public const string PlayPause = "PlayPause";
    public const string Stop = "Stop";
    public const string VolumeUp = "VolumeUp";
    public const string VolumeDown = "VolumeDown";
    public const string ToggleMute = "ToggleMute";
    public const string ToggleFavorite = "ToggleFavorite";
    public const string RefreshDatabase = "RefreshDatabase";
    public const string OpenHistory = "OpenHistory";
    public const string OpenFavorites = "OpenFavorites";
    public const string ToggleRecording = "ToggleRecording";
    public const string OpenRecordings = "OpenRecordings";
    public const string CopyStreamUrl = "CopyStreamUrl";
    public const string PlayRandomStation = "PlayRandomStation";
    public const string CheckUpdates = "CheckUpdates";
    public const string ToggleVoiceCommands = "ToggleVoiceCommands";
    public const string NextStation = "NextStation";
    public const string PreviousStation = "PreviousStation";
}

public sealed class AppSettings
{
    // General
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public bool RememberWindowBounds { get; set; } = true;
    public bool RememberNavigationPosition { get; set; } = true;
    public double WindowWidth { get; set; } = 1280;
    public double WindowHeight { get; set; } = 820;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool WindowMaximized { get; set; }
    public string LanguageCode { get; set; } = "en";

    // Playback
    public int DefaultVolume { get; set; } = 75;
    public int LastVolume { get; set; } = 75;
    public bool AutoConnectLastStation { get; set; }
    public string LastPlayedStationUuid { get; set; } = string.Empty;
    public string LastPlayedStationName { get; set; } = string.Empty;
    public string LastPlayedStationUrl { get; set; } = string.Empty;
    public string LastPlayedStationCountry { get; set; } = string.Empty;
    public string LastPlayedStationCity { get; set; } = string.Empty;
    public bool LastPlayedWasFavoritesQueue { get; set; }
    public bool AutoReconnect { get; set; } = true;
    public int MaxReconnectAttempts { get; set; } = 4;
    public bool AutoFallbackStream { get; set; } = true;
    public bool VolumeNormalizationEnabled { get; set; } = false;
    public CloseBehavior CloseBehavior { get; set; } = CloseBehavior.ExitApplication;
    public bool ShowSongMetadata { get; set; } = true;
    public FavoriteSortMode FavoriteSortMode { get; set; } = FavoriteSortMode.AddedNewestFirst;
    public EqualizerSettings Equalizer { get; set; } = new();

    // Database
    public bool AutoRefreshDatabase { get; set; } = true;
    public AutoRefreshInterval RefreshInterval { get; set; } = AutoRefreshInterval.Weekly;
    public DateTime? LastDatabaseRefreshUtc { get; set; }
    public bool OnlyWorkingStations { get; set; } = true;

    // Voice Commands
    public string VoiceRecognitionLanguage { get; set; } = "sr-RS";

    // Appearance
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public double FontSize { get; set; } = 14;
    public bool HighContrastMode { get; set; }
    public bool EnableVisualAnimations { get; set; } = true;
    public bool ShowSplashOnStartup { get; set; } = true;
    public bool CompactMode { get; set; } = false;

    // Accessibility
    public bool AnnouncePlaybackChanges { get; set; } = true;
    public bool AnnounceSongChanges { get; set; } = true;
    public bool AccessibleNotificationsEnabled { get; set; } = true;
    public Dictionary<string, string> Shortcuts { get; set; } = CreateDefaultShortcuts();

    // Privacy
    public bool SaveListeningHistory { get; set; } = true;

    // Recording
    public string RecordingDirectory { get; set; } = string.Empty;
    public RecordingFormat RecordingFormat { get; set; } = RecordingFormat.Mp3;
    public RecordingMode RecordingMode { get; set; } = RecordingMode.SingleFile;
    public int RecordingBitrateKbps { get; set; } = 192;
    public int RecordingSegmentMinutes { get; set; } = 0;

    // Updates
    public bool CheckUpdatesOnStartup { get; set; } = true;

    // Central Problem Report Relay (optional; empty = zero-secret serverless GitHub Issue Form)
    public string ReportRelayUrl { get; set; } = string.Empty;
    public string SyncServerUrl { get; set; } = string.Empty;

    public static Dictionary<string, string> CreateDefaultShortcuts() => new(StringComparer.OrdinalIgnoreCase)
    {
        [ShortcutActionNames.FocusSearch] = "Ctrl+F",
        [ShortcutActionNames.PlayPause] = "Ctrl+P",
        [ShortcutActionNames.Stop] = "Ctrl+S",
        [ShortcutActionNames.VolumeUp] = "Ctrl+Up",
        [ShortcutActionNames.VolumeDown] = "Ctrl+Down",
        [ShortcutActionNames.ToggleMute] = "Ctrl+M",
        [ShortcutActionNames.ToggleFavorite] = "Ctrl+D",
        [ShortcutActionNames.RefreshDatabase] = "Ctrl+R",
        [ShortcutActionNames.OpenHistory] = "Ctrl+H",
        [ShortcutActionNames.OpenFavorites] = "Ctrl+O",
        [ShortcutActionNames.ToggleRecording] = "Ctrl+Shift+R",
        [ShortcutActionNames.OpenRecordings] = "Ctrl+E",
        [ShortcutActionNames.CopyStreamUrl] = "Ctrl+Shift+C",
        [ShortcutActionNames.PlayRandomStation] = "Ctrl+L",
        [ShortcutActionNames.CheckUpdates] = "Ctrl+U",
        [ShortcutActionNames.ToggleVoiceCommands] = "Ctrl+Shift+V",
        [ShortcutActionNames.NextStation] = "Ctrl+Right",
        [ShortcutActionNames.PreviousStation] = "Ctrl+Left"
    };

    public AppSettings Clone()
    {
        return new AppSettings
        {
            StartWithWindows = StartWithWindows,
            StartMinimized = StartMinimized,
            RememberWindowBounds = RememberWindowBounds,
            RememberNavigationPosition = RememberNavigationPosition,
            WindowWidth = WindowWidth,
            WindowHeight = WindowHeight,
            WindowLeft = WindowLeft,
            WindowTop = WindowTop,
            WindowMaximized = WindowMaximized,
            LanguageCode = LanguageCode,
            DefaultVolume = DefaultVolume,
            LastVolume = LastVolume,
            AutoConnectLastStation = AutoConnectLastStation,
            LastPlayedStationUuid = LastPlayedStationUuid,
            LastPlayedStationName = LastPlayedStationName,
            LastPlayedStationUrl = LastPlayedStationUrl,
            LastPlayedStationCountry = LastPlayedStationCountry,
            LastPlayedStationCity = LastPlayedStationCity,
            LastPlayedWasFavoritesQueue = LastPlayedWasFavoritesQueue,
            AutoReconnect = AutoReconnect,
            MaxReconnectAttempts = MaxReconnectAttempts,
            AutoFallbackStream = AutoFallbackStream,
            VolumeNormalizationEnabled = VolumeNormalizationEnabled,
            CloseBehavior = CloseBehavior,
            ShowSongMetadata = ShowSongMetadata,
            FavoriteSortMode = FavoriteSortMode,
            Equalizer = Equalizer?.Clone() ?? new EqualizerSettings(),
            AutoRefreshDatabase = AutoRefreshDatabase,
            RefreshInterval = RefreshInterval,
            LastDatabaseRefreshUtc = LastDatabaseRefreshUtc,
            OnlyWorkingStations = OnlyWorkingStations,
            VoiceRecognitionLanguage = VoiceRecognitionLanguage,
            Theme = Theme,
            FontSize = FontSize,
            HighContrastMode = HighContrastMode,
            EnableVisualAnimations = EnableVisualAnimations,
            ShowSplashOnStartup = ShowSplashOnStartup,
            CompactMode = CompactMode,
            AnnouncePlaybackChanges = AnnouncePlaybackChanges,
            AnnounceSongChanges = AnnounceSongChanges,
            AccessibleNotificationsEnabled = AccessibleNotificationsEnabled,
            Shortcuts = new Dictionary<string, string>(Shortcuts, StringComparer.OrdinalIgnoreCase),
            SaveListeningHistory = SaveListeningHistory,
            RecordingDirectory = RecordingDirectory,
            RecordingFormat = RecordingFormat,
            RecordingMode = RecordingMode,
            RecordingBitrateKbps = RecordingBitrateKbps,
            RecordingSegmentMinutes = RecordingSegmentMinutes,
            CheckUpdatesOnStartup = CheckUpdatesOnStartup,
            ReportRelayUrl = ReportRelayUrl,
            SyncServerUrl = SyncServerUrl
        };
    }

    public void EnsureValidDefaults()
    {
        if (DefaultVolume < 0 || DefaultVolume > 100) DefaultVolume = 75;
        if (LastVolume < 0 || LastVolume > 100) LastVolume = DefaultVolume;
        if (FontSize < 11 || FontSize > 26) FontSize = 14;
        if (MaxReconnectAttempts < 1 || MaxReconnectAttempts > 10) MaxReconnectAttempts = 4;
        if (string.IsNullOrWhiteSpace(LanguageCode)) LanguageCode = "en";
        if (string.IsNullOrWhiteSpace(VoiceRecognitionLanguage)) VoiceRecognitionLanguage = "sr-RS";
        if (RecordingBitrateKbps is not (64 or 128 or 192 or 320)) RecordingBitrateKbps = 128;
        if (RecordingSegmentMinutes is not (0 or 30 or 60 or 120)) RecordingSegmentMinutes = 0;
        if (RecordingDirectory is null) RecordingDirectory = string.Empty;
        Equalizer ??= new EqualizerSettings();
        Equalizer.EnsureValidDefaults();
        if (Shortcuts is null) Shortcuts = CreateDefaultShortcuts();
        foreach (var pair in CreateDefaultShortcuts())
        {
            if (!Shortcuts.ContainsKey(pair.Key) || string.IsNullOrWhiteSpace(Shortcuts[pair.Key]))
                Shortcuts[pair.Key] = pair.Value;
        }
    }
}
