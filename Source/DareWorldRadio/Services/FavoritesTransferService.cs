// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public sealed class FavoritesImportPreview
{
    public string SourceFormat { get; init; } = string.Empty;
    public List<FavoriteCategory> Categories { get; init; } = [];
    public List<RadioStation> StationsToImport { get; init; } = [];
    public int DuplicateCount { get; init; }
    public int InvalidUrlCount { get; init; }
}

public sealed class FavoritesTransferService
{
    private static readonly JsonSerializerOptions WriteJsonOptions = new()
    {
        WriteIndented = true
    };

    public static string ExportToJson(
        IReadOnlyList<FavoriteCategory> categories,
        IReadOnlyList<RadioStation> favorites)
    {
        var nowUtc = DateTime.UtcNow.ToString("O");
        var payload = new Dictionary<string, object?>
        {
            ["schema_version"] = 1,
            ["source_platform"] = "windows",
            ["exported_at_utc"] = nowUtc,
            ["categories"] = categories
                .Where(c => !string.IsNullOrWhiteSpace(c.Id))
                .Select((c, idx) => new Dictionary<string, object?>
                {
                    ["id"] = c.Id,
                    ["name"] = c.Name,
                    ["sort_order"] = c.SortOrder >= 0 ? c.SortOrder : idx
                })
                .ToList(),
            ["favorites"] = favorites
                .Select((f, idx) => new Dictionary<string, object?>
                {
                    ["station_uuid"] = f.StationUuid,
                    ["category_id"] = string.IsNullOrWhiteSpace(f.FavoriteCategoryId) ? "default" : f.FavoriteCategoryId,
                    ["sort_order"] = f.FavoriteSortOrder >= 0 ? f.FavoriteSortOrder : idx,
                    ["added_at_utc"] = string.IsNullOrWhiteSpace(f.AddedAtUtc) ? nowUtc : f.AddedAtUtc,
                    ["updated_at_utc"] = nowUtc,
                    ["snapshot_name"] = f.Name,
                    ["snapshot_url"] = f.EffectiveStreamUrl,
                    ["snapshot_country"] = f.Country,
                    ["snapshot_city"] = f.City,
                    ["snapshot_tags"] = f.Tags,
                    ["snapshot_language"] = f.Language,
                    ["snapshot_codec"] = f.Codec,
                    ["snapshot_bitrate"] = f.Bitrate,
                    ["snapshot_favicon"] = f.Favicon
                })
                .ToList()
        };

        return JsonSerializer.Serialize(payload, WriteJsonOptions);
    }

    public static string ExportToCsv(IReadOnlyList<RadioStation> favorites)
    {
        var sb = new StringBuilder();
        sb.AppendLine("name,url,country,city,tags,language,codec,bitrate,category_id,station_uuid");
        foreach (var f in favorites)
        {
            sb.Append(CsvEscape(f.Name)).Append(',')
              .Append(CsvEscape(f.EffectiveStreamUrl)).Append(',')
              .Append(CsvEscape(f.Country)).Append(',')
              .Append(CsvEscape(f.City)).Append(',')
              .Append(CsvEscape(f.Tags)).Append(',')
              .Append(CsvEscape(f.Language)).Append(',')
              .Append(CsvEscape(f.Codec)).Append(',')
              .Append(f.Bitrate.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(CsvEscape(string.IsNullOrWhiteSpace(f.FavoriteCategoryId) ? "default" : f.FavoriteCategoryId)).Append(',')
              .Append(CsvEscape(f.StationUuid))
              .AppendLine();
        }
        return sb.ToString();
    }

    public static string ExportToM3u(IReadOnlyList<RadioStation> favorites)
    {
        var sb = new StringBuilder();
        sb.AppendLine("#EXTM3U");
        foreach (var f in favorites)
        {
            var url = f.EffectiveStreamUrl;
            if (string.IsNullOrWhiteSpace(url)) continue;
            sb.Append("#EXTINF:-1,").AppendLine(f.Name.Replace('\r', ' ').Replace('\n', ' '));
            sb.AppendLine(url);
        }
        return sb.ToString();
    }

    public static FavoritesImportPreview ParseImportContent(
        string content,
        string? fileName,
        IReadOnlyList<RadioStation> existingFavorites)
    {
        var trimmed = (content ?? string.Empty).Trim();
        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        var categories = new List<FavoriteCategory>();
        var rawCandidates = new List<RadioStation>();
        var invalidCount = 0;
        string format;

        if (ext == ".json" || trimmed.StartsWith("{") || trimmed.StartsWith("["))
        {
            format = "JSON";
            ParseJson(trimmed, categories, rawCandidates, ref invalidCount);
        }
        else if (ext is ".m3u" or ".m3u8" || trimmed.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase))
        {
            format = "M3U";
            ParseM3u(trimmed, rawCandidates, ref invalidCount);
        }
        else if (ext == ".pls" || trimmed.StartsWith("[playlist]", StringComparison.OrdinalIgnoreCase))
        {
            format = "PLS";
            ParsePls(trimmed, rawCandidates, ref invalidCount);
        }
        else
        {
            format = "CSV";
            ParseCsv(trimmed, rawCandidates, ref invalidCount);
        }

        // Deduplicate against existing favorites and within the imported batch itself
        var existingUuids = new HashSet<string>(
            existingFavorites.Select(f => f.StationUuid).Where(u => !string.IsNullOrWhiteSpace(u)),
            StringComparer.OrdinalIgnoreCase);
        var existingUrls = new HashSet<string>(
            existingFavorites.Select(f => RadioBrowserApiService.NormalizeStreamUrlKey(f.EffectiveStreamUrl))
                             .Where(u => !string.IsNullOrWhiteSpace(u)),
            StringComparer.OrdinalIgnoreCase);

        var accepted = new List<RadioStation>();
        var dupCount = 0;

        foreach (var candidate in rawCandidates)
        {
            var url = candidate.EffectiveStreamUrl;
            if (!RadioBrowserApiService.IsValidStreamUrl(url))
            {
                invalidCount++;
                continue;
            }

            var normUrl = RadioBrowserApiService.NormalizeStreamUrlKey(url);
            if ((!string.IsNullOrWhiteSpace(candidate.StationUuid) && existingUuids.Contains(candidate.StationUuid)) ||
                (!string.IsNullOrWhiteSpace(normUrl) && existingUrls.Contains(normUrl)))
            {
                dupCount++;
                continue;
            }

            if (string.IsNullOrWhiteSpace(candidate.StationUuid))
            {
                candidate.StationUuid = GenerateDeterministicUuid(normUrl, candidate.Name);
            }

            existingUuids.Add(candidate.StationUuid);
            if (!string.IsNullOrWhiteSpace(normUrl)) existingUrls.Add(normUrl);
            accepted.Add(candidate);
        }

        return new FavoritesImportPreview
        {
            SourceFormat = format,
            Categories = categories,
            StationsToImport = accepted,
            DuplicateCount = dupCount,
            InvalidUrlCount = invalidCount
        };
    }

    private static void ParseJson(
        string json,
        List<FavoriteCategory> categories,
        List<RadioStation> stations,
        ref int invalidCount)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("categories", out var catArr) && catArr.ValueKind == JsonValueKind.Array)
            {
                var idx = 0;
                foreach (var c in catArr.EnumerateArray())
                {
                    if (c.ValueKind != JsonValueKind.Object) continue;
                    var id = GetStringProp(c, "id");
                    var name = GetStringProp(c, "name");
                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
                    {
                        categories.Add(new FavoriteCategory
                        {
                            Id = id,
                            Name = name,
                            SortOrder = GetIntProp(c, "sort_order", idx)
                        });
                    }
                    idx++;
                }
            }

            JsonElement listEl = default;
            var hasList =
                (root.TryGetProperty("favorites", out listEl) && listEl.ValueKind == JsonValueKind.Array) ||
                (root.TryGetProperty("stations", out listEl) && listEl.ValueKind == JsonValueKind.Array) ||
                (root.TryGetProperty("items", out listEl) && listEl.ValueKind == JsonValueKind.Array);

            if (hasList)
            {
                foreach (var obj in listEl.EnumerateArray())
                {
                    if (obj.ValueKind != JsonValueKind.Object) continue;
                    var parsed = ParseJsonStationObject(obj);
                    if (parsed is not null) stations.Add(parsed);
                    else invalidCount++;
                }
            }
        }
        else if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var obj in root.EnumerateArray())
            {
                if (obj.ValueKind != JsonValueKind.Object) continue;
                var parsed = ParseJsonStationObject(obj);
                if (parsed is not null) stations.Add(parsed);
                else invalidCount++;
            }
        }
    }

    private static RadioStation? ParseJsonStationObject(JsonElement obj)
    {
        var url = GetStringProp(obj, "snapshot_url", "url_resolved", "url", "stream_url", "streamUrl", "stream", "link");
        if (!RadioBrowserApiService.IsValidStreamUrl(url)) return null;

        var name = GetStringProp(obj, "snapshot_name", "name", "title", "station", "station_name");
        if (string.IsNullOrWhiteSpace(name))
        {
            name = Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Host : url;
        }

        var uuid = GetStringProp(obj, "station_uuid", "stationuuid", "uuid", "id");
        if (string.IsNullOrWhiteSpace(uuid))
        {
            uuid = GenerateDeterministicUuid(RadioBrowserApiService.NormalizeStreamUrlKey(url), name);
        }

        return new RadioStation
        {
            StationUuid = uuid,
            Name = name,
            Url = url,
            UrlResolved = url,
            Country = GetStringProp(obj, "snapshot_country", "country"),
            CountryCode = GetStringProp(obj, "snapshot_country_code", "country_code", "countrycode"),
            City = GetStringProp(obj, "snapshot_city", "city", "location"),
            Tags = GetStringProp(obj, "snapshot_tags", "tags", "genre", "genres"),
            Language = GetStringProp(obj, "snapshot_language", "language"),
            Codec = GetStringProp(obj, "snapshot_codec", "codec"),
            Bitrate = GetIntProp(obj, "snapshot_bitrate", GetIntProp(obj, "bitrate", 0)),
            Favicon = GetStringProp(obj, "snapshot_favicon", "favicon", "logo"),
            FavoriteCategoryId = GetStringProp(obj, "category_id") is { Length: > 0 } cid ? cid : "default",
            IsFavorite = true
        };
    }

    private static void ParseCsv(string content, List<RadioStation> stations, ref int invalidCount)
    {
        var lines = content.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return;

        var delimiter = DetectCsvDelimiter(lines[0]);
        var firstFields = SplitCsvLine(lines[0], delimiter);
        var hasHeader = firstFields.Any(f =>
            f.Equals("name", StringComparison.OrdinalIgnoreCase) ||
            f.Equals("url", StringComparison.OrdinalIgnoreCase) ||
            f.Equals("stream", StringComparison.OrdinalIgnoreCase) ||
            f.Equals("stream_url", StringComparison.OrdinalIgnoreCase) ||
            f.Equals("title", StringComparison.OrdinalIgnoreCase) ||
            f.Equals("station", StringComparison.OrdinalIgnoreCase));

        var colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var startRow = 0;
        if (hasHeader)
        {
            for (var i = 0; i < firstFields.Count; i++)
            {
                var key = firstFields[i].Trim().TrimStart('\uFEFF').ToLowerInvariant();
                if (!colMap.ContainsKey(key)) colMap[key] = i;
            }
            startRow = 1;
        }

        for (var row = startRow; row < lines.Length; row++)
        {
            var line = lines[row].Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
            var cols = SplitCsvLine(line, delimiter);

            string GetCol(params string[] aliases)
            {
                if (hasHeader)
                {
                    foreach (var a in aliases)
                    {
                        if (colMap.TryGetValue(a, out var idx) && idx < cols.Count)
                        {
                            var val = cols[idx].Trim();
                            if (!string.IsNullOrEmpty(val)) return val;
                        }
                    }
                    return string.Empty;
                }
                return string.Empty;
            }

            string name, url;
            if (hasHeader)
            {
                name = GetCol("name", "station", "station_name", "title", "snapshot_name");
                url = GetCol("url", "stream_url", "stream", "url_resolved", "snapshot_url", "link");
            }
            else if (cols.Count >= 2 && RadioBrowserApiService.IsValidStreamUrl(cols[1]))
            {
                name = cols[0].Trim();
                url = cols[1].Trim();
            }
            else if (cols.Count >= 1 && RadioBrowserApiService.IsValidStreamUrl(cols[0]))
            {
                url = cols[0].Trim();
                name = cols.Count >= 2 ? cols[1].Trim() : string.Empty;
            }
            else
            {
                invalidCount++;
                continue;
            }

            if (!RadioBrowserApiService.IsValidStreamUrl(url))
            {
                invalidCount++;
                continue;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Host : url;
            }

            var uuid = hasHeader ? GetCol("station_uuid", "uuid", "id") : string.Empty;
            if (string.IsNullOrWhiteSpace(uuid))
            {
                uuid = GenerateDeterministicUuid(RadioBrowserApiService.NormalizeStreamUrlKey(url), name);
            }

            int.TryParse(hasHeader ? GetCol("bitrate", "snapshot_bitrate") : string.Empty, out var bitrate);
            var catId = hasHeader ? GetCol("category_id") : string.Empty;

            stations.Add(new RadioStation
            {
                StationUuid = uuid,
                Name = name,
                Url = url,
                UrlResolved = url,
                Country = hasHeader ? GetCol("country", "snapshot_country") : string.Empty,
                City = hasHeader ? GetCol("city", "location", "snapshot_city") : string.Empty,
                Tags = hasHeader ? GetCol("tags", "genre", "genres", "snapshot_tags") : string.Empty,
                Language = hasHeader ? GetCol("language", "snapshot_language") : string.Empty,
                Codec = hasHeader ? GetCol("codec", "snapshot_codec") : string.Empty,
                Bitrate = Math.Max(0, bitrate),
                FavoriteCategoryId = string.IsNullOrWhiteSpace(catId) ? "default" : catId,
                IsFavorite = true
            });
        }
    }

    private static void ParseM3u(string content, List<RadioStation> stations, ref int invalidCount)
    {
        var lines = content.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);
        string? pendingName = null;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                var comma = line.IndexOf(',');
                if (comma >= 0 && comma + 1 < line.Length)
                    pendingName = line[(comma + 1)..].Trim();
                continue;
            }
            if (line.StartsWith('#')) continue;

            if (!RadioBrowserApiService.IsValidStreamUrl(line))
            {
                invalidCount++;
                pendingName = null;
                continue;
            }

            var name = !string.IsNullOrWhiteSpace(pendingName)
                ? pendingName
                : (Uri.TryCreate(line, UriKind.Absolute, out var u) ? u.Host : line);
            stations.Add(new RadioStation
            {
                StationUuid = GenerateDeterministicUuid(RadioBrowserApiService.NormalizeStreamUrlKey(line), name),
                Name = name,
                Url = line,
                UrlResolved = line,
                FavoriteCategoryId = "default",
                IsFavorite = true
            });
            pendingName = null;
        }
    }

    private static void ParsePls(string content, List<RadioStation> stations, ref int invalidCount)
    {
        var files = new Dictionary<int, string>();
        var titles = new Dictionary<int, string>();
        foreach (var raw in content.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line[..eq].Trim();
            var val = line[(eq + 1)..].Trim();
            if (key.StartsWith("File", StringComparison.OrdinalIgnoreCase) && int.TryParse(key[4..], out var fi))
                files[fi] = val;
            else if (key.StartsWith("Title", StringComparison.OrdinalIgnoreCase) && int.TryParse(key[5..], out var ti))
                titles[ti] = val;
        }

        foreach (var kv in files.OrderBy(k => k.Key))
        {
            if (!RadioBrowserApiService.IsValidStreamUrl(kv.Value))
            {
                invalidCount++;
                continue;
            }
            var name = titles.TryGetValue(kv.Key, out var t) && !string.IsNullOrWhiteSpace(t)
                ? t
                : (Uri.TryCreate(kv.Value, UriKind.Absolute, out var u) ? u.Host : kv.Value);
            stations.Add(new RadioStation
            {
                StationUuid = GenerateDeterministicUuid(RadioBrowserApiService.NormalizeStreamUrlKey(kv.Value), name),
                Name = name,
                Url = kv.Value,
                UrlResolved = kv.Value,
                FavoriteCategoryId = "default",
                IsFavorite = true
            });
        }
    }

    private static char DetectCsvDelimiter(string headerLine)
    {
        var commas = headerLine.Count(c => c == ',');
        var semis = headerLine.Count(c => c == ';');
        var tabs = headerLine.Count(c => c == '\t');
        if (tabs > commas && tabs > semis) return '\t';
        if (semis > commas) return ';';
        return ',';
    }

    private static List<string> SplitCsvLine(string line, char delimiter)
    {
        var fields = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == delimiter && !inQuotes)
            {
                fields.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(ch);
            }
        }
        fields.Add(sb.ToString());
        return fields;
    }

    private static string CsvEscape(string? value)
    {
        var s = value ?? string.Empty;
        if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
        {
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        return s;
    }

    private static string GetStringProp(JsonElement obj, params string[] names)
    {
        foreach (var n in names)
        {
            if (obj.TryGetProperty(n, out var el) && el.ValueKind == JsonValueKind.String)
            {
                var v = el.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(v)) return v;
            }
        }
        return string.Empty;
    }

    private static int GetIntProp(JsonElement obj, string name, int fallback)
    {
        if (obj.TryGetProperty(name, out var el))
        {
            if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var iv)) return iv;
            if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out var sv)) return sv;
        }
        return fallback;
    }

    public static string GenerateDeterministicUuid(string normalizedUrl, string name)
    {
        var seed = !string.IsNullOrWhiteSpace(normalizedUrl) ? normalizedUrl : name;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("dwr-fav:" + seed.Trim().ToLowerInvariant()));
        return "imp-" + Convert.ToHexString(hash)[..20].ToLowerInvariant();
    }
}
