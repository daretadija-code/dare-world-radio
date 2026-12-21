// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using DareWorldRadio.Models;
using LibVLCSharp.Shared;

namespace DareWorldRadio.Services;

public sealed class RecordingStateChangedEventArgs : EventArgs
{
    public RecordingStatus Status { get; init; }
    public string StationName { get; init; } = string.Empty;
    public string FilePath { get; init; } = string.Empty;
    public RecordingFormat Format { get; init; }
    public int BitrateKbps { get; init; }
    public TimeSpan Elapsed { get; init; }
    public long FileSizeBytes { get; init; }
    public string? MessageKey { get; init; }
    public string? Detail { get; init; }
}

public sealed class RecordingStartResult
{
    public bool Success { get; init; }
    public string FilePath { get; init; } = string.Empty;
    public string? ErrorKey { get; init; }
    public string? ErrorDetail { get; init; }

    public static RecordingStartResult Ok(string filePath) => new() { Success = true, FilePath = filePath };
    public static RecordingStartResult Fail(string errorKey, string? detail = null) => new() { Success = false, ErrorKey = errorKey, ErrorDetail = detail };
}

public sealed class RecordingStopResult
{
    public bool WasRecording { get; init; }
    public bool FileSaved { get; init; }
    public string FilePath { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public TimeSpan Duration { get; init; }
}

public sealed class RecordingService : IDisposable
{
    private static readonly int[] SupportedMp3Bitrates = [64, 128, 192, 320];
    private const long MinConfirmedAudioBytes = 512;

    private readonly AppPaths _paths;
    private readonly SettingsService _settings;
    private readonly LogService _log;
    private readonly LocalStreamProxyService? _streamProxy;
    private readonly SemaphoreSlim _opLock = new(1, 1);

    private LibVLC? _recordVlc;
    private MediaPlayer? _recordPlayer;
    private Media? _recordMedia;
    private System.Threading.Timer? _progressTimer;

    private string? _activeStationUuid;
    private string? _activeNormalizedUrl;
    private string _activeStationName = string.Empty;
    private string _activeStreamUrl = string.Empty;
    private List<string> _activeCandidateUrls = [];
    private string _activeDirectory = string.Empty;
    private string? _activeCustomName;
    private string _activeFilePath = string.Empty;
    private string _singleFileFinalPath = string.Empty;
    private readonly List<string> _singleFilePartPaths = [];
    private RecordingFormat _activeFormat = RecordingFormat.Mp3;
    private RecordingMode _activeMode = RecordingMode.SingleFile;
    private int _activeBitrateKbps = 192;
    private int _activeSegmentMinutes;
    private int _activeSegmentIndex = 1;
    private string _activeTrackTitle = string.Empty;
    private string _activeTrackNormKey = string.Empty;
    private DateTime _lastTrackSplitUtc = DateTime.MinValue;
    private int _tracksSavedCount;
    private DateTime _startedUtc;
    private DateTime _segmentStartedUtc;
    private TimeSpan _accumulatedElapsed = TimeSpan.Zero;
    private bool _userStopping;
    private bool _isRotatingSegment;
    private volatile bool _isVerifyingStream;
    private volatile bool _streamFailedDuringVerify;
    private bool _disposed;

    private static readonly HashSet<string> WindowsReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public RecordingStatus Status { get; private set; } = RecordingStatus.Idle;
    public bool IsRecording => Status is RecordingStatus.Connecting or RecordingStatus.Probing or RecordingStatus.Recording or RecordingStatus.Reconnecting;
    public bool IsPaused => Status == RecordingStatus.Paused;
    public bool IsSessionActive => Status is RecordingStatus.Connecting or RecordingStatus.Probing or RecordingStatus.Recording or RecordingStatus.Reconnecting or RecordingStatus.Paused;
    public string ActiveStationName => _activeStationName;
    public string ActiveFilePath => _activeMode == RecordingMode.SingleFile && !string.IsNullOrWhiteSpace(_singleFileFinalPath)
        ? _singleFileFinalPath
        : _activeFilePath;
    public RecordingFormat ActiveFormat => _activeFormat;
    public RecordingMode ActiveMode => _activeMode;
    public string ActiveTrackTitle => _activeTrackTitle;
    public int TracksSavedCount => _tracksSavedCount;
    public int ActiveBitrateKbps => _activeBitrateKbps;
    public int ActiveSegmentMinutes => _activeSegmentMinutes;
    public int ActiveSegmentIndex => _activeSegmentIndex;
    public TimeSpan Elapsed => Status switch
    {
        RecordingStatus.Recording => _accumulatedElapsed + (DateTime.UtcNow - _startedUtc),
        RecordingStatus.Paused => _accumulatedElapsed,
        _ => TimeSpan.Zero
    };

    public static bool ShouldRotateSegment(TimeSpan currentSegmentElapsed, int segmentMinutes) =>
        segmentMinutes > 0 && currentSegmentElapsed >= TimeSpan.FromMinutes(segmentMinutes);

    public static string GetFileExtension(RecordingFormat format) => format switch
    {
        RecordingFormat.Aac => ".m4a",
        RecordingFormat.Ogg => ".ogg",
        RecordingFormat.Wav => ".wav",
        RecordingFormat.Avi => ".avi",
        RecordingFormat.Flac => ".flac",
        RecordingFormat.Opus => ".opus",
        RecordingFormat.Original => ".mp3",
        _ => ".mp3"
    };

    public event EventHandler<RecordingStateChangedEventArgs>? StateChanged;
    public event EventHandler<(TimeSpan Elapsed, long FileSizeBytes)>? ProgressUpdated;

    public RecordingService(AppPaths paths, SettingsService settings, LogService log, LocalStreamProxyService? streamProxy = null)
    {
        _paths = paths;
        _settings = settings;
        _log = log;
        _streamProxy = streamProxy;
    }

    public string GetEffectiveRecordingsDirectory()
    {
        var configured = _settings.Current.RecordingDirectory?.Trim();
        var dir = !string.IsNullOrWhiteSpace(configured) ? configured : _paths.DefaultRecordingsDirectory;
        try
        {
            Directory.CreateDirectory(dir);
            return dir;
        }
        catch (Exception ex)
        {
            _log.Warn($"Could not access configured recordings directory '{dir}', falling back to default.", ex);
            try
            {
                Directory.CreateDirectory(_paths.DefaultRecordingsDirectory);
                return _paths.DefaultRecordingsDirectory;
            }
            catch (Exception fallbackEx)
            {
                _log.Warn($"Could not create default recordings directory '{_paths.DefaultRecordingsDirectory}', falling back to temp.", fallbackEx);
                var tempRec = Path.Combine(Path.GetTempPath(), "DareWorldRadio_Recordings");
                try { Directory.CreateDirectory(tempRec); } catch { }
                return tempRec;
            }
        }
    }

    public bool IsRecordingStation(RadioStation? station)
    {
        if (!IsSessionActive || station is null) return false;
        if (!string.IsNullOrWhiteSpace(_activeStationUuid) &&
            !string.IsNullOrWhiteSpace(station.StationUuid) &&
            string.Equals(_activeStationUuid, station.StationUuid, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var urlKey = RadioBrowserApiService.NormalizeStreamUrlKey(station.EffectiveStreamUrl);
        return !string.IsNullOrWhiteSpace(urlKey) &&
               string.Equals(_activeNormalizedUrl, urlKey, StringComparison.OrdinalIgnoreCase);
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_recordVlc is not null && _recordPlayer is not null) return;

        await _opLock.WaitAsync(ct);
        try
        {
            await EnsureEngineInitializedUnlockedAsync(ct);
        }
        finally
        {
            _opLock.Release();
        }
    }

    private async Task EnsureEngineInitializedUnlockedAsync(CancellationToken ct)
    {
        if (_recordVlc is not null && _recordPlayer is not null) return;

        await Task.Run(() =>
        {
            if (!string.IsNullOrWhiteSpace(_paths.LibVlcDirectory) && Directory.Exists(_paths.LibVlcDirectory))
            {
                Core.Initialize(_paths.LibVlcDirectory);
            }
            else
            {
                Core.Initialize();
            }

            // Dedicated LibVLC instance with dummy audio/video output and single-threaded codec
            // so background recording runs completely independently of playback and never starves
            // live audio decoding/resampling threads or duplicates sound.
            _recordVlc = new LibVLC(
                "--quiet",
                "--aout=dummy",
                "--vout=dummy",
                "--network-caching=3500",
                "--live-caching=3500",
                "--http-reconnect",
                "--avcodec-threads=1",
                $"--http-user-agent={RadioPlayerService.StreamUserAgent}"
            );
            _recordPlayer = new MediaPlayer(_recordVlc);
            _recordPlayer.EndReached += OnRecordEndReached;
            _recordPlayer.EncounteredError += OnRecordEncounteredError;

            _log.Info("Dedicated LibVLC recording engine initialized.");
        }, ct);
    }

    public async Task<RecordingStartResult> StartRecordingAsync(
        RadioStation station,
        RecordingFormat format,
        int bitrateKbps,
        string? customFileName = null,
        string? overrideDirectory = null,
        CancellationToken ct = default,
        int? segmentMinutes = null,
        string? resolvedStreamUrl = null,
        RecordingMode? mode = null,
        string? initialTrackTitle = null)
    {
        if (_disposed)
            return RecordingStartResult.Fail("Rec_Err_Generic");

        var candidateUrl = !string.IsNullOrWhiteSpace(resolvedStreamUrl) &&
                           RadioBrowserApiService.IsValidStreamUrl(resolvedStreamUrl)
            ? resolvedStreamUrl.Trim()
            : station?.EffectiveStreamUrl ?? string.Empty;

        if (station is null || !RadioBrowserApiService.IsValidStreamUrl(candidateUrl))
            return RecordingStartResult.Fail("Err_InvalidStreamUrl");

        var normalizedUrl = RadioBrowserApiService.NormalizeStreamUrlKey(candidateUrl);

        await _opLock.WaitAsync(ct);
        try
        {
            if (IsSessionActive)
            {
                var sameUuid = !string.IsNullOrWhiteSpace(_activeStationUuid) &&
                               string.Equals(_activeStationUuid, station.StationUuid, StringComparison.OrdinalIgnoreCase);
                var sameUrl = !string.IsNullOrWhiteSpace(_activeNormalizedUrl) &&
                              string.Equals(_activeNormalizedUrl, normalizedUrl, StringComparison.OrdinalIgnoreCase);

                if (sameUuid || sameUrl)
                {
                    return RecordingStartResult.Fail("Rec_Err_AlreadyRecordingSameStation", station.Name);
                }

                return RecordingStartResult.Fail("Rec_Err_AlreadyRecordingOther", _activeStationName);
            }

            await EnsureEngineInitializedUnlockedAsync(ct);
            if (_recordVlc is null || _recordPlayer is null)
                return RecordingStartResult.Fail("Rec_Err_Generic");

            // Resolve wrapper playlists (.pls, .m3u, .asx, play.mrt.com.mk/live/*) to direct media URL
            var directUrl = await ResolveDirectStreamUrlAsync(candidateUrl, ct);

            // Build candidate stream list: direct URL + LocalStreamProxy bridge (HLS / Schannel HTTP-ICY) + station backups
            var candidateUrls = BuildRecordingCandidateUrls(directUrl, station);

            var effectiveBitrate = SupportedMp3Bitrates.Contains(bitrateKbps) ? bitrateKbps : 192;
            var effectiveMode = mode ?? _settings.Current.RecordingMode;
            var effectiveSegmentMinutes = effectiveMode is RecordingMode.SplitByTrack or RecordingMode.SingleSong
                ? 0
                : (segmentMinutes ?? _settings.Current.RecordingSegmentMinutes);
            if (effectiveSegmentMinutes is not (0 or 30 or 60 or 120)) effectiveSegmentMinutes = 0;

            var baseDir = !string.IsNullOrWhiteSpace(overrideDirectory)
                ? overrideDirectory
                : GetEffectiveRecordingsDirectory();
            var targetDir = !string.IsNullOrWhiteSpace(overrideDirectory)
                ? baseDir
                : RecordingAutomationService.ResolveStationRecordingDirectory(
                    baseDir,
                    station.Name,
                    _settings.Current.OrganizeRecordingsByStationFolder);
            Directory.CreateDirectory(targetDir);

            // AVI is ONLY permitted when the source stream genuinely contains a video track.
            if (format == RecordingFormat.Avi)
            {
                Status = RecordingStatus.Probing;
                RaiseState(RecordingStatus.Probing, station.Name, string.Empty, format, effectiveBitrate, "Rec_Status_ProbingVideo");

                var hasVideo = await ProbeStreamHasVideoTrackUnlockedAsync(directUrl, ct);
                if (!hasVideo)
                {
                    Status = RecordingStatus.Idle;
                    _log.Info($"Rejected AVI recording for audio-only radio stream '{station.Name}' ({directUrl}).");
                    RaiseState(RecordingStatus.Idle, station.Name, string.Empty, format, effectiveBitrate, "Rec_Err_AviNoVideo");
                    return RecordingStartResult.Fail("Rec_Err_AviNoVideo", station.Name);
                }
            }

            var cleanInitialTrack = effectiveMode is RecordingMode.SplitByTrack or RecordingMode.SingleSong
                ? NormalizeTrackMetadataTitle(initialTrackTitle, station.Name)
                : string.Empty;
            var overwrite = _settings.Current.OverwriteSameRecordingFile;
            var outputPath = effectiveMode is RecordingMode.SplitByTrack or RecordingMode.SingleSong
                ? BuildTrackSplitFilePath(targetDir, station.Name, cleanInitialTrack, format, DateTime.Now, overwrite)
                : BuildUniqueFilePath(targetDir, station.Name, format, DateTime.Now, customFileName, segmentIndex: 1, overwriteExisting: overwrite);

            _userStopping = false;
            _isRotatingSegment = false;
            _activeStationUuid = station.StationUuid;
            _activeNormalizedUrl = normalizedUrl;
            _activeStationName = station.Name;
            _activeStreamUrl = directUrl;
            _activeCandidateUrls = candidateUrls;
            _activeDirectory = targetDir;
            _activeCustomName = customFileName;
            _activeFilePath = outputPath;
            _singleFileFinalPath = effectiveMode == RecordingMode.SingleFile ? outputPath : string.Empty;
            _singleFilePartPaths.Clear();
            if (effectiveMode == RecordingMode.SingleFile)
            {
                _singleFilePartPaths.Add(outputPath);
            }
            _activeFormat = format;
            _activeMode = effectiveMode;
            _activeBitrateKbps = effectiveBitrate;
            _activeSegmentMinutes = effectiveSegmentMinutes;
            _activeSegmentIndex = 1;
            _activeTrackTitle = cleanInitialTrack;
            _activeTrackNormKey = NormalizeTrackKey(cleanInitialTrack);
            _lastTrackSplitUtc = DateTime.UtcNow;
            _tracksSavedCount = 0;
            _accumulatedElapsed = TimeSpan.Zero;

            // Transition to Connecting first; NEVER announce "Recording started" until real audio bytes are received!
            Status = RecordingStatus.Connecting;
            RaiseState(RecordingStatus.Connecting, station.Name, outputPath, format, effectiveBitrate, "Rec_Status_Connecting");

            var verifiedUrl = await StartAndVerifyStreamUnlockedAsync(candidateUrls, outputPath, format, effectiveBitrate, effectiveMode, ct);
            if (string.IsNullOrWhiteSpace(verifiedUrl))
            {
                TryDeleteEmptyFile(outputPath, format);
                try { if (File.Exists(outputPath) && GetFileSizeSafe(outputPath) < MinConfirmedAudioBytes) File.Delete(outputPath); } catch { }
                ResetActiveSessionUnlocked();
                Status = RecordingStatus.Error;
                _log.Warn($"Recording failed to receive audio data for '{station.Name}' across {candidateUrls.Count} candidate URL(s).");
                RaiseState(RecordingStatus.Error, station.Name, string.Empty, format, effectiveBitrate, "Rec_Err_StreamNotReady", station.Name);
                return RecordingStartResult.Fail("Rec_Err_StreamNotReady", station.Name);
            }

            _activeStreamUrl = verifiedUrl;
            _startedUtc = DateTime.UtcNow;
            _segmentStartedUtc = _startedUtc;
            Status = RecordingStatus.Recording;
            StartProgressTimer();

            var initialBytes = GetFileSizeSafe(outputPath);
            _log.Info($"Recording active (verified {initialBytes} bytes): station='{station.Name}', mode={effectiveMode}, format={format}, bitrate={effectiveBitrate}kbps, segmentMin={effectiveSegmentMinutes}, file='{outputPath}'");
            RaiseState(RecordingStatus.Recording, station.Name, outputPath, format, effectiveBitrate, "Rec_Msg_Started", Path.GetFileName(outputPath), TimeSpan.Zero, initialBytes);

            return RecordingStartResult.Ok(outputPath);
        }
        catch (OperationCanceledException)
        {
            Status = RecordingStatus.Idle;
            return RecordingStartResult.Fail("Rec_Err_Generic");
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to start recording for '{station.Name}'.", ex);
            ResetActiveSessionUnlocked();
            Status = RecordingStatus.Error;
            RaiseState(RecordingStatus.Error, station.Name, string.Empty, format, bitrateKbps, "Rec_Err_StartFailed", ex.Message);
            return RecordingStartResult.Fail("Rec_Err_StartFailed", ex.Message);
        }
        finally
        {
            _opLock.Release();
        }
    }

    public async Task<bool> PauseRecordingAsync(CancellationToken ct = default)
    {
        if (_disposed || Status != RecordingStatus.Recording) return false;

        await _opLock.WaitAsync(ct);
        try
        {
            if (Status != RecordingStatus.Recording) return false;

            _userStopping = true;
            StopProgressTimer();
            _accumulatedElapsed += DateTime.UtcNow - _startedUtc;

            var pausedFile = _activeFilePath;
            await Task.Run(() =>
            {
                try { _recordPlayer?.Stop(); } catch { }
                DisposeCurrentMediaUnlocked();
            }, ct);
            await Task.Delay(200, ct);

            var size = GetFileSizeSafe(pausedFile);
            if (IsEffectivelyEmptyFile(size, _activeFormat)) TryDeleteEmptyFile(pausedFile, _activeFormat);

            Status = RecordingStatus.Paused;
            var displayPath = ActiveFilePath;
            var totalBytes = ComputeActiveRecordingBytesSafe();
            _log.Info($"Recording paused: station='{_activeStationName}', elapsed={_accumulatedElapsed:hh\\:mm\\:ss}, segment='{pausedFile}' ({size} bytes), totalBytes={totalBytes}");
            RaiseState(RecordingStatus.Paused, _activeStationName, displayPath, _activeFormat, _activeBitrateKbps, "Rec_Msg_Paused", Path.GetFileName(displayPath), _accumulatedElapsed, totalBytes);
            return true;
        }
        finally
        {
            _opLock.Release();
        }
    }

    public async Task<bool> ResumeRecordingAsync(CancellationToken ct = default)
    {
        if (_disposed || Status != RecordingStatus.Paused) return false;

        await _opLock.WaitAsync(ct);
        try
        {
            if (Status != RecordingStatus.Paused || _recordVlc is null || _recordPlayer is null) return false;

            _activeSegmentIndex++;
            string nextPath;
            if (_activeMode == RecordingMode.SplitByTrack)
            {
                nextPath = BuildTrackSplitFilePath(_activeDirectory, _activeStationName, _activeTrackTitle, _activeFormat, DateTime.Now);
            }
            else if (!string.IsNullOrWhiteSpace(_singleFileFinalPath))
            {
                // Single-file mode: record resumed segment to a hidden temporary part file
                // and merge seamlessly into _singleFileFinalPath when recording finishes.
                nextPath = BuildTempPartFilePath(_singleFileFinalPath, _activeSegmentIndex);
                _singleFilePartPaths.Add(nextPath);
            }
            else
            {
                nextPath = BuildUniqueFilePath(_activeDirectory, _activeStationName, _activeFormat, DateTime.Now, _activeCustomName, _activeSegmentIndex);
            }

            _userStopping = false;
            _activeFilePath = nextPath;

            Status = RecordingStatus.Reconnecting;
            RaiseState(RecordingStatus.Reconnecting, _activeStationName, ActiveFilePath, _activeFormat, _activeBitrateKbps, "Rec_Status_Connecting", Path.GetFileName(ActiveFilePath), _accumulatedElapsed, ComputeActiveRecordingBytesSafe());

            var resumeCandidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(_activeStreamUrl)) resumeCandidates.Add(_activeStreamUrl);
            foreach (var u in _activeCandidateUrls)
            {
                if (!resumeCandidates.Contains(u, StringComparer.OrdinalIgnoreCase)) resumeCandidates.Add(u);
            }

            var verifiedUrl = await StartAndVerifyStreamUnlockedAsync(resumeCandidates, nextPath, _activeFormat, _activeBitrateKbps, _activeMode, ct);
            if (string.IsNullOrWhiteSpace(verifiedUrl))
            {
                TryDeleteEmptyFile(nextPath, _activeFormat);
                if (_activeMode == RecordingMode.SingleFile)
                {
                    _singleFilePartPaths.Remove(nextPath);
                }
                Status = RecordingStatus.Paused;
                _log.Warn($"Could not reconnect stream to resume recording for '{_activeStationName}'. Staying paused.");
                RaiseState(RecordingStatus.Paused, _activeStationName, ActiveFilePath, _activeFormat, _activeBitrateKbps, "Rec_Err_StreamNotReady", _activeStationName, _accumulatedElapsed, ComputeActiveRecordingBytesSafe());
                return false;
            }

            _activeStreamUrl = verifiedUrl;
            _startedUtc = DateTime.UtcNow;
            _segmentStartedUtc = _startedUtc;
            Status = RecordingStatus.Recording;
            StartProgressTimer();

            var displayPath = ActiveFilePath;
            _log.Info($"Recording resumed (segment #{_activeSegmentIndex}): station='{_activeStationName}', target='{displayPath}'");
            RaiseState(RecordingStatus.Recording, _activeStationName, displayPath, _activeFormat, _activeBitrateKbps, "Rec_Msg_Resumed", Path.GetFileName(displayPath), _accumulatedElapsed, ComputeActiveRecordingBytesSafe());
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to resume recording for '{_activeStationName}'.", ex);
            Status = RecordingStatus.Paused;
            RaiseState(RecordingStatus.Paused, _activeStationName, ActiveFilePath, _activeFormat, _activeBitrateKbps, "Rec_Err_StartFailed", ex.Message, _accumulatedElapsed, ComputeActiveRecordingBytesSafe());
            return false;
        }
        finally
        {
            _opLock.Release();
        }
    }

    private async Task RotateSegmentAsync()
    {
        if (_disposed || Status != RecordingStatus.Recording || _isRotatingSegment) return;
        await _opLock.WaitAsync();
        try
        {
            if (_disposed || Status != RecordingStatus.Recording || _isRotatingSegment || _recordVlc is null || _recordPlayer is null) return;
            _isRotatingSegment = true;
            _userStopping = true;

            var completedFile = _activeFilePath;
            _accumulatedElapsed += DateTime.UtcNow - _startedUtc;

            await Task.Run(() =>
            {
                try { _recordPlayer.Stop(); } catch { }
                DisposeCurrentMediaUnlocked();
            });
            await Task.Delay(200);

            var completedSize = GetFileSizeSafe(completedFile);
            if (IsEffectivelyEmptyFile(completedSize, _activeFormat)) TryDeleteEmptyFile(completedFile, _activeFormat);

            _activeSegmentIndex++;
            var nextPath = _activeMode == RecordingMode.SplitByTrack
                ? BuildTrackSplitFilePath(_activeDirectory, _activeStationName, _activeTrackTitle, _activeFormat, DateTime.Now)
                : BuildUniqueFilePath(_activeDirectory, _activeStationName, _activeFormat, DateTime.Now, _activeCustomName, _activeSegmentIndex);
            var soutOption = BuildSoutOption(nextPath, _activeFormat, _activeBitrateKbps);

            _userStopping = false;
            _activeFilePath = nextPath;
            _startedUtc = DateTime.UtcNow;
            _segmentStartedUtc = _startedUtc;

            await Task.Run(() =>
            {
                var media = new Media(_recordVlc, new Uri(_activeStreamUrl));
                media.AddOption(":network-caching=3500");
                media.AddOption(":live-caching=3500");
                media.AddOption(":http-reconnect");
                media.AddOption(":http-forward-cookies");
                media.AddOption($":http-user-agent={RadioPlayerService.StreamUserAgent}");
                media.AddOption(soutOption);
                media.AddOption(":no-sout-all");
                _recordMedia = media;
                if (!_recordPlayer.Play(media))
                    throw new InvalidOperationException($"LibVLC could not rotate recording segment: {_activeStreamUrl}");
            });

            _log.Info($"Recording rotated to segment #{_activeSegmentIndex}: prev='{completedFile}' ({completedSize}B), next='{nextPath}'");
            RaiseState(RecordingStatus.Recording, _activeStationName, nextPath, _activeFormat, _activeBitrateKbps, "Rec_Msg_SegmentRotated", Path.GetFileName(completedFile), _accumulatedElapsed, completedSize);
        }
        catch (Exception ex)
        {
            _log.Error("Error rotating recording segment.", ex);
            StopProgressTimer();
            Status = RecordingStatus.Error;
            RaiseState(RecordingStatus.Error, _activeStationName, _activeFilePath, _activeFormat, _activeBitrateKbps, "Rec_Err_StartFailed", ex.Message);
        }
        finally
        {
            _isRotatingSegment = false;
            _opLock.Release();
        }
    }

    public async Task<RecordingStopResult> StopRecordingAsync(CancellationToken ct = default)
    {
        if (_disposed) return new RecordingStopResult { WasRecording = false };

        await _opLock.WaitAsync(ct);
        try
        {
            if (Status == RecordingStatus.Paused)
            {
                var stationName = _activeStationName;
                var format = _activeFormat;
                var bitrate = _activeBitrateKbps;
                var duration = _accumulatedElapsed;
                var filePath = FinalizeSingleFileRecordingUnlocked(format);
                var size = GetFileSizeSafe(filePath);
                var saved = !IsEffectivelyEmptyFile(size, format);
                if (!saved)
                {
                    TryDeleteEmptyFile(filePath, format);
                }
                ResetActiveSessionUnlocked();
                Status = saved ? RecordingStatus.Completed : RecordingStatus.Error;
                var key = saved ? "Rec_Msg_Saved" : "Rec_Err_EmptyFile";
                RaiseState(Status, stationName, filePath, format, bitrate, key, Path.GetFileName(filePath), duration, size);
                return new RecordingStopResult
                {
                    WasRecording = true,
                    FileSaved = saved,
                    FilePath = filePath,
                    FileSizeBytes = size,
                    Duration = duration
                };
            }
            return await StopRecordingUnlockedAsync(interrupted: false, ct);
        }
        finally
        {
            _opLock.Release();
        }
    }

    /// <summary>
    /// Synchronously stops and flushes any active recording during application shutdown
    /// so the user's recording file is safely finalized on disk.
    /// </summary>
    public RecordingStopResult StopRecordingSafelyForShutdown()
    {
        if (_disposed || !IsRecording)
            return new RecordingStopResult { WasRecording = false };

        var acquired = _opLock.Wait(TimeSpan.FromSeconds(4));
        try
        {
            return StopRecordingSyncUnlocked();
        }
        catch (Exception ex)
        {
            _log.Warn("Error while safely stopping recording on shutdown.", ex);
            return new RecordingStopResult { WasRecording = true, FilePath = _activeFilePath };
        }
        finally
        {
            if (acquired)
            {
                try { _opLock.Release(); } catch { }
            }
        }
    }

    private RecordingStopResult StopRecordingSyncUnlocked()
    {
        if (!IsRecording)
            return new RecordingStopResult { WasRecording = false };

        _userStopping = true;
        StopProgressTimer();

        var filePath = _activeFilePath;
        var stationName = _activeStationName;
        var format = _activeFormat;
        var bitrate = _activeBitrateKbps;
            var duration = _accumulatedElapsed + (DateTime.UtcNow - _startedUtc);

        try { _recordPlayer?.Stop(); } catch { }
        DisposeCurrentMediaUnlocked();

        // Allow brief flush window for LibVLC file access module to close the handle
        Thread.Sleep(250);

        filePath = FinalizeSingleFileRecordingUnlocked(format);
        var fileSize = GetFileSizeSafe(filePath);
        var saved = !IsEffectivelyEmptyFile(fileSize, format);
        if (!saved)
        {
            TryDeleteEmptyFile(filePath, format);
        }

        ResetActiveSessionUnlocked();
        Status = RecordingStatus.Completed;
        _log.Info($"Recording finalized on shutdown: station='{stationName}', saved={saved}, bytes={fileSize}, file='{filePath}'");

        return new RecordingStopResult
        {
            WasRecording = true,
            FileSaved = saved,
            FilePath = filePath,
            FileSizeBytes = fileSize,
            Duration = duration
        };
    }

    private async Task<RecordingStopResult> StopRecordingUnlockedAsync(bool interrupted, CancellationToken ct)
    {
        if (!IsRecording)
            return new RecordingStopResult { WasRecording = false };

        _userStopping = !interrupted;
        Status = RecordingStatus.Stopping;
        StopProgressTimer();

        var filePath = _activeFilePath;
        var stationName = _activeStationName;
        var format = _activeFormat;
        var bitrate = _activeBitrateKbps;
        var duration = _accumulatedElapsed + (_startedUtc == default ? TimeSpan.Zero : DateTime.UtcNow - _startedUtc);

        await Task.Run(() =>
        {
            try { _recordPlayer?.Stop(); } catch { }
            DisposeCurrentMediaUnlocked();
        }, ct);

        // Brief wait so OS finishes flushing file output buffers
        await Task.Delay(250, ct);

        filePath = FinalizeSingleFileRecordingUnlocked(format);
        var fileSize = GetFileSizeSafe(filePath);
        var saved = !IsEffectivelyEmptyFile(fileSize, format);
        if (!saved)
        {
            TryDeleteEmptyFile(filePath, format);
        }

        ResetActiveSessionUnlocked();

        if (interrupted)
        {
            Status = saved ? RecordingStatus.Interrupted : RecordingStatus.Error;
            var key = saved ? "Rec_Msg_StreamDroppedSaved" : "Rec_Err_StreamDroppedEmpty";
            _log.Warn($"Recording interrupted by stream drop: station='{stationName}', saved={saved}, bytes={fileSize}, file='{filePath}'");
            RaiseState(Status, stationName, filePath, format, bitrate, key, Path.GetFileName(filePath), duration, fileSize);
        }
        else
        {
            Status = saved ? RecordingStatus.Completed : RecordingStatus.Error;
            var key = saved ? "Rec_Msg_Saved" : "Rec_Err_EmptyFile";
            _log.Info($"Recording stopped: station='{stationName}', saved={saved}, bytes={fileSize}, duration={duration:hh\\:mm\\:ss}, file='{filePath}'");
            RaiseState(Status, stationName, filePath, format, bitrate, key, Path.GetFileName(filePath), duration, fileSize);
        }

        return new RecordingStopResult
        {
            WasRecording = true,
            FileSaved = saved,
            FilePath = filePath,
            FileSizeBytes = fileSize,
            Duration = duration
        };
    }

    public async Task<bool> HasVideoTrackAsync(string streamUrl, CancellationToken ct = default)
    {
        if (!RadioBrowserApiService.IsValidStreamUrl(streamUrl)) return false;

        await _opLock.WaitAsync(ct);
        try
        {
            await EnsureEngineInitializedUnlockedAsync(ct);
            return await ProbeStreamHasVideoTrackUnlockedAsync(streamUrl, ct);
        }
        finally
        {
            _opLock.Release();
        }
    }

    private static readonly HttpClient ProbeHttpClient = new(new HttpClientHandler { AllowAutoRedirect = true })
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    private async Task<bool> ProbeStreamHasVideoTrackUnlockedAsync(string streamUrl, CancellationToken ct)
    {
        try
        {
            // Step 1: Fast, safe HTTP header inspection.
            // Standard internet radio streams report audio/* Content-Type or Shoutcast/Icecast icy-* headers.
            using var req = new HttpRequestMessage(HttpMethod.Get, streamUrl);
            req.Headers.TryAddWithoutValidation("User-Agent", $"DareWorldRadio/{LicenseContentProvider.AppVersion}");
            req.Headers.TryAddWithoutValidation("Icy-MetaData", "1");

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            using var resp = await ProbeHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
            var contentType = resp.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? string.Empty;

            if (contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ||
                contentType.Equals("application/ogg", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Icecast/Shoutcast audio stream without video content-type
            var hasIcyHeader = resp.Headers.Any(h => h.Key.StartsWith("icy-", StringComparison.OrdinalIgnoreCase));
            if (hasIcyHeader)
            {
                return false;
            }

            // HLS playlist check for video RESOLUTION / video codecs
            if (contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase) ||
                streamUrl.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase))
            {
                var playlist = await resp.Content.ReadAsStringAsync(timeoutCts.Token);
                if (playlist.Contains("RESOLUTION=", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                return false;
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"HTTP header probe inconclusive for '{streamUrl}': {ex.Message}");
        }

        // Step 2: Safe LibVLC MediaPlayer probe (avoids libvlc_media_parse_with_options UAF bug in LibVLC 3.0.x)
        if (_recordVlc is null) return false;
        try
        {
            using var probePlayer = new MediaPlayer(_recordVlc);
            using var probeMedia = new Media(_recordVlc, new Uri(streamUrl));
            probeMedia.AddOption(":network-caching=1000");

            var playingTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnPlaying(object? s, EventArgs e) => playingTcs.TrySetResult(true);
            void OnErr(object? s, EventArgs e) => playingTcs.TrySetResult(false);

            probePlayer.Playing += OnPlaying;
            probePlayer.EncounteredError += OnErr;
            probePlayer.EndReached += OnErr;
            try
            {
                if (probePlayer.Play(probeMedia))
                {
                    await Task.WhenAny(playingTcs.Task, Task.Delay(3500, ct));
                    if (playingTcs.Task.IsCompleted && await playingTcs.Task)
                    {
                        await Task.Delay(400, ct);
                        var hasVideo = probePlayer.VideoTrackCount > 0 || ContainsGenuineVideoTrack(probeMedia.Tracks);
                        probePlayer.Stop();
                        return hasVideo;
                    }
                }
                probePlayer.Stop();
            }
            finally
            {
                probePlayer.Playing -= OnPlaying;
                probePlayer.EncounteredError -= OnErr;
                probePlayer.EndReached -= OnErr;
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"Video track probe failed for '{streamUrl}'. Treating stream as audio-only.", ex);
        }

        return false;
    }

    public static bool ContainsGenuineVideoTrack(MediaTrack[]? tracks)
    {
        if (tracks is null || tracks.Length == 0) return false;

        foreach (var track in tracks)
        {
            if (track.TrackType != TrackType.Video) continue;

            // Reject still image album art (JPEG/PNG/BMP) embedded in audio streams
            var fourcc = FourCcToString(track.Codec).ToLowerInvariant();
            if (fourcc is "mjpg" or "jpeg" or "png " or "png" or "bmp " or "bmp" or "gif ")
            {
                if (track.Data.Video.FrameRateNum == 0) continue;
            }

            if (track.Data.Video.Width > 0 && track.Data.Video.Height > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static string FourCcToString(uint fourcc)
    {
        if (fourcc == 0) return string.Empty;
        Span<char> chars =
        [
            (char)(fourcc & 0xFF),
            (char)((fourcc >> 8) & 0xFF),
            (char)((fourcc >> 16) & 0xFF),
            (char)((fourcc >> 24) & 0xFF)
        ];
        return new string(chars);
    }

    public static string BuildSoutOption(string outputPath, RecordingFormat format, int bitrateKbps)
    {
        var validBitrate = SupportedMp3Bitrates.Contains(bitrateKbps) ? bitrateKbps : 192;
        var escapedDst = outputPath.Replace('\\', '/').Replace("'", "\\'");

        return format switch
        {
            RecordingFormat.Avi => $":sout=#std{{access=file,mux=avi,dst='{escapedDst}'}}",
            RecordingFormat.Aac => $":sout=#transcode{{vcodec=none,acodec=mp4a,ab={validBitrate},channels=2,samplerate=44100}}:std{{access=file,mux=mp4,dst='{escapedDst}'}}",
            RecordingFormat.Ogg => $":sout=#transcode{{vcodec=none,acodec=vorb,ab={validBitrate},channels=2,samplerate=44100}}:std{{access=file,mux=ogg,dst='{escapedDst}'}}",
            RecordingFormat.Wav => $":sout=#transcode{{vcodec=none,acodec=s16l,channels=2,samplerate=44100}}:std{{access=file,mux=wav,dst='{escapedDst}'}}",
            RecordingFormat.Flac => $":sout=#transcode{{vcodec=none,acodec=flac,channels=2,samplerate=44100}}:std{{access=file,mux=flac,dst='{escapedDst}'}}",
            RecordingFormat.Opus => $":sout=#transcode{{vcodec=none,acodec=opus,ab={validBitrate},channels=2,samplerate=48000}}:std{{access=file,mux=ogg,dst='{escapedDst}'}}",
            RecordingFormat.Original => $":sout=#std{{access=file,mux=raw,dst='{escapedDst}'}}",
            _ => $":sout=#transcode{{vcodec=none,acodec=mp3,ab={validBitrate},channels=2,samplerate=44100}}:std{{access=file,mux=raw,dst='{escapedDst}'}}"
        };
    }

    public static string SanitizeFileName(string? rawName, string fallback = "DareWorldRadio")
    {
        if (string.IsNullOrWhiteSpace(rawName)) return fallback;

        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(rawName.Length);
        foreach (var ch in rawName.Trim())
        {
            if (Array.IndexOf(invalid, ch) >= 0 || ch is '\'' or '"' or '`')
            {
                sb.Append('_');
            }
            else
            {
                sb.Append(ch);
            }
        }

        var cleaned = sb.ToString().Trim(' ', '.', '_');
        while (cleaned.Contains("  ", StringComparison.Ordinal))
            cleaned = cleaned.Replace("  ", " ", StringComparison.Ordinal);

        if (string.IsNullOrWhiteSpace(cleaned)) return fallback;
        if (cleaned.Length > 80) cleaned = cleaned[..80].TrimEnd(' ', '.', '_');
        if (WindowsReservedNames.Contains(cleaned))
        {
            cleaned = $"{cleaned}_rec";
        }
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }

    public static string NormalizeTrackMetadataTitle(string? rawTitle, string stationName)
    {
        if (string.IsNullOrWhiteSpace(rawTitle)) return string.Empty;
        var trimmed = rawTitle.Trim();
        if (trimmed.Length < 3) return string.Empty;
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return string.Empty;
        if (!string.IsNullOrWhiteSpace(stationName) &&
            string.Equals(trimmed, stationName.Trim(), StringComparison.OrdinalIgnoreCase))
            return string.Empty;
        if (trimmed.Equals("unknown", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("no title", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("stream", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("live", StringComparison.OrdinalIgnoreCase))
            return string.Empty;
        return trimmed;
    }

    private static string NormalizeTrackKey(string? trackTitle)
    {
        if (string.IsNullOrWhiteSpace(trackTitle)) return string.Empty;
        var sb = new StringBuilder(trackTitle.Length);
        foreach (var ch in trackTitle.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
        }
        return sb.ToString();
    }

    public static string BuildTrackSplitFilePath(
        string directory,
        string stationName,
        string? trackTitle,
        RecordingFormat format,
        DateTime localNow,
        bool overwriteExisting = false)
    {
        var ext = GetFileExtension(format);
        var cleanTrack = NormalizeTrackMetadataTitle(trackTitle, stationName);
        string baseName;
        if (!string.IsNullOrWhiteSpace(cleanTrack))
        {
            // Format "Artist - Song" cleanly with underscores matching Tapin Radio / user preferred style
            var replaced = cleanTrack
                .Replace(" - ", "_", StringComparison.Ordinal)
                .Replace(" – ", "_", StringComparison.Ordinal)
                .Replace(" — ", "_", StringComparison.Ordinal)
                .Replace(' ', '_');
            while (replaced.Contains("__", StringComparison.Ordinal))
                replaced = replaced.Replace("__", "_", StringComparison.Ordinal);
            baseName = SanitizeFileName(replaced, "Track");
        }
        else
        {
            var safeStation = SanitizeFileName(stationName, "Radio").Replace(' ', '_');
            baseName = $"{safeStation}_{localNow:yyyy-MM-dd_HH-mm-ss}";
        }

        var candidate = Path.Combine(directory, baseName + ext);
        if (overwriteExisting)
            return candidate;

        var counter = 2;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, $"{baseName}_{counter}{ext}");
            counter++;
        }

        return candidate;
    }

    public void NotifyTrackMetadataChanged(string? rawTrackTitle)
    {
        if (_disposed || Status != RecordingStatus.Recording || _activeMode != RecordingMode.SplitByTrack || _isRotatingSegment)
            return;

        var cleanTitle = NormalizeTrackMetadataTitle(rawTrackTitle, _activeStationName);
        if (string.IsNullOrWhiteSpace(cleanTitle)) return;

        var normKey = NormalizeTrackKey(cleanTitle);
        if (string.IsNullOrWhiteSpace(normKey) || string.Equals(normKey, _activeTrackNormKey, StringComparison.Ordinal))
            return;

        // Allow immediate split when the very first real ICY title arrives on a station that started without metadata;
        // otherwise debounce rapid metadata flips (< 4s) to avoid creating empty/spurious track files.
        var isFirstRealTitle = string.IsNullOrEmpty(_activeTrackNormKey);
        if (!isFirstRealTitle && (DateTime.UtcNow - _lastTrackSplitUtc).TotalSeconds < 4.0)
            return;

        _ = Task.Run(() => RotateToNewTrackAsync(cleanTitle, normKey));
    }

    private void OnRecordMediaMetaChanged(object? sender, MediaMetaChangedEventArgs e)
    {
        if (_disposed || _activeMode != RecordingMode.SplitByTrack || Status != RecordingStatus.Recording)
            return;
        if (e.MetadataType is not (MetadataType.NowPlaying or MetadataType.Title or MetadataType.Artist))
            return;

        try
        {
            var media = _recordMedia;
            if (media is null) return;
            var nowPlaying = media.Meta(MetadataType.NowPlaying)?.Trim();
            if (!string.IsNullOrWhiteSpace(nowPlaying))
            {
                NotifyTrackMetadataChanged(nowPlaying);
                return;
            }
            var artist = media.Meta(MetadataType.Artist)?.Trim();
            var title = media.Meta(MetadataType.Title)?.Trim();
            if (!string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(title))
            {
                NotifyTrackMetadataChanged($"{artist} - {title}");
            }
            else if (!string.IsNullOrWhiteSpace(title))
            {
                NotifyTrackMetadataChanged(title);
            }
        }
        catch
        {
            // Ignore transient metadata read errors
        }
    }

    private async Task RotateToNewTrackAsync(string cleanTrackTitle, string trackNormKey)
    {
        if (_disposed || Status != RecordingStatus.Recording || _activeMode != RecordingMode.SplitByTrack || _isRotatingSegment)
            return;

        await _opLock.WaitAsync();
        try
        {
            if (_disposed || Status != RecordingStatus.Recording || _activeMode != RecordingMode.SplitByTrack ||
                _isRotatingSegment || _recordVlc is null || _recordPlayer is null)
                return;
            if (string.Equals(trackNormKey, _activeTrackNormKey, StringComparison.Ordinal))
                return;

            // If we started without metadata and only a few seconds elapsed, rename/retarget cleanly on first real track title
            _isRotatingSegment = true;
            _userStopping = true;

            var completedFile = _activeFilePath;
            _accumulatedElapsed += DateTime.UtcNow - _startedUtc;

            await Task.Run(() =>
            {
                try { _recordPlayer.Stop(); } catch { }
                DisposeCurrentMediaUnlocked();
            });
            await Task.Delay(200);

            var completedSize = GetFileSizeSafe(completedFile);
            if (IsEffectivelyEmptyFile(completedSize, _activeFormat))
            {
                TryDeleteEmptyFile(completedFile, _activeFormat);
            }
            else
            {
                _tracksSavedCount++;
            }

            _activeSegmentIndex++;
            _activeTrackTitle = cleanTrackTitle;
            _activeTrackNormKey = trackNormKey;
            _lastTrackSplitUtc = DateTime.UtcNow;

            var nextPath = BuildTrackSplitFilePath(_activeDirectory, _activeStationName, cleanTrackTitle, _activeFormat, DateTime.Now, _settings.Current.OverwriteSameRecordingFile);
            var soutOption = BuildSoutOption(nextPath, _activeFormat, _activeBitrateKbps);

            _userStopping = false;
            _activeFilePath = nextPath;
            _startedUtc = DateTime.UtcNow;
            _segmentStartedUtc = _startedUtc;

            await Task.Run(() =>
            {
                var media = new Media(_recordVlc, new Uri(_activeStreamUrl));
                media.AddOption(":network-caching=3500");
                media.AddOption(":live-caching=3500");
                media.AddOption(":http-reconnect");
                media.AddOption(":http-forward-cookies");
                media.AddOption($":http-user-agent={RadioPlayerService.StreamUserAgent}");
                media.AddOption(soutOption);
                media.AddOption(":no-sout-all");
                media.MetaChanged += OnRecordMediaMetaChanged;
                _recordMedia = media;
                if (!_recordPlayer.Play(media))
                    throw new InvalidOperationException($"LibVLC could not rotate track recording: {_activeStreamUrl}");
            });

            _log.Info($"Track split recording: saved='{completedFile}' ({completedSize}B), nextTrack='{cleanTrackTitle}', nextFile='{nextPath}'");
            RaiseState(RecordingStatus.Recording, _activeStationName, nextPath, _activeFormat, _activeBitrateKbps, "Rec_Msg_TrackSplit", cleanTrackTitle, _accumulatedElapsed, completedSize);
        }
        catch (Exception ex)
        {
            _log.Error($"Error splitting recording on track change '{cleanTrackTitle}'.", ex);
            StopProgressTimer();
            Status = RecordingStatus.Error;
            RaiseState(RecordingStatus.Error, _activeStationName, _activeFilePath, _activeFormat, _activeBitrateKbps, "Rec_Err_StartFailed", ex.Message);
        }
        finally
        {
            _isRotatingSegment = false;
            _opLock.Release();
        }
    }

    public static string BuildUniqueFilePath(
        string directory,
        string stationName,
        RecordingFormat format,
        DateTime localNow,
        string? customBaseName = null,
        int segmentIndex = 1,
        bool overwriteExisting = false)
    {
        var ext = GetFileExtension(format);
        string baseName;
        if (!string.IsNullOrWhiteSpace(customBaseName))
        {
            var stripped = Path.GetFileNameWithoutExtension(customBaseName.Trim());
            baseName = SanitizeFileName(stripped, "Recording");
        }
        else
        {
            var safeStation = SanitizeFileName(stationName, "Radio").Replace(' ', '-');
            baseName = $"{safeStation}_{localNow:yyyy-MM-dd_HH-mm-ss}";
        }

        if (segmentIndex > 1)
        {
            baseName = $"{baseName}_part{segmentIndex:D2}";
        }

        var candidate = Path.Combine(directory, baseName + ext);
        if (overwriteExisting)
            return candidate;

        var counter = 2;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, $"{baseName}_{counter}{ext}");
            counter++;
        }

        return candidate;
    }

    private static async Task<string> ResolveDirectStreamUrlAsync(string url, CancellationToken ct)
    {
        try
        {
            var clean = url.Trim();
            var lower = clean.Split('?')[0].ToLowerInvariant();
            if (lower.StartsWith("https://play.mrt.com.mk/live/") || lower.StartsWith("http://play.mrt.com.mk/live/"))
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, clean);
                req.Headers.TryAddWithoutValidation("User-Agent", $"DareWorldRadio/{LicenseContentProvider.AppVersion}");
                using var resp = await ProbeHttpClient.SendAsync(req, ct);
                if (resp.IsSuccessStatusCode)
                {
                    var html = await resp.Content.ReadAsStringAsync(ct);
                    var m = System.Text.RegularExpressions.Regex.Match(html, @"https?:\\?/\\?/[^\s""'<>]+?\.m3u8(?:\?[^\s""'<>]+)?", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success)
                        return m.Value.Replace("\\/", "/").Replace("&amp;", "&").Trim();
                }
            }
            if (lower.EndsWith(".pls") || lower.EndsWith(".m3u") || lower.EndsWith(".asx"))
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, clean);
                req.Headers.TryAddWithoutValidation("User-Agent", $"DareWorldRadio/{LicenseContentProvider.AppVersion}");
                using var resp = await ProbeHttpClient.SendAsync(req, ct);
                if (resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync(ct);
                    if (body.Contains("#EXT-X-STREAM-INF", StringComparison.OrdinalIgnoreCase))
                        return clean;
                    foreach (var line in body.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                    {
                        var t = line.Trim();
                        if (t.StartsWith("File", StringComparison.OrdinalIgnoreCase) && t.Contains('='))
                            t = t[(t.IndexOf('=') + 1)..].Trim();
                        if (t.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || t.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                            return t;
                    }
                }
            }
        }
        catch { }
        return url;
    }

    public List<RecordingItem> ListRecordings(string? overrideDirectory = null)
    {
        var dir = !string.IsNullOrWhiteSpace(overrideDirectory)
            ? overrideDirectory
            : GetEffectiveRecordingsDirectory();

        var items = new List<RecordingItem>();
        if (!Directory.Exists(dir)) return items;

        try
        {
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                var ext = Path.GetExtension(file);
                if (!ext.Equals(".mp3", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".m4a", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".ogg", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".wav", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".avi", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Do not list an actively recording file until it is stopped and saved
                if (IsRecording && string.Equals(file, _activeFilePath, StringComparison.OrdinalIgnoreCase))
                    continue;

                var info = new FileInfo(file);
                items.Add(new RecordingItem
                {
                    FilePath = info.FullName,
                    FileName = info.Name,
                    DisplayName = Path.GetFileNameWithoutExtension(info.Name),
                    Format = ext.TrimStart('.').ToUpperInvariant(),
                    FileSizeBytes = info.Length,
                    CreatedLocal = info.LastWriteTime
                });
            }

            items.Sort((a, b) => b.CreatedLocal.CompareTo(a.CreatedLocal));
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to list recordings in '{dir}'.", ex);
        }

        return items;
    }

    public (bool Success, string? NewPath, string? ErrorKey) RenameRecording(string filePath, string newName)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return (false, null, "Rec_Err_FileNotFound");

        if (IsRecording && string.Equals(filePath, _activeFilePath, StringComparison.OrdinalIgnoreCase))
            return (false, null, "Rec_Err_FileInUse");

        var dir = Path.GetDirectoryName(filePath);
        var ext = Path.GetExtension(filePath);
        if (string.IsNullOrWhiteSpace(dir))
            return (false, null, "Rec_Err_Generic");

        var sanitized = SanitizeFileName(Path.GetFileNameWithoutExtension(newName.Trim()), string.Empty);
        if (string.IsNullOrWhiteSpace(sanitized))
            return (false, null, "Rec_Err_InvalidFileName");

        var targetPath = Path.Combine(dir, sanitized + ext);
        if (string.Equals(filePath, targetPath, StringComparison.OrdinalIgnoreCase))
            return (true, targetPath, null);

        if (File.Exists(targetPath))
            return (false, null, "Rec_Err_FileAlreadyExists");

        try
        {
            File.Move(filePath, targetPath);
            _log.Info($"Renamed recording '{filePath}' -> '{targetPath}'.");
            return (true, targetPath, null);
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to rename recording '{filePath}'.", ex);
            return (false, null, "Rec_Err_RenameFailed");
        }
    }

    public (bool Success, string? ErrorKey) DeleteRecording(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return (false, "Rec_Err_FileNotFound");

        if (IsRecording && string.Equals(filePath, _activeFilePath, StringComparison.OrdinalIgnoreCase))
            return (false, "Rec_Err_FileInUse");

        try
        {
            File.Delete(filePath);
            _log.Info($"Deleted recording '{filePath}'.");
            return (true, null);
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to delete recording '{filePath}'.", ex);
            return (false, "Rec_Err_DeleteFailed");
        }
    }

    public bool OpenRecordingsFolder(string? overrideDirectory = null)
    {
        try
        {
            var dir = !string.IsNullOrWhiteSpace(overrideDirectory)
                ? overrideDirectory
                : GetEffectiveRecordingsDirectory();
            Directory.CreateDirectory(dir);

            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{dir}\"",
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            _log.Warn("Could not open recordings folder in Explorer.", ex);
            return false;
        }
    }

    private void OnRecordEndReached(object? sender, EventArgs e)
    {
        if (_isVerifyingStream)
        {
            _streamFailedDuringVerify = true;
            return;
        }
        if (_userStopping || _disposed || !IsRecording) return;
        _ = Task.Run(async () =>
        {
            await _opLock.WaitAsync();
            try
            {
                if (_userStopping || _disposed || !IsRecording || _isVerifyingStream) return;
                await StopRecordingUnlockedAsync(interrupted: true, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _log.Error("Error handling unexpected end of recorded stream.", ex);
            }
            finally
            {
                _opLock.Release();
            }
        });
    }

    private void OnRecordEncounteredError(object? sender, EventArgs e)
    {
        if (_isVerifyingStream)
        {
            _streamFailedDuringVerify = true;
            return;
        }
        if (_userStopping || _disposed || !IsRecording) return;
        _ = Task.Run(async () =>
        {
            await _opLock.WaitAsync();
            try
            {
                if (_userStopping || _disposed || !IsRecording || _isVerifyingStream) return;
                await StopRecordingUnlockedAsync(interrupted: true, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _log.Error("Error handling recording stream error.", ex);
            }
            finally
            {
                _opLock.Release();
            }
        });
    }

    private void StartProgressTimer()
    {
        StopProgressTimer();
        _progressTimer = new System.Threading.Timer(_ =>
        {
            if (_disposed || Status != RecordingStatus.Recording) return;
            var elapsed = _accumulatedElapsed + (DateTime.UtcNow - _startedUtc);
            var segElapsed = DateTime.UtcNow - _segmentStartedUtc;
            var size = ComputeActiveRecordingBytesSafe();
            ProgressUpdated?.Invoke(this, (elapsed, size));
            if (!_isRotatingSegment && ShouldRotateSegment(segElapsed, _activeSegmentMinutes))
            {
                _ = Task.Run(RotateSegmentAsync);
            }
        }, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    private void StopProgressTimer()
    {
        try { _progressTimer?.Dispose(); } catch { }
        _progressTimer = null;
    }

    private static long GetFileSizeSafe(string path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                return new FileInfo(path).Length;
        }
        catch { }
        return 0;
    }

    public static bool IsEffectivelyEmptyFile(long fileSizeBytes, RecordingFormat format)
    {
        if (fileSizeBytes <= 0) return true;
        return format switch
        {
            RecordingFormat.Wav => fileSizeBytes <= 64,
            RecordingFormat.Aac => fileSizeBytes < 128,
            _ => fileSizeBytes < 64
        };
    }

    private static void TryDeleteEmptyFile(string path, RecordingFormat format = RecordingFormat.Mp3)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path) && IsEffectivelyEmptyFile(new FileInfo(path).Length, format))
                File.Delete(path);
        }
        catch { }
    }

    private void ResetActiveSessionUnlocked()
    {
        _activeStationUuid = null;
        _activeNormalizedUrl = null;
        _activeStationName = string.Empty;
        _activeStreamUrl = string.Empty;
        _activeCandidateUrls = [];
        _activeDirectory = string.Empty;
        _activeCustomName = null;
        _activeFilePath = string.Empty;
        _singleFileFinalPath = string.Empty;
        _singleFilePartPaths.Clear();
        _activeSegmentIndex = 1;
        _activeTrackTitle = string.Empty;
        _activeTrackNormKey = string.Empty;
        _tracksSavedCount = 0;
        _accumulatedElapsed = TimeSpan.Zero;
        _startedUtc = default;
    }

    private List<string> BuildRecordingCandidateUrls(string directUrl, RadioStation station)
    {
        var list = new List<string>();
        void AddUnique(string? u)
        {
            if (!string.IsNullOrWhiteSpace(u) && !list.Contains(u, StringComparer.OrdinalIgnoreCase))
                list.Add(u);
        }

        var isHls = Uri.TryCreate(directUrl, UriKind.Absolute, out var uri) &&
                    uri.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);
        var proxySessionId = DateTime.UtcNow.Ticks;

        if (isHls && _streamProxy is not null)
        {
            var hlsBridge = _streamProxy.CreateHlsBridgeUrl(directUrl, proxySessionId);
            if (!string.IsNullOrWhiteSpace(hlsBridge)) AddUnique(hlsBridge);
        }

        if (!isHls && _streamProxy is not null && _settings.Current.RecordingBufferSeconds > 0)
        {
            var streamKey = RadioBrowserApiService.NormalizeStreamUrlKey(directUrl);
            if (_streamProxy.PreRecordBuffer.GetSnapshot(streamKey, _settings.Current.RecordingBufferSeconds).Length > 0)
            {
                var bufferedBridge = _streamProxy.CreateBufferedRecordBridgeUrl(directUrl, proxySessionId, _settings.Current.RecordingBufferSeconds);
                if (!string.IsNullOrWhiteSpace(bufferedBridge)) AddUnique(bufferedBridge);
            }
        }

        AddUnique(directUrl);

        if (!isHls && _streamProxy is not null)
        {
            // Schannel HTTP/ICY bridge handles SHOUTcast v1, TLS/GnuTLS quirks, chunked streams (e.g. Radio Čaršija)
            var bridge = _streamProxy.CreateBridgeUrl(directUrl, proxySessionId);
            if (!string.IsNullOrWhiteSpace(bridge)) AddUnique(bridge);
        }

        if (!string.IsNullOrWhiteSpace(station.BackupUrl1) && RadioBrowserApiService.IsValidStreamUrl(station.BackupUrl1))
        {
            AddUnique(station.BackupUrl1.Trim());
            if (_streamProxy is not null)
            {
                var b1 = _streamProxy.CreateBridgeUrl(station.BackupUrl1.Trim(), proxySessionId);
                if (!string.IsNullOrWhiteSpace(b1)) AddUnique(b1);
            }
        }
        if (!string.IsNullOrWhiteSpace(station.BackupUrl2) && RadioBrowserApiService.IsValidStreamUrl(station.BackupUrl2))
        {
            AddUnique(station.BackupUrl2.Trim());
        }

        return list;
    }

    private async Task<string?> StartAndVerifyStreamUnlockedAsync(
        IReadOnlyList<string> candidateUrls,
        string outputPath,
        RecordingFormat format,
        int bitrateKbps,
        RecordingMode mode,
        CancellationToken ct)
    {
        if (_recordVlc is null || _recordPlayer is null) return null;

        var soutOption = BuildSoutOption(outputPath, format, bitrateKbps);

        foreach (var candidateUrl in candidateUrls)
        {
            ct.ThrowIfCancellationRequested();
            _isVerifyingStream = true;
            _streamFailedDuringVerify = false;

            try
            {
                try { if (File.Exists(outputPath)) File.Delete(outputPath); } catch { }

                await Task.Run(() =>
                {
                    DisposeCurrentMediaUnlocked();
                    var media = new Media(_recordVlc, new Uri(candidateUrl));
                    media.AddOption(":network-caching=3500");
                    media.AddOption(":live-caching=3500");
                    media.AddOption(":http-reconnect");
                    media.AddOption(":http-forward-cookies");
                    media.AddOption($":http-user-agent={RadioPlayerService.StreamUserAgent}");
                    media.AddOption(soutOption);
                    media.AddOption(":no-sout-all");
                    if (mode == RecordingMode.SplitByTrack)
                    {
                        media.MetaChanged += OnRecordMediaMetaChanged;
                    }
                    _recordMedia = media;

                    if (!_recordPlayer.Play(media))
                    {
                        _streamFailedDuringVerify = true;
                    }
                }, ct);

                // Wait up to 7 seconds for real audio data to be written to disk
                var deadline = DateTime.UtcNow.AddSeconds(7);
                while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
                {
                    if (_streamFailedDuringVerify) break;
                    var bytes = GetFileSizeSafe(outputPath);
                    if (bytes >= MinConfirmedAudioBytes && !IsEffectivelyEmptyFile(bytes, format))
                    {
                        _isVerifyingStream = false;
                        return candidateUrl;
                    }
                    await Task.Delay(200, ct);
                }

                // Candidate did not deliver audio bytes in time; stop cleanly before trying next candidate
                await Task.Run(() =>
                {
                    try { _recordPlayer.Stop(); } catch { }
                    DisposeCurrentMediaUnlocked();
                }, ct);
                await Task.Delay(150, ct);
            }
            catch (OperationCanceledException)
            {
                _isVerifyingStream = false;
                throw;
            }
            catch (Exception ex)
            {
                _log.Warn($"Recording candidate failed ({candidateUrl}): {ex.Message}");
                await Task.Run(() =>
                {
                    try { _recordPlayer.Stop(); } catch { }
                    DisposeCurrentMediaUnlocked();
                }, CancellationToken.None);
            }
            finally
            {
                _isVerifyingStream = false;
            }
        }

        return null;
    }

    private long ComputeActiveRecordingBytesSafe()
    {
        if (_activeMode == RecordingMode.SingleFile && _singleFilePartPaths.Count > 0)
        {
            long sum = 0;
            foreach (var p in _singleFilePartPaths)
            {
                sum += GetFileSizeSafe(p);
            }
            return sum;
        }
        return GetFileSizeSafe(_activeFilePath);
    }

    private static string BuildTempPartFilePath(string finalPath, int segmentIndex)
    {
        var dir = Path.GetDirectoryName(finalPath) ?? string.Empty;
        var baseName = Path.GetFileNameWithoutExtension(finalPath);
        var ext = Path.GetExtension(finalPath);
        return Path.Combine(dir, $".{baseName}.dwrpart{segmentIndex:D2}{ext}");
    }

    private string FinalizeSingleFileRecordingUnlocked(RecordingFormat format)
    {
        if (_activeMode != RecordingMode.SingleFile || string.IsNullOrWhiteSpace(_singleFileFinalPath))
            return _activeFilePath;

        var validParts = _singleFilePartPaths
            .Where(p => !string.IsNullOrWhiteSpace(p) && File.Exists(p) && !IsEffectivelyEmptyFile(GetFileSizeSafe(p), format))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (validParts.Count <= 1)
        {
            // Clean up any empty temp parts
            foreach (var p in _singleFilePartPaths)
            {
                if (!string.Equals(p, _singleFileFinalPath, StringComparison.OrdinalIgnoreCase))
                {
                    try { if (File.Exists(p)) File.Delete(p); } catch { }
                }
            }
            if (validParts.Count == 1 && !string.Equals(validParts[0], _singleFileFinalPath, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Move(validParts[0], _singleFileFinalPath, overwrite: true); } catch { }
            }
            return _singleFileFinalPath;
        }

        var merged = MergeSingleFileParts(validParts, _singleFileFinalPath, format);
        if (merged)
        {
            foreach (var p in _singleFilePartPaths)
            {
                if (!string.Equals(p, _singleFileFinalPath, StringComparison.OrdinalIgnoreCase))
                {
                    try { if (File.Exists(p)) File.Delete(p); } catch { }
                }
            }
            _log.Info($"Merged {validParts.Count} paused/resumed segments into single file: '{_singleFileFinalPath}' ({GetFileSizeSafe(_singleFileFinalPath)} bytes)");
        }
        else
        {
            _log.Warn($"Could not merge {validParts.Count} segments cleanly for format {format}; preserving primary file '{_singleFileFinalPath}'.");
        }

        return _singleFileFinalPath;
    }

    public static bool MergeSingleFileParts(IReadOnlyList<string> partPaths, string finalPath, RecordingFormat format)
    {
        if (partPaths.Count == 0 || string.IsNullOrWhiteSpace(finalPath)) return false;
        var tempMerged = finalPath + ".dwrmerging";
        try
        {
            if (format == RecordingFormat.Wav)
            {
                return MergeWavParts(partPaths, finalPath, tempMerged);
            }

            // MP3 (frame-aligned MPEG audio) and OGG (chained Ogg logical bitstreams) concatenate cleanly
            using (var outStream = new FileStream(tempMerged, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                for (int i = 0; i < partPaths.Count; i++)
                {
                    var part = partPaths[i];
                    if (!File.Exists(part)) continue;
                    var data = File.ReadAllBytes(part);
                    if (data.Length == 0) continue;

                    var offset = 0;
                    if (format == RecordingFormat.Mp3 && i > 0)
                    {
                        offset = FindMp3AudioStartOffset(data);
                    }
                    if (offset < data.Length)
                    {
                        outStream.Write(data, offset, data.Length - offset);
                    }
                }
                outStream.Flush();
            }

            if (File.Exists(tempMerged) && new FileInfo(tempMerged).Length > 0)
            {
                File.Move(tempMerged, finalPath, overwrite: true);
                return true;
            }
            return false;
        }
        catch
        {
            try { if (File.Exists(tempMerged)) File.Delete(tempMerged); } catch { }
            return false;
        }
    }

    private static int FindMp3AudioStartOffset(byte[] data)
    {
        var start = 0;
        // Skip leading ID3v2 tag if present on subsequent parts
        if (data.Length >= 10 && data[0] == (byte)'I' && data[1] == (byte)'D' && data[2] == (byte)'3')
        {
            var tagSize = ((data[6] & 0x7F) << 21) | ((data[7] & 0x7F) << 14) | ((data[8] & 0x7F) << 7) | (data[9] & 0x7F);
            start = Math.Min(data.Length, 10 + tagSize);
        }
        // Align to first MPEG audio frame sync word (11 set bits: 0xFF followed by 0xE0 mask)
        for (int i = start; i < data.Length - 1; i++)
        {
            if (data[i] == 0xFF && (data[i + 1] & 0xE0) == 0xE0)
            {
                return i;
            }
        }
        return start;
    }

    private static bool MergeWavParts(IReadOnlyList<string> partPaths, string finalPath, string tempMerged)
    {
        byte[]? header = null;
        long totalPcmBytes = 0;
        var pcmChunks = new List<(string Path, int DataOffset, int DataLength)>();

        foreach (var part in partPaths)
        {
            if (!File.Exists(part)) continue;
            var bytes = File.ReadAllBytes(part);
            if (bytes.Length <= 44) continue;
            if (header is null)
            {
                header = new byte[44];
                Buffer.BlockCopy(bytes, 0, header, 0, 44);
            }
            var dataOffset = 44;
            var dataLen = bytes.Length - dataOffset;
            if (dataLen > 0)
            {
                pcmChunks.Add((part, dataOffset, dataLen));
                totalPcmBytes += dataLen;
            }
        }

        if (header is null || totalPcmBytes <= 0 || totalPcmBytes > int.MaxValue - 44)
            return false;

        using (var outStream = new FileStream(tempMerged, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            // Patch RIFF chunk size (offset 4) and data subchunk size (offset 40)
            var riffSize = (int)(36 + totalPcmBytes);
            var dataSize = (int)totalPcmBytes;
            Buffer.BlockCopy(BitConverter.GetBytes(riffSize), 0, header, 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(dataSize), 0, header, 40, 4);
            outStream.Write(header, 0, 44);

            foreach (var chunk in pcmChunks)
            {
                var bytes = File.ReadAllBytes(chunk.Path);
                outStream.Write(bytes, chunk.DataOffset, chunk.DataLength);
            }
            outStream.Flush();
        }

        File.Move(tempMerged, finalPath, overwrite: true);
        return true;
    }

    private void RaiseState(
        RecordingStatus status,
        string stationName,
        string filePath,
        RecordingFormat format,
        int bitrateKbps,
        string? messageKey = null,
        string? detail = null,
        TimeSpan? elapsed = null,
        long fileSizeBytes = 0)
    {
        StateChanged?.Invoke(this, new RecordingStateChangedEventArgs
        {
            Status = status,
            StationName = stationName,
            FilePath = filePath,
            Format = format,
            BitrateKbps = bitrateKbps,
            Elapsed = elapsed ?? Elapsed,
            FileSizeBytes = fileSizeBytes,
            MessageKey = messageKey,
            Detail = detail
        });
    }

    private void DisposeCurrentMediaUnlocked()
    {
        if (_recordMedia is null) return;
        try { _recordMedia.MetaChanged -= OnRecordMediaMetaChanged; } catch { }
        try { _recordMedia.Dispose(); } catch { }
        _recordMedia = null;
    }

    public void Dispose()
    {
        if (_disposed) return;

        if (IsRecording)
        {
            StopRecordingSafelyForShutdown();
        }

        _disposed = true;
        StopProgressTimer();

        var recPlayer = _recordPlayer;
        var recVlc = _recordVlc;
        _recordPlayer = null;
        _recordVlc = null;
        if (recPlayer is not null || recVlc is not null)
        {
            try
            {
                Task.Run(() =>
                {
                    if (recPlayer is not null)
                    {
                        try
                        {
                            recPlayer.EndReached -= OnRecordEndReached;
                            recPlayer.EncounteredError -= OnRecordEncounteredError;
                            try { recPlayer.Stop(); } catch { }
                            recPlayer.Dispose();
                        }
                        catch { }
                    }

                    DisposeCurrentMediaUnlocked();
                    try { recVlc?.Dispose(); } catch { }
                }).Wait(TimeSpan.FromMilliseconds(1500));
            }
            catch { }
        }
        else
        {
            DisposeCurrentMediaUnlocked();
        }
        try { _opLock.Dispose(); } catch { }
    }
}
