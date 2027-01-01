// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using DareWorldRadio.Controls;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Version471Tests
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

    private static RadioStation MakeStation(string uuid, string name, string url, string country = "Bosnia and Herzegovina") =>
        new()
        {
            StationUuid = uuid,
            Name = name,
            Url = url,
            UrlResolved = url,
            Country = country,
            LastCheckOk = true
        };

    [Fact]
    public void SingleFavorite_AvazRadio_NextAndPrevious_TransitionToDifferentCatalogStationAndKeepStepping()
    {
        var avaz = MakeStation("fav-avaz", "AVAZ Radio", "https://stream.avaz.ba/live");
        var cat1 = MakeStation("cat-1", "Radio Beograd 1", "https://stream.rts.rs/rb1");
        var cat2 = MakeStation("cat-2", "BN Radio", "https://stream.radiobn.net/live");
        var cat3 = MakeStation("cat-3", "Radio Sarajevo", "https://stream.radiosarajevo.ba/live");

        var catalog = new List<RadioStation> { avaz, cat1, cat2, cat3 };
        var favs = new List<RadioStation> { avaz };

        // Click 1: Next from single favorite AVAZ Radio
        var step1 = PlaybackQueueNavigator.ResolveAdjacentStation(
            step: +1,
            currentStation: avaz,
            selectedStation: avaz,
            isPlayingFavoritesQueue: true,
            isInFavoritesSection: true,
            allFavorites: favs,
            activePlaybackQueue: favs,
            sectionList: favs,
            catalogFallback: catalog);

        Assert.NotNull(step1.TargetStation);
        Assert.NotEqual(avaz.StationUuid, step1.TargetStation!.StationUuid);
        Assert.Equal("cat-1", step1.TargetStation.StationUuid);
        Assert.True(step1.SwitchedFromSingleFavoriteToCatalog);
        Assert.False(step1.IsFavoritesQueue);

        // Click 2: Still viewing Favorites section, Next advances forward in catalog instead of snapping back to AVAZ
        var step2 = PlaybackQueueNavigator.ResolveAdjacentStation(
            step: +1,
            currentStation: step1.TargetStation,
            selectedStation: step1.TargetStation,
            isPlayingFavoritesQueue: step1.IsFavoritesQueue,
            isInFavoritesSection: true,
            allFavorites: favs,
            activePlaybackQueue: step1.UpdatedQueue,
            sectionList: favs,
            catalogFallback: catalog);

        Assert.NotNull(step2.TargetStation);
        Assert.Equal("cat-2", step2.TargetStation!.StationUuid);
        Assert.False(step2.IsFavoritesQueue);

        // Previous from single favorite AVAZ Radio also moves to a different station
        var prevFromFav = PlaybackQueueNavigator.ResolveAdjacentStation(
            step: -1,
            currentStation: avaz,
            selectedStation: avaz,
            isPlayingFavoritesQueue: true,
            isInFavoritesSection: true,
            allFavorites: favs,
            activePlaybackQueue: favs,
            sectionList: favs,
            catalogFallback: catalog);

        Assert.NotNull(prevFromFav.TargetStation);
        Assert.NotEqual(avaz.StationUuid, prevFromFav.TargetStation!.StationUuid);
        Assert.Equal("cat-3", prevFromFav.TargetStation.StationUuid);
        Assert.True(prevFromFav.SwitchedFromSingleFavoriteToCatalog);
    }

    [Fact]
    public void MultipleFavorites_WrapCleanlyForwardAndBackwardAndDeduplicate()
    {
        var f1 = MakeStation("f1", "AVAZ Radio", "https://stream.avaz.ba/live");
        var f2 = MakeStation("f2", "Radio Beograd 1", "https://stream.rts.rs/rb1");
        var f3 = MakeStation("f3", "Radio S", "https://stream.radios.rs/live");
        var favsWithDup = new List<RadioStation> { f1, f1, f2, f3 };

        var next1 = PlaybackQueueNavigator.ResolveAdjacentStation(
            step: +1, currentStation: f1, selectedStation: f1,
            isPlayingFavoritesQueue: true, isInFavoritesSection: true,
            allFavorites: favsWithDup, activePlaybackQueue: favsWithDup,
            sectionList: favsWithDup, catalogFallback: []);
        Assert.Equal("f2", next1.TargetStation?.StationUuid);
        Assert.True(next1.IsFavoritesQueue);
        Assert.False(next1.SwitchedFromSingleFavoriteToCatalog);
        Assert.Equal(3, next1.UpdatedQueue.Count);

        // Wrap last -> first
        var wrapNext = PlaybackQueueNavigator.ResolveAdjacentStation(
            step: +1, currentStation: f3, selectedStation: f3,
            isPlayingFavoritesQueue: true, isInFavoritesSection: true,
            allFavorites: favsWithDup, activePlaybackQueue: next1.UpdatedQueue,
            sectionList: favsWithDup, catalogFallback: []);
        Assert.Equal("f1", wrapNext.TargetStation?.StationUuid);

        // Wrap first -> last
        var wrapPrev = PlaybackQueueNavigator.ResolveAdjacentStation(
            step: -1, currentStation: f1, selectedStation: f1,
            isPlayingFavoritesQueue: true, isInFavoritesSection: true,
            allFavorites: favsWithDup, activePlaybackQueue: next1.UpdatedQueue,
            sectionList: favsWithDup, catalogFallback: []);
        Assert.Equal("f3", wrapPrev.TargetStation?.StationUuid);
    }

    [Fact]
    public void AutoSkipCoordinator_RespectsDisabledOfflineErrorsLoopLimitAndCatalogFallback()
    {
        var coord = new AutoSkipCoordinator(maxConsecutiveSkips: 3);
        var broken1 = MakeStation("b1", "Broken 1", "https://dead1.invalid/stream");
        var broken2 = MakeStation("b2", "Broken 2", "https://dead2.invalid/stream");
        var working = MakeStation("ok1", "Working Radio", "https://ok.example.com/stream");

        Assert.Equal(AutoSkipDecision.Disabled, coord.TryBeginAutoSkip(false, true, "Err_StreamUnavailable", broken1));
        Assert.Equal(AutoSkipDecision.Offline, coord.TryBeginAutoSkip(true, false, "Err_StreamUnavailable", broken1));
        Assert.Equal(AutoSkipDecision.NonSkippableError, coord.TryBeginAutoSkip(true, true, "Err_NoInternet", broken1));
        Assert.Equal(AutoSkipDecision.NonSkippableError, coord.TryBeginAutoSkip(true, true, "Err_AudioEngineInit", broken1));
        Assert.Equal(AutoSkipDecision.NonSkippableError, coord.TryBeginAutoSkip(true, true, "Rec_Err_PlaybackFailed", broken1));

        // Single-favorite broken station falls back automatically to working catalog station
        Assert.Equal(AutoSkipDecision.Proceed, coord.TryBeginAutoSkip(true, true, "Err_ConnectionTimeout", broken1));
        Assert.Equal(AutoSkipDecision.AlreadySkipping, coord.TryBeginAutoSkip(true, true, "Err_StreamUnavailable", broken1));

        var pick1 = coord.SelectNextCandidate(broken1, isPlayingFavoritesQueue: true, preferredQueue: [broken1], catalogFallback: [broken1, broken2, working]);
        Assert.Equal("b2", pick1.TargetStation?.StationUuid);
        Assert.True(pick1.UsedCatalogFallback);
        Assert.False(pick1.IsFavoritesQueue);
        coord.EndSkipAttempt();

        // Second consecutive broken station skips b1 & b2 and lands on working station
        Assert.Equal(AutoSkipDecision.Proceed, coord.TryBeginAutoSkip(true, true, "Err_StreamUnavailable", broken2));
        var pick2 = coord.SelectNextCandidate(broken2, isPlayingFavoritesQueue: false, preferredQueue: [broken1, broken2, working], catalogFallback: [working]);
        Assert.Equal("ok1", pick2.TargetStation?.StationUuid);
        coord.EndSkipAttempt();

        // Third skip succeeds, fourth hits loop limit
        Assert.Equal(AutoSkipDecision.Proceed, coord.TryBeginAutoSkip(true, true, "Err_StreamUnavailable", working));
        coord.EndSkipAttempt();
        Assert.Equal(AutoSkipDecision.LimitReached, coord.TryBeginAutoSkip(true, true, "Err_StreamUnavailable", working));

        // Reset restores clean state and increments generation
        var genBefore = coord.Generation;
        coord.Reset();
        Assert.False(coord.IsCurrentGeneration(genBefore));
        Assert.Equal(0, coord.ConsecutiveSkipCount);
        Assert.Equal(AutoSkipDecision.Proceed, coord.TryBeginAutoSkip(true, true, "Err_StreamUnavailable", broken1));
    }

    [Fact]
    public void Version471_MetadataLocalizationsAndLinuxRpmStatsAreSynchronized()
    {
        var root = FindRepoRoot();
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json"), Encoding.UTF8));
        Assert.Equal("4.7.1", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.7.1.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40701, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.7.1", vDoc.RootElement.GetProperty("releaseTag").GetString());
        Assert.Equal("all", vDoc.RootElement.GetProperty("releasePlatform").GetString());
        Assert.Equal("4.7.1", LicenseContentProvider.AppVersion);

        // RPM classification parity in GitHubDownloadStatsService
        Assert.Equal(
            ReleaseAssetKind.LinuxRpm,
            GitHubDownloadStatsService.ClassifyAsset("Dare-World-Radio-Linux-4.7.1-1.x86_64.rpm", "Linux"));

        // Verify MainWindow and SettingsWindow use AccessibleComboBox for JAWS/NVDA/Narrator ValuePattern support
        var mainXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "MainWindow.xaml"), Encoding.UTF8);
        var settingsXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "SettingsWindow.xaml"), Encoding.UTF8);
        Assert.Contains("<controls:AccessibleComboBox x:Name=\"ContinentFilterBox\"", mainXaml);
        Assert.Contains("<controls:AccessibleComboBox x:Name=\"CountryFilterBox\"", mainXaml);
        Assert.Contains("<controls:AccessibleComboBox x:Name=\"CityFilterBox\"", mainXaml);
        Assert.Contains("<controls:AccessibleComboBox x:Name=\"GenreFilterBox\"", mainXaml);
        Assert.Contains("<controls:AccessibleComboBox x:Name=\"LanguageFilterBox\"", mainXaml);
        Assert.Contains("<controls:AccessibleComboBox x:Name=\"CategoryFilterBox\"", mainXaml);
        Assert.DoesNotContain("<ComboBox ", mainXaml);
        Assert.DoesNotContain("<ComboBox ", settingsXaml);

        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        var requiredKeys = new[]
        {
            "Msg_SingleFavoriteSwitchedToCatalog",
            "Msg_AutoSkippingBrokenStation",
            "Msg_AutoSkipStoppedLimit",
            "Msg_AutoSkipNoWorkingStation"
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

    private sealed class SampleNamedModel
    {
        public string DisplayName { get; init; } = string.Empty;
        public override string ToString() => "SampleNamedModel.RawTypeName";
    }

    [Fact]
    public void AccessibleComboBox_ClosedNonEditable_ExposesUiaValuePatternAndUpdatesSelectionForJaws()
    {
        Exception? threadEx = null;
        var t = new Thread(() =>
        {
            try
            {
                // 1. OptionItem<string> ComboBox (exact pattern used by Continent/Country/City/Genre/Language/Category filters)
                var genreBox = new AccessibleComboBox
                {
                    ItemsSource = new[]
                    {
                        new DareWorldRadio.ViewModels.OptionItem<string>(string.Empty, "All"),
                        new DareWorldRadio.ViewModels.OptionItem<string>("pop", "Pop (2,410)"),
                        new DareWorldRadio.ViewModels.OptionItem<string>("rock", "Rock (1,820)")
                    },
                    SelectedIndex = 0
                };
                Assert.False(genreBox.IsEditable);
                Assert.False(genreBox.IsDropDownOpen);

                var peer = UIElementAutomationPeer.CreatePeerForElement(genreBox);
                Assert.NotNull(peer);
                Assert.Equal(AutomationControlType.ComboBox, peer!.GetAutomationControlType());

                var valueProvider = peer.GetPattern(PatternInterface.Value) as IValueProvider;
                Assert.NotNull(valueProvider);
                Assert.True(valueProvider!.IsReadOnly);
                Assert.Equal("All", valueProvider.Value);

                // Simulate user pressing Down Arrow on closed ComboBox without opening dropdown
                genreBox.SelectedIndex = 1;
                Assert.False(genreBox.IsDropDownOpen);
                Assert.Equal("Pop (2,410)", valueProvider.Value);

                genreBox.SelectedIndex = 2;
                Assert.Equal("Rock (1,820)", valueProvider.Value);

                // 2. DisplayMemberPath ComboBox (used in Settings & Dialogs)
                var modelBox = new AccessibleComboBox
                {
                    DisplayMemberPath = "DisplayName",
                    ItemsSource = new[]
                    {
                        new SampleNamedModel { DisplayName = "Standard" },
                        new SampleNamedModel { DisplayName = "Compact" }
                    },
                    SelectedIndex = 0
                };
                var modelPeer = UIElementAutomationPeer.CreatePeerForElement(modelBox);
                var modelValue = modelPeer!.GetPattern(PatternInterface.Value) as IValueProvider;
                Assert.NotNull(modelValue);
                Assert.Equal("Standard", modelValue!.Value);
                modelBox.SelectedIndex = 1;
                Assert.Equal("Compact", modelValue.Value);

                // 3. Explicit ComboBoxItem Content (used in SubmitStationWindow)
                var explicitBox = new AccessibleComboBox();
                explicitBox.Items.Add(new ComboBoxItem { Content = "Default Windows email client" });
                explicitBox.Items.Add(new ComboBoxItem { Content = "Mozilla Thunderbird" });
                explicitBox.SelectedIndex = 0;

                var explicitPeer = UIElementAutomationPeer.CreatePeerForElement(explicitBox);
                var explicitValue = explicitPeer!.GetPattern(PatternInterface.Value) as IValueProvider;
                Assert.NotNull(explicitValue);
                Assert.Equal("Default Windows email client", explicitValue!.Value);
                explicitBox.SelectedIndex = 1;
                Assert.Equal("Mozilla Thunderbird", explicitValue.Value);
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (threadEx is not null) throw new Exception("AccessibleComboBox STA UIA test failed.", threadEx);
    }
}
