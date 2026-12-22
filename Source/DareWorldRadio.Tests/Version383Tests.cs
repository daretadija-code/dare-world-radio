// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.IO;
using System.Text.Json;
using Xunit;

namespace DareWorldRadio.Tests;

public class Version383Tests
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
    public void Version383_UnifiedMetadataAndHistoryAreAligned()
    {
        var root = FindRepoRoot();
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json")));
        Assert.Equal("4.2.5", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.2.5.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40205, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.2.5", vDoc.RootElement.GetProperty("releaseTag").GetString());
        Assert.Equal("com.dareworldradio.android", vDoc.RootElement.GetProperty("androidApplicationId").GetString());

        using var hDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "Catalog", "version-history.json")));
        Assert.Equal("4.2.5", hDoc.RootElement.GetProperty("latestVersion").GetString());
        Assert.Equal("4.2.5", hDoc.RootElement.GetProperty("releases")[0].GetProperty("version").GetString());
    }

    [Fact]
    public void Version383_NewMultiResolutionIcoAndPngIconsExistAndAreValid()
    {
        var root = FindRepoRoot();
        var icoPath = Path.Combine(root, "Assets", "app.ico");
        var pngPath = Path.Combine(root, "Assets", "app.png");

        Assert.True(File.Exists(icoPath), "Assets/app.ico must exist");
        Assert.True(File.Exists(pngPath), "Assets/app.png must exist");

        var icoBytes = File.ReadAllBytes(icoPath);
        Assert.True(icoBytes.Length > 20_000, "Multi-resolution ICO should contain rich high-DPI frames");
        // ICO header: reserved=0, type=1, count>=5
        Assert.Equal(0, BitConverter.ToUInt16(icoBytes, 0));
        Assert.Equal(1, BitConverter.ToUInt16(icoBytes, 2));
        var frameCount = BitConverter.ToUInt16(icoBytes, 4);
        Assert.True(frameCount >= 5, $"Expected at least 5 icon resolutions in app.ico, found {frameCount}");

        var pngBytes = File.ReadAllBytes(pngPath);
        Assert.True(pngBytes.Length > 10_000);
        // Valid PNG signature: 89 50 4E 47 0D 0A 1A 0A
        Assert.Equal(0x89, pngBytes[0]);
        Assert.Equal(0x50, pngBytes[1]);
        Assert.Equal(0x4E, pngBytes[2]);
        Assert.Equal(0x47, pngBytes[3]);
    }

    [Fact]
    public void Version383_AllFiveThemesDefineUnifiedVisualTokensIncludingHighContrast()
    {
        var root = FindRepoRoot();
        var themesDir = Path.Combine(root, "Source", "DareWorldRadio", "Themes");
        var themeFiles = new[]
        {
            "DarkTheme.xaml",
            "LightTheme.xaml",
            "BlueTheme.xaml",
            "GreenTheme.xaml",
            "HighContrastTheme.xaml"
        };
        var requiredKeys = new[]
        {
            "SidebarBrandBackgroundBrush",
            "PlayerBarAccentBorderBrush",
            "BadgeBackgroundBrush",
            "BadgeTextBrush",
            "StatAccentBrush",
            "BrandHeroBackgroundBrush",
            "FocusBorderBrush"
        };

        foreach (var theme in themeFiles)
        {
            var content = File.ReadAllText(Path.Combine(themesDir, theme));
            foreach (var key in requiredKeys)
            {
                Assert.Contains($"x:Key=\"{key}\"", content);
            }
        }
    }

    [Fact]
    public void Version383_InstallerRefreshesDesktopShortcutAndShellIconCacheOnUpgrade()
    {
        var root = FindRepoRoot();
        var issContent = File.ReadAllText(Path.Combine(root, "Installer", "DareWorldRadio.iss"));
        Assert.Contains("#define MyAppVersion \"4.2.5\"", issContent);
        Assert.Contains("SHChangeNotify", issContent);
        Assert.Contains("ExistingDesktopShortcutNeedsRefresh", issContent);
        Assert.Contains("UsePreviousAppDir=yes", issContent);
    }
}
