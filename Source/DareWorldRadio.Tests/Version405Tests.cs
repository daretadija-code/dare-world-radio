// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using DareWorldRadio.Models;
using DareWorldRadio.Services;
using Xunit;

namespace DareWorldRadio.Tests;

public class Version405Tests
{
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
        throw new InvalidOperationException("Could not locate repository root.");
    }

    [Fact]
    public void Version405_BalkanCountries_ContainsAll10BalkanCountriesInOrder()
    {
        var sample = new List<FacetCount>
        {
            new() { Key = "Serbia", CountryCode = "RS", DisplayName = "Srbija", Count = 400 },
            new() { Key = "Croatia", CountryCode = "HR", DisplayName = "Hrvatska", Count = 250 },
            new() { Key = "Bulgaria", CountryCode = "BG", DisplayName = "Bugarska", Count = 180 },
            new() { Key = "Greece", CountryCode = "GR", DisplayName = "Grčka", Count = 500 },
            new() { Key = "Romania", CountryCode = "RO", DisplayName = "Rumunija", Count = 320 },
            new() { Key = "Albania", CountryCode = "AL", DisplayName = "Albanija", Count = 75 },
            new() { Key = "Germany", CountryCode = "DE", DisplayName = "Nemačka", Count = 3000 },
        };

        var balkan = CountryMenuOrganizer.BuildBalkanCountries(sample);
        Assert.Equal(10, balkan.Count);
        Assert.Equal(
            new[] { "RS", "ME", "BA", "SI", "MK", "HR", "AL", "BG", "GR", "RO" },
            balkan.Select(x => x.CountryCode).ToArray());
        Assert.Equal(400, balkan[0].Count);
        Assert.Equal(180, balkan[7].Count);
        Assert.Equal(500, balkan[8].Count);
        Assert.Equal(320, balkan[9].Count);
    }

    [Fact]
    public void Version405_AlternativeMenuLabel_RemovesTapinRadioAcrossAll23Locales()
    {
        var locDir = Path.Combine(FindRepoRoot(), "Resources", "Localization");
        var files = Directory.GetFiles(locDir, "*.json");
        Assert.Equal(23, files.Length);

        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var classic = doc.RootElement.GetProperty("MenuLayout_Classic").GetString() ?? "";
            Assert.False(string.IsNullOrWhiteSpace(classic), $"MenuLayout_Classic missing in {Path.GetFileName(file)}");
            Assert.DoesNotContain("tapin", classic, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("тапин", classic, StringComparison.OrdinalIgnoreCase);

            var metaUnavailable = doc.RootElement.GetProperty("Player_MetadataUnavailable").GetString() ?? "";
            Assert.False(string.IsNullOrWhiteSpace(metaUnavailable), $"Player_MetadataUnavailable missing in {Path.GetFileName(file)}");

            var xyTitle = doc.RootElement.GetProperty("Card_XyBalkan_Title").GetString() ?? "";
            Assert.False(string.IsNullOrWhiteSpace(xyTitle), $"Card_XyBalkan_Title missing in {Path.GetFileName(file)}");
        }

        using var srDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(locDir, "sr-Latn.json")));
        Assert.Equal("Alternativni meni – klasična gornja traka", srDoc.RootElement.GetProperty("MenuLayout_Classic").GetString());
    }

    [Fact]
    public async Task Version405_LiveIcyMetadataPoller_ExtractsArtistAndSongWithoutRecording()
    {
        const int metaInt = 16;
        var audioBytes = new byte[metaInt];
        var icyMetaText = "StreamTitle='Zdravko Čolić - Ti si mi u krvi';";
        var icyBytes = Encoding.UTF8.GetBytes(icyMetaText);
        var blocks = (icyBytes.Length + 15) / 16;
        var paddedMeta = new byte[blocks * 16];
        Buffer.BlockCopy(icyBytes, 0, paddedMeta, 0, icyBytes.Length);

        using var payload = new MemoryStream();
        payload.Write(audioBytes, 0, audioBytes.Length);
        payload.WriteByte((byte)blocks);
        payload.Write(paddedMeta, 0, paddedMeta.Length);

        using var handler = new FakeIcyHandler(metaInt, payload.ToArray());
        using var http = new HttpClient(handler);

        var (hasMetaInt, streamTitle) = await RadioPlayerService.ProbeSingleIcyMetadataAsync(
            http, "http://example.test/live.mp3", CancellationToken.None);

        Assert.True(hasMetaInt);
        Assert.Equal("Zdravko Čolić - Ti si mi u krvi", streamTitle);

        var parsed = NowPlayingMetadataParser.Parse(streamTitle, stationName: "Radio Test");
        Assert.True(parsed.HasTrackInfo);
        Assert.Equal("Zdravko Čolić", parsed.Artist);
        Assert.Equal("Ti si mi u krvi", parsed.Title);
    }

    [Fact]
    public async Task Version405_LiveIcyMetadataPoller_ReportsUnavailableWhenNoIcyMetaIntHeader()
    {
        using var handler = new FakeIcyHandler(metaInt: 0, Array.Empty<byte>());
        using var http = new HttpClient(handler);

        var (hasMetaInt, streamTitle) = await RadioPlayerService.ProbeSingleIcyMetadataAsync(
            http, "http://example.test/noicy.mp3", CancellationToken.None);

        Assert.False(hasMetaInt);
        Assert.Equal(string.Empty, streamTitle);
    }

    [Fact]
    public void Version405_MainWindowXaml_ContainsRestoredCardsMenuItemsAndMetadataNotice()
    {
        var xaml = File.ReadAllText(Path.Combine(FindRepoRoot(), "Source", "DareWorldRadio", "Views", "MainWindow.xaml"));
        Assert.Contains("HomeCardXyBalkan", xaml);
        Assert.Contains("HeaderEqualizerButton", xaml);
        Assert.Contains("MetadataUnavailableBarText", xaml);
        Assert.Contains("Nav_RecentlyPlayed", xaml);
        Assert.Contains("OpenXyBalkanCommand", xaml);
        Assert.Contains("TabAdminSubmissions", xaml);
    }

    private sealed class FakeIcyHandler(int metaInt, byte[] body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.True(request.Headers.Contains("Icy-MetaData"));
            var resp = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(body)
            };
            if (metaInt > 0)
            {
                resp.Headers.TryAddWithoutValidation("icy-metaint", metaInt.ToString());
            }
            return Task.FromResult(resp);
        }
    }
}
