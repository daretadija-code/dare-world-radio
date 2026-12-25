// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Globalization;
using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version425Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Resources", "Localization")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repository root.");
    }

    [Fact]
    public void Version425_IsSynchronizedAcrossCoreFiles()
    {
        Assert.Equal("4.6.0", LicenseContentProvider.AppVersion);

        var root = FindRepoRoot();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.6.0", doc.RootElement.GetProperty("version").GetString());
        Assert.Equal(40600, doc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.6.0", doc.RootElement.GetProperty("releaseTag").GetString());

        using var vh = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Catalog", "version-history.json")));
        Assert.Equal("4.6.0", vh.RootElement.GetProperty("latestVersion").GetString());
        Assert.Equal("4.6.0", vh.RootElement.GetProperty("releases")[0].GetProperty("version").GetString());
    }

    [Fact]
    public void Localization_All23Languages_HaveAuthorBioAndNoMissingKeys()
    {
        var root = FindRepoRoot();
        var locDir = Path.Combine(root, "Resources", "Localization");
        var enDict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(locDir, "en.json")))!;
        Assert.Equal("4.6.0", enDict["App_Version"]);
        Assert.Contains("Darko Tadić", enDict["About_Author_Bio_Full"]);

        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(27, files.Length);

        foreach (var file in files)
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))!;
            Assert.Equal("4.6.0", dict["App_Version"]);
            Assert.True(dict.TryGetValue("About_Author_Bio_Full", out var bio) && bio.Length > 200,
                $"Author bio missing or too short in {Path.GetFileName(file)}");
            Assert.True(dict.ContainsKey("Settings_Cat_CommunityAbout_Full"),
                $"Missing Settings_Cat_CommunityAbout_Full in {Path.GetFileName(file)}");
            foreach (var key in enDict.Keys)
            {
                Assert.True(dict.ContainsKey(key), $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
        }
    }

    [Theory]
    [InlineData("sv-SE", "sv")]
    [InlineData("nl-NL", "nl")]
    [InlineData("cs-CZ", "cs")]
    [InlineData("hu-HU", "hu")]
    [InlineData("uk-UA", "uk")]
    [InlineData("sr-Latn-RS", "sr-Latn")]
    [InlineData("sr-Cyrl-RS", "sr-Cyrl")]
    [InlineData("de-DE", "de")]
    public void DetectSystemLanguageCode_DetectsAllSupportedLanguages(string cultureName, string expected)
    {
        var detected = LocalizationService.DetectSystemLanguageCode(CultureInfo.GetCultureInfo(cultureName));
        Assert.Equal(expected, detected);
    }

    [Fact]
    public void AppSettings_425Fields_CloneAndValidateCleanly()
    {
        var settings = new AppSettings
        {
            ConfirmBeforeExit = true,
            RestoreLastVolumeOnStartup = false,
            ShowTechnicalBadgesInList = false,
            EnhancedFocusIndicator = true,
            AnnounceExtendedStationDetails = true,
            MaxHistoryItems = 500,
            RecordingFilenameTemplate = "Station_Track",
            NotifyOnStreamError = false,
            StereoBalance = -25,
            RememberLastSettingsTab = true,
            LastSettingsTabIndex = 19
        };

        var cloned = settings.Clone();
        Assert.True(cloned.ConfirmBeforeExit);
        Assert.False(cloned.RestoreLastVolumeOnStartup);
        Assert.False(cloned.ShowTechnicalBadgesInList);
        Assert.True(cloned.EnhancedFocusIndicator);
        Assert.True(cloned.AnnounceExtendedStationDetails);
        Assert.Equal(500, cloned.MaxHistoryItems);
        Assert.Equal("Station_Track", cloned.RecordingFilenameTemplate);
        Assert.False(cloned.NotifyOnStreamError);
        Assert.Equal(-25, cloned.StereoBalance);
        Assert.True(cloned.RememberLastSettingsTab);
        Assert.Equal(19, cloned.LastSettingsTabIndex);

        cloned.MaxHistoryItems = 9999;
        cloned.StereoBalance = 500;
        cloned.LastSettingsTabIndex = 99;
        cloned.RecordingFilenameTemplate = "Invalid";
        cloned.EnsureValidDefaults();

        Assert.Equal(250, cloned.MaxHistoryItems);
        Assert.Equal(0, cloned.StereoBalance);
        Assert.Equal(0, cloned.LastSettingsTabIndex);
        Assert.Equal("Station_Date_Time", cloned.RecordingFilenameTemplate);
    }
}
