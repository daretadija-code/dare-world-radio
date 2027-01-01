// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text;
using System.Text.Json;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version470Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "version.json")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Catalog")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repository root.");
    }

    [Fact]
    public void Version470_EveryReleaseExposesStructuredSections_WithDedicatedCopyMetadataAndNvdaLabels()
    {
        var root = FindRepoRoot();
        var tempDir = Path.Combine(Path.GetTempPath(), $"dwr_v470_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var loc = new LocalizationService(paths, log);
            loc.SetLanguage("sr-Latn");

            var svc = new VersionHistoryService(log);
            var items = svc.BuildDisplayItems(VersionPlatformFilter.All, loc);

            Assert.NotEmpty(items);
            var latest = Assert.Single(items, i => i.Version == "4.7.0");
            Assert.Equal("4.7.0", latest.Version);
            Assert.NotEmpty(latest.Sections);

            var newSection = Assert.Single(latest.Sections, s => s.SectionKey == "added");
            Assert.Equal("Šta je novo", newSection.Heading);
            Assert.Equal("Kopiraj", newSection.CopyButtonText);
            Assert.Contains("Šta je novo", newSection.CopyButtonAccessibleName);
            Assert.Contains("4.7.0", newSection.CopyButtonAccessibleName);
            Assert.Contains("Dare World Radio 4.7.0", newSection.CopyText);
            Assert.Equal(latest.CopyAddedSectionText, newSection.CopyText);
            Assert.Contains("4.7.0", newSection.CopiedAnnouncement);

            // Historical release with 'removed' entries also exposes a dedicated Copy section
            var v230 = Assert.Single(items, i => i.Version == "2.3.0");
            Assert.True(v230.HasRemovedSection);
            var removedSec = Assert.Single(v230.Sections, s => s.SectionKey == "removed");
            Assert.Equal("Šta je uklonjeno", removedSec.Heading);
            Assert.Equal("Kopiraj", removedSec.CopyButtonText);
            Assert.Contains("2.3.0", removedSec.CopyButtonAccessibleName);
            Assert.Equal(v230.CopyRemovedSectionText, removedSec.CopyText);

            // Every release that has entries has at least one section with non-empty copy text & NVDA label
            foreach (var item in items)
            {
                Assert.NotEmpty(item.Sections);
                Assert.Contains(item.Version, item.CopyVersionAccessibleName);
                foreach (var sec in item.Sections)
                {
                    Assert.False(string.IsNullOrWhiteSpace(sec.Heading));
                    Assert.False(string.IsNullOrWhiteSpace(sec.BodyText));
                    Assert.False(string.IsNullOrWhiteSpace(sec.CopyText));
                    Assert.Equal("Kopiraj", sec.CopyButtonText);
                    Assert.Contains(item.Version, sec.CopyButtonAccessibleName);
                    Assert.Contains(sec.Heading, sec.CopyButtonAccessibleName);
                }
            }
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void Version470_MainWindowAndSettingsWindow_WirePerSectionCopyButtonsAndCollapsedUiaGuard()
    {
        var root = FindRepoRoot();
        var mainXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "MainWindow.xaml"), Encoding.UTF8);
        var settingsXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "SettingsWindow.xaml"), Encoding.UTF8);

        foreach (var xaml in new[] { mainXaml, settingsXaml })
        {
            Assert.Contains("ItemsSource=\"{Binding Sections}\"", xaml);
            Assert.Contains("CopyVersionSectionItemCommand", xaml);
            Assert.Contains("CopyButtonText", xaml);
            Assert.Contains("CopyButtonAccessibleName", xaml);
            Assert.Contains("SectionAccessibleName", xaml);
            Assert.Contains("Visibility=\"{Binding IsExpanded, Converter={StaticResource BoolToVis}}\"", xaml);
        }

        // MainWindow now also includes Linux platform filter parity
        Assert.Contains("MainWhatsNewFilterLinuxRadio", mainXaml);
        Assert.Contains("WhatsNew_Filter_Linux", mainXaml);
    }

    [Fact]
    public void Version470_All27LocalesAndThreePlatformVersionHistoryAreSynchronized()
    {
        var root = FindRepoRoot();
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json"), Encoding.UTF8));
        Assert.Equal("4.7.1", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.7.1.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40701, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.7.1", vDoc.RootElement.GetProperty("releaseTag").GetString());
        Assert.Equal("all", vDoc.RootElement.GetProperty("releasePlatform").GetString());

        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        var requiredKeys = new[]
        {
            "WhatsNew_Btn_Copy",
            "WhatsNew_Btn_CopySectionRemoved",
            "WhatsNew_Msg_SectionCopied"
        };

        foreach (var file in locFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file, Encoding.UTF8));
            Assert.Equal("4.7.1", doc.RootElement.GetProperty("App_Version").GetString());
            foreach (var key in requiredKeys)
            {
                Assert.True(
                    doc.RootElement.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                    $"Missing key '{key}' in {Path.GetFileName(file)}");
            }
        }
    }
}
