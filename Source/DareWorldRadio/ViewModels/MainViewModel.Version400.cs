// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DareWorldRadio.Models;
using DareWorldRadio.Services;

namespace DareWorldRadio.ViewModels;

public sealed partial class MainViewModel
{
    private string _lastAutomatedTrackTitle = string.Empty;
    private bool _recordingStartedByWishlist;

    [ObservableProperty] private bool _isClassicMenuMode = false;
    [ObservableProperty] private bool _isMonoOutputEnabled;
    [ObservableProperty] private VolumeBoostLevel _activeVolumeBoost = VolumeBoostLevel.Off;

    public bool IsLegacySidebarVisible => !IsCompactMode && !IsClassicMenuMode;
    public bool IsHeaderEqualizerVisible => !IsClassicMenuMode;

    public event EventHandler<bool>? AlwaysOnTopChangedRequested;
    public event EventHandler? MinimizeToTrayRequested;
    public event EventHandler? OpenLocalFileDialogRequested;
    public event EventHandler<string?>? OpenSettingsTabRequested;
    public event EventHandler? OpenUrlDirectRequested;
    public event EventHandler<RadioStation>? OpenStationPropertiesRequested;
    public event EventHandler? ImportStationsRequested;
    public event EventHandler<string?>? ExportStationsRequested;

    partial void OnIsClassicMenuModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsLegacySidebarVisible));
        OnPropertyChanged(nameof(IsHeaderEqualizerVisible));
    }

    private void InitializeVersion400State()
    {
        var s = _settings.Current;
        IsClassicMenuMode = s.MenuLayoutMode == MenuLayoutMode.ClassicMenu;
        IsMonoOutputEnabled = s.MonoOutputEnabled;
        ActiveVolumeBoost = s.VolumeBoost;

        _player.NowPlayingChanged += OnPlayerNowPlayingForAutomation;
        _recorder.StateChanged += OnRecorderStateChangedForPlaylist;
        if (_scheduledRecorder is not null)
        {
            _scheduledRecorder.EndActionRequested += OnScheduledEndActionRequested;
        }
    }

    private void ApplyVersion400Settings(AppSettings s)
    {
        IsClassicMenuMode = s.MenuLayoutMode == MenuLayoutMode.ClassicMenu;
        IsMonoOutputEnabled = s.MonoOutputEnabled;
        ActiveVolumeBoost = s.VolumeBoost;

        OnPropertyChanged(nameof(IsLegacySidebarVisible));
        OnPropertyChanged(nameof(IsHeaderEqualizerVisible));

        _player.SetAudioOutputDevice(s.SelectedAudioDeviceId);
        _player.ApplyMonoOutput(s.MonoOutputEnabled);
        _player.ApplyVolumeBoost(s.VolumeBoost);
        AlwaysOnTopChangedRequested?.Invoke(this, s.AlwaysOnTop);
    }

    [RelayCommand]
    public void SwitchToClassicMenu()
    {
        SetMenuLayoutMode(MenuLayoutMode.ClassicMenu);
    }

    [RelayCommand]
    public void RestoreLegacySidebarMenu()
    {
        SetMenuLayoutMode(MenuLayoutMode.LegacySidebar);
    }

    public void SetMenuLayoutMode(MenuLayoutMode mode)
    {
        var updated = _settings.Current.Clone();
        updated.MenuLayoutMode = mode;
        _settings.Save(updated);
        IsClassicMenuMode = mode == MenuLayoutMode.ClassicMenu;
        var msg = mode == MenuLayoutMode.ClassicMenu
            ? _loc["MenuLayout_Classic"]
            : _loc["MenuLayout_Legacy"];
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public async Task RecordSingleSongAsync()
    {
        if (CurrentStation is null)
        {
            ShowNotification(_loc["Err_NoStationSelected"], isError: true);
            _a11y.AnnounceError(_loc["Err_NoStationSelected"]);
            return;
        }

        if (_recorder.IsSessionActive)
        {
            await ToggleRecordingAsync();
            return;
        }

        _recordingStartedByWishlist = false;
        var res = await _recorder.StartRecordingAsync(
            CurrentStation,
            _settings.Current.RecordingFormat,
            _settings.Current.RecordingBitrateKbps,
            resolvedStreamUrl: _player.ActiveResolvedStreamUrl,
            mode: RecordingMode.SingleSong,
            initialTrackTitle: _player.NowPlaying);

        if (res.Success)
        {
            var msg = _loc["Menu_RecordSingleSong"];
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        else
        {
            var err = !string.IsNullOrWhiteSpace(res.ErrorKey) ? _loc[res.ErrorKey] : _loc["Rec_Err_Generic"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
        }
    }

    [RelayCommand]
    public async Task QuickAddFavoriteAsync()
    {
        var target = SelectedStation ?? CurrentStation;
        if (target is null) return;
        if (!target.IsFavorite)
        {
            await ToggleFavoriteAsync(target);
        }
        else
        {
            var msg = $"{target.Name}: {_loc["Nav_Favorites"]}";
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
    }

    [RelayCommand]
    public async Task QuickAddSelectedToFavoritesAsync(RadioStation? station)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        if (target is null) return;
        if (!target.IsFavorite)
        {
            await ToggleFavoriteAsync(target);
        }
    }

    [RelayCommand]
    public async Task RemoveSelectedFromFavoritesAsync(RadioStation? station)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        if (target is null) return;
        if (target.IsFavorite)
        {
            await ToggleFavoriteAsync(target);
        }
    }

    [RelayCommand]
    public async Task RecordSelectedStationAsync(RadioStation? station)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        if (target is null)
        {
            ShowNotification(_loc["Err_NoStationSelected"], isError: true);
            _a11y.AnnounceError(_loc["Err_NoStationSelected"]);
            return;
        }
        if (_recorder.IsSessionActive)
        {
            await ToggleRecordingAsync();
            return;
        }
        var res = await _recorder.StartRecordingAsync(
            target,
            _settings.Current.RecordingFormat,
            _settings.Current.RecordingBitrateKbps,
            resolvedStreamUrl: ReferenceEquals(target, CurrentStation) ? _player.ActiveResolvedStreamUrl : null);
        if (res.Success)
        {
            var msg = $"{_loc["Rec_Menu_StartStop"]}: {target.Name}";
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        else
        {
            var err = !string.IsNullOrWhiteSpace(res.ErrorKey) ? _loc[res.ErrorKey] : _loc["Rec_Err_Generic"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
        }
    }

    [RelayCommand]
    public async Task RecordSelectedSingleSongAsync(RadioStation? station)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        if (target is null)
        {
            ShowNotification(_loc["Err_NoStationSelected"], isError: true);
            _a11y.AnnounceError(_loc["Err_NoStationSelected"]);
            return;
        }
        if (_recorder.IsSessionActive)
        {
            await ToggleRecordingAsync();
            return;
        }
        _recordingStartedByWishlist = false;
        var res = await _recorder.StartRecordingAsync(
            target,
            _settings.Current.RecordingFormat,
            _settings.Current.RecordingBitrateKbps,
            resolvedStreamUrl: ReferenceEquals(target, CurrentStation) ? _player.ActiveResolvedStreamUrl : null,
            mode: RecordingMode.SingleSong,
            initialTrackTitle: ReferenceEquals(target, CurrentStation) ? _player.NowPlaying : null);
        if (res.Success)
        {
            var msg = $"{_loc["Menu_RecordSingleSong"]}: {target.Name}";
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        else
        {
            var err = !string.IsNullOrWhiteSpace(res.ErrorKey) ? _loc[res.ErrorKey] : _loc["Rec_Err_Generic"];
            ShowNotification(err, isError: true);
            _a11y.AnnounceError(err);
        }
    }

    [RelayCommand]
    public void CopySelectedStationName(RadioStation? station)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        if (target is null || string.IsNullOrWhiteSpace(target.Name)) return;
        try
        {
            System.Windows.Clipboard.SetText(target.Name);
            var msg = $"{_loc["Ctx_CopyStationName"]}: {target.Name}";
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (Exception ex)
        {
            _log.Warn("CopySelectedStationName failed.", ex);
        }
    }

    [RelayCommand]
    public void OpenSelectedStationWebsite(RadioStation? station)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        var url = target?.Homepage?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(url) ||
            (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
             !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            ShowNotification(_loc["Ctx_NoWebsiteAvailable"], isError: true);
            _a11y.AnnounceError(_loc["Ctx_NoWebsiteAvailable"]);
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            _a11y.Announce(_loc["Ctx_OpenWebsite"]);
        }
        catch (Exception ex)
        {
            _log.Warn("OpenSelectedStationWebsite failed.", ex);
        }
    }

    [RelayCommand]
    public void PlaySelectedExternally(RadioStation? station)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        var url = target?.EffectiveStreamUrl?.Trim() ?? string.Empty;
        if (!RadioBrowserApiService.IsValidStreamUrl(url))
        {
            ShowNotification(_loc["Err_InvalidStreamUrl"], isError: true);
            _a11y.AnnounceError(_loc["Err_InvalidStreamUrl"]);
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            _a11y.Announce(_loc["Ctx_PlayExternally"]);
        }
        catch (Exception ex)
        {
            _log.Warn("PlaySelectedExternally failed.", ex);
        }
    }

    [RelayCommand]
    public void ShowSelectedStationProperties(RadioStation? station)
    {
        var target = station ?? SelectedStation ?? CurrentStation;
        if (target is null) return;
        OpenStationPropertiesRequested?.Invoke(this, target);
    }

    [RelayCommand]
    public void RequestOpenUrlDirect()
    {
        OpenUrlDirectRequested?.Invoke(this, EventArgs.Empty);
    }

    public async Task PlayDirectStreamUrlAsync(string rawUrl)
    {
        var raw = rawUrl?.Trim() ?? string.Empty;
        if (!RadioBrowserApiService.IsValidStreamUrl(raw))
        {
            ShowNotification(_loc["Err_InvalidStreamUrl"], isError: true);
            _a11y.AnnounceError(_loc["Err_InvalidStreamUrl"]);
            return;
        }
        var station = new RadioStation
        {
            StationUuid = $"direct-{Guid.NewGuid():N}",
            Name = Uri.TryCreate(raw, UriKind.Absolute, out var u) ? u.Host : raw,
            Url = raw,
            UrlResolved = raw,
            IsCustom = true
        };
        await PlayStationAsync(station);
    }

    [RelayCommand]
    public void OpenDataFolder()
    {
        try
        {
            var dir = new AppPaths().DataDirectory;
            Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir) { UseShellExecute = true });
            _a11y.Announce(_loc["Menu_OpenDataFolder"]);
        }
        catch (Exception ex)
        {
            _log.Warn("OpenDataFolder failed.", ex);
        }
    }

    [RelayCommand]
    public void RequestImportStations()
    {
        ImportStationsRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void RequestExportStations(string? format)
    {
        ExportStationsRequested?.Invoke(this, format);
    }

    [RelayCommand]
    public void ToggleAutoVolume()
    {
        var updated = _settings.Current.Clone();
        updated.VolumeNormalizationEnabled = !updated.VolumeNormalizationEnabled;
        _settings.Save(updated);
        _player.ApplyVolumeNormalizationSetting(updated.VolumeNormalizationEnabled);
        var state = updated.VolumeNormalizationEnabled ? "ON" : "OFF";
        var msg = $"{_loc["Set_VolumeNormalization"]}: {state}";
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public void ToggleMonoOutput()
    {
        var updated = _settings.Current.Clone();
        updated.MonoOutputEnabled = !updated.MonoOutputEnabled;
        _settings.Save(updated);
        IsMonoOutputEnabled = updated.MonoOutputEnabled;
        _player.ApplyMonoOutput(updated.MonoOutputEnabled);
        var state = updated.MonoOutputEnabled ? "ON" : "OFF";
        var msg = $"{_loc["Set_MonoOutput"]}: {state}";
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public void CycleVolumeBoost()
    {
        var next = (VolumeBoostLevel)(((int)_settings.Current.VolumeBoost + 1) % 4);
        var updated = _settings.Current.Clone();
        updated.VolumeBoost = next;
        _settings.Save(updated);
        ActiveVolumeBoost = next;
        _player.ApplyVolumeBoost(next);
        var label = next switch
        {
            VolumeBoostLevel.Low => _loc["Set_VolumeBoost_Low"],
            VolumeBoostLevel.Medium => _loc["Set_VolumeBoost_Medium"],
            VolumeBoostLevel.High => _loc["Set_VolumeBoost_High"],
            _ => _loc["Set_VolumeBoost_Off"]
        };
        var msg = $"{_loc["Set_VolumeBoost"]}: {label}";
        ShowNotification(msg, isError: false);
        _a11y.Announce(msg);
    }

    [RelayCommand]
    public void AnnounceNowPlayingDetails()
    {
        if (CurrentStation is null)
        {
            _a11y.Announce(_loc["Player_NoStation"], assertive: true);
            return;
        }
        var track = !string.IsNullOrWhiteSpace(_player.NowPlaying) ? $" — {_player.NowPlaying}" : string.Empty;
        var msg = $"{CurrentStation.Name}{track}";
        _a11y.Announce(msg, assertive: true);
    }

    [RelayCommand]
    public void AnnounceStreamAndRecordingDetails()
    {
        var parts = new List<string>();
        if (CurrentStation is not null) parts.Add(CurrentStation.Name);
        var quality = _player.CurrentAudioQuality.FormatDisplaySummary();
        if (!string.IsNullOrWhiteSpace(quality)) parts.Add(quality);
        parts.Add($"Volume {Volume}%");
        if (_recorder.IsSessionActive)
            parts.Add($"Recording ({_recorder.ActiveMode}, {_recorder.Elapsed:hh\\:mm\\:ss})");
        if (_settings.Current.MonoOutputEnabled) parts.Add("Mono");
        if (_settings.Current.VolumeBoost != VolumeBoostLevel.Off) parts.Add($"Boost {_settings.Current.VolumeBoost}");

        var msg = parts.Count > 0 ? string.Join(" | ", parts) : _loc["Status_Stopped"];
        _a11y.Announce(msg, assertive: true);
    }

    [RelayCommand]
    public async Task PasteAndPlayUrlFromClipboardAsync()
    {
        try
        {
            if (!System.Windows.Clipboard.ContainsText()) return;
            var raw = System.Windows.Clipboard.GetText()?.Trim() ?? string.Empty;
            if (!RadioBrowserApiService.IsValidStreamUrl(raw))
            {
                ShowNotification(_loc["Err_InvalidStreamUrl"], isError: true);
                _a11y.AnnounceError(_loc["Err_InvalidStreamUrl"]);
                return;
            }

            var station = new RadioStation
            {
                StationUuid = $"clipboard-{Guid.NewGuid():N}",
                Name = Uri.TryCreate(raw, UriKind.Absolute, out var u) ? u.Host : raw,
                Url = raw,
                UrlResolved = raw,
                IsCustom = true
            };
            await PlayStationAsync(station);
        }
        catch (Exception ex)
        {
            _log.Warn("PasteAndPlayUrlFromClipboardAsync failed.", ex);
        }
    }

    [RelayCommand]
    public void RequestMinimizeToTray()
    {
        MinimizeToTrayRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void RequestOpenLocalFiles()
    {
        OpenLocalFileDialogRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void OpenSettingsToTab(string? tabName)
    {
        OpenSettingsTabRequested?.Invoke(this, tabName);
    }

    [RelayCommand]
    public void GeneratePlaylistFromRecordings()
    {
        try
        {
            var dir = _recorder.GetEffectiveRecordingsDirectory();
            var (path, count) = RecordingAutomationService.GeneratePlaylistFromFolder(dir);
            var msg = $"M3U: {Path.GetFileName(path)} ({count})";
            ShowNotification(msg, isError: false);
            _a11y.Announce(msg);
        }
        catch (Exception ex)
        {
            _log.Warn("GeneratePlaylistFromRecordings failed.", ex);
            ShowNotification(ex.Message, isError: true);
        }
    }

    [RelayCommand]
    public void NavigateToSectionCommand(NavigationSection section)
    {
        NavigateToSection(section);
    }

    private void OnPlayerNowPlayingForAutomation(object? sender, string newTrackTitle)
    {
        var previous = _lastAutomatedTrackTitle;
        _lastAutomatedTrackTitle = newTrackTitle ?? string.Empty;

        var decision = RecordingAutomationService.EvaluateTrackChange(
            newTrackTitle,
            previous,
            _settings.Current,
            _recorder.IsSessionActive,
            _recorder.ActiveMode,
            _recordingStartedByWishlist);

        if (decision == TrackRecordingDecision.None) return;

        _ = Task.Run(async () =>
        {
            try
            {
                switch (decision)
                {
                    case TrackRecordingDecision.StopSingleSongRecording:
                    case TrackRecordingDecision.StopWishlistRecording:
                        _recordingStartedByWishlist = false;
                        await _recorder.StopRecordingAsync();
                        _a11y.Announce(_loc["Rec_Status_Idle"]);
                        break;

                    case TrackRecordingDecision.StartWishlistRecording:
                        if (CurrentStation is not null && !_recorder.IsSessionActive)
                        {
                            _recordingStartedByWishlist = true;
                            await _recorder.StartRecordingAsync(
                                CurrentStation,
                                _settings.Current.RecordingFormat,
                                _settings.Current.RecordingBitrateKbps,
                                resolvedStreamUrl: _player.ActiveResolvedStreamUrl,
                                mode: RecordingMode.SingleSong,
                                initialTrackTitle: newTrackTitle);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"Recording automation decision '{decision}' failed.", ex);
            }
        });
    }

    private void OnRecorderStateChangedForPlaylist(object? sender, RecordingStateChangedEventArgs e)
    {
        if (e.Status == RecordingStatus.Completed &&
            _settings.Current.AutoCreateRecordingPlaylist &&
            !string.IsNullOrWhiteSpace(e.FilePath) &&
            File.Exists(e.FilePath))
        {
            try
            {
                var dir = Path.GetDirectoryName(e.FilePath);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    RecordingAutomationService.AppendToPlaylist(dir, e.FilePath, _player.NowPlaying);
                }
            }
            catch (Exception ex)
            {
                _log.Warn("Auto-append to recording M3U playlist failed.", ex);
            }
        }
    }

    private void OnScheduledEndActionRequested(object? sender, TimerEndAction endAction)
    {
        ExecuteTimerEndAction(endAction);
    }

    public void ExecuteTimerEndAction(TimerEndAction endAction)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;
        app.Dispatcher.BeginInvoke(async () =>
        {
            switch (endAction)
            {
                case TimerEndAction.StopRecording:
                    if (_recorder.IsSessionActive) await _recorder.StopRecordingAsync();
                    break;
                case TimerEndAction.StopPlayback:
                    await _player.StopAsync();
                    break;
                case TimerEndAction.ExitApplication:
                    if (_recorder.IsSessionActive) await _recorder.StopRecordingAsync();
                    await _player.StopAsync();
                    ExitApplicationCommand.Execute(null);
                    break;
                case TimerEndAction.SleepComputer:
                case TimerEndAction.ShutdownComputer:
                    PowerAndEndActionService.ExecutePowerAction(
                        endAction,
                        _log,
                        a => PowerAndEndActionService.ShowPowerConfirmationDialog(a, _loc, _a11y));
                    break;
            }
        });
    }
}
