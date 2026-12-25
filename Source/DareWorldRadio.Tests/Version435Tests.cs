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

public sealed class Version435Tests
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
        throw new InvalidOperationException("Repository root not found.");
    }

    [Fact]
    public void VersionMetadata_Is435AcrossAllSources()
    {
        var root = FindRepoRoot();
        Assert.Equal("4.6.1", LicenseContentProvider.AppVersion);

        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.6.1", doc.RootElement.GetProperty("version").GetString());
        Assert.Equal(40601, doc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.6.1", doc.RootElement.GetProperty("releaseTag").GetString());

        using var vh = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Catalog", "version-history.json")));
        Assert.Equal("4.6.1", vh.RootElement.GetProperty("latestVersion").GetString());
        Assert.Equal("4.6.1", vh.RootElement.GetProperty("releases")[0].GetProperty("version").GetString());
    }

    [Fact]
    public void SupportedLanguages_Has27CompleteLanguagesIncludingBgRoElSq()
    {
        Assert.Equal(27, LocalizationService.SupportedLanguages.Count);
        Assert.Equal("bg", LocalizationService.DetectSystemLanguageCode(new CultureInfo("bg-BG")));
        Assert.Equal("ro", LocalizationService.DetectSystemLanguageCode(new CultureInfo("ro-RO")));
        Assert.Equal("el", LocalizationService.DetectSystemLanguageCode(new CultureInfo("el-GR")));
        Assert.Equal("sq", LocalizationService.DetectSystemLanguageCode(new CultureInfo("sq-AL")));
    }

    [Fact]
    public void AppSettings_435DefaultsAndCloning_WorkProperly()
    {
        var s = new AppSettings
        {
            StreamConnectTimeoutSeconds = 20,
            FadeOutBeforeSleepTimer = false,
            ConfirmBeforeRemoveFavorite = true
        };
        var clone = s.Clone();
        Assert.Equal(20, clone.StreamConnectTimeoutSeconds);
        Assert.False(clone.FadeOutBeforeSleepTimer);
        Assert.True(clone.ConfirmBeforeRemoveFavorite);

        clone.StreamConnectTimeoutSeconds = 999;
        clone.EnsureValidDefaults();
        Assert.Equal(15, clone.StreamConnectTimeoutSeconds);
    }
}
