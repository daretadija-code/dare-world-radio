// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Text;
using System.Text.RegularExpressions;

namespace DareWorldRadio.Services;

public sealed record ParsedNowPlaying(
    string Artist,
    string Title,
    string DisplayText)
{
    public static readonly ParsedNowPlaying Empty = new(string.Empty, string.Empty, string.Empty);

    public bool HasTrackInfo => !string.IsNullOrWhiteSpace(Title) || !string.IsNullOrWhiteSpace(Artist);
}

/// <summary>
/// Parses, cleans, and repairs ICY / LibVLC radio stream track metadata into structured Artist &amp; Song Title.
/// Handles common Balkan stream encodings (UTF-8, Windows-1250, Windows-1251) and filters out station-name / URL noise.
/// </summary>
public static partial class NowPlayingMetadataParser
{
    private static readonly string[] NoiseExactValues =
    [
        "-", "--", "---", "unknown", "unknown artist", "unknown title",
        "no title", "live", "stream", "radio", "untitled", "n/a", "none", "null"
    ];

    static NowPlayingMetadataParser()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static ParsedNowPlaying Parse(
        string? rawNowPlaying,
        string? rawArtist = null,
        string? rawTitle = null,
        string? stationName = null)
    {
        var cleanStation = NormalizeForCompare(stationName);

        // 1. Prefer explicit separate Artist + Title when both are meaningful
        var explicitArtist = CleanField(RepairMojibake(rawArtist));
        var explicitTitle = CleanField(RepairMojibake(rawTitle));
        if (!string.IsNullOrWhiteSpace(explicitArtist) &&
            !string.IsNullOrWhiteSpace(explicitTitle) &&
            !IsNoiseOrStation(explicitTitle, cleanStation) &&
            !IsNoiseOrStation(explicitArtist, cleanStation))
        {
            return new ParsedNowPlaying(explicitArtist, explicitTitle, $"{explicitArtist} - {explicitTitle}");
        }

        // 2. Otherwise inspect rawNowPlaying (typical ICY StreamTitle: "Artist - Song Title")
        var combined = CleanField(RepairMojibake(rawNowPlaying));
        if (string.IsNullOrWhiteSpace(combined))
        {
            combined = !string.IsNullOrWhiteSpace(explicitTitle) ? explicitTitle : explicitArtist;
        }

        if (string.IsNullOrWhiteSpace(combined) || IsNoiseOrStation(combined, cleanStation))
        {
            return ParsedNowPlaying.Empty;
        }

        // Try splitting "Artist - Title", "Artist — Title", "Artist – Title", "Artist | Title"
        var splitMatch = ArtistTitleSeparatorRegex().Match(combined);
        if (splitMatch.Success)
        {
            var left = CleanField(splitMatch.Groups[1].Value);
            var right = CleanField(splitMatch.Groups[2].Value);

            // If left or right is actually just the station name, keep only the track part
            if (IsNoiseOrStation(left, cleanStation) && !IsNoiseOrStation(right, cleanStation))
            {
                return new ParsedNowPlaying(string.Empty, right, right);
            }
            if (IsNoiseOrStation(right, cleanStation) && !IsNoiseOrStation(left, cleanStation))
            {
                return new ParsedNowPlaying(string.Empty, left, left);
            }
            if (!IsNoiseOrStation(left, cleanStation) && !IsNoiseOrStation(right, cleanStation))
            {
                return new ParsedNowPlaying(left, right, $"{left} - {right}");
            }
        }

        return new ParsedNowPlaying(string.Empty, combined, combined);
    }

    /// <summary>
    /// Decodes raw ICY metadata bytes safely: prefers valid UTF-8, otherwise falls back to Windows-1250 / Windows-1251.
    /// </summary>
    public static string DecodeIcyBytes(byte[] bytes, int offset, int count)
    {
        if (count <= 0) return string.Empty;

        // Trim trailing null padding
        while (count > 0 && bytes[offset + count - 1] == 0) count--;
        if (count <= 0) return string.Empty;

        try
        {
            var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            return strictUtf8.GetString(bytes, offset, count);
        }
        catch (DecoderFallbackException)
        {
            // Heuristic: if many bytes in 0xC0..0xFF look like Cyrillic (Windows-1251), decode with 1251; else 1250 (Central/SE Europe)
            var cyrillicScore = 0;
            var highBytes = 0;
            for (var i = 0; i < count; i++)
            {
                var b = bytes[offset + i];
                if (b >= 0x80)
                {
                    highBytes++;
                    if (b >= 0xC0) cyrillicScore++;
                }
            }

            try
            {
                var codePage = highBytes >= 4 && cyrillicScore >= (highBytes * 3) / 4 ? 1251 : 1250;
                return Encoding.GetEncoding(codePage).GetString(bytes, offset, count);
            }
            catch
            {
                return Encoding.Latin1.GetString(bytes, offset, count);
            }
        }
    }

    /// <summary>
    /// Extracts StreamTitle='...' from an ICY metadata payload.
    /// </summary>
    public static string ExtractStreamTitleFromIcyPayload(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return string.Empty;
        var match = IcyStreamTitleRegex().Match(payload);
        if (!match.Success) return string.Empty;
        return match.Groups[1].Value.Trim();
    }

    /// <summary>
    /// Repairs UTF-8 text that was mistakenly decoded as Latin-1 / Windows-1252 (e.g. "ÄŒ" -> "Č", "Å¡" -> "š").
    /// </summary>
    public static string RepairMojibake(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var text = input.Trim();

        // Only attempt Latin-1 -> UTF-8 repair if string contains typical UTF-8 lead mojibake sequences (Ã, Ä, Å, Ð, Ñ)
        if (text.IndexOfAny(['\u00C3', '\u00C4', '\u00C5', '\u00D0', '\u00D1', '\u00C2']) < 0)
        {
            return text;
        }

        try
        {
            var rawBytes = Encoding.Latin1.GetBytes(text);
            var strictUtf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);
            var repaired = strictUtf8.GetString(rawBytes);
            if (!string.IsNullOrWhiteSpace(repaired) && repaired.Length < text.Length)
            {
                return repaired;
            }
        }
        catch
        {
            // Keep original text if not valid mojibake
        }

        return text;
    }

    private static string CleanField(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var cleaned = MultiWhitespaceRegex().Replace(text.Trim(), " ");
        cleaned = cleaned.Trim(' ', '-', '\u2013', '\u2014', '|', ':', ';', '"', '\'');
        return cleaned;
    }

    private static bool IsNoiseOrStation(string value, string normalizedStation)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        var trimmed = value.Trim();
        if (trimmed.Length <= 1) return true;
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var lower = trimmed.ToLowerInvariant();
        if (Array.Exists(NoiseExactValues, n => n == lower))
            return true;

        // Filter out LibVLC default MRL filenames (e.g. "bh_radio1.m3u8", "stream.mp3") and raw hex/UUID tokens
        if (StreamFilenameNoiseRegex().IsMatch(lower) || HexTokenNoiseRegex().IsMatch(lower))
            return true;

        var norm = NormalizeForCompare(trimmed);
        if (string.IsNullOrEmpty(norm)) return true;
        if (!string.IsNullOrEmpty(normalizedStation) &&
            string.Equals(norm, normalizedStation, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static string NormalizeForCompare(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        return NonAlphaNumRegex().Replace(text.Trim().ToLowerInvariant(), string.Empty);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiWhitespaceRegex();

    [GeneratedRegex(@"^(.+?)\s+(?:-|\u2013|\u2014|\|)\s+(.+)$")]
    private static partial Regex ArtistTitleSeparatorRegex();

    [GeneratedRegex(@"StreamTitle='(.*?)';", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex IcyStreamTitleRegex();

    [GeneratedRegex(@"[^\p{L}\p{Nd}]+")]
    private static partial Regex NonAlphaNumRegex();

    [GeneratedRegex(@"^[^\s/]+\.(?:m3u8|m3u|pls|mp3|aacp|aac|ogg|oga|opus|ts|asx|xspf)$", RegexOptions.IgnoreCase)]
    private static partial Regex StreamFilenameNoiseRegex();

    [GeneratedRegex(@"^[0-9a-f]{24,64}$", RegexOptions.IgnoreCase)]
    private static partial Regex HexTokenNoiseRegex();
}
