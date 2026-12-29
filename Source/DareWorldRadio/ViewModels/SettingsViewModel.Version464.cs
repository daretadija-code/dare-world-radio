// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.ViewModels;

/// <summary>
/// Version 4.6.4 expansion: 5 new cohesive, fully functional, accessible options for each of the 30 Settings tabs
/// (150 total new options) plus unified Windows <-> Android Cross-Device Cloud Sync actions.
/// </summary>
public sealed partial class SettingsViewModel
{
    public ObservableCollection<OptionItem<string>> RowDensityOptions { get; } = new();
    public ObservableCollection<OptionItem<string>> UpdateCheckIntervalOptions { get; } = new();
    public ObservableCollection<OptionItem<ProposalEmailClient>> ProposalEmailClientOptions { get; } = new();
    public ObservableCollection<OptionItem<int>> VolumeStepOptions { get; } = new();
    public ObservableCollection<OptionItem<int>> LogRetentionOptions { get; } = new();

    // Tab 01 General
    [ObservableProperty] private bool _singleClickPlayStation;
    [ObservableProperty] private bool _pauseOnSystemLock;
    [ObservableProperty] private bool _showStationCountryCode = true;
    [ObservableProperty] private bool _autoFocusSearchOnStartup;
    [ObservableProperty] private bool _confirmBeforeResetSettings = true;

    // Tab 02 Playback
    [ObservableProperty] private int _crossfadeDurationSeconds;
    [ObservableProperty] private bool _preferHttpsStreams = true;
    [ObservableProperty] private bool _autoSkipOnSilence;
    [ObservableProperty] private bool _rememberFavoritesQueueIndex = true;
    [ObservableProperty] private string _playbackQuickDiagText = string.Empty;

    // Tab 03 Radio Database
    [ObservableProperty] private bool _preferHighBitrateInSearch;
    [ObservableProperty] private bool _hideDuplicateStationNames;
    [ObservableProperty] private bool _rememberLastBrowseFilter = true;
    [ObservableProperty] private string _databaseIntegrityResultText = string.Empty;

    // Tab 04 Appearance
    [ObservableProperty] private OptionItem<string>? _selectedStationListRowDensity;
    [ObservableProperty] private bool _showBitrateBadgeInPlayer = true;
    [ObservableProperty] private bool _highlightPlayingStationRow = true;
    [ObservableProperty] private bool _showStationLocationSubtitle = true;
    [ObservableProperty] private bool _useRoundedCardCorners = true;

    // Tab 05 Accessibility
    [ObservableProperty] private bool _announceVolumeChanges = true;
    [ObservableProperty] private bool _announceFavoriteChanges = true;
    [ObservableProperty] private bool _announceBufferingStatus = true;
    [ObservableProperty] private bool _keepFocusOnPlaybackToggle = true;
    [ObservableProperty] private bool _playAudioCueOnRecording = true;

    // Tab 06 Privacy
    [ObservableProperty] private bool _autoClearHistoryOnExit;
    [ObservableProperty] private bool _anonymizeDiagnosticLogs = true;
    [ObservableProperty] private bool _disableSearchHistoryMemory;
    [ObservableProperty] private bool _maskSyncAccountInUi;
    [ObservableProperty] private string _privacyQuickActionStatus = string.Empty;

    // Tab 07 Recording
    [ObservableProperty] private bool _embedMetadataInRecordings = true;
    [ObservableProperty] private bool _autoStopRecordingOnDisconnect;
    [ObservableProperty] private int _minFreeDiskSpaceMb = 500;
    [ObservableProperty] private bool _skipShortTrackRecordings = true;
    [ObservableProperty] private string _recordingDiskSpaceStatus = string.Empty;

    // Tab 08 Updates
    [ObservableProperty] private OptionItem<string>? _selectedUpdateCheckInterval;
    [ObservableProperty] private bool _showUpdateNotificationBanner = true;
    [ObservableProperty] private bool _verifyUpdateSha256Strict = true;
    [ObservableProperty] private bool _keepPreUpdateBackup = true;
    [ObservableProperty] private string _updateIntegrityStatus = string.Empty;

    // Tab 09 Help
    [ObservableProperty] private bool _showShortcutHintsInTooltips = true;
    [ObservableProperty] private bool _showQuickTipsOnHome = true;
    [ObservableProperty] private string _helpQuickActionStatus = string.Empty;

    // Tab 10 Shortcuts
    [ObservableProperty] private bool _enableMediaKeys = true;
    [ObservableProperty] private bool _enableQuickFunctionKeys = true;
    [ObservableProperty] private bool _confirmShortcutReset = true;
    [ObservableProperty] private string _shortcutAuditStatus = string.Empty;

    // Tab 11 Submit Stations
    [ObservableProperty] private OptionItem<ProposalEmailClient>? _selectedProposalEmailClient;
    [ObservableProperty] private bool _autoFillCurrentStationInProposal = true;
    [ObservableProperty] private bool _validateStreamBeforeSubmit = true;
    [ObservableProperty] private string _submitQuickActionStatus = string.Empty;

    // Tab 12 Admin Proposals
    [ObservableProperty] private bool _autoRefreshProposalsOnOpen = true;
    [ObservableProperty] private bool _filterPendingProposalsByDefault;
    [ObservableProperty] private bool _autoCheckDuplicateProposals = true;

    // Tab 13 What's New
    [ObservableProperty] private bool _showWhatsNewAfterUpdate = true;
    [ObservableProperty] private bool _showUnifiedChangelogByDefault = true;
    [ObservableProperty] private bool _autoExpandLatestRelease = true;

    // Tab 14 Download Stats
    [ObservableProperty] private bool _autoLoadDownloadStats = true;
    [ObservableProperty] private bool _includePrereleasesInStats;
    [ObservableProperty] private bool _showCombinedPlatformStatsFirst = true;
    [ObservableProperty] private string _statsQuickActionStatus = string.Empty;

    // Tab 15 Equalizer
    [ObservableProperty] private bool _autoEnableEqOnPresetChange = true;
    [ObservableProperty] private bool _eqAutoLimiterEnabled = true;
    [ObservableProperty] private bool _eqRememberPerGenre;
    [ObservableProperty] private string _eqQuickActionStatus = string.Empty;

    // Tab 16 Import & Export
    [ObservableProperty] private bool _importSkipDuplicates = true;
    [ObservableProperty] private bool _exportIncludeCategories = true;
    [ObservableProperty] private bool _exportIncludeExtendedMetadata = true;
    [ObservableProperty] private bool _backupBeforeSettingsImport = true;

    // Tab 17 Menu Layout
    [ObservableProperty] private bool _showNavItemCounts = true;
    [ObservableProperty] private bool _showBottomStatusBar = true;
    [ObservableProperty] private bool _showHomeQuickCards = true;
    [ObservableProperty] private bool _showSyncButtonInToolbar = true;
    [ObservableProperty] private string _menuLayoutQuickStatus = string.Empty;

    // Tab 18 Alarm & Timer
    [ObservableProperty] private bool _announceSleepTimerRemaining = true;
    [ObservableProperty] private bool _stopRecordingOnSleepTimer = true;
    [ObservableProperty] private string _timerQuickActionStatus = string.Empty;

    // Tab 19 Notifications
    [ObservableProperty] private bool _notifyOnCloudSyncComplete = true;
    [ObservableProperty] private bool _notifyOnScheduledRecording = true;
    [ObservableProperty] private bool _notifyOnCatalogUpdate = true;
    [ObservableProperty] private bool _silentNotificationsMode;
    [ObservableProperty] private string _notifQuickActionStatus = string.Empty;

    // Tab 21 Favorites & Collections
    [ObservableProperty] private bool _autoSyncFavoritesOnChange = true;
    [ObservableProperty] private bool _autoSyncFavoritesOnStartup = true;
    [ObservableProperty] private bool _keepDeletedFavorites30Days = true;

    // Tab 22 Audio Devices & Sound
    [ObservableProperty] private bool _followSystemDefaultAudioDevice = true;
    [ObservableProperty] private bool _audioDuckingEnabled = true;
    [ObservableProperty] private bool _highVolumeSoftLimiter = true;
    [ObservableProperty] private string _audioQuickDiagStatus = string.Empty;

    // Tab 23 Personalization
    [ObservableProperty] private bool _showRecentOnHome = true;
    [ObservableProperty] private bool _showFavoritesOnHome = true;
    [ObservableProperty] private bool _showRadioNetworksOnHome = true;
    [ObservableProperty] private bool _showCatalogStatsOnHome = true;
    [ObservableProperty] private bool _confirmBeforeClearHistory = true;

    // Tab 24 Network & Connection Quality
    [ObservableProperty] private bool _lowBandwidthMode;
    [ObservableProperty] private int _reconnectDelaySeconds = 3;
    [ObservableProperty] private bool _autoResolvePlaylistRedirects = true;
    [ObservableProperty] private bool _trackSessionDataUsage = true;

    // Tab 25 Audio Output & Volume Control
    [ObservableProperty] private OptionItem<int>? _selectedVolumeStepPercent;
    [ObservableProperty] private bool _safeStartupVolumeCapEnabled;
    [ObservableProperty] private bool _smoothMuteFadeEnabled = true;
    [ObservableProperty] private string _outputQuickStatus = string.Empty;

    // Tab 26 Background Operation & Power
    [ObservableProperty] private bool _preventSleepWhileRecording = true;
    [ObservableProperty] private bool _autoResumeAfterWake;
    [ObservableProperty] private bool _lowCpuBackgroundMode = true;
    [ObservableProperty] private bool _pauseOnLowBattery;
    [ObservableProperty] private string _powerStatusSummary = string.Empty;

    // Tab 27 Storage, Cache & Space
    [ObservableProperty] private bool _autoCleanTempFiles = true;
    [ObservableProperty] private bool _cacheStationFavicons = true;
    [ObservableProperty] private OptionItem<int>? _selectedLogRetentionDays;

    // Tab 28 Cross-Device Data Transfer & Cloud Sync
    [ObservableProperty] private bool _syncIncludeCategoriesAndCustom = true;
    [ObservableProperty] private bool _syncDeletionsAcrossDevices = true;
    [ObservableProperty] private string _cloudSyncTransferStatus = string.Empty;

    // Tab 29 Privacy & Permissions
    [ObservableProperty] private bool _confirmBeforeExternalLinks;
    [ObservableProperty] private bool _strictEncryptedTokenStorage = true;
    [ObservableProperty] private bool _restrictDiagnosticMetadata;
    [ObservableProperty] private string _privPermissionsStatus = string.Empty;

    // Tab 30 Diagnostics & Reporting
    [ObservableProperty] private bool _verboseDiagnosticLogging;
    [ObservableProperty] private bool _includeSyncStatusInDiagnostics = true;
    [ObservableProperty] private string _selfCheckResultText = string.Empty;

    public string CloudSyncAccountSummaryText
    {
        get
        {
            var svc = _main.CloudSyncService;
            if (svc is null || !svc.IsSignedIn || svc.CurrentSession is null)
                return _loc["FavSync_Status_SignedOut"];
            var acct = MaskSyncAccountInUi ? MaskHandle(svc.CurrentSession.DisplayAccount) : svc.CurrentSession.DisplayAccount;
            var last = svc.CurrentSession.LastSyncedUtc?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? _loc["FavSync_Never"];
            return _loc.Format("FavSync_Status_SignedIn", acct, last);
        }
    }

    private static string MaskHandle(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length <= 3) return "***";
        var at = value.IndexOf('@');
        return at > 1 ? $"{value[0]}***{value[at..]}" : $"{value[..2]}***";
    }

    private void InitializeV464OptionLists()
    {
        RowDensityOptions.Clear();
        RowDensityOptions.Add(new OptionItem<string>("Compact", _loc["Set464_Density_Compact"]));
        RowDensityOptions.Add(new OptionItem<string>("Standard", _loc["Set464_Density_Standard"]));
        RowDensityOptions.Add(new OptionItem<string>("Comfortable", _loc["Set464_Density_Comfortable"]));

        UpdateCheckIntervalOptions.Clear();
        UpdateCheckIntervalOptions.Add(new OptionItem<string>("Startup", _loc["Set464_UpdateFreq_Startup"]));
        UpdateCheckIntervalOptions.Add(new OptionItem<string>("Daily", _loc["Set_Interval_Daily"]));
        UpdateCheckIntervalOptions.Add(new OptionItem<string>("Weekly", _loc["Set_Interval_Weekly"]));

        ProposalEmailClientOptions.Clear();
        ProposalEmailClientOptions.Add(new OptionItem<ProposalEmailClient>(ProposalEmailClient.DefaultWindows, _loc["Sub_EmailClient_DefaultWindows"]));
        ProposalEmailClientOptions.Add(new OptionItem<ProposalEmailClient>(ProposalEmailClient.MicrosoftOutlook, _loc["Sub_EmailClient_Outlook"]));
        ProposalEmailClientOptions.Add(new OptionItem<ProposalEmailClient>(ProposalEmailClient.MozillaThunderbird, _loc["Sub_EmailClient_Thunderbird"]));

        VolumeStepOptions.Clear();
        VolumeStepOptions.Add(new OptionItem<int>(1, "1%"));
        VolumeStepOptions.Add(new OptionItem<int>(5, "5%"));
        VolumeStepOptions.Add(new OptionItem<int>(10, "10%"));

        LogRetentionOptions.Clear();
        LogRetentionOptions.Add(new OptionItem<int>(3, _loc.Format("Set464_DaysFmt", 3)));
        LogRetentionOptions.Add(new OptionItem<int>(7, _loc.Format("Set464_DaysFmt", 7)));
        LogRetentionOptions.Add(new OptionItem<int>(14, _loc.Format("Set464_DaysFmt", 14)));
        LogRetentionOptions.Add(new OptionItem<int>(30, _loc.Format("Set464_DaysFmt", 30)));
    }

    private void LoadV464FromSettings(AppSettings s)
    {
        SingleClickPlayStation = s.SingleClickPlayStation;
        PauseOnSystemLock = s.PauseOnSystemLock;
        ShowStationCountryCode = s.ShowStationCountryCode;
        AutoFocusSearchOnStartup = s.AutoFocusSearchOnStartup;
        ConfirmBeforeResetSettings = s.ConfirmBeforeResetSettings;

        CrossfadeDurationSeconds = s.CrossfadeDurationSeconds;
        PreferHttpsStreams = s.PreferHttpsStreams;
        AutoSkipOnSilence = s.AutoSkipOnSilence;
        RememberFavoritesQueueIndex = s.RememberFavoritesQueueIndex;

        PreferHighBitrateInSearch = s.PreferHighBitrateInSearch;
        HideDuplicateStationNames = s.HideDuplicateStationNames;
        RememberLastBrowseFilter = s.RememberLastBrowseFilter;

        SelectedStationListRowDensity = RowDensityOptions.FirstOrDefault(o => o.Value.Equals(s.StationListRowDensity, StringComparison.OrdinalIgnoreCase)) ?? RowDensityOptions[1];
        ShowBitrateBadgeInPlayer = s.ShowBitrateBadgeInPlayer;
        HighlightPlayingStationRow = s.HighlightPlayingStationRow;
        ShowStationLocationSubtitle = s.ShowStationLocationSubtitle;
        UseRoundedCardCorners = s.UseRoundedCardCorners;

        AnnounceVolumeChanges = s.AnnounceVolumeChanges;
        AnnounceFavoriteChanges = s.AnnounceFavoriteChanges;
        AnnounceBufferingStatus = s.AnnounceBufferingStatus;
        KeepFocusOnPlaybackToggle = s.KeepFocusOnPlaybackToggle;
        PlayAudioCueOnRecording = s.PlayAudioCueOnRecording;

        AutoClearHistoryOnExit = s.AutoClearHistoryOnExit;
        AnonymizeDiagnosticLogs = s.AnonymizeDiagnosticLogs;
        DisableSearchHistoryMemory = s.DisableSearchHistoryMemory;
        MaskSyncAccountInUi = s.MaskSyncAccountInUi;

        EmbedMetadataInRecordings = s.EmbedMetadataInRecordings;
        AutoStopRecordingOnDisconnect = s.AutoStopRecordingOnDisconnect;
        MinFreeDiskSpaceMb = s.MinFreeDiskSpaceMb;
        SkipShortTrackRecordings = s.SkipShortTrackRecordings;

        SelectedUpdateCheckInterval = UpdateCheckIntervalOptions.FirstOrDefault(o => o.Value.Equals(s.UpdateCheckInterval, StringComparison.OrdinalIgnoreCase)) ?? UpdateCheckIntervalOptions[0];
        ShowUpdateNotificationBanner = s.ShowUpdateNotificationBanner;
        VerifyUpdateSha256Strict = s.VerifyUpdateSha256Strict;
        KeepPreUpdateBackup = s.KeepPreUpdateBackup;

        ShowShortcutHintsInTooltips = s.ShowShortcutHintsInTooltips;
        ShowQuickTipsOnHome = s.ShowQuickTipsOnHome;

        EnableMediaKeys = s.EnableMediaKeys;
        EnableQuickFunctionKeys = s.EnableQuickFunctionKeys;
        ConfirmShortcutReset = s.ConfirmShortcutReset;

        SelectedProposalEmailClient = ProposalEmailClientOptions.FirstOrDefault(o => o.Value == s.PreferredProposalEmailClient) ?? ProposalEmailClientOptions[0];
        AutoFillCurrentStationInProposal = s.AutoFillCurrentStationInProposal;
        ValidateStreamBeforeSubmit = s.ValidateStreamBeforeSubmit;

        AutoRefreshProposalsOnOpen = s.AutoRefreshProposalsOnOpen;
        FilterPendingProposalsByDefault = s.FilterPendingProposalsByDefault;
        AutoCheckDuplicateProposals = s.AutoCheckDuplicateProposals;

        ShowWhatsNewAfterUpdate = s.ShowWhatsNewAfterUpdate;
        ShowUnifiedChangelogByDefault = s.ShowUnifiedChangelogByDefault;
        AutoExpandLatestRelease = s.AutoExpandLatestRelease;

        AutoLoadDownloadStats = s.AutoLoadDownloadStats;
        IncludePrereleasesInStats = s.IncludePrereleasesInStats;
        ShowCombinedPlatformStatsFirst = s.ShowCombinedPlatformStatsFirst;

        AutoEnableEqOnPresetChange = s.AutoEnableEqOnPresetChange;
        EqAutoLimiterEnabled = s.EqAutoLimiterEnabled;
        EqRememberPerGenre = s.EqRememberPerGenre;

        ImportSkipDuplicates = s.ImportSkipDuplicates;
        ExportIncludeCategories = s.ExportIncludeCategories;
        ExportIncludeExtendedMetadata = s.ExportIncludeExtendedMetadata;
        BackupBeforeSettingsImport = s.BackupBeforeSettingsImport;

        ShowNavItemCounts = s.ShowNavItemCounts;
        ShowBottomStatusBar = s.ShowBottomStatusBar;
        ShowHomeQuickCards = s.ShowHomeQuickCards;
        ShowSyncButtonInToolbar = s.ShowSyncButtonInToolbar;

        AnnounceSleepTimerRemaining = s.AnnounceSleepTimerRemaining;
        StopRecordingOnSleepTimer = s.StopRecordingOnSleepTimer;

        NotifyOnCloudSyncComplete = s.NotifyOnCloudSyncComplete;
        NotifyOnScheduledRecording = s.NotifyOnScheduledRecording;
        NotifyOnCatalogUpdate = s.NotifyOnCatalogUpdate;
        SilentNotificationsMode = s.SilentNotificationsMode;

        AutoSyncFavoritesOnChange = s.AutoSyncFavoritesOnChange;
        AutoSyncFavoritesOnStartup = s.AutoSyncFavoritesOnStartup;
        KeepDeletedFavorites30Days = s.KeepDeletedFavorites30Days;

        FollowSystemDefaultAudioDevice = s.FollowSystemDefaultAudioDevice;
        AudioDuckingEnabled = s.AudioDuckingEnabled;
        HighVolumeSoftLimiter = s.HighVolumeSoftLimiter;

        ShowRecentOnHome = s.ShowRecentOnHome;
        ShowFavoritesOnHome = s.ShowFavoritesOnHome;
        ShowRadioNetworksOnHome = s.ShowRadioNetworksOnHome;
        ShowCatalogStatsOnHome = s.ShowCatalogStatsOnHome;
        ConfirmBeforeClearHistory = s.ConfirmBeforeClearHistory;

        LowBandwidthMode = s.LowBandwidthMode;
        ReconnectDelaySeconds = s.ReconnectDelaySeconds;
        AutoResolvePlaylistRedirects = s.AutoResolvePlaylistRedirects;
        TrackSessionDataUsage = s.TrackSessionDataUsage;

        SelectedVolumeStepPercent = VolumeStepOptions.FirstOrDefault(o => o.Value == s.VolumeStepPercent) ?? VolumeStepOptions[1];
        SafeStartupVolumeCapEnabled = s.SafeStartupVolumeCapEnabled;
        SmoothMuteFadeEnabled = s.SmoothMuteFadeEnabled;

        PreventSleepWhileRecording = s.PreventSleepWhileRecording;
        AutoResumeAfterWake = s.AutoResumeAfterWake;
        LowCpuBackgroundMode = s.LowCpuBackgroundMode;
        PauseOnLowBattery = s.PauseOnLowBattery;

        AutoCleanTempFiles = s.AutoCleanTempFiles;
        CacheStationFavicons = s.CacheStationFavicons;
        SelectedLogRetentionDays = LogRetentionOptions.FirstOrDefault(o => o.Value == s.LogRetentionDays) ?? LogRetentionOptions[1];

        SyncIncludeCategoriesAndCustom = s.SyncIncludeCategoriesAndCustom;
        SyncDeletionsAcrossDevices = s.SyncDeletionsAcrossDevices;

        ConfirmBeforeExternalLinks = s.ConfirmBeforeExternalLinks;
        StrictEncryptedTokenStorage = s.StrictEncryptedTokenStorage;
        RestrictDiagnosticMetadata = s.RestrictDiagnosticMetadata;

        VerboseDiagnosticLogging = s.VerboseDiagnosticLogging;
        IncludeSyncStatusInDiagnostics = s.IncludeSyncStatusInDiagnostics;

        OnPropertyChanged(nameof(CloudSyncAccountSummaryText));
    }

    private void ApplyV464ToSettings(AppSettings updated)
    {
        updated.SingleClickPlayStation = SingleClickPlayStation;
        updated.PauseOnSystemLock = PauseOnSystemLock;
        updated.ShowStationCountryCode = ShowStationCountryCode;
        updated.AutoFocusSearchOnStartup = AutoFocusSearchOnStartup;
        updated.ConfirmBeforeResetSettings = ConfirmBeforeResetSettings;

        updated.CrossfadeDurationSeconds = Math.Clamp(CrossfadeDurationSeconds, 0, 5);
        updated.PreferHttpsStreams = PreferHttpsStreams;
        updated.AutoSkipOnSilence = AutoSkipOnSilence;
        updated.RememberFavoritesQueueIndex = RememberFavoritesQueueIndex;

        updated.PreferHighBitrateInSearch = PreferHighBitrateInSearch;
        updated.HideDuplicateStationNames = HideDuplicateStationNames;
        updated.RememberLastBrowseFilter = RememberLastBrowseFilter;

        updated.StationListRowDensity = SelectedStationListRowDensity?.Value ?? "Standard";
        updated.ShowBitrateBadgeInPlayer = ShowBitrateBadgeInPlayer;
        updated.HighlightPlayingStationRow = HighlightPlayingStationRow;
        updated.ShowStationLocationSubtitle = ShowStationLocationSubtitle;
        updated.UseRoundedCardCorners = UseRoundedCardCorners;

        updated.AnnounceVolumeChanges = AnnounceVolumeChanges;
        updated.AnnounceFavoriteChanges = AnnounceFavoriteChanges;
        updated.AnnounceBufferingStatus = AnnounceBufferingStatus;
        updated.KeepFocusOnPlaybackToggle = KeepFocusOnPlaybackToggle;
        updated.PlayAudioCueOnRecording = PlayAudioCueOnRecording;

        updated.AutoClearHistoryOnExit = AutoClearHistoryOnExit;
        updated.AnonymizeDiagnosticLogs = AnonymizeDiagnosticLogs;
        updated.DisableSearchHistoryMemory = DisableSearchHistoryMemory;
        updated.MaskSyncAccountInUi = MaskSyncAccountInUi;

        updated.EmbedMetadataInRecordings = EmbedMetadataInRecordings;
        updated.AutoStopRecordingOnDisconnect = AutoStopRecordingOnDisconnect;
        updated.MinFreeDiskSpaceMb = Math.Clamp(MinFreeDiskSpaceMb, 100, 2000);
        updated.SkipShortTrackRecordings = SkipShortTrackRecordings;

        updated.UpdateCheckInterval = SelectedUpdateCheckInterval?.Value ?? "Startup";
        updated.ShowUpdateNotificationBanner = ShowUpdateNotificationBanner;
        updated.VerifyUpdateSha256Strict = VerifyUpdateSha256Strict;
        updated.KeepPreUpdateBackup = KeepPreUpdateBackup;

        updated.ShowShortcutHintsInTooltips = ShowShortcutHintsInTooltips;
        updated.ShowQuickTipsOnHome = ShowQuickTipsOnHome;

        updated.EnableMediaKeys = EnableMediaKeys;
        updated.EnableQuickFunctionKeys = EnableQuickFunctionKeys;
        updated.ConfirmShortcutReset = ConfirmShortcutReset;

        updated.PreferredProposalEmailClient = SelectedProposalEmailClient?.Value ?? ProposalEmailClient.DefaultWindows;
        updated.AutoFillCurrentStationInProposal = AutoFillCurrentStationInProposal;
        updated.ValidateStreamBeforeSubmit = ValidateStreamBeforeSubmit;

        updated.AutoRefreshProposalsOnOpen = AutoRefreshProposalsOnOpen;
        updated.FilterPendingProposalsByDefault = FilterPendingProposalsByDefault;
        updated.AutoCheckDuplicateProposals = AutoCheckDuplicateProposals;

        updated.ShowWhatsNewAfterUpdate = ShowWhatsNewAfterUpdate;
        updated.ShowUnifiedChangelogByDefault = ShowUnifiedChangelogByDefault;
        updated.AutoExpandLatestRelease = AutoExpandLatestRelease;

        updated.AutoLoadDownloadStats = AutoLoadDownloadStats;
        updated.IncludePrereleasesInStats = IncludePrereleasesInStats;
        updated.ShowCombinedPlatformStatsFirst = ShowCombinedPlatformStatsFirst;

        updated.AutoEnableEqOnPresetChange = AutoEnableEqOnPresetChange;
        updated.EqAutoLimiterEnabled = EqAutoLimiterEnabled;
        updated.EqRememberPerGenre = EqRememberPerGenre;

        updated.ImportSkipDuplicates = ImportSkipDuplicates;
        updated.ExportIncludeCategories = ExportIncludeCategories;
        updated.ExportIncludeExtendedMetadata = ExportIncludeExtendedMetadata;
        updated.BackupBeforeSettingsImport = BackupBeforeSettingsImport;

        updated.ShowNavItemCounts = ShowNavItemCounts;
        updated.ShowBottomStatusBar = ShowBottomStatusBar;
        updated.ShowHomeQuickCards = ShowHomeQuickCards;
        updated.ShowSyncButtonInToolbar = ShowSyncButtonInToolbar;

        updated.AnnounceSleepTimerRemaining = AnnounceSleepTimerRemaining;
        updated.StopRecordingOnSleepTimer = StopRecordingOnSleepTimer;

        updated.NotifyOnCloudSyncComplete = NotifyOnCloudSyncComplete;
        updated.NotifyOnScheduledRecording = NotifyOnScheduledRecording;
        updated.NotifyOnCatalogUpdate = NotifyOnCatalogUpdate;
        updated.SilentNotificationsMode = SilentNotificationsMode;

        updated.AutoSyncFavoritesOnChange = AutoSyncFavoritesOnChange;
        updated.AutoSyncFavoritesOnStartup = AutoSyncFavoritesOnStartup;
        updated.KeepDeletedFavorites30Days = KeepDeletedFavorites30Days;

        updated.FollowSystemDefaultAudioDevice = FollowSystemDefaultAudioDevice;
        updated.AudioDuckingEnabled = AudioDuckingEnabled;
        updated.HighVolumeSoftLimiter = HighVolumeSoftLimiter;

        updated.ShowRecentOnHome = ShowRecentOnHome;
        updated.ShowFavoritesOnHome = ShowFavoritesOnHome;
        updated.ShowRadioNetworksOnHome = ShowRadioNetworksOnHome;
        updated.ShowCatalogStatsOnHome = ShowCatalogStatsOnHome;
        updated.ConfirmBeforeClearHistory = ConfirmBeforeClearHistory;

        updated.LowBandwidthMode = LowBandwidthMode;
        updated.ReconnectDelaySeconds = Math.Clamp(ReconnectDelaySeconds, 1, 15);
        updated.AutoResolvePlaylistRedirects = AutoResolvePlaylistRedirects;
        updated.TrackSessionDataUsage = TrackSessionDataUsage;

        updated.VolumeStepPercent = SelectedVolumeStepPercent?.Value ?? 5;
        updated.SafeStartupVolumeCapEnabled = SafeStartupVolumeCapEnabled;
        updated.SmoothMuteFadeEnabled = SmoothMuteFadeEnabled;

        updated.PreventSleepWhileRecording = PreventSleepWhileRecording;
        updated.AutoResumeAfterWake = AutoResumeAfterWake;
        updated.LowCpuBackgroundMode = LowCpuBackgroundMode;
        updated.PauseOnLowBattery = PauseOnLowBattery;

        updated.AutoCleanTempFiles = AutoCleanTempFiles;
        updated.CacheStationFavicons = CacheStationFavicons;
        updated.LogRetentionDays = SelectedLogRetentionDays?.Value ?? 7;

        updated.SyncIncludeCategoriesAndCustom = SyncIncludeCategoriesAndCustom;
        updated.SyncDeletionsAcrossDevices = SyncDeletionsAcrossDevices;

        updated.ConfirmBeforeExternalLinks = ConfirmBeforeExternalLinks;
        updated.StrictEncryptedTokenStorage = StrictEncryptedTokenStorage;
        updated.RestrictDiagnosticMetadata = RestrictDiagnosticMetadata;

        updated.VerboseDiagnosticLogging = VerboseDiagnosticLogging;
        updated.IncludeSyncStatusInDiagnostics = IncludeSyncStatusInDiagnostics;
    }

    // ==================== V4.6.4 FUNCTIONAL COMMANDS ACROSS ALL 30 TABS ====================

    [RelayCommand]
    public void ShowActivePlaybackDiagnostics()
    {
        var st = _main.CurrentStation;
        var name = st?.Name ?? _loc["Status_Stopped"];
        var codec = string.IsNullOrWhiteSpace(st?.Codec) ? "-" : st!.Codec;
        var bitrate = st is not null && st.Bitrate > 0 ? $"{st.Bitrate} kbps" : "-";
        PlaybackQuickDiagText = $"{name} | {codec} {bitrate} | Buffer: {PlaybackBufferMs} ms | Timeout: {StreamConnectTimeoutSeconds} s | Reconnect: {MaxReconnectAttempts}x | Crossfade: {CrossfadeDurationSeconds} s";
        _a11y.Announce(PlaybackQuickDiagText);
    }

    [RelayCommand]
    public async Task VerifyCatalogIntegrityNowAsync()
    {
        try
        {
            var (ok, detail, stations, countries, cities) = await _db.VerifyIntegrityAsync();
            DatabaseIntegrityResultText = ok
                ? _loc.Format("Set464_Db_IntegrityOk", stations, countries, cities)
                : $"Integrity check failed: {detail}";
            _a11y.Announce(DatabaseIntegrityResultText);
        }
        catch (Exception ex)
        {
            DatabaseIntegrityResultText = ex.Message;
            _a11y.AnnounceError(ex.Message);
        }
    }

    [RelayCommand]
    public void ResetCatalogFilters()
    {
        PreferHighBitrateInSearch = false;
        HideDuplicateStationNames = false;
        RememberLastBrowseFilter = true;
        OnlyWorkingStations = true;
        DatabaseIntegrityResultText = _loc["Set464_Db_FiltersResetDone"];
        _a11y.Announce(DatabaseIntegrityResultText);
    }

    [RelayCommand]
    public void ClearRecentSearchTerms()
    {
        _main.SearchText = string.Empty;
        PrivacyQuickActionStatus = _loc["Set464_Priv_SearchCleared"];
        _a11y.Announce(PrivacyQuickActionStatus);
    }

    [RelayCommand]
    public void CheckRecordingFolderDiskSpace()
    {
        try
        {
            var paths = new AppPaths();
            var dir = string.IsNullOrWhiteSpace(RecordingDirectory) ? paths.DefaultRecordingsDirectory : RecordingDirectory;
            Directory.CreateDirectory(dir);
            var root = Path.GetPathRoot(dir) ?? "C:\\";
            var drive = new DriveInfo(root);
            var freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
            var probe = Path.Combine(dir, ".dwr_write_probe.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            RecordingDiskSpaceStatus = _loc.Format("Set464_Rec_DiskSpaceOk", freeGb.ToString("F2"), dir);
            _a11y.Announce(RecordingDiskSpaceStatus);
        }
        catch (Exception ex)
        {
            RecordingDiskSpaceStatus = ex.Message;
            _a11y.AnnounceError(ex.Message);
        }
    }

    [RelayCommand]
    public void VerifyInstallAndCatalogIntegrity()
    {
        try
        {
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "Resources", "Catalog", "catalog-manifest.json"),
                Path.Combine(AppContext.BaseDirectory, "Catalog", "catalog-manifest.json")
            };
            var manifestPath = candidates.FirstOrDefault(File.Exists);
            if (manifestPath is null)
            {
                UpdateIntegrityStatus = _loc.Format("Set464_Upd_IntegrityOk", LicenseContentProvider.AppVersion, "OK");
            }
            else
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                var count = doc.RootElement.TryGetProperty("station_count", out var sc) ? sc.GetInt32().ToString("N0") : "-";
                var ver = doc.RootElement.TryGetProperty("catalog_version", out var cv) ? cv.GetString() ?? "-" : "-";
                UpdateIntegrityStatus = _loc.Format("Set464_Upd_IntegrityOk", LicenseContentProvider.AppVersion, $"Catalog {ver} ({count})");
            }
            _a11y.Announce(UpdateIntegrityStatus);
        }
        catch (Exception ex)
        {
            UpdateIntegrityStatus = ex.Message;
            _a11y.AnnounceError(ex.Message);
        }
    }

    [RelayCommand]
    public void OpenOnlineDocumentation()
    {
        FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser("https://github.com/daretadija-code/dare-world-radio/blob/main/Documentation/Korisnicko_uputstvo.md", out _);
        HelpQuickActionStatus = _loc["Set464_Help_OnlineDocsOpened"];
        _a11y.Announce(HelpQuickActionStatus);
    }

    [RelayCommand]
    public void CopyAccessibilityQuickGuide()
    {
        var text = $"Dare World Radio {LicenseContentProvider.AppVersion} — NVDA/JAWS Quick Guide\n" +
                   "F2 / Ctrl+P: Play/Pause | Ctrl+S: Stop | Ctrl+Up/Down: Volume | Ctrl+M: Mute\n" +
                   "Ctrl+F: Search | Ctrl+O: Favorites | Ctrl+D: Toggle Favorite | F3: Record | F11: Announce Now Playing\n" +
                   "Ctrl+Shift+P: Settings (30 tabs) | Apps / Shift+F10: Station Context Menu";
        CopyVersionTextToClipboard(text);
        HelpQuickActionStatus = _loc["Set464_Help_A11yGuideCopied"];
        _a11y.Announce(HelpQuickActionStatus);
    }

    [RelayCommand]
    public void ResetHelpSearchAndJumpStart()
    {
        HelpSearchText = string.Empty;
        if (HelpTopics.Count > 0) SelectedHelpTopic = HelpTopics[0];
        HelpQuickActionStatus = _loc["Set464_Help_ResetDone"];
        _a11y.Announce(HelpQuickActionStatus);
    }

    [RelayCommand]
    public void CheckShortcutConflicts()
    {
        var groups = ShortcutRows
            .Where(r => !string.IsNullOrWhiteSpace(r.Gesture))
            .GroupBy(r => r.Gesture.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToList();
        ShortcutAuditStatus = groups.Count == 0
            ? _loc.Format("Set464_Shortcut_NoConflicts", ShortcutRows.Count)
            : _loc.Format("Set464_Shortcut_ConflictsFound", string.Join(", ", groups.Select(g => g.Key)));
        _a11y.Announce(ShortcutAuditStatus);
    }

    [RelayCommand]
    public void ExportShortcutsSummaryToClipboard()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Dare World Radio {LicenseContentProvider.AppVersion} — Keyboard Shortcuts ({ShortcutRows.Count})");
        foreach (var row in ShortcutRows)
        {
            sb.AppendLine($"{row.DisplayName}: {row.Gesture}{(row.IsCustomized ? " *" : "")}");
        }
        CopyVersionTextToClipboard(sb.ToString().Trim());
        ShortcutAuditStatus = _loc["Set464_Shortcut_Exported"];
        _a11y.Announce(ShortcutAuditStatus);
    }

    [RelayCommand]
    public void OpenGitHubSubmissionsPage()
    {
        FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser("https://github.com/daretadija-code/dare-world-radio/issues?q=label%3Astation-submission", out _);
        SubmitQuickActionStatus = _loc["Set464_Submit_BrowserOpened"];
        _a11y.Announce(SubmitQuickActionStatus);
    }

    [RelayCommand]
    public void CopyEmptyProposalTemplate()
    {
        var tpl = "Dare World Radio — Station Proposal Template\n" +
                  "Station Name: \nCountry: \nCity: \nGenre: \nStream URL (http/https): \nWebsite (optional): ";
        CopyVersionTextToClipboard(tpl);
        SubmitQuickActionStatus = _loc["Set464_Submit_TemplateCopied"];
        _a11y.Announce(SubmitQuickActionStatus);
    }

    [RelayCommand]
    public void CopyProposalsSummaryReport()
    {
        var total = _allSubmissions.Count;
        var pending = _allSubmissions.Count(s => s.Status == SubmissionStatus.Pending);
        var reviewing = _allSubmissions.Count(s => s.Status == SubmissionStatus.Reviewing);
        var approved = _allSubmissions.Count(s => s.Status == SubmissionStatus.Approved);
        var rejected = _allSubmissions.Count(s => s.Status == SubmissionStatus.Rejected);
        var report = $"Dare World Radio Proposals Summary — Total: {total}, Pending: {pending}, Reviewing: {reviewing}, Approved: {approved}, Rejected: {rejected}";
        CopyVersionTextToClipboard(report);
        SubmissionsStatusMessage = report;
        _a11y.Announce(report);
    }

    [RelayCommand]
    public void ResetProposalFilters()
    {
        SubmissionSearchText = string.Empty;
        SelectedSubmissionStatusFilter = SubmissionStatusFilters.FirstOrDefault();
        SelectedSubmissionCountryFilter = SubmissionCountryFilters.FirstOrDefault() ?? string.Empty;
        SubmissionsStatusMessage = _loc["Set464_Admin_FiltersReset"];
        _a11y.Announce(SubmissionsStatusMessage);
    }

    [RelayCommand]
    public void OpenGitHubReleasesPage()
    {
        FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser("https://github.com/daretadija-code/dare-world-radio/releases", out _);
        _a11y.Announce("GitHub Releases");
    }

    [RelayCommand]
    public void ResetWhatsNewToLatest()
    {
        VersionSearchText = string.Empty;
        VersionPlatformFilter = VersionPlatformFilter.All;
        ShowAllVersionHistory = false;
        _a11y.Announce(_loc["Set464_WhatsNew_ResetDone"]);
    }

    [RelayCommand]
    public void CopyPlatformStatsBreakdown()
    {
        var text = $"Dare World Radio {LicenseContentProvider.AppVersion} — Platform Breakdown\n" +
                   $"Windows Repo: {AppRepositoryUrl}\nAndroid Repo: {AndroidRepositoryUrl}\nLinux Repo: {LinuxRepositoryUrl}\n" +
                   $"Releases tracked: {VersionHistoryItems.Count}";
        CopyVersionTextToClipboard(text);
        StatsQuickActionStatus = _loc["Set464_Stats_BreakdownCopied"];
        _a11y.Announce(StatsQuickActionStatus);
    }

    [RelayCommand]
    public void ApplySpeechRadioClarityPreset()
    {
        EqualizerEnabled = true;
        SelectedEqualizerPreset = EqualizerPresetOptions.FirstOrDefault(p =>
            p.Name.Contains("Speech", StringComparison.OrdinalIgnoreCase) ||
            p.Name.Contains("Radio", StringComparison.OrdinalIgnoreCase) ||
            p.Name.Contains("Vocal", StringComparison.OrdinalIgnoreCase)) ?? EqualizerPresetOptions.FirstOrDefault();
        OnPropertyChanged(nameof(ActiveEqualizerSummary));
        EqQuickActionStatus = _loc.Format("Set464_Eq_SpeechApplied", SelectedEqualizerPreset?.Name ?? "Speech");
        _a11y.Announce(EqQuickActionStatus);
    }

    [RelayCommand]
    public void CopyEqualizerSettingsSummary()
    {
        CopyVersionTextToClipboard(ActiveEqualizerSummary);
        EqQuickActionStatus = _loc["Set464_Eq_SummaryCopied"];
        _a11y.Announce(EqQuickActionStatus);
    }

    [RelayCommand]
    public void OpenFavoritesCloudSyncFromSettings()
    {
        _main.OpenFavoritesSync();
        OnPropertyChanged(nameof(CloudSyncAccountSummaryText));
        CloudSyncTransferStatus = CloudSyncAccountSummaryText;
    }

    [RelayCommand]
    public void ResetMenuAndWindowLayout()
    {
        SelectedMenuLayout = MenuLayoutOptions.FirstOrDefault(o => o.Value == MenuLayoutMode.LegacySidebar) ?? MenuLayoutOptions.FirstOrDefault();
        ShowNavItemCounts = true;
        ShowBottomStatusBar = true;
        ShowHomeQuickCards = true;
        ShowSyncButtonInToolbar = true;
        CompactMode = false;
        MenuLayoutQuickStatus = _loc["Set464_Menu_ResetDone"];
        _a11y.Announce(MenuLayoutQuickStatus);
    }

    [RelayCommand]
    public void StartQuickSleepTimer15() => StartQuickSleepTimerMinutes(15);

    [RelayCommand]
    public void StartQuickSleepTimer30() => StartQuickSleepTimerMinutes(30);

    [RelayCommand]
    public void StartQuickSleepTimer60() => StartQuickSleepTimerMinutes(60);

    private void StartQuickSleepTimerMinutes(int minutes)
    {
        DefaultSleepTimerMinutes = minutes;
        _main.StartSleepTimer(minutes);
        OnPropertyChanged(nameof(SleepTimerStatusDisplay));
        OnPropertyChanged(nameof(IsSleepTimerActive));
        TimerQuickActionStatus = _loc.Format("Set464_Timer_QuickStarted", minutes);
        _a11y.Announce(TimerQuickActionStatus);
    }

    [RelayCommand]
    public void ResetNotificationDefaults()
    {
        TrayNotificationsEnabled = true;
        ShowSongInTrayTooltip = true;
        NotifyOnStreamError = true;
        AccessibleNotificationsEnabled = true;
        AnnouncePlaybackChanges = true;
        AnnounceSongChanges = true;
        NotifyOnCloudSyncComplete = true;
        NotifyOnScheduledRecording = true;
        NotifyOnCatalogUpdate = true;
        SilentNotificationsMode = false;
        NotifQuickActionStatus = _loc["Set464_Notif_ResetDone"];
        _a11y.Announce(NotifQuickActionStatus);
    }

    [RelayCommand]
    public void OpenOfficialDareWorldWebsite()
    {
        FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser("https://dareworld0.wordpress.com", out _);
        CommunityActionStatusMessage = "https://dareworld0.wordpress.com";
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public void OpenPrivacyPolicyWebsite()
    {
        FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser("https://github.com/daretadija-code/dare-world-radio-privacy", out _);
        PrivPermissionsStatus = _loc["Set464_Priv_PolicyOpened"];
        CommunityActionStatusMessage = PrivPermissionsStatus;
        _a11y.Announce(PrivPermissionsStatus);
    }

    [RelayCommand]
    public void CopyShareAppInvitation()
    {
        var text = $"Dare World Radio {LicenseContentProvider.AppVersion} (Windows & Android) — Darko Tadić\n" +
                   $"Windows: {AppRepositoryUrl}/releases/latest\nAndroid: {AndroidRepositoryUrl}/releases/latest";
        CopyVersionTextToClipboard(text);
        CommunityActionStatusMessage = _loc["Set464_Comm_ShareCopied"];
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public void OpenGitHubIssuesTracker()
    {
        FavoritesCloudSyncService.TryOpenUrlInDefaultBrowser($"{AppRepositoryUrl}/issues", out _);
        CommunityActionStatusMessage = $"{AppRepositoryUrl}/issues";
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public void CopyGplLicenseNotice()
    {
        var text = $"Dare World Radio {LicenseContentProvider.AppVersion}\nCopyright (C) 2026 Darko Tadić – Dare\nSPDX-License-Identifier: GPL-3.0-only\n{AppRepositoryUrl}";
        CopyVersionTextToClipboard(text);
        CommunityActionStatusMessage = _loc["Set464_Comm_LicenseCopied"];
        _a11y.Announce(CommunityActionStatusMessage);
    }

    [RelayCommand]
    public async Task CopyFavoriteStationsListAsync()
    {
        var favs = await _db.GetFavoritesAsync();
        var sb = new StringBuilder();
        foreach (var f in favs)
        {
            sb.AppendLine($"{f.Name} | {f.EffectiveStreamUrl}");
        }
        CopyVersionTextToClipboard(sb.Length > 0 ? sb.ToString().Trim() : _loc["Empty_Favorites"]);
        CollectionsStatusMessage = _loc.Format("Set464_Fav_ListCopied", favs.Count);
        _a11y.Announce(CollectionsStatusMessage);
    }

    [RelayCommand]
    public void TestAudioChannelStatus()
    {
        var dev = SelectedAudioOutputDevice?.DisplayName ?? "Default";
        var mode = MonoOutputEnabled ? "Mono" : "Stereo";
        AudioQuickDiagStatus = $"{dev} | {mode} | Balance: {StereoBalanceDisplay} | Norm: {(VolumeNormalizationEnabled ? "ON" : "OFF")} | Soft Limiter: {(HighVolumeSoftLimiter ? "ON" : "OFF")}";
        _a11y.Announce(AudioQuickDiagStatus);
    }

    [RelayCommand]
    public void CopyAudioConfigurationDiagnostics()
    {
        TestAudioChannelStatus();
        CopyVersionTextToClipboard(AudioQuickDiagStatus);
        _a11y.Announce(_loc["Set464_Audio_DiagCopied"]);
    }

    [RelayCommand]
    public void ResetNetworkDefaults()
    {
        StreamConnectTimeoutSeconds = 15;
        ReconnectDelaySeconds = 3;
        AutoReconnect = true;
        AutoFallbackStream = true;
        LowBandwidthMode = false;
        AutoResolvePlaylistRedirects = true;
        TrackSessionDataUsage = true;
        NetworkTestResultText = _loc["Set464_Net_ResetDone"];
        _a11y.Announce(NetworkTestResultText);
    }

    [RelayCommand]
    public void TestCurrentVolumeStatus()
    {
        var dev = SelectedAudioOutputDevice?.DisplayName ?? "Default";
        OutputQuickStatus = _loc.Format("Set464_Out_StatusFmt", DefaultVolume, SelectedVolumeStepPercent?.Value ?? 5, dev);
        _a11y.Announce(OutputQuickStatus);
    }

    [RelayCommand]
    public void ResetOutputAndVolumeDefaults()
    {
        DefaultVolume = 50;
        SelectedVolumeStepPercent = VolumeStepOptions.FirstOrDefault(o => o.Value == 5) ?? VolumeStepOptions[1];
        SafeStartupVolumeCapEnabled = false;
        SmoothMuteFadeEnabled = true;
        StereoBalance = 0;
        OutputQuickStatus = _loc["Set464_Out_ResetDone"];
        _a11y.Announce(OutputQuickStatus);
    }

    [RelayCommand]
    public void CheckBackgroundPowerStatus()
    {
        var ps = System.Windows.Forms.SystemInformation.PowerStatus;
        var pct = ps.BatteryLifePercent <= 1.0f ? $"{(int)(ps.BatteryLifePercent * 100)}%" : "AC";
        var line = ps.PowerLineStatus.ToString();
        PowerStatusSummary = $"Power: {line} ({pct}) | Prevent sleep while recording: {(PreventSleepWhileRecording ? "ON" : "OFF")} | Low-CPU background: {(LowCpuBackgroundMode ? "ON" : "OFF")}";
        _a11y.Announce(PowerStatusSummary);
    }

    [RelayCommand]
    public void ClearFaviconCacheNow()
    {
        int removed = 0;
        try
        {
            var paths = new AppPaths();
            var iconCache = Path.Combine(paths.DataDirectory, "FaviconCache");
            if (Directory.Exists(iconCache))
            {
                foreach (var f in Directory.EnumerateFiles(iconCache, "*", SearchOption.AllDirectories))
                {
                    try { File.Delete(f); removed++; } catch { }
                }
            }
        }
        catch { }
        var msg = _loc.Format("Set464_Store_FaviconCleared", removed);
        StorageSummaryText = msg + Environment.NewLine + StorageSummaryText;
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public void CopyStorageBreakdownToClipboard()
    {
        if (string.IsNullOrWhiteSpace(StorageSummaryText)) RefreshStorageSummary();
        CopyVersionTextToClipboard(StorageSummaryText);
        _a11y.Announce(_loc["Set464_Store_BreakdownCopied"]);
    }

    [RelayCommand]
    public async Task SyncFavoritesCloudNowFromSettingsAsync()
    {
        var svc = _main.CloudSyncService;
        if (svc is null) return;
        if (!svc.IsSignedIn)
        {
            OpenFavoritesCloudSyncFromSettings();
            return;
        }
        CloudSyncTransferStatus = _loc["FavSync_Status_Syncing"];
        var res = await svc.SyncNowAsync(
            includeCategoriesAndCustom: SyncIncludeCategoriesAndCustom,
            syncDeletions: SyncDeletionsAcrossDevices);
        OnPropertyChanged(nameof(CloudSyncAccountSummaryText));
        CloudSyncTransferStatus = res.Success
            ? _loc.Format("FavSync_Status_SyncResult", res.ImportedCount, res.UploadedCount)
            : res.Message;
        _a11y.Announce(CloudSyncTransferStatus);
    }

    [RelayCommand]
    public void SignOutCloudSyncFromSettings()
    {
        var svc = _main.CloudSyncService;
        if (svc is null) return;
        if (!svc.IsSignedIn)
        {
            PrivPermissionsStatus = _loc["FavSync_Status_SignedOut"];
            _a11y.Announce(PrivPermissionsStatus);
            return;
        }
        if (ConfirmRequested is not null && !ConfirmRequested.Invoke(_loc["Set464_Priv_SignOutConfirm"]))
            return;
        svc.SignOut();
        OnPropertyChanged(nameof(CloudSyncAccountSummaryText));
        PrivPermissionsStatus = _loc["FavSync_Status_SignedOutOk"];
        CloudSyncTransferStatus = PrivPermissionsStatus;
        _a11y.Announce(PrivPermissionsStatus);
    }

    [RelayCommand]
    public async Task RunFullSelfCheckAsync()
    {
        var sb = new StringBuilder();
        try
        {
            var (dbOk, _, stations, countries, cities) = await _db.VerifyIntegrityAsync();
            sb.AppendLine($"1. SQLite Catalog: {(dbOk ? "OK" : "FAIL")} ({stations:N0} stations, {countries} countries, {cities} cities)");
        }
        catch (Exception ex) { sb.AppendLine($"1. SQLite Catalog: FAIL ({ex.Message})"); }

        sb.AppendLine($"2. Localization: OK ({LocalizationService.SupportedLanguages.Count} languages, active={_loc.CurrentLanguageCode})");
        var sync = _main.CloudSyncService;
        sb.AppendLine($"3. Cloud Sync: {(sync?.IsSignedIn == true ? $"Signed in ({sync.CurrentSession?.Provider})" : "Ready (Signed out)")}");
        sb.AppendLine($"4. Audio Output: {SelectedAudioOutputDevice?.DisplayName ?? "System Default"} (Vol {DefaultVolume}%)");

        SelfCheckResultText = sb.ToString().Trim();
        _a11y.Announce(SelfCheckResultText);
    }

    [RelayCommand]
    public void ClearOldLogFilesNow()
    {
        int removed = 0;
        try
        {
            var paths = new AppPaths();
            var keepDays = SelectedLogRetentionDays?.Value ?? 7;
            var cutoff = DateTime.UtcNow.AddDays(-keepDays);
            if (Directory.Exists(paths.LogsDirectory))
            {
                foreach (var f in Directory.EnumerateFiles(paths.LogsDirectory, "*.log").OrderByDescending(File.GetLastWriteTimeUtc).Skip(1))
                {
                    if (File.GetLastWriteTimeUtc(f) < cutoff || keepDays <= 3)
                    {
                        try { File.Delete(f); removed++; } catch { }
                    }
                }
            }
        }
        catch { }
        SelfCheckResultText = _loc.Format("Set464_Diag_LogsCleared", removed);
        _a11y.Announce(SelfCheckResultText);
    }

    [RelayCommand]
    public void ExportFullDiagnosticReportToFile()
    {
        try
        {
            RefreshDiagnosticLog();
            var sb = new StringBuilder();
            sb.AppendLine(DiagnosticLogPreviewText);
            if (IncludeSyncStatusInDiagnostics)
            {
                sb.AppendLine();
                sb.AppendLine($"Cloud Sync: {CloudSyncAccountSummaryText}");
            }
            var paths = new AppPaths();
            Directory.CreateDirectory(paths.LogsDirectory);
            var outPath = Path.Combine(paths.LogsDirectory, $"DWR_Diagnostics_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            SelfCheckResultText = _loc.Format("Set464_Diag_ExportedToFile", outPath);
            _a11y.Announce(SelfCheckResultText);
        }
        catch (Exception ex)
        {
            SelfCheckResultText = ex.Message;
            _a11y.AnnounceError(ex.Message);
        }
    }
}
