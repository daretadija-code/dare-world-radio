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

public sealed class Version460Tests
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
    public void DefaultVolume_Is50PercentForNewInstallations_AndPreservesUserChoice()
    {
        var fresh = new AppSettings();
        Assert.Equal(50, fresh.DefaultVolume);
        Assert.Equal(50, fresh.LastVolume);

        // Existing saved user volume must never be overwritten
        var existingUser = new AppSettings { DefaultVolume = 82, LastVolume = 82 };
        existingUser.EnsureValidDefaults();
        Assert.Equal(82, existingUser.DefaultVolume);
        Assert.Equal(82, existingUser.LastVolume);
    }

    [Fact]
    public void Catalog460_ContainsKlikFmKula_And_SokoRadioLjubovija()
    {
        var root = FindRepoRoot();
        var dbPath = Path.Combine(root, "Database", "dare_world_radio.db");
        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        conn.Open();

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT name, country, city FROM stations WHERE station_uuid = 'a8e12e86-f5f7-4a2b-a122-a4c1248ce834';";
            using var r = cmd.ExecuteReader();
            Assert.True(r.Read(), "Radio Klik FM Kula must exist in 4.6.0 catalog");
            Assert.Equal("Radio Klik FM Kula", r.GetString(0));
            Assert.Equal("Serbia", r.GetString(1));
            Assert.Equal("Kula", r.GetString(2));
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT name, country, city, url FROM stations WHERE name LIKE '%Soko Radio Ljubovija%';";
            using var r = cmd.ExecuteReader();
            Assert.True(r.Read(), "Soko Radio Ljubovija must exist in 4.6.0 catalog");
            Assert.Equal("Serbia", r.GetString(1));
            Assert.Equal("Ljubovija", r.GetString(2));
            Assert.StartsWith("https://", r.GetString(3));
        }
    }

    [Fact]
    public void SettingsWindow_Has30FunctionalTabs_And_27CompleteLocalizations()
    {
        var root = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "SettingsWindow.xaml"));
        Assert.Contains("AutomationProperties.PositionInSet=\"30\"", xaml);
        Assert.Contains("AutomationProperties.SizeOfSet=\"30\"", xaml);
        Assert.Contains("x:Name=\"TabNetworkQuality\"", xaml);
        Assert.Contains("x:Name=\"TabDiagnosticsReporting\"", xaml);

        var locDir = Path.Combine(root, "Resources", "Localization");
        var en = JsonDocument.Parse(File.ReadAllText(Path.Combine(locDir, "en.json")));
        var enCount = en.RootElement.EnumerateObject().Count();
        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(27, files.Length);
        foreach (var f in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            Assert.Equal(enCount, doc.RootElement.EnumerateObject().Count());
            Assert.True(doc.RootElement.TryGetProperty("Settings_Cat_NetworkQuality", out _));
            Assert.True(doc.RootElement.TryGetProperty("Settings_Cat_DiagnosticsReporting", out _));
        }
    }
}
