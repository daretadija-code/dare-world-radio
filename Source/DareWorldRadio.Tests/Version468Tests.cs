// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DareWorldRadio.Controls;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using DareWorldRadio.ViewModels;
using Xunit;

namespace DareWorldRadio.Tests;

[Collection("WpfUi")]
public sealed class Version468Tests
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
        throw new DirectoryNotFoundException("Could not locate Dare World Radio repo root.");
    }

    [Fact]
    public void AccessibilityService_CoalescesRapidPoliteBurst_AndDeliversAssertivePromptly()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "DWR_A11y468_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                _ = System.Windows.Application.Current ?? new System.Windows.Application();
                var currentDispatcher = Dispatcher.CurrentDispatcher;
                var paths = new AppPaths(tempDir);
                var log = new LogService(paths);
                var settings = new SettingsService(paths, log);
                using var a11y = new AccessibilityService(settings)
                {
                    PoliteCoalesceDelayMs = 60,
                    MinUiaRaiseIntervalMs = 60
                };

                var host = new Window
                {
                    Width = 200,
                    Height = 120,
                    WindowStyle = WindowStyle.None,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Opacity = 0.01
                };
                var polite = new TextBlock { Visibility = Visibility.Visible };
                var assertive = new TextBlock { Visibility = Visibility.Visible };
                var panel = new StackPanel();
                panel.Children.Add(polite);
                panel.Children.Add(assertive);
                host.Content = panel;
                host.Show();
                PumpDispatcher(currentDispatcher, 40);

                a11y.RegisterLiveRegions(polite, assertive);

                var announced = new List<(string Message, bool Assertive)>();
                a11y.Announced += (m, a) => announced.Add((m, a));

                // Simulate rapid station-startup burst: Connecting -> Buffering -> Playing
                a11y.AnnouncePlayback("Povezivanje Radio Beograd 1");
                a11y.AnnouncePlayback("Baferovanje Radio Beograd 1");
                a11y.AnnouncePlayback("Pokrenuta stanica: Radio Beograd 1");

                // All 3 fired the logical Announced event immediately
                Assert.Equal(3, announced.Count);
                // Rapid polite messages were coalesced instead of flooding NVDA with 3 UIA LiveRegionChanged bursts
                Assert.True(a11y.CoalescedCount >= 2, $"Expected >=2 coalesced polite bursts, got {a11y.CoalescedCount}");

                PumpDispatcher(currentDispatcher, 220);

                Assert.Equal(1, a11y.UiaRaiseCount);
                Assert.Contains("Pokrenuta stanica: Radio Beograd 1", polite.Text);

                // Assertive errors must cancel stale polite work and deliver to the assertive live region
                a11y.AnnouncePlayback("Stara polite najava");
                a11y.AnnounceError("Strim trenutno nije dostupan");
                PumpDispatcher(currentDispatcher, 180);

                Assert.Contains("Strim trenutno nije dostupan", assertive.Text);
                Assert.Equal(2, a11y.UiaRaiseCount);

                host.Close();
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
            throw new Exception("AccessibilityService NVDA coalescing test failed.", threadEx);
    }

    [Fact]
    public void AudioEqualizerIndicator_IsHiddenFromUiaTree_AndUsesLayoutFreeScaleTransform()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            try
            {
                _ = System.Windows.Application.Current ?? new System.Windows.Application();
                var indicator = new AudioEqualizerIndicator();
                indicator.Measure(new System.Windows.Size(60, 22));
                indicator.Arrange(new Rect(0, 0, 60, 22));
                indicator.UpdateLayout();

                var peer = UIElementAutomationPeer.CreatePeerForElement(indicator);
                Assert.NotNull(peer);
                Assert.False(peer!.IsControlElement(), "Decorative AudioEqualizerIndicator must not appear in UIA Control View.");
                Assert.False(peer.IsContentElement(), "Decorative AudioEqualizerIndicator must not appear in UIA Content View.");
                Assert.Empty(peer.GetChildren());

                foreach (var barName in new[] { "Bar1", "Bar2", "Bar3", "Bar4", "Bar5" })
                {
                    var bar = indicator.FindName(barName) as Border;
                    Assert.NotNull(bar);
                    Assert.Equal(22.0, bar!.Height);
                    Assert.IsType<ScaleTransform>(bar.RenderTransform);
                }
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
            throw new Exception("AudioEqualizerIndicator UIA/layout test failed.", threadEx);
    }

    [Fact]
    public void WindowsMediaControlsService_DeduplicatesIdenticalSnapshots()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_Smtc468_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            using var smtc = new WindowsMediaControlsService(log);

            // Repeated identical Connecting/Buffering snapshots map to the same SMTC Changing state
            smtc.UpdateSystemMediaDisplay("Radio Beograd 1", "", "", PlaybackStatus.Connecting);
            smtc.UpdateSystemMediaDisplay("Radio Beograd 1", "", "", PlaybackStatus.Buffering);
            smtc.UpdateSystemMediaDisplay("Radio Beograd 1", "", "", PlaybackStatus.Buffering);
            Assert.Equal(1, smtc.SmtcUpdateCount);

            // Transition to Playing increments once; duplicate Playing calls are deduplicated
            smtc.UpdateSystemMediaDisplay("Radio Beograd 1", "", "", PlaybackStatus.Playing);
            smtc.UpdateSystemMediaDisplay("Radio Beograd 1", "", "", PlaybackStatus.Playing);
            Assert.Equal(2, smtc.SmtcUpdateCount);

            // New track metadata increments once; duplicate metadata is deduplicated
            smtc.UpdateSystemMediaDisplay("Radio Beograd 1", "Zdravko Čolić", "Ti si mi u krvi", PlaybackStatus.Playing);
            smtc.UpdateSystemMediaDisplay("Radio Beograd 1", "Zdravko Čolić", "Ti si mi u krvi", PlaybackStatus.Playing);
            Assert.Equal(3, smtc.SmtcUpdateCount);
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task RadioPlayerService_HandlesRapidStartSwitchStop_WithoutCallbackDeadlock()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_Vlc468_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var wav1 = Path.Combine(tempDir, "station1.wav");
            var wav2 = Path.Combine(tempDir, "station2.wav");
            WriteQuietWav(wav1, seconds: 3);
            WriteQuietWav(wav2, seconds: 3);

            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var settings = new SettingsService(paths, log);
            var db = new DatabaseService(paths, log);

            using var player = new RadioPlayerService(log, db, settings);
            var states = new List<PlaybackStatus>();
            var reachedPlaying = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            // Simulate a subscriber interacting back with player properties on Playing (used to risk LibVLC re-entrancy deadlock)
            player.StateChanged += (_, args) =>
            {
                lock (states) states.Add(args.Status);
                if (args.Status == PlaybackStatus.Playing)
                {
                    player.SetVolume(70);
                    reachedPlaying.TrySetResult(true);
                }
            };

            await player.InitializeAsync();
            await player.PlayLocalFileAsync(wav1, "Test Station 1");

            var completed = await Task.WhenAny(reachedPlaying.Task, Task.Delay(5000));
            Assert.True(completed == reachedPlaying.Task, "Playback should enter Playing without LibVLC callback deadlock.");

            // Switch immediately to second stream and stop cleanly without hanging
            await player.PlayLocalFileAsync(wav2, "Test Station 2");
            await Task.Delay(300);
            await player.StopAsync();

            Assert.Equal(PlaybackStatus.Stopped, player.Status);
            Assert.Equal(70, player.Volume);
            Assert.Equal(84, RadioPlayerService.MapUiVolumeToLibVlcVolume(player.Volume));
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void MainViewModel_SuppressesFocusedStationAccessibleLabelChurnDuringBufferingTicks()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "DWR_Vm468_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var paths = new AppPaths(tempDir);
            var log = new LogService(paths);
            var settings = new SettingsService(paths, log);
            var loc = new LocalizationService(paths, log);
            loc.SetLanguage("sr-Latn");
            using var a11y = new AccessibilityService(settings);
            var theme = new ThemeService();
            var db = new DatabaseService(paths, log);
            using var api = new RadioBrowserApiService(log);
            using var player = new RadioPlayerService(log, db, settings);
            using var recorder = new RecordingService(paths, settings, log);
            using var updater = new UpdateService(paths, log);
            using var voice = new VoiceCommandService(paths, log);
            using var vm = new MainViewModel(db, api, player, recorder, updater, voice, settings, loc, a11y, theme, log);
            vm.ForceSynchronousUiUpdates = true;

            var station = new RadioStation
            {
                StationUuid = "nvda-test-1",
                Name = "Radio Beograd 1",
                Url = "https://stream.example.rs/rb1.mp3",
                Country = "Serbia",
                CountryCode = "RS",
                Codec = "MP3",
                Bitrate = 128
            };
            vm.Stations.Add(station);
            vm.SelectedStation = station;

            var accessibleLabelChanges = 0;
            station.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(RadioStation.AccessibleLabel))
                    accessibleLabelChanges++;
            };

            // Invoke private OnPlayerStateChanged via reflection to simulate rapid Buffering 0% -> 20% -> 50% -> 80% -> Playing
            var method = typeof(MainViewModel).GetMethod("OnPlayerStateChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(method);

            method!.Invoke(vm, [player, new PlaybackStateChangedEventArgs { Status = PlaybackStatus.Connecting, Station = station, MessageKey = "Status_Connecting" }]);
            var changesAfterConnect = accessibleLabelChanges;

            foreach (var pct in new[] { "0%", "20%", "50%", "80%" })
            {
                method.Invoke(vm, [player, new PlaybackStateChangedEventArgs { Status = PlaybackStatus.Buffering, Station = station, MessageKey = "Status_Buffering", Detail = pct }]);
            }

            // Buffering percentage ticks must cause ZERO AccessibleLabel changes on the focused ListBoxItem
            Assert.Equal(changesAfterConnect, accessibleLabelChanges);
            Assert.DoesNotContain("%", station.AccessibleLabel);
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void Version468_WindowsOnlyMetadata_All27Locales_AndHistoryAreConsistent()
    {
        var root = FindRepoRoot();

        // 1. Central version.json: Windows-only 4.6.9, Android untouched at 40607
        using var vDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "version.json"), Encoding.UTF8));
        Assert.Equal("4.6.9", vDoc.RootElement.GetProperty("version").GetString());
        Assert.Equal("4.6.9.0", vDoc.RootElement.GetProperty("assemblyVersion").GetString());
        Assert.Equal(40607, vDoc.RootElement.GetProperty("androidVersionCode").GetInt32());
        Assert.Equal("v4.6.9", vDoc.RootElement.GetProperty("releaseTag").GetString());
        Assert.Equal("windows", vDoc.RootElement.GetProperty("releasePlatform").GetString());

        // 2. AppVersion, csproj, Inno Setup, MainWindow title
        Assert.Equal("4.6.9", LicenseContentProvider.AppVersion);
        var csproj = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "DareWorldRadio.csproj"), Encoding.UTF8);
        Assert.Contains("<Version>4.6.9</Version>", csproj);
        var iss = File.ReadAllText(Path.Combine(root, "Installer", "DareWorldRadio.iss"), Encoding.UTF8);
        Assert.Contains("#define MyAppVersion \"4.6.9\"", iss);
        var mainXaml = File.ReadAllText(Path.Combine(root, "Source", "DareWorldRadio", "Views", "MainWindow.xaml"), Encoding.UTF8);
        Assert.Contains("Title=\"Dare World Radio 4.6.9\"", mainXaml);

        // 3. Version history: 4.6.9 & 4.6.8 are Windows-only; 4.6.7 retains all 3 platforms
        var paths = new AppPaths(root);
        var log = new LogService(paths);
        var hist = new VersionHistoryService(log);
        Assert.NotNull(hist.LatestRelease);
        Assert.Equal("4.6.9", hist.LatestRelease!.Version);
        Assert.Single(hist.LatestRelease.Platforms);
        Assert.Contains("windows", hist.LatestRelease.Platforms, StringComparer.OrdinalIgnoreCase);

        var rel468 = Assert.Single(hist.Releases, r => r.Version == "4.6.8");
        Assert.Single(rel468.Platforms);
        Assert.Contains("windows", rel468.Platforms, StringComparer.OrdinalIgnoreCase);

        var rel467 = hist.Releases.FirstOrDefault(r => r.Version == "4.6.7");
        Assert.NotNull(rel467);
        Assert.Contains("windows", rel467!.Platforms, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("android", rel467.Platforms, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("linux", rel467.Platforms, StringComparer.OrdinalIgnoreCase);

        // 4. All 27 locales updated to 4.6.9
        var locFiles = Directory.GetFiles(Path.Combine(root, "Resources", "Localization"), "*.json");
        Assert.Equal(27, locFiles.Length);
        foreach (var file in locFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file, Encoding.UTF8));
            Assert.Equal("4.6.9", doc.RootElement.GetProperty("App_Version").GetString());
        }
    }

    private static void PumpDispatcher(Dispatcher dispatcher, int durationMs)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(durationMs)
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void WriteQuietWav(string path, int seconds)
    {
        const int sampleRate = 44100;
        const short channels = 2;
        const short bitsPerSample = 16;
        var dataBytes = sampleRate * channels * (bitsPerSample / 8) * seconds;
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);
        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1);
        bw.Write(channels);
        bw.Write(sampleRate);
        bw.Write(sampleRate * channels * (bitsPerSample / 8));
        bw.Write((short)(channels * (bitsPerSample / 8)));
        bw.Write(bitsPerSample);
        bw.Write("data"u8);
        bw.Write(dataBytes);
        var samples = sampleRate * seconds;
        for (var i = 0; i < samples; i++)
        {
            var val = (short)(Math.Sin(2.0 * Math.PI * 440.0 * i / sampleRate) * 60);
            bw.Write(val);
            bw.Write(val);
        }
    }
}
