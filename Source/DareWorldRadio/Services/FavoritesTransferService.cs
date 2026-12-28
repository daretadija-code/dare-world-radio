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
using System.Xml.Linq;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public sealed class DeletedFavoriteTombstone
{
    public string StationUuid { get; init; } = string.Empty;
    public string DeletedAtUtc { get; init; } = string.Empty;
}

public sealed class FavoritesImportPreview
{
    public string SourceFormat { get; init; } = string.Empty;
    public List<FavoriteCategory> Categories { get; init; } = [];
    public List<RadioStation> StationsToImport { get; init; } = [];
    public List<RadioStation> DuplicateStations { get; init; } = [];
    public List<DeletedFavoriteTombstone> DeletedFavorites { get; init; } = [];
    public List<string> ErrorMessages { get; init; } = [];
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
        => ExportToJson(categories, favorites, deletedFavorites: null, includeCategories: true, includeExtendedMetadata: true);

    public static string ExportToJson(
        IReadOnlyList<FavoriteCategory> categories,
        IReadOnlyList<RadioStation> favorites,
        IReadOnlyList<DeletedFavoriteTombstone>? deletedFavorites,
        bool includeCategories = true,
        bool includeExtendedMetadata = true)
    {
        var nowUtc = DateTime.UtcNow.ToString("O");
        var payload = new Dictionary<string, object?>
        {
            ["schema_version"] = 1,
            ["source_platform"] = "windows",
            ["exported_at_utc"] = nowUtc,
            ["categories"] = includeCategories
                ? categories
                    .Where(c => !string.IsNullOrWhiteSpace(c.Id))
                    .Select((c, idx) => new Dictionary<string, object?>
                    {
                        ["id"] = c.Id,
                        ["name"] = c.Name,
                        ["sort_order"] = c.SortOrder >= 0 ? c.SortOrder : idx
                    })
                    .ToList()
                : new List<Dictionary<string, object?>>(),
            ["favorites"] = favorites
                .Select((f, idx) => new Dictionary<string, object?>
                {
                    ["station_uuid"] = f.StationUuid,
                    ["category_id"] = includeCategories && !string.IsNullOrWhiteSpace(f.FavoriteCategoryId) ? f.FavoriteCategoryId : "default",
                    ["sort_order"] = f.FavoriteSortOrder >= 0 ? f.FavoriteSortOrder : idx,
                    ["added_at_utc"] = string.IsNullOrWhiteSpace(f.AddedAtUtc) ? nowUtc : f.AddedAtUtc,
                    ["updated_at_utc"] = string.IsNullOrWhiteSpace(f.AddedAtUtc) ? nowUtc : f.AddedAtUtc,
                    ["snapshot_name"] = f.Name,
                    ["snapshot_url"] = f.EffectiveStreamUrl,
                    ["snapshot_country"] = includeExtendedMetadata ? f.Country : string.Empty,
                    ["snapshot_city"] = includeExtendedMetadata ? f.City : string.Empty,
                    ["snapshot_tags"] = includeExtendedMetadata ? f.Tags : string.Empty,
                    ["snapshot_language"] = includeExtendedMetadata ? f.Language : string.Empty,
                    ["snapshot_codec"] = includeExtendedMetadata ? f.Codec : string.Empty,
                    ["snapshot_bitrate"] = includeExtendedMetadata ? f.Bitrate : 0,
                    ["snapshot_favicon"] = includeExtendedMetadata ? f.Favicon : string.Empty
                })
                .ToList()
        };

        if (deletedFavorites is not null && deletedFavorites.Count > 0)
        {
            payload["deleted_favorites"] = deletedFavorites
                .Where(d => !string.IsNullOrWhiteSpace(d.StationUuid) && !string.IsNullOrWhiteSpace(d.DeletedAtUtc))
                .Select(d => new Dictionary<string, object?>
                {
                    ["station_uuid"] = d.StationUuid,
                    ["deleted_at_utc"] = d.DeletedAtUtc
                })
                .ToList();
        }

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

    public static string ExportToPls(IReadOnlyList<RadioStation> favorites)
    {
        var sb = new StringBuilder();
        sb.AppendLine("[playlist]");
        var count = 0;
        foreach (var f in favorites)
        {
            var url = f.EffectiveStreamUrl;
            if (string.IsNullOrWhiteSpace(url)) continue;
            count++;
            sb.Append("File").Append(count).Append('=').AppendLine(url);
            sb.Append("Title").Append(count).Append('=').AppendLine(f.Name.Replace('\r', ' ').Replace('\n', ' '));
            sb.Append("Length").Append(count).AppendLine("=-1");
        }
        sb.Append("NumberOfEntries=").AppendLine(count.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("Version=2");
        return sb.ToString();
    }

    public static string ExportToTxt(IReadOnlyList<RadioStation> favorites)
    {
        var sb = new StringBuilder();
        foreach (var f in favorites)
        {
            var url = f.EffectiveStreamUrl;
            if (string.IsNullOrWhiteSpace(url)) continue;
            var name = f.Name.Replace('\r', ' ').Replace('\n', ' ').Trim();
            sb.Append(name).Append(" | ").AppendLine(url);
        }
        return sb.ToString();
    }

    public static string ExportToXml(
        IReadOnlyList<FavoriteCategory> categories,
        IReadOnlyList<RadioStation> favorites)
    {
        var catNames = categories
            .Where(c => !string.IsNullOrWhiteSpace(c.Id))
            .ToDictionary(c => c.Id, c => c.Name, StringComparer.OrdinalIgnoreCase);

        var root = new XElement("Favorites",
            new XAttribute("generator", "Dare World Radio"),
            new XAttribute("version", "4.0.1"));

        var grouped = favorites
            .Where(f => !string.IsNullOrWhiteSpace(f.EffectiveStreamUrl))
            .GroupBy(f => string.IsNullOrWhiteSpace(f.FavoriteCategoryId) ? "default" : f.FavoriteCategoryId, StringComparer.OrdinalIgnoreCase);

        foreach (var g in grouped)
        {
            var groupTitle = catNames.TryGetValue(g.Key, out var name) && !string.IsNullOrWhiteSpace(name) ? name : "Favorites";
            var groupEl = new XElement("Group", new XAttribute("Title", groupTitle));
            foreach (var f in g)
            {
                groupEl.Add(new XElement("Station",
                    new XAttribute("Name", f.Name ?? string.Empty),
                    new XAttribute("URL", f.EffectiveStreamUrl),
                    new XAttribute("Country", f.Country ?? string.Empty),
                    new XAttribute("City", f.City ?? string.Empty),
                    new XAttribute("Genre", f.Tags ?? string.Empty),
                    new XAttribute("Codec", f.Codec ?? string.Empty),
                    new XAttribute("Bitrate", f.Bitrate.ToString(CultureInfo.InvariantCulture)),
                    new XAttribute("Homepage", f.Homepage ?? string.Empty)));
            }
            root.Add(groupEl);
        }

        return new XDocument(new XDeclaration("1.0", "utf-8", "yes"), root).ToString();
    }

    private static readonly System.Text.RegularExpressions.Regex InlineUrlRegex = new(
        @"(https?://\S+)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// Reads a local station file (.pls, .txt, .m3u, .m3u8, .json, .csv) with automatic
    /// BOM / UTF-8 / Windows-1250 encoding detection so Serbian/Croatian/Bosnian diacritics are preserved.
    /// </summary>
    public static string ReadFileTextSafe(string filePath)
    {
        var bytes = File.ReadAllBytes(filePath);
        return DecodeBytes(bytes);
    }

    public static string DecodeBytes(byte[] bytes)
    {
        if (bytes is null || bytes.Length == 0) return string.Empty;
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        try
        {
            var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            return strictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            try
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(1250).GetString(bytes);
            }
            catch
            {
                return Encoding.Latin1.GetString(bytes);
            }
        }
    }

    public static FavoritesImportPreview ParseMultipleFiles(
        IEnumerable<(string FileName, string Content)> files,
        IReadOnlyList<RadioStation> existingFavorites)
    {
        var allCategories = new List<FavoriteCategory>();
        var allNew = new List<RadioStation>();
        var allDups = new List<RadioStation>();
        var allErrors = new List<string>();
        var formats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var invalidCount = 0;

        var runningExisting = existingFavorites.ToList();
        foreach (var (fileName, content) in files)
        {
            var single = ParseImportContent(content, fileName, runningExisting);
            if (!string.IsNullOrWhiteSpace(single.SourceFormat))
                formats.Add(single.SourceFormat);
            allCategories.AddRange(single.Categories);
            allNew.AddRange(single.StationsToImport);
            allDups.AddRange(single.DuplicateStations);
            allErrors.AddRange(single.ErrorMessages);
            invalidCount += single.InvalidUrlCount;
            runningExisting.AddRange(single.StationsToImport);
        }

        return new FavoritesImportPreview
        {
            SourceFormat = formats.Count == 0 ? "TXT" : string.Join(" / ", formats),
            Categories = allCategories,
            StationsToImport = allNew,
            DuplicateStations = allDups,
            ErrorMessages = allErrors,
            DuplicateCount = allDups.Count,
            InvalidUrlCount = invalidCount
        };
    }

    public static FavoritesImportPreview ParseImportContent(
        string content,
        string? fileName,
        IReadOnlyList<RadioStation> existingFavorites)
    {
        var trimmed = (content ?? string.Empty).TrimStart('\uFEFF').Trim();
        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        var fallbackBaseName = DeriveFallbackNameFromFileName(fileName);
        var categories = new List<FavoriteCategory>();
        var rawCandidates = new List<RadioStation>();
        var errors = new List<string>();
        var invalidCount = 0;
        string format;

        if (string.IsNullOrWhiteSpace(trimmed))
        {
            errors.Add($"Datoteka '{Path.GetFileName(fileName ?? string.Empty)}' je prazna.");
            return new FavoritesImportPreview
            {
                SourceFormat = ext.TrimStart('.').ToUpperInvariant(),
                ErrorMessages = errors
            };
        }

        // Content-signature-first detection prevents PLS/M3U inside .txt or extensionless files from being misclassified
        if (trimmed.StartsWith("[playlist]", StringComparison.OrdinalIgnoreCase) ||
            (trimmed.Contains("File1=", StringComparison.OrdinalIgnoreCase) &&
             trimmed.Contains("NumberOfEntries=", StringComparison.OrdinalIgnoreCase)))
        {
            format = "PLS";
            ParsePls(trimmed, fallbackBaseName, rawCandidates, errors, ref invalidCount);
        }
        else if (trimmed.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase) ||
                 trimmed.Contains("#EXTINF:", StringComparison.OrdinalIgnoreCase) ||
                 ext is ".m3u" or ".m3u8")
        {
            format = "M3U";
            ParseM3u(trimmed, fallbackBaseName, rawCandidates, ref invalidCount);
        }
        else if (ext == ".pls")
        {
            format = "PLS";
            ParsePls(trimmed, fallbackBaseName, rawCandidates, errors, ref invalidCount);
        }
        else if (ext == ".xml" || trimmed.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("<Favorites", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("<Stations", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("<playlist", StringComparison.OrdinalIgnoreCase))
        {
            format = "XML";
            try
            {
                ParseXml(trimmed, categories, rawCandidates, ref invalidCount);
            }
            catch (Exception ex)
            {
                errors.Add($"Neispravan XML format: {ex.Message}");
                invalidCount++;
            }
        }
        else if (ext == ".json" || trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            format = "JSON";
            try
            {
                ParseJson(trimmed, categories, rawCandidates, ref invalidCount);
            }
            catch (Exception ex)
            {
                errors.Add($"Neispravan JSON format: {ex.Message}");
                invalidCount++;
            }
        }
        else if (ext == ".csv" || LooksLikeCsv(trimmed))
        {
            format = "CSV";
            ParseCsv(trimmed, rawCandidates, ref invalidCount);
        }
        else
        {
            format = "TXT";
            ParseTxt(trimmed, fallbackBaseName, rawCandidates, errors, ref invalidCount);
        }

        // Deduplicate against existing stations/favorites and within the imported batch itself
        var existingUuids = new HashSet<string>(
            existingFavorites.Select(f => f.StationUuid).Where(u => !string.IsNullOrWhiteSpace(u)),
            StringComparer.OrdinalIgnoreCase);
        var existingUrls = new HashSet<string>(
            existingFavorites.Select(f => RadioBrowserApiService.NormalizeStreamUrlKey(f.EffectiveStreamUrl))
                             .Where(u => !string.IsNullOrWhiteSpace(u)),
            StringComparer.OrdinalIgnoreCase);

        var accepted = new List<RadioStation>();
        var duplicates = new List<RadioStation>();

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
                duplicates.Add(candidate);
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
            DuplicateStations = duplicates,
            ErrorMessages = errors,
            DuplicateCount = duplicates.Count,
            InvalidUrlCount = invalidCount
        };
    }

    private static bool LooksLikeCsv(string trimmed)
    {
        var firstLine = trimmed.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant() ?? string.Empty;
        return (firstLine.Contains(',') || firstLine.Contains(';')) &&
               (firstLine.Contains("url") || firstLine.Contains("stream")) &&
               (firstLine.Contains("name") || firstLine.Contains("naziv") || firstLine.Contains("station") || firstLine.Contains("title"));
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

    private static void ParseM3u(string content, string fallbackBaseName, List<RadioStation> stations, ref int invalidCount)
    {
        var lines = content.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);
        string? pendingName = null;
        var parsed = new List<RadioStation>();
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
                : DeriveNameFromUrl(line);
            parsed.Add(new RadioStation
            {
                StationUuid = GenerateDeterministicUuid(RadioBrowserApiService.NormalizeStreamUrlKey(line), name),
                Name = name,
                Url = line,
                UrlResolved = line,
                IsHls = line.Split('?')[0].EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase),
                FavoriteCategoryId = "default",
                IsFavorite = true
            });
            pendingName = null;
        }
        if (parsed.Count == 1 && !string.IsNullOrWhiteSpace(fallbackBaseName) && string.IsNullOrWhiteSpace(parsed[0].Name))
        {
            parsed[0].Name = fallbackBaseName;
        }
        stations.AddRange(parsed);
    }

    private static void ParsePls(string content, string fallbackBaseName, List<RadioStation> stations, List<string> errors, ref int invalidCount)
    {
        var files = new Dictionary<int, string>();
        var titles = new Dictionary<int, string>();
        foreach (var raw in content.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('[') || line.StartsWith(';') || line.StartsWith('#')) continue;
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line[..eq].Trim();
            var val = line[(eq + 1)..].Trim();
            if (key.StartsWith("File", StringComparison.OrdinalIgnoreCase) && int.TryParse(key[4..], out var fi))
                files[fi] = val;
            else if (key.StartsWith("Title", StringComparison.OrdinalIgnoreCase) && int.TryParse(key[5..], out var ti))
                titles[ti] = val;
        }

        if (files.Count == 0)
        {
            errors.Add("PLS datoteka ne sadrži nijednu File1=... stavku sa stream URL adresom.");
            return;
        }

        foreach (var kv in files.OrderBy(k => k.Key))
        {
            if (!RadioBrowserApiService.IsValidStreamUrl(kv.Value))
            {
                errors.Add($"Neispravan URL u PLS stavci File{kv.Key}: {kv.Value}");
                invalidCount++;
                continue;
            }
            var rawTitle = titles.TryGetValue(kv.Key, out var t) ? t.Trim() : string.Empty;
            var name = !string.IsNullOrWhiteSpace(rawTitle)
                ? rawTitle
                : (files.Count == 1 && !string.IsNullOrWhiteSpace(fallbackBaseName)
                    ? fallbackBaseName
                    : DeriveNameFromUrl(kv.Value));
            stations.Add(new RadioStation
            {
                StationUuid = GenerateDeterministicUuid(RadioBrowserApiService.NormalizeStreamUrlKey(kv.Value), name),
                Name = name,
                Url = kv.Value,
                UrlResolved = kv.Value,
                IsHls = kv.Value.Split('?')[0].EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase),
                FavoriteCategoryId = "default",
                IsFavorite = true
            });
        }
    }

    private static void ParseTxt(string content, string fallbackBaseName, List<RadioStation> stations, List<string> errors, ref int invalidCount)
    {
        var parsed = new List<RadioStation>();
        var pendingLabel = string.Empty;
        var pendingCountry = string.Empty;
        var pendingCity = string.Empty;
        var pendingGenre = string.Empty;
        var blankLinesSinceLabel = 0;

        var lines = content.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
        for (var lineIdx = 0; lineIdx < lines.Length; lineIdx++)
        {
            var line = lines[lineIdx].Trim();
            if (string.IsNullOrWhiteSpace(line))
            {
                blankLinesSinceLabel++;
                if (blankLinesSinceLabel >= 2)
                {
                    pendingLabel = string.Empty;
                    pendingCountry = string.Empty;
                    pendingCity = string.Empty;
                    pendingGenre = string.Empty;
                }
                continue;
            }
            if (line.StartsWith('#') || line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith(';'))
                continue;

            var matches = InlineUrlRegex.Matches(line);
            if (matches.Count > 0)
            {
                foreach (System.Text.RegularExpressions.Match urlMatch in matches)
                {
                    var url = urlMatch.Groups[1].Value.Trim().TrimEnd(',', '"', '\'', ')', ']', '>', ';');
                    if (!RadioBrowserApiService.IsValidStreamUrl(url))
                    {
                        errors.Add($"Linija {lineIdx + 1}: neispravna URL adresa '{url}'.");
                        invalidCount++;
                        continue;
                    }

                    var prefix = line[..urlMatch.Index].Trim().TrimEnd(':', '-', '|', '–', '—', '=', '\t', ',').Trim();
                    var suffix = line[(urlMatch.Index + urlMatch.Length)..].Trim().TrimStart(':', '-', '|', '–', '—', '=', '\t', ',').Trim();

                    if (IsGenericUrlKey(prefix)) prefix = string.Empty;

                    var entryCountry = pendingCountry;
                    var entryCity = pendingCity;
                    var entryGenre = pendingGenre;
                    var trailingName = string.Empty;

                    if (!string.IsNullOrWhiteSpace(suffix) && matches.Count == 1)
                    {
                        var extraParts = suffix.Split(['|', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        if (string.IsNullOrWhiteSpace(prefix) && string.IsNullOrWhiteSpace(pendingLabel) && extraParts.Length > 0)
                        {
                            trailingName = extraParts[0];
                            if (extraParts.Length >= 2) entryCountry = extraParts[1];
                            if (extraParts.Length >= 3) entryCity = extraParts[2];
                            if (extraParts.Length >= 4) entryGenre = extraParts[3];
                        }
                        else if (extraParts.Length > 0)
                        {
                            if (string.IsNullOrWhiteSpace(entryCountry)) entryCountry = extraParts[0];
                            if (extraParts.Length >= 2 && string.IsNullOrWhiteSpace(entryCity)) entryCity = extraParts[1];
                            if (extraParts.Length >= 3 && string.IsNullOrWhiteSpace(entryGenre)) entryGenre = extraParts[2];
                        }
                    }

                    var chosenName = !string.IsNullOrWhiteSpace(prefix) && matches.Count == 1
                        ? prefix
                        : (!string.IsNullOrWhiteSpace(pendingLabel) && matches.Count == 1
                            ? pendingLabel
                            : trailingName);

                    parsed.Add(new RadioStation
                    {
                        Name = chosenName,
                        Url = url,
                        UrlResolved = url,
                        Country = entryCountry,
                        City = entryCity,
                        Tags = entryGenre,
                        IsHls = url.Split('?')[0].EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase),
                        FavoriteCategoryId = "default",
                        IsFavorite = true
                    });
                }

                pendingLabel = string.Empty;
                pendingCountry = string.Empty;
                pendingCity = string.Empty;
                pendingGenre = string.Empty;
                blankLinesSinceLabel = 0;
            }
            else
            {
                // Detect broken/invalid URL attempt (e.g. "ftp://..." or "www.example.rs/stream")
                if (line.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("mms://", StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Linija {lineIdx + 1}: nepodržan protokol '{line}'.");
                    invalidCount++;
                    continue;
                }

                var colonIdx = line.IndexOf(':');
                var eqIdx = line.IndexOf('=');
                var sepIdx = colonIdx > 0 && (eqIdx < 0 || colonIdx < eqIdx) ? colonIdx : (eqIdx > 0 ? eqIdx : -1);
                if (sepIdx is >= 1 and <= 20)
                {
                    var key = line[..sepIdx].Trim().ToLowerInvariant();
                    var val = line[(sepIdx + 1)..].Trim();
                    switch (key)
                    {
                        case "name" or "naziv" or "station" or "stanica" or "title" or "radio":
                            if (!string.IsNullOrWhiteSpace(val)) pendingLabel = val;
                            blankLinesSinceLabel = 0;
                            continue;
                        case "country" or "drzava" or "država":
                            pendingCountry = val;
                            blankLinesSinceLabel = 0;
                            continue;
                        case "city" or "grad":
                            pendingCity = val;
                            blankLinesSinceLabel = 0;
                            continue;
                        case "genre" or "zanr" or "žanr" or "tags" or "category" or "kategorija":
                            pendingGenre = val;
                            blankLinesSinceLabel = 0;
                            continue;
                    }
                }

                pendingLabel = line.TrimEnd(':', '-', '|', '=').Trim();
                blankLinesSinceLabel = 0;
            }
        }

        for (var i = 0; i < parsed.Count; i++)
        {
            var st = parsed[i];
            if (string.IsNullOrWhiteSpace(st.Name))
            {
                st.Name = parsed.Count == 1 && !string.IsNullOrWhiteSpace(fallbackBaseName)
                    ? fallbackBaseName
                    : DeriveNameFromUrl(st.Url);
            }
            st.StationUuid = GenerateDeterministicUuid(RadioBrowserApiService.NormalizeStreamUrlKey(st.Url), st.Name);
            stations.Add(st);
        }
    }

    private static bool IsGenericUrlKey(string text)
    {
        var lower = text.Trim().ToLowerInvariant();
        return lower is "url" or "stream" or "strim" or "link" or "stream_url" or "stream url" or "adresa" or "address" or "file" or "file1";
    }

    private static string DeriveFallbackNameFromFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return string.Empty;
        var baseName = Path.GetFileNameWithoutExtension(fileName).Trim();
        if (string.IsNullOrWhiteSpace(baseName)) return string.Empty;
        var lower = baseName.ToLowerInvariant();
        if (lower.StartsWith("linkovi", StringComparison.Ordinal) ||
            lower.StartsWith("playlist", StringComparison.Ordinal) ||
            lower.StartsWith("stations", StringComparison.Ordinal) ||
            lower is "listen" or "stream" or "radio" or "favorites" or "omiljene" or "export" or "import")
        {
            return string.Empty;
        }
        return baseName;
    }

    private static string DeriveNameFromUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return url;
        var seg = uri.AbsolutePath.TrimEnd('/').Split('/').LastOrDefault() ?? string.Empty;
        var dot = seg.LastIndexOf('.');
        if (dot > 0) seg = seg[..dot];
        seg = seg.Replace('_', ' ').Replace('-', ' ').Trim();
        if (seg.Length >= 3 && !seg.All(c => char.IsDigit(c) || c == ';'))
        {
            return string.Join(' ', seg.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(w => char.ToUpperInvariant(w[0]) + (w.Length > 1 ? w[1..] : string.Empty)));
        }
        return uri.Host;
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

    private static void ParseXml(
        string xml,
        List<FavoriteCategory> categories,
        List<RadioStation> stations,
        ref int invalidCount)
    {
        var doc = XDocument.Parse(xml, LoadOptions.None);
        if (doc.Root is null) return;

        var seenCategories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static string GetAttrOrElem(XElement el, params string[] names)
        {
            foreach (var n in names)
            {
                var attr = el.Attributes().FirstOrDefault(a => a.Name.LocalName.Equals(n, StringComparison.OrdinalIgnoreCase));
                if (attr is not null && !string.IsNullOrWhiteSpace(attr.Value))
                    return attr.Value.Trim();
                var child = el.Elements().FirstOrDefault(c => c.Name.LocalName.Equals(n, StringComparison.OrdinalIgnoreCase));
                if (child is not null && !string.IsNullOrWhiteSpace(child.Value))
                    return child.Value.Trim();
            }
            return string.Empty;
        }

        // Supports TapinRadio favorites.xml (<Group Title="..."><Station .../></Group>), XSPF (<track><location>...</location></track>), and flat <Station> / <Item> elements
        foreach (var el in doc.Root.Descendants())
        {
            var localName = el.Name.LocalName;
            if (!localName.Equals("Station", StringComparison.OrdinalIgnoreCase) &&
                !localName.Equals("track", StringComparison.OrdinalIgnoreCase) &&
                !localName.Equals("Item", StringComparison.OrdinalIgnoreCase) &&
                !localName.Equals("Entry", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var url = GetAttrOrElem(el, "URL", "Url", "StreamUrl", "Stream", "location", "href", "Address");
            if (string.IsNullOrWhiteSpace(url))
            {
                // Some TapinRadio XML files nest <Streams><Stream URL="..."/></Streams>
                var streamChild = el.Descendants().FirstOrDefault(d => d.Name.LocalName.Equals("Stream", StringComparison.OrdinalIgnoreCase));
                if (streamChild is not null)
                    url = GetAttrOrElem(streamChild, "URL", "Url", "Address") is { Length: > 0 } u ? u : streamChild.Value.Trim();
            }

            if (!RadioBrowserApiService.IsValidStreamUrl(url))
            {
                if (!string.IsNullOrWhiteSpace(url)) invalidCount++;
                continue;
            }

            var name = GetAttrOrElem(el, "Name", "Title", "Caption", "StationName");
            if (string.IsNullOrWhiteSpace(name))
                name = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : url;

            var catId = "default";
            var parentGroup = el.Ancestors().FirstOrDefault(a =>
                a.Name.LocalName.Equals("Group", StringComparison.OrdinalIgnoreCase) ||
                a.Name.LocalName.Equals("Folder", StringComparison.OrdinalIgnoreCase) ||
                a.Name.LocalName.Equals("Category", StringComparison.OrdinalIgnoreCase));
            if (parentGroup is not null)
            {
                var groupTitle = GetAttrOrElem(parentGroup, "Title", "Name");
                if (!string.IsNullOrWhiteSpace(groupTitle) &&
                    !groupTitle.Equals("Favorites", StringComparison.OrdinalIgnoreCase) &&
                    !groupTitle.Equals("Default", StringComparison.OrdinalIgnoreCase))
                {
                    if (!seenCategories.TryGetValue(groupTitle, out var existingCatId))
                    {
                        existingCatId = "xml-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(groupTitle.ToLowerInvariant())))[..10].ToLowerInvariant();
                        seenCategories[groupTitle] = existingCatId;
                        categories.Add(new FavoriteCategory
                        {
                            Id = existingCatId,
                            Name = groupTitle,
                            SortOrder = categories.Count + 1
                        });
                    }
                    catId = existingCatId;
                }
            }

            int.TryParse(GetAttrOrElem(el, "Bitrate"), out var bitrate);
            stations.Add(new RadioStation
            {
                Name = name,
                Url = url,
                UrlResolved = url,
                Country = GetAttrOrElem(el, "Country"),
                City = GetAttrOrElem(el, "City"),
                Tags = GetAttrOrElem(el, "Genre", "Tags"),
                Codec = GetAttrOrElem(el, "Codec"),
                Bitrate = bitrate,
                Homepage = GetAttrOrElem(el, "Homepage", "Website", "Web"),
                FavoriteCategoryId = catId,
                IsCustom = true
            });
        }
    }
}
