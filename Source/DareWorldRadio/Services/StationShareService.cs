// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.IO;
using System.Text;
using DareWorldRadio.Models;
using Microsoft.Win32;

namespace DareWorldRadio.Services;

/// <summary>
/// Cross-platform radio station sharing and `dareworldradio://station?...` deep-link helper.
/// Matches the exact link & message schema used by Dare World Radio Android.
/// </summary>
public static class StationShareService
{
    public const string DeepLinkScheme = "dareworldradio";
    public const string DeepLinkHost = "station";

    public static string GetEffectiveUrl(RadioStation station) =>
        (!string.IsNullOrWhiteSpace(station.UrlResolved) ? station.UrlResolved : station.Url).Trim();

    public static string BuildDeepLink(RadioStation station)
    {
        var streamUrl = GetEffectiveUrl(station);
        var parts = new List<string>(5);
        if (!string.IsNullOrWhiteSpace(station.Name))
            parts.Add($"name={Uri.EscapeDataString(station.Name.Trim())}");
        if (!string.IsNullOrWhiteSpace(streamUrl))
            parts.Add($"url={Uri.EscapeDataString(streamUrl)}");
        if (!string.IsNullOrWhiteSpace(station.Country))
            parts.Add($"country={Uri.EscapeDataString(station.Country.Trim())}");
        if (!string.IsNullOrWhiteSpace(station.City))
            parts.Add($"city={Uri.EscapeDataString(station.City.Trim())}");
        if (!string.IsNullOrWhiteSpace(station.StationUuid))
            parts.Add($"uuid={Uri.EscapeDataString(station.StationUuid.Trim())}");
        return $"{DeepLinkScheme}://{DeepLinkHost}?{string.Join("&", parts)}";
    }

    public static RadioStation? TryParseDeepLink(string? rawUri)
    {
        if (string.IsNullOrWhiteSpace(rawUri)) return null;
        if (!Uri.TryCreate(rawUri.Trim(), UriKind.Absolute, out var uri)) return null;
        if (!DeepLinkScheme.Equals(uri.Scheme, StringComparison.OrdinalIgnoreCase)) return null;
        if (!DeepLinkHost.Equals(uri.Host, StringComparison.OrdinalIgnoreCase)) return null;

        var query = uri.Query.TrimStart('?');
        if (string.IsNullOrWhiteSpace(query)) return null;

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = pair.IndexOf('=');
            if (idx <= 0) continue;
            var key = DecodeQueryPart(pair[..idx]);
            var val = DecodeQueryPart(pair[(idx + 1)..]);
            map[key] = val;
        }

        if (!map.TryGetValue("url", out var streamUrl) || string.IsNullOrWhiteSpace(streamUrl))
            return null;

        streamUrl = streamUrl.Trim();
        if (!streamUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !streamUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var name = map.TryGetValue("name", out var n) && !string.IsNullOrWhiteSpace(n) ? n.Trim() : streamUrl;
        var country = map.TryGetValue("country", out var c) ? c.Trim() : string.Empty;
        var city = map.TryGetValue("city", out var ci) ? ci.Trim() : string.Empty;
        var uuid = map.TryGetValue("uuid", out var u) && !string.IsNullOrWhiteSpace(u)
            ? u.Trim()
            : $"shared-{streamUrl.GetHashCode():X8}";

        return new RadioStation
        {
            StationUuid = uuid,
            Name = name,
            Url = streamUrl,
            UrlResolved = streamUrl,
            Country = country,
            City = city
        };
    }

    public static string BuildShareMessage(RadioStation station, LocalizationService loc)
    {
        var streamUrl = GetEffectiveUrl(station);
        var locationParts = new List<string>(2);
        if (!string.IsNullOrWhiteSpace(station.Country)) locationParts.Add(station.Country.Trim());
        if (!string.IsNullOrWhiteSpace(station.City)) locationParts.Add(station.City.Trim());
        var location = string.Join(", ", locationParts);
        var deepLink = BuildDeepLink(station);

        var sb = new StringBuilder();
        sb.AppendLine($"📻 {station.Name.Trim()}");
        if (!string.IsNullOrWhiteSpace(location))
            sb.AppendLine($"🌍 {location}");
        if (!string.IsNullOrWhiteSpace(streamUrl))
            sb.AppendLine($"🔗 {streamUrl}");
        sb.AppendLine($"▶ {loc["Share_OpenInAppLabel"]}: {deepLink}");
        sb.AppendLine($"📲 {loc["Update_Btn_DirectAndroid"]}: {UpdateService.OfficialAndroidLatestReleasePageUrl}");
        sb.AppendLine($"💻 {loc["Update_Btn_DirectWindows"]}: {UpdateService.OfficialLatestReleasePageUrl}");
        sb.Append("— Dare World Radio");
        return sb.ToString();
    }

    public static string BuildTelegramShareUrl(RadioStation station, string message)
    {
        var url = GetEffectiveUrl(station);
        return $"https://t.me/share/url?url={Uri.EscapeDataString(url)}&text={Uri.EscapeDataString(message)}";
    }

    public static string BuildWhatsAppShareUrl(string message) =>
        $"https://api.whatsapp.com/send?text={Uri.EscapeDataString(message)}";

    public static string BuildMailtoShareUrl(RadioStation station, string message) =>
        $"mailto:?subject={Uri.EscapeDataString($"{station.Name} — Dare World Radio")}&body={Uri.EscapeDataString(message)}";

    /// <summary>
    /// Registers the per-user `dareworldradio://` URL protocol handler under HKCU (no admin required)
    /// when running from the packaged DareWorldRadio.exe binary.
    /// </summary>
    public static void TryRegisterPerUserProtocolHandler(LogService? log = null)
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath) ||
                !Path.GetFileName(exePath).Equals("DareWorldRadio.exe", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(exePath))
            {
                return;
            }

            using var root = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{DeepLinkScheme}");
            root.SetValue(string.Empty, "URL:Dare World Radio Station Link");
            root.SetValue("URL Protocol", string.Empty);

            using var iconKey = root.CreateSubKey("DefaultIcon");
            iconKey.SetValue(string.Empty, $"\"{exePath}\",0");

            using var cmdKey = root.CreateSubKey(@"shell\open\command");
            cmdKey.SetValue(string.Empty, $"\"{exePath}\" \"%1\"");
        }
        catch (Exception ex)
        {
            log?.Warn("Could not register dareworldradio:// per-user protocol handler.", ex);
        }
    }

    private static string DecodeQueryPart(string raw)
    {
        try
        {
            return Uri.UnescapeDataString(raw.Replace('+', ' '));
        }
        catch
        {
            return raw;
        }
    }
}
