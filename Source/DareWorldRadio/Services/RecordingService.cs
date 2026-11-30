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
    private static readonly int[] SupportedMp3Bitrates = [128, 192, 320];

    private readonly AppPaths _paths;
    private readonly SettingsService _settings;
    private readonly LogService _log;
    private readonly SemaphoreSlim _opLock = new(1, 1);

    private LibVLC? _recordVlc;
    private MediaPlayer? _recordPlayer;
    private Media? _recordMedia;
    private System.Threading.Timer? _progressTimer;

    private string? _activeStationUuid;
    private string? _activeNormalizedUrl;
    private string _activeStationName = string.Empty;
    private string _activeFilePath = string.Empty;
    private RecordingFormat _activeFormat = RecordingFormat.Mp3;
    private int _activeBitrateKbps = 192;
    private DateTime _startedUtc;
    private bool _userStopping;
    private bool _disposed;

    public RecordingStatus Status { get; private set; } = RecordingStatus.Idle;
    public bool IsRecording => Status is RecordingStatus.Probing or RecordingStatus.Recording;
    public string ActiveStationName => _activeStationName;
    public string ActiveFilePath => _activeFilePath;
    public RecordingFormat ActiveFormat => _activeFormat;
    public int ActiveBitrateKbps => _activeBitrateKbps;
    public TimeSpan Elapsed => Status == RecordingStatus.Recording ? DateTime.UtcNow - _startedUtc : TimeSpan.Zero;

    public event EventHandler<RecordingStateChangedEventArgs>? StateChanged;
    public event EventHandler<(TimeSpan Elapsed, long FileSizeBytes)>? ProgressUpdated;

    public RecordingService(AppPaths paths, SettingsService settings, LogService log)
    {
        _paths = paths;
        _settings = settings;
        _log = log;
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
            Directory.CreateDirectory(_paths.DefaultRecordingsDirectory);
            return _paths.DefaultRecordingsDirectory;
        }
    }

    public bool IsRecordingStation(RadioStation? station)
    {
        if (!IsRecording || station is null) return false;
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

            // Dedicated LibVLC instance with dummy audio/video output so recording runs
            // completely independently of playback and never duplicates sound or opens windows.
            _recordVlc = new LibVLC(
                "--quiet",
                "--aout=dummy",
                "--vout=dummy",
                "--network-caching=2000"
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
        CancellationToken ct = default)
    {
        if (_disposed)
            return RecordingStartResult.Fail("Rec_Err_Generic");

        if (station is null || !RadioBrowserApiService.IsValidStreamUrl(station.EffectiveStreamUrl))
            return RecordingStartResult.Fail("Err_InvalidStreamUrl");

        var normalizedUrl = RadioBrowserApiService.NormalizeStreamUrlKey(station.EffectiveStreamUrl);

        await _opLock.WaitAsync(ct);
        try
        {
            if (IsRecording)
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

            var effectiveBitrate = SupportedMp3Bitrates.Contains(bitrateKbps) ? bitrateKbps : 192;
            var targetDir = !string.IsNullOrWhiteSpace(overrideDirectory)
                ? overrideDirectory
                : GetEffectiveRecordingsDirectory();
            Directory.CreateDirectory(targetDir);

            // AVI is ONLY permitted when the source stream genuinely contains a video track.
            if (format == RecordingFormat.Avi)
            {
                Status = RecordingStatus.Probing;
                RaiseState(RecordingStatus.Probing, station.Name, string.Empty, format, effectiveBitrate, "Rec_Status_ProbingVideo");

                var hasVideo = await ProbeStreamHasVideoTrackUnlockedAsync(station.EffectiveStreamUrl, ct);
                if (!hasVideo)
                {
                    Status = RecordingStatus.Idle;
                    _log.Info($"Rejected AVI recording for audio-only radio stream '{station.Name}' ({station.EffectiveStreamUrl}).");
                    RaiseState(RecordingStatus.Idle, station.Name, string.Empty, format, effectiveBitrate, "Rec_Err_AviNoVideo");
                    return RecordingStartResult.Fail("Rec_Err_AviNoVideo", station.Name);
                }
            }

            var outputPath = BuildUniqueFilePath(targetDir, station.Name, format, DateTime.Now, customFileName);
            var soutOption = BuildSoutOption(outputPath, format, effectiveBitrate);

            _userStopping = false;
            _activeStationUuid = station.StationUuid;
            _activeNormalizedUrl = normalizedUrl;
            _activeStationName = station.Name;
            _activeFilePath = outputPath;
            _activeFormat = format;
            _activeBitrateKbps = effectiveBitrate;
            _startedUtc = DateTime.UtcNow;

            await Task.Run(() =>
            {
                DisposeCurrentMediaUnlocked();

                var media = new Media(_recordVlc, new Uri(station.EffectiveStreamUrl));
                media.AddOption(":network-caching=2000");
                media.AddOption(soutOption);
                media.AddOption(":no-sout-all");
                _recordMedia = media;

                if (!_recordPlayer.Play(media))
                {
                    throw new InvalidOperationException($"LibVLC could not start recording stream: {station.EffectiveStreamUrl}");
                }
            }, ct);

            Status = RecordingStatus.Recording;
            StartProgressTimer();

            _log.Info($"Recording started: station='{station.Name}', format={format}, bitrate={effectiveBitrate}kbps, file='{outputPath}'");
            RaiseState(RecordingStatus.Recording, station.Name, outputPath, format, effectiveBitrate, "Rec_Msg_Started");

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

    public async Task<RecordingStopResult> StopRecordingAsync(CancellationToken ct = default)
    {
        if (_disposed) return new RecordingStopResult { WasRecording = false };

        await _opLock.WaitAsync(ct);
        try
        {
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
        var duration = DateTime.UtcNow - _startedUtc;

        try { _recordPlayer?.Stop(); } catch { }
        DisposeCurrentMediaUnlocked();

        // Allow brief flush window for LibVLC file access module to close the handle
        Thread.Sleep(250);

        var fileSize = GetFileSizeSafe(filePath);
        var saved = fileSize > 0;
        if (!saved)
        {
            TryDeleteEmptyFile(filePath);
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
        var duration = DateTime.UtcNow - _startedUtc;

        await Task.Run(() =>
        {
            try { _recordPlayer?.Stop(); } catch { }
            DisposeCurrentMediaUnlocked();
        }, ct);

        // Brief wait so OS finishes flushing file output buffers
        await Task.Delay(250, ct);

        var fileSize = GetFileSizeSafe(filePath);
        var saved = fileSize > 0;
        if (!saved)
        {
            TryDeleteEmptyFile(filePath);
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

        if (format == RecordingFormat.Avi)
        {
            return $":sout=#std{{access=file,mux=avi,dst='{escapedDst}'}}";
        }

        return $":sout=#transcode{{vcodec=none,acodec=mp3,ab={validBitrate},channels=2,samplerate=44100}}:std{{access=file,mux=raw,dst='{escapedDst}'}}";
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
        return cleaned.Length > 80 ? cleaned[..80].TrimEnd(' ', '.', '_') : cleaned;
    }

    public static string BuildUniqueFilePath(
        string directory,
        string stationName,
        RecordingFormat format,
        DateTime localNow,
        string? customBaseName = null)
    {
        var ext = format == RecordingFormat.Avi ? ".avi" : ".mp3";
        string baseName;
        if (!string.IsNullOrWhiteSpace(customBaseName))
        {
            var stripped = Path.GetFileNameWithoutExtension(customBaseName.Trim());
            baseName = SanitizeFileName(stripped, "Recording");
        }
        else
        {
            var safeStation = SanitizeFileName(stationName, "Radio");
            baseName = $"{safeStation}_{localNow:yyyy-MM-dd_HH-mm-ss}";
        }

        var candidate = Path.Combine(directory, baseName + ext);
        var counter = 2;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, $"{baseName}_{counter}{ext}");
            counter++;
        }

        return candidate;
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
        if (_userStopping || _disposed || !IsRecording) return;
        _ = Task.Run(async () =>
        {
            await _opLock.WaitAsync();
            try
            {
                if (_userStopping || _disposed || !IsRecording) return;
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
        if (_userStopping || _disposed || !IsRecording) return;
        _ = Task.Run(async () =>
        {
            await _opLock.WaitAsync();
            try
            {
                if (_userStopping || _disposed || !IsRecording) return;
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
            var elapsed = DateTime.UtcNow - _startedUtc;
            var size = GetFileSizeSafe(_activeFilePath);
            ProgressUpdated?.Invoke(this, (elapsed, size));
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

    private static void TryDeleteEmptyFile(string path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path) && new FileInfo(path).Length == 0)
                File.Delete(path);
        }
        catch { }
    }

    private void ResetActiveSessionUnlocked()
    {
        _activeStationUuid = null;
        _activeNormalizedUrl = null;
        _activeStationName = string.Empty;
        _activeFilePath = string.Empty;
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

        try
        {
            if (_recordPlayer is not null)
            {
                _recordPlayer.EndReached -= OnRecordEndReached;
                _recordPlayer.EncounteredError -= OnRecordEncounteredError;
                try { _recordPlayer.Stop(); } catch { }
                _recordPlayer.Dispose();
            }
        }
        catch { }

        DisposeCurrentMediaUnlocked();
        try { _recordVlc?.Dispose(); } catch { }
        try { _opLock.Dispose(); } catch { }
    }
}
