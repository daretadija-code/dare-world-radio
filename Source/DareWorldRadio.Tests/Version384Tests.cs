// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public class Version384Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Assets")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repository root.");
    }

    [Fact]
    public void Version384_UnifiedMetadataAndHistoryAreAligned()
    {
        var root = FindRepoRoot();
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("3.8.4", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("3.8.4.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(30804, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v3.8.4", vDoc.RootElement.GetProperty("releaseTag").GetString());
        Assert.Equal("com.dareworldradio.android", vDoc.RootElement.GetProperty("androidApplicationId").GetString());

        using var hDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Catalog", "version-history.json")));
        Assert.Equal("3.8.4", hDoc.RootElement.GetProperty("latestVersion").GetString());
        Assert.Equal("3.8.4", hDoc.RootElement.GetProperty("releases")[0].GetProperty("version").GetString());
    }

    [Fact]
    public void Version384_SystemThemeAndVisualPreferencesPersistCleanly()
    {
        var resolved = ThemeService.ResolveEffectiveTheme(AppTheme.System, highContrastOverride: false);
        Assert.True(resolved == AppTheme.Light || resolved == AppTheme.Dark);
        Assert.Equal(AppTheme.HighContrast, ThemeService.ResolveEffectiveTheme(AppTheme.System, highContrastOverride: true));

        var settings = new AppSettings
        {
            Theme = AppTheme.System,
            EnableVisualAnimations = false,
            ShowSplashOnStartup = false,
            CompactMode = true
        };
        var cloned = settings.Clone();
        Assert.Equal(AppTheme.System, cloned.Theme);
        Assert.False(cloned.EnableVisualAnimations);
        Assert.False(cloned.ShowSplashOnStartup);
        Assert.True(cloned.CompactMode);
    }

    [Fact]
    public void Version384_All18LocalesContainNew384KeysAndVersion384()
    {
        var root = FindRepoRoot();
        var locDir = Path.Combine(root, "Resources", "Localization");
        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(18, files.Length);

        var requiredKeys = new[]
        {
            "Theme_System",
            "Set_EnableVisualAnimations",
            "Set_ShowSplashOnStartup",
            "Set_CompactMode",
            "Btn_CompactMode",
            "Btn_FullMode",
            "Btn_NowPlaying",
            "NowPlaying_Title"
        };

        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var el = doc.RootElement;
            Assert.Equal("3.8.4", el.GetProperty("App_Version").GetString());
            foreach (var key in requiredKeys)
            {
                Assert.True(el.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                    $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
        }
    }
}
