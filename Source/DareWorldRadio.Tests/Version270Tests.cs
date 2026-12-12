// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version270Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly AppPaths _paths;
    private readonly LogService _log;

    public Version270Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DareWorldRadio_V270Test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _paths = new AppPaths(_tempDir);
        _log = new LogService(_paths);
    }

    public void Dispose()
    {
        try
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
        }
        catch { }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Source")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repository root with version.json.");
    }

    [Fact]
    public void UnifiedVersionJson_MatchesWindowsAppVersion()
    {
        var root = FindRepoRoot();
        var versionJsonPath = Path.Combine(root, "version.json");
        Assert.True(File.Exists(versionJsonPath));

        using var doc = JsonDocument.Parse(File.ReadAllText(versionJsonPath));
        var version = doc.RootElement.GetProperty("version").GetString();
        var tag = doc.RootElement.GetProperty("releaseTag").GetString();
        var androidCode = doc.RootElement.GetProperty("androidVersionCode").GetInt32();

        Assert.Equal(LicenseContentProvider.AppVersion, version);
        Assert.Equal($"v{LicenseContentProvider.AppVersion}", tag);
        Assert.True(androidCode >= 20700);
    }

    [Fact]
    public void CountryMenuOrganizer_PlacesXyuFirst_WithExactSixCountryOrder_AndNoRepetition()
    {
        var input = new List<FacetCount>
        {
            new() { Key = "Germany", CountryCode = "DE", DisplayName = "Nemačka", Count = 5600 },
            new() { Key = "Croatia", CountryCode = "HR", DisplayName = "Hrvatska", Count = 409 },
            new() { Key = "Austria", CountryCode = "AT", DisplayName = "Austrija", Count = 405 },
            new() { Key = "Serbia", CountryCode = "RS", DisplayName = "Srbija", Count = 707 },
            new() { Key = "Brazil", CountryCode = "BR", DisplayName = "Brazil", Count = 2000 },
            new() { Key = "Montenegro", CountryCode = "ME", DisplayName = "Crna Gora", Count = 91 },
            new() { Key = "Slovenia", CountryCode = "SI", DisplayName = "Slovenija", Count = 170 },
            new() { Key = "North Macedonia", CountryCode = "MK", DisplayName = "Severna Makedonija", Count = 160 },
            new() { Key = "Bosnia and Herzegovina", CountryCode = "BA", DisplayName = "Bosna i Hercegovina", Count = 306 },
            new() { Key = "Switzerland", CountryCode = "CH", DisplayName = "Švajcarska", Count = 586 }
        };

        var primary = CountryMenuOrganizer.BuildPrimaryCountriesMenu(input);

        // First item must be XYU with summed station count across the 6 XYU countries
        Assert.True(CountryMenuOrganizer.IsXyuGroup(primary[0]));
        Assert.Equal("XYU", primary[0].DisplayName);
        Assert.Equal(707 + 91 + 306 + 170 + 160 + 409, primary[0].Count);

        // None of the 6 XYU countries may repeat in the primary list
        var restCodes = primary.Skip(1).Select(f => f.CountryCode).ToList();
        Assert.DoesNotContain("RS", restCodes);
        Assert.DoesNotContain("ME", restCodes);
        Assert.DoesNotContain("BA", restCodes);
        Assert.DoesNotContain("SI", restCodes);
        Assert.DoesNotContain("MK", restCodes);
        Assert.DoesNotContain("HR", restCodes);

        // Remaining countries must be sorted alphabetically by DisplayName
        var restNames = primary.Skip(1).Select(f => f.DisplayName).ToList();
        var expectedSorted = restNames.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        Assert.Equal(expectedSorted, restNames);

        // Clicking XYU must display exact 6 countries in fixed order: RS, ME, BA, SI, MK, HR
        var xyuSub = CountryMenuOrganizer.BuildXyuSubCountries(input);
        Assert.Equal(6, xyuSub.Count);
        Assert.Equal(
            new[] { "RS", "ME", "BA", "SI", "MK", "HR" },
            xyuSub.Select(f => f.CountryCode).ToArray());
    }

    [Fact]
    public void StationCategoryClassifier_ClassifiesExYuAndDiaspora()
    {
        var rsStation = new RadioStation
        {
            Name = "Belami Radio Niš",
            Country = "Serbia",
            CountryCode = "RS",
            Language = "serbian",
            Tags = "narodna, folk"
        };
        var rsCats = StationCategoryClassifier.Classify(rsStation);
        Assert.Contains(StationCategoryClassifier.ExYu, rsCats);

        var diasporaStation = new RadioStation
        {
            Name = "Radio Srce Beč",
            Country = "Austria",
            CountryCode = "AT",
            Language = "serbian",
            Tags = "exyu, balkan, dijaspora, folk"
        };
        var diasporaCats = StationCategoryClassifier.Classify(diasporaStation);
        Assert.Contains(StationCategoryClassifier.Diaspora, diasporaCats);
        Assert.Contains(StationCategoryClassifier.ExYu, diasporaCats);
    }

    [Fact]
    public void RecordingService_SupportsAllFormats_Naming_AndSegmentation()
    {
        var stamp = new DateTime(2026, 12, 6, 14, 30, 0);

        var mp3Path = RecordingService.BuildUniqueFilePath(_tempDir, "Radio Stanica", RecordingFormat.Mp3, stamp);
        Assert.EndsWith("Radio-Stanica_2026-12-06_14-30-00.mp3", mp3Path);

        var aacPath = RecordingService.BuildUniqueFilePath(_tempDir, "Radio Stanica", RecordingFormat.Aac, stamp, segmentIndex: 2);
        Assert.EndsWith("Radio-Stanica_2026-12-06_14-30-00_part02.m4a", aacPath);

        var oggPath = RecordingService.BuildUniqueFilePath(_tempDir, "Radio Stanica", RecordingFormat.Ogg, stamp);
        Assert.EndsWith(".ogg", oggPath);

        var wavPath = RecordingService.BuildUniqueFilePath(_tempDir, "Radio Stanica", RecordingFormat.Wav, stamp);
        Assert.EndsWith(".wav", wavPath);

        var aviPath = RecordingService.BuildUniqueFilePath(_tempDir, "Radio Stanica", RecordingFormat.Avi, stamp);
        Assert.EndsWith(".avi", aviPath);

        Assert.Contains("acodec=mp3", RecordingService.BuildSoutOption(mp3Path, RecordingFormat.Mp3, 192));
        Assert.Contains("acodec=mp4a", RecordingService.BuildSoutOption(aacPath, RecordingFormat.Aac, 192));
        Assert.Contains("acodec=vorb", RecordingService.BuildSoutOption(oggPath, RecordingFormat.Ogg, 192));
        Assert.Contains("acodec=s16l", RecordingService.BuildSoutOption(wavPath, RecordingFormat.Wav, 192));
        Assert.Contains("mux=avi", RecordingService.BuildSoutOption(aviPath, RecordingFormat.Avi, 192));

        Assert.False(RecordingService.ShouldRotateSegment(TimeSpan.FromMinutes(90), 0));
        Assert.False(RecordingService.ShouldRotateSegment(TimeSpan.FromMinutes(29), 30));
        Assert.True(RecordingService.ShouldRotateSegment(TimeSpan.FromMinutes(30), 30));
        Assert.True(RecordingService.ShouldRotateSegment(TimeSpan.FromMinutes(60), 60));
        Assert.True(RecordingService.ShouldRotateSegment(TimeSpan.FromMinutes(120), 120));
    }

    [Fact]
    public async Task UpdateService_UnifiedRelease_NeverSelectsAndroidApkOrAab()
    {
        var shaSetup = new string('1', 64);
        var shaPortable = new string('2', 64);
        var shaApk = new string('9', 64);

        var unifiedReleaseJson = $$"""
        {
          "tag_name": "v2.7.0",
          "name": "Dare World Radio v2.7.0",
          "html_url": "https://github.com/daretadija-code/dare-world-radio/releases/tag/v2.7.0",
          "published_at": "2026-12-06T01:00:00Z",
          "body": "Unified Windows + Android release 2.7.0",
          "assets": [
            {
              "name": "Dare-World-Radio-2.7.0-Android.apk",
              "size": 31000000,
              "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v2.7.0/Dare-World-Radio-2.7.0-Android.apk",
              "digest": "sha256:{{shaApk}}"
            },
            {
              "name": "Dare.World.Radio.2.7.0.Setup.exe",
              "size": 195000000,
              "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v2.7.0/Dare.World.Radio.2.7.0.Setup.exe",
              "digest": "sha256:{{shaSetup}}"
            },
            {
              "name": "Dare.World.Radio.2.7.0.Portable.zip",
              "size": 250000000,
              "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v2.7.0/Dare.World.Radio.2.7.0.Portable.zip",
              "digest": "sha256:{{shaPortable}}"
            }
          ]
        }
        """;

        using var updater = new UpdateService(_paths, _log);

        var installedRelease = await updater.ParseReleaseJsonAsync(unifiedReleaseJson, isPortableMode: false, currentVersion: "2.6.4", allowSmallPatchZip: false);
        Assert.NotNull(installedRelease);
        Assert.Equal("Dare.World.Radio.2.7.0.Setup.exe", installedRelease!.PackageFileName);
        Assert.DoesNotContain(".apk", installedRelease.PackageFileName, StringComparison.OrdinalIgnoreCase);

        var portableRelease = await updater.ParseReleaseJsonAsync(unifiedReleaseJson, isPortableMode: true, currentVersion: "2.6.4", allowSmallPatchZip: false);
        Assert.NotNull(portableRelease);
        Assert.Equal("Dare.World.Radio.2.7.0.Portable.zip", portableRelease!.PackageFileName);
        Assert.DoesNotContain(".apk", portableRelease.PackageFileName, StringComparison.OrdinalIgnoreCase);

        // Release with ONLY Android APK must NOT be selected by Windows updater
        var apkOnlyJson = $$"""
        {
          "tag_name": "v2.7.0",
          "name": "Dare World Radio v2.7.0",
          "html_url": "https://github.com/daretadija-code/dare-world-radio/releases/tag/v2.7.0",
          "assets": [
            {
              "name": "Dare-World-Radio-2.7.0-Android.apk",
              "size": 31000000,
              "browser_download_url": "https://github.com/daretadija-code/dare-world-radio/releases/download/v2.7.0/Dare-World-Radio-2.7.0-Android.apk",
              "digest": "sha256:{{shaApk}}"
            }
          ]
        }
        """;

        var apkOnlyResult = await updater.ParseReleaseJsonAsync(apkOnlyJson, isPortableMode: false, currentVersion: "2.6.4", allowSmallPatchZip: false);
        Assert.NotNull(apkOnlyResult);
        Assert.True(string.IsNullOrEmpty(apkOnlyResult!.PackageFileName));
        Assert.True(string.IsNullOrEmpty(apkOnlyResult.PackageDownloadUrl));
    }

    [Fact]
    public void BundledCatalog270_ContainsPriorityExYuStationsAndMetadataColumns()
    {
        var root = FindRepoRoot();
        var dbPath = Path.Combine(root, "Database", "dare_world_radio.db");
        Assert.True(File.Exists(dbPath));

        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        conn.Open();

        using var countCmd = conn.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM stations";
        var total = Convert.ToInt64(countCmd.ExecuteScalar());
        Assert.True(total >= 63000, $"Expected >= 63000 stations in v2.7.0 catalog, found {total}");

        foreach (var uuid in new[] { "dwr-me-srpski-radio-podgorica", "dwr-rs-belami-radio-nis", "dwr-rs-delfin-radio-prokuplje" })
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT name, url, country_code, sources, health_status FROM stations WHERE station_uuid = $u";
            cmd.Parameters.AddWithValue("$u", uuid);
            using var reader = cmd.ExecuteReader();
            Assert.True(reader.Read(), $"Missing required station {uuid} in v2.7.0 catalog");
            Assert.False(string.IsNullOrWhiteSpace(reader.GetString(0)));
            Assert.False(string.IsNullOrWhiteSpace(reader.GetString(1)));
        }
    }
}
