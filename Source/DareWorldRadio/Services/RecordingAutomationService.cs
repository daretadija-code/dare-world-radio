// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public enum TrackRecordingDecision
{
    None,
    StartWishlistRecording,
    StopSingleSongRecording,
    StopWishlistRecording,
    SplitTrack,
    SkipExcludedTrack
}

/// <summary>
/// Independent 4.0.0 recording automation engine:
/// - Keyword-based Wishlist auto-recording
/// - Exclude list filtering (ads, jingles, commercials)
/// - Single-song auto-stop detection
/// - Per-station folder organization
/// - Automatic and on-demand M3U playlist generation
/// </summary>
public static class RecordingAutomationService
{
    private static readonly string[] AudioExtensions = [".mp3", ".m4a", ".aac", ".ogg", ".opus", ".flac", ".wav", ".wma"];

    public static bool MatchesAnyKeyword(string? trackTitle, IEnumerable<string>? keywords)
    {
        if (string.IsNullOrWhiteSpace(trackTitle) || keywords is null) return false;
        var normTitle = CountryLocalizationService.NormalizeSearchText(trackTitle);
        if (string.IsNullOrWhiteSpace(normTitle)) return false;

        foreach (var raw in keywords)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var kw = CountryLocalizationService.NormalizeSearchText(raw);
            if (!string.IsNullOrWhiteSpace(kw) && normTitle.Contains(kw, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsExcludedTrack(string? trackTitle, IEnumerable<string>? excludeKeywords) =>
        MatchesAnyKeyword(trackTitle, excludeKeywords);

    public static bool IsWishlistMatch(string? trackTitle, IEnumerable<string>? wishlistKeywords) =>
        MatchesAnyKeyword(trackTitle, wishlistKeywords);

    public static TrackRecordingDecision EvaluateTrackChange(
        string? newTrackTitle,
        string? previousTrackTitle,
        AppSettings settings,
        bool isRecording,
        RecordingMode activeMode,
        bool startedByWishlist)
    {
        var hasChanged = !string.IsNullOrWhiteSpace(newTrackTitle) &&
                         !string.Equals(newTrackTitle.Trim(), (previousTrackTitle ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);

        if (!hasChanged) return TrackRecordingDecision.None;

        var excluded = IsExcludedTrack(newTrackTitle, settings.RecordingExcludeKeywords);

        if (isRecording)
        {
            if (activeMode == RecordingMode.SingleSong)
                return TrackRecordingDecision.StopSingleSongRecording;

            if (startedByWishlist)
            {
                if (excluded || !IsWishlistMatch(newTrackTitle, settings.RecordingWishlistKeywords))
                    return TrackRecordingDecision.StopWishlistRecording;
                return TrackRecordingDecision.SplitTrack;
            }

            if (activeMode == RecordingMode.SplitByTrack)
                return excluded ? TrackRecordingDecision.SkipExcludedTrack : TrackRecordingDecision.SplitTrack;

            return TrackRecordingDecision.None;
        }

        // Not currently recording: check Wishlist auto-record
        if (settings.RecordingWishlistEnabled && !excluded && IsWishlistMatch(newTrackTitle, settings.RecordingWishlistKeywords))
            return TrackRecordingDecision.StartWishlistRecording;

        return TrackRecordingDecision.None;
    }

    public static string ResolveStationRecordingDirectory(string baseDirectory, string stationName, bool organizeByStationFolder)
    {
        if (!organizeByStationFolder || string.IsNullOrWhiteSpace(stationName))
        {
            Directory.CreateDirectory(baseDirectory);
            return baseDirectory;
        }

        var safeName = SanitizeFolderName(stationName);
        var target = Path.Combine(baseDirectory, safeName);
        Directory.CreateDirectory(target);
        return target;
    }

    public static string SanitizeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name.Trim())
        {
            sb.Append(invalid.Contains(ch) ? '_' : ch);
        }
        var cleaned = sb.ToString().Trim().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(cleaned)) cleaned = "RadioStation";
        if (cleaned.Length > 64) cleaned = cleaned[..64].Trim();
        return cleaned;
    }

    public static string AppendToPlaylist(string directory, string savedFilePath, string? displayTitle = null)
    {
        Directory.CreateDirectory(directory);
        var playlistPath = Path.Combine(directory, "recordings.m3u");
        var fileName = Path.GetFileName(savedFilePath);
        var title = string.IsNullOrWhiteSpace(displayTitle)
            ? Path.GetFileNameWithoutExtension(savedFilePath)
            : displayTitle.Trim();

        if (!File.Exists(playlistPath))
        {
            File.WriteAllText(playlistPath, "#EXTM3U\n", new UTF8Encoding(false));
        }

        var existing = File.ReadAllText(playlistPath, Encoding.UTF8);
        if (!existing.Contains(fileName, StringComparison.OrdinalIgnoreCase))
        {
            File.AppendAllText(playlistPath, $"#EXTINF:-1,{title}\n{fileName}\n", new UTF8Encoding(false));
        }
        return playlistPath;
    }

    public static (string PlaylistPath, int TrackCount) GeneratePlaylistFromFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            throw new DirectoryNotFoundException($"Recording folder not found: {folderPath}");

        var files = Directory.EnumerateFiles(folderPath, "*.*", SearchOption.TopDirectoryOnly)
            .Where(f => AudioExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .OrderBy(f => File.GetCreationTimeUtc(f))
            .ThenBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
            .ToList();

        var playlistPath = Path.Combine(folderPath, "playlist.m3u");
        var sb = new StringBuilder();
        sb.AppendLine("#EXTM3U");
        foreach (var f in files)
        {
            sb.AppendLine($"#EXTINF:-1,{Path.GetFileNameWithoutExtension(f)}");
            sb.AppendLine(Path.GetFileName(f));
        }
        File.WriteAllText(playlistPath, sb.ToString(), new UTF8Encoding(false));
        return (playlistPath, files.Count);
    }

    public static List<string> ParseKeywordList(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText)) return [];
        return rawText
            .Split([',', ';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string FormatKeywordList(IEnumerable<string>? keywords) =>
        keywords is null ? string.Empty : string.Join(", ", keywords.Where(k => !string.IsNullOrWhiteSpace(k)));
}
