// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using DareWorldRadio.Models;
using NAudio.Wave;
using Whisper.net;

namespace DareWorldRadio.Services;

/// <summary>
/// Parses spoken Serbian (Latin / Cyrillic / ASCII-folded) and English voice commands
/// into structured application actions.
/// </summary>
public static class VoiceCommandParser
{
    private static readonly Regex BracketArtifactsRegex = new(@"\[[^\]]*\]|\([^\)]*\)", RegexOptions.Compiled);
    private static readonly Regex PunctuationRegex = new(@"[^\p{L}\p{N}\s]+", RegexOptions.Compiled);

    public static VoiceCommandParseResult Parse(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
            return new VoiceCommandParseResult(VoiceCommandAction.Unknown, string.Empty);

        var cleaned = BracketArtifactsRegex.Replace(rawText, " ");
        cleaned = PunctuationRegex.Replace(cleaned, " ").Trim();
        while (cleaned.Contains("  ", StringComparison.Ordinal))
            cleaned = cleaned.Replace("  ", " ", StringComparison.Ordinal);

        if (string.IsNullOrWhiteSpace(cleaned))
            return new VoiceCommandParseResult(VoiceCommandAction.Unknown, rawText.Trim());

        var norm = CountryLocalizationService.NormalizeSearchText(cleaned).Trim();
        while (norm.Contains("  ", StringComparison.Ordinal))
            norm = norm.Replace("  ", " ", StringComparison.Ordinal);

        // 1. Named station playback ("Pusti Radio Beograd", "Pusti <stanica>", "Play <station>")
        if (TryExtractStationPlayQuery(cleaned, norm, out var stationQuery))
        {
            if (IsGenericRadioTarget(stationQuery))
            {
                return new VoiceCommandParseResult(VoiceCommandAction.PlayRadio, rawText.Trim());
            }
            return new VoiceCommandParseResult(VoiceCommandAction.PlayNamedStation, rawText.Trim(), stationQuery);
        }

        // 2. Close application
        if (MatchesAny(norm,
            "zatvori program", "zatvori aplikaciju", "izadji iz programa", "ugasi program",
            "close program", "close application", "close app", "exit program", "exit application", "quit program", "quit"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.CloseApplication, rawText.Trim());
        }

        // 3. Open settings
        if (MatchesAny(norm,
            "otvori podesavanja", "podesavanja", "otvori postavke", "postavke",
            "open settings", "settings", "preferences"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.OpenSettings, rawText.Trim());
        }

        // 4. Open favorites
        if (MatchesAny(norm,
            "otvori omiljene stanice", "otvori omiljene", "omiljene stanice", "omiljene",
            "open favorite stations", "open favorites", "open favourites", "favorite stations", "favorites"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.OpenFavorites, rawText.Trim());
        }

        // 5. Next station
        if (MatchesAny(norm,
            "sledeca radio stanica", "sledeca stanica", "sljedeca radio stanica", "sljedeca stanica",
            "sledeca", "naredna stanica", "next radio station", "next station", "next channel", "next"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.NextStation, rawText.Trim());
        }

        // 6. Previous station
        if (MatchesAny(norm,
            "prethodna radio stanica", "prethodna stanica", "prethodna", "nazad stanica",
            "previous radio station", "previous station", "previous channel", "previous", "last station"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.PreviousStation, rawText.Trim());
        }

        // 7. Mute / Unmute (check unmute/ukljuci and iskljuci carefully so "unmute" is not matched as "mute")
        if (MatchesAny(norm,
            "iskljuci zvuk", "ugasi zvuk", "mutiraj", "bez zvuka", "mute audio", "mute sound", "mute"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.Mute, rawText.Trim());
        }

        if (MatchesAny(norm,
            "ukljuci zvuk", "vrati zvuk", "odmutiraj", "unmute audio", "unmute sound", "unmute"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.Unmute, rawText.Trim());
        }

        // 8. Volume up / Volume down
        if (MatchesAny(norm,
            "pojacaj zvuk", "pojacaj ton", "pojacaj", "glasnije",
            "volume up", "turn up volume", "increase volume", "louder"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.VolumeUp, rawText.Trim());
        }

        if (MatchesAny(norm,
            "smanji zvuk", "smanji ton", "smanji", "utisaj", "tise",
            "volume down", "turn down volume", "decrease volume", "quieter", "lower volume"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.VolumeDown, rawText.Trim());
        }

        // 9. Pause playback
        if (MatchesAny(norm,
            "pauziraj reprodukciju", "pauziraj radio", "pauziraj", "pauza",
            "pause playback", "pause radio", "pause"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.PausePlayback, rawText.Trim());
        }

        // 10. Stop radio
        if (MatchesAny(norm,
            "zaustavi radio", "zaustavi reprodukciju", "zaustavi", "prekini", "ugasi radio",
            "stop radio", "stop playback", "stop"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.StopRadio, rawText.Trim());
        }

        // 11. Play / Start radio
        if (MatchesAny(norm,
            "pokreni radio", "pokreni reprodukciju", "pusti radio", "nastavi reprodukciju", "nastavi",
            "play radio", "start radio", "start playback", "resume playback", "resume", "play"))
        {
            return new VoiceCommandParseResult(VoiceCommandAction.PlayRadio, rawText.Trim());
        }

        return new VoiceCommandParseResult(VoiceCommandAction.Unknown, rawText.Trim());
    }

    private static bool TryExtractStationPlayQuery(string cleanedOriginal, string normalized, out string query)
    {
        query = string.Empty;

        string[] prefixes =
        [
            "pusti radio stanicu ",
            "pusti stanicu ",
            "pokreni radio stanicu ",
            "pokreni stanicu ",
            "ukljuci radio stanicu ",
            "ukljuci stanicu ",
            "play radio station ",
            "play station ",
            "pusti ",
            "play "
        ];

        foreach (var prefix in prefixes)
        {
            if (normalized.StartsWith(prefix, StringComparison.Ordinal))
            {
                var remainder = normalized[prefix.Length..].Trim();
                if (string.IsNullOrWhiteSpace(remainder))
                    return false;

                // Preserve clean original text tail when word count matches, else use normalized remainder
                var prefixWords = prefix.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                var origWords = cleanedOriginal.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                query = origWords.Length > prefixWords
                    ? string.Join(" ", origWords.Skip(prefixWords)).Trim()
                    : remainder;
                return !string.IsNullOrWhiteSpace(query);
            }
        }

        return false;
    }

    private static bool IsGenericRadioTarget(string target)
    {
        var norm = CountryLocalizationService.NormalizeSearchText(target).Trim();
        return norm is "radio" or "muziku" or "music" or "reprodukciju" or "playback" or "program" or "stanicu" or "station";
    }

    private static bool MatchesAny(string normalized, params string[] phrases)
    {
        foreach (var phrase in phrases)
        {
            if (normalized.Equals(phrase, StringComparison.Ordinal))
                return true;
            if (phrase.Length >= 5 && normalized.Contains(phrase, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}

public sealed class VoiceStatusChangedEventArgs : EventArgs
{
    public VoiceRecognitionStatus Status { get; init; }
    public string? Detail { get; init; }
    public string? MessageKey { get; init; }
}

/// <summary>
/// Manages explicit opt-in microphone capture (NAudio) and local offline Whisper.net speech recognition
/// with Serbian (priority) and English support. Never activates the microphone unless explicitly started.
/// </summary>
public sealed class VoiceCommandService : IDisposable
{
    public const string DefaultModelFileName = "ggml-base-q5_1.bin";
    public const string FallbackModelFileName = "ggml-tiny-q5_1.bin";
    public const string OfficialModelDownloadUrl = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base-q5_1.bin";

    public static readonly IReadOnlyList<VoiceLanguageOption> SupportedVoiceLanguages =
    [
        new("sr-RS", "sr", "Srpski (sr-RS)"),
        new("en-US", "en", "English (en-US)")
    ];

    private const int SampleRate = 16000;
    private const float SpeechStartRmsThreshold = 0.015f;
    private const float SpeechContinueRmsThreshold = 0.009f;
    private const double MinSpeechSeconds = 0.35;
    private const double SilenceEndSeconds = 1.05;
    private const double MaxUtteranceSeconds = 6.0;

    private readonly AppPaths _paths;
    private readonly LogService _log;
    private readonly SemaphoreSlim _engineLock = new(1, 1);
    private readonly object _audioLock = new();

    private WaveInEvent? _waveIn;
    private WhisperFactory? _whisperFactory;
    private string? _loadedModelPath;
    private CancellationTokenSource? _sessionCts;
    private string _languageCode = "sr-RS";
    private bool _disposed;

    // VAD capture state
    private readonly List<float> _preSpeechBuffer = new(SampleRate / 2);
    private readonly List<float> _activeSpeechBuffer = new(SampleRate * 6);
    private bool _isCapturingSpeech;
    private DateTime _speechStartedUtc;
    private DateTime _lastVoiceDetectedUtc;
    private int _isTranscribingFlag;

    public VoiceRecognitionStatus Status { get; private set; } = VoiceRecognitionStatus.Off;
    public bool IsListening => Status is VoiceRecognitionStatus.Listening or VoiceRecognitionStatus.Processing or VoiceRecognitionStatus.Initializing or VoiceRecognitionStatus.DownloadingModel;
    public string LanguageCode => _languageCode;
    public Func<bool>? MicrophoneAvailabilityCheckOverride { get; set; }

    public event EventHandler<VoiceStatusChangedEventArgs>? StatusChanged;
    public event EventHandler<VoiceCommandParseResult>? CommandRecognized;

    public VoiceCommandService(AppPaths paths, LogService log)
    {
        _paths = paths;
        _log = log;
    }

    public bool HasMicrophone()
    {
        if (MicrophoneAvailabilityCheckOverride is not null)
            return MicrophoneAvailabilityCheckOverride();

        try
        {
            return WaveInEvent.DeviceCount > 0;
        }
        catch (Exception ex)
        {
            _log.Warn("Could not query Windows audio input devices.", ex);
            return false;
        }
    }

    public string? GetDefaultMicrophoneName()
    {
        try
        {
            if (!HasMicrophone()) return null;
            var caps = WaveInEvent.GetCapabilities(0);
            return string.IsNullOrWhiteSpace(caps.ProductName) ? null : caps.ProductName.Trim();
        }
        catch
        {
            return null;
        }
    }

    public void SetLanguage(string? languageCode)
    {
        var matched = SupportedVoiceLanguages.FirstOrDefault(l =>
            l.Code.Equals(languageCode, StringComparison.OrdinalIgnoreCase) ||
            l.WhisperLanguageCode.Equals(languageCode, StringComparison.OrdinalIgnoreCase));
        _languageCode = matched?.Code ?? "sr-RS";
    }

    public string? ResolveExistingModelPath()
    {
        string[] candidates =
        [
            Path.Combine(_paths.BundledVoiceModelsDirectory, DefaultModelFileName),
            Path.Combine(_paths.VoiceModelsDirectory, DefaultModelFileName),
            Path.Combine(_paths.BundledVoiceModelsDirectory, FallbackModelFileName),
            Path.Combine(_paths.VoiceModelsDirectory, FallbackModelFileName)
        ];

        foreach (var path in candidates)
        {
            if (File.Exists(path) && new FileInfo(path).Length > 10_000_000)
                return path;
        }

        return null;
    }

    public async Task<(bool Started, string? ErrorKey)> StartListeningAsync(string? languageCode = null, CancellationToken ct = default)
    {
        if (_disposed)
            return (false, "Voice_Err_Unavailable");

        if (!string.IsNullOrWhiteSpace(languageCode))
            SetLanguage(languageCode);

        if (IsListening)
            return (true, null);

        if (!HasMicrophone())
        {
            SetStatus(VoiceRecognitionStatus.Unavailable, "Voice_Err_NoMicrophone");
            return (false, "Voice_Err_NoMicrophone");
        }

        _sessionCts?.Cancel();
        _sessionCts?.Dispose();
        _sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = _sessionCts.Token;

        try
        {
            SetStatus(VoiceRecognitionStatus.Initializing, "Voice_Status_Initializing");
            var modelPath = await EnsureModelAvailableAsync(token);
            if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
            {
                SetStatus(VoiceRecognitionStatus.Unavailable, "Voice_Err_ModelUnavailable");
                return (false, "Voice_Err_ModelUnavailable");
            }

            await EnsureWhisperLoadedAsync(modelPath, token);
            if (token.IsCancellationRequested || _disposed)
            {
                SetStatus(VoiceRecognitionStatus.Off, "Voice_Status_Off");
                return (false, null);
            }

            StartWaveInCapture();
            SetStatus(VoiceRecognitionStatus.Listening, "Voice_Status_Listening");
            _log.Info($"Voice command recognition started (language={_languageCode}, mic='{GetDefaultMicrophoneName() ?? "default"}').");
            return (true, null);
        }
        catch (OperationCanceledException)
        {
            StopWaveInCapture();
            SetStatus(VoiceRecognitionStatus.Off, "Voice_Status_Off");
            return (false, null);
        }
        catch (Exception ex)
        {
            _log.Error("Failed to start voice command recognition.", ex);
            StopWaveInCapture();
            SetStatus(VoiceRecognitionStatus.Unavailable, "Voice_Err_Unavailable", ex.Message);
            return (false, "Voice_Err_Unavailable");
        }
    }

    public void StopListening()
    {
        try { _sessionCts?.Cancel(); } catch { }
        StopWaveInCapture();
        lock (_audioLock)
        {
            _preSpeechBuffer.Clear();
            _activeSpeechBuffer.Clear();
            _isCapturingSpeech = false;
        }
        SetStatus(VoiceRecognitionStatus.Off, "Voice_Status_Off");
        _log.Info("Voice command recognition stopped and microphone released.");
    }

    /// <summary>
    /// Evaluates a direct text command through the exact same parser and event pipeline.
    /// Useful for accessibility testing and fallback control without a microphone.
    /// </summary>
    public VoiceCommandParseResult SimulateOrExecuteTextCommand(string spokenText)
    {
        var parsed = VoiceCommandParser.Parse(spokenText);
        CommandRecognized?.Invoke(this, parsed);
        return parsed;
    }

    private async Task<string?> EnsureModelAvailableAsync(CancellationToken ct)
    {
        var existing = ResolveExistingModelPath();
        if (!string.IsNullOrWhiteSpace(existing))
            return existing;

        // One-time download from official whisper.cpp HuggingFace mirror when model is not bundled
        try
        {
            Directory.CreateDirectory(_paths.VoiceModelsDirectory);
            var targetPath = Path.Combine(_paths.VoiceModelsDirectory, DefaultModelFileName);
            var tempPath = targetPath + ".download";

            SetStatus(VoiceRecognitionStatus.DownloadingModel, "Voice_Status_DownloadingModel");
            _log.Info($"Downloading Whisper speech model ({DefaultModelFileName}) to '{targetPath}'...");

            using var handler = new HttpClientHandler { AllowAutoRedirect = true };
            using var http = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(5) };
            http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"DareWorldRadio/{LicenseContentProvider.AppVersion}");

            using var resp = await http.GetAsync(OfficialModelDownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _log.Warn($"Speech model download returned HTTP {(int)resp.StatusCode}.");
                return null;
            }

            if (File.Exists(tempPath)) File.Delete(tempPath);
            await using (var remote = await resp.Content.ReadAsStreamAsync(ct))
            await using (var local = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await remote.CopyToAsync(local, ct);
            }

            if (new FileInfo(tempPath).Length < 10_000_000)
            {
                try { File.Delete(tempPath); } catch { }
                return null;
            }

            if (File.Exists(targetPath)) File.Delete(targetPath);
            File.Move(tempPath, targetPath);
            _log.Info($"Whisper speech model downloaded successfully: '{targetPath}'.");
            return targetPath;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Warn("Could not download offline speech recognition model.", ex);
            return null;
        }
    }

    private async Task EnsureWhisperLoadedAsync(string modelPath, CancellationToken ct)
    {
        await _engineLock.WaitAsync(ct);
        try
        {
            if (_whisperFactory is not null && string.Equals(_loadedModelPath, modelPath, StringComparison.OrdinalIgnoreCase))
                return;

            await Task.Run(() =>
            {
                _whisperFactory?.Dispose();
                _whisperFactory = WhisperFactory.FromPath(modelPath);
                _loadedModelPath = modelPath;
            }, ct);
        }
        finally
        {
            _engineLock.Release();
        }
    }

    private void StartWaveInCapture()
    {
        StopWaveInCapture();
        lock (_audioLock)
        {
            _preSpeechBuffer.Clear();
            _activeSpeechBuffer.Clear();
            _isCapturingSpeech = false;
        }

        _waveIn = new WaveInEvent
        {
            DeviceNumber = 0,
            WaveFormat = new WaveFormat(SampleRate, 16, 1),
            BufferMilliseconds = 100
        };
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.RecordingStopped += OnAudioCaptureStopped;
        _waveIn.StartRecording();
    }

    private void StopWaveInCapture()
    {
        if (_waveIn is null) return;
        try
        {
            _waveIn.DataAvailable -= OnAudioDataAvailable;
            _waveIn.RecordingStopped -= OnAudioCaptureStopped;
            _waveIn.StopRecording();
            _waveIn.Dispose();
        }
        catch { }
        _waveIn = null;
    }

    private void OnAudioCaptureStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null && IsListening && !_disposed)
        {
            _log.Warn("Microphone capture stopped unexpectedly.", e.Exception);
            SetStatus(VoiceRecognitionStatus.Error, "Voice_Err_Unavailable", e.Exception.Message);
        }
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_disposed || !IsListening || e.BytesRecorded < 2)
            return;

        var sampleCount = e.BytesRecorded / 2;
        var samples = new float[sampleCount];
        double sumSquares = 0;
        for (var i = 0; i < sampleCount; i++)
        {
            var pcm = BitConverter.ToInt16(e.Buffer, i * 2);
            var normalized = pcm / 32768f;
            samples[i] = normalized;
            sumSquares += normalized * normalized;
        }

        var rms = (float)Math.Sqrt(sumSquares / Math.Max(1, sampleCount));
        var now = DateTime.UtcNow;
        float[]? utteranceToProcess = null;

        lock (_audioLock)
        {
            if (!_isCapturingSpeech)
            {
                _preSpeechBuffer.AddRange(samples);
                const int maxPreSamples = SampleRate / 3; // ~330ms lead-in
                if (_preSpeechBuffer.Count > maxPreSamples)
                {
                    _preSpeechBuffer.RemoveRange(0, _preSpeechBuffer.Count - maxPreSamples);
                }

                if (rms >= SpeechStartRmsThreshold)
                {
                    _isCapturingSpeech = true;
                    _speechStartedUtc = now;
                    _lastVoiceDetectedUtc = now;
                    _activeSpeechBuffer.Clear();
                    _activeSpeechBuffer.AddRange(_preSpeechBuffer);
                    _preSpeechBuffer.Clear();
                }
            }
            else
            {
                _activeSpeechBuffer.AddRange(samples);
                if (rms >= SpeechContinueRmsThreshold)
                {
                    _lastVoiceDetectedUtc = now;
                }

                var silenceSec = (now - _lastVoiceDetectedUtc).TotalSeconds;
                var totalSec = (now - _speechStartedUtc).TotalSeconds;

                if (silenceSec >= SilenceEndSeconds || totalSec >= MaxUtteranceSeconds)
                {
                    _isCapturingSpeech = false;
                    var capturedDuration = (double)_activeSpeechBuffer.Count / SampleRate;
                    if (capturedDuration >= MinSpeechSeconds)
                    {
                        utteranceToProcess = _activeSpeechBuffer.ToArray();
                    }
                    _activeSpeechBuffer.Clear();
                }
            }
        }

        if (utteranceToProcess is not null)
        {
            _ = ProcessUtteranceAsync(utteranceToProcess);
        }
    }

    private async Task ProcessUtteranceAsync(float[] samples)
    {
        if (_disposed || !IsListening) return;
        if (Interlocked.CompareExchange(ref _isTranscribingFlag, 1, 0) != 0)
            return;

        var token = _sessionCts?.Token ?? CancellationToken.None;
        try
        {
            SetStatus(VoiceRecognitionStatus.Processing, "Voice_Status_Processing");
            var whisperLang = SupportedVoiceLanguages
                .FirstOrDefault(l => l.Code.Equals(_languageCode, StringComparison.OrdinalIgnoreCase))
                ?.WhisperLanguageCode ?? "sr";

            var prompt = whisperLang == "sr"
                ? "Pokreni radio, zaustavi radio, pauziraj reprodukciju, pojačaj zvuk, smanji zvuk, isključi zvuk, uključi zvuk, sledeća radio stanica, prethodna radio stanica, pusti Radio Beograd, otvori omiljene stanice, otvori podešavanja, zatvori program."
                : "Play radio, stop radio, pause playback, volume up, volume down, mute, unmute, next radio station, previous radio station, play Radio Beograd, open favorites, open settings, close program.";

            var sb = new StringBuilder();
            await _engineLock.WaitAsync(token);
            try
            {
                if (_whisperFactory is null) return;
                using var processor = _whisperFactory
                    .CreateBuilder()
                    .WithLanguage(whisperLang)
                    .WithPrompt(prompt)
                    .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 2, 6))
                    .Build();

                await foreach (var segment in processor.ProcessAsync(samples, token))
                {
                    if (!string.IsNullOrWhiteSpace(segment.Text))
                    {
                        sb.Append(' ').Append(segment.Text.Trim());
                    }
                }
            }
            finally
            {
                _engineLock.Release();
            }

            var text = sb.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(text) && !token.IsCancellationRequested)
            {
                _log.Info($"Voice recognized ({_languageCode}): '{text}'");
                var parsed = VoiceCommandParser.Parse(text);
                CommandRecognized?.Invoke(this, parsed);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _log.Warn("Error while transcribing voice command.", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _isTranscribingFlag, 0);
            if (!_disposed && _waveIn is not null && !token.IsCancellationRequested)
            {
                SetStatus(VoiceRecognitionStatus.Listening, "Voice_Status_Listening");
            }
        }
    }

    private void SetStatus(VoiceRecognitionStatus status, string? messageKey = null, string? detail = null)
    {
        Status = status;
        StatusChanged?.Invoke(this, new VoiceStatusChangedEventArgs
        {
            Status = status,
            MessageKey = messageKey,
            Detail = detail
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopListening();
        try { _sessionCts?.Dispose(); } catch { }
        try { _whisperFactory?.Dispose(); } catch { }
        try { _engineLock.Dispose(); } catch { }
    }
}
