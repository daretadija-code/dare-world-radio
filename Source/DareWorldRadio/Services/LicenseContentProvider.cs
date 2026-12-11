using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;

namespace DareWorldRadio.Services;

/// <summary>
/// Provides the official Dare World Radio software license text in all 17 supported languages
/// (18 locale variants including Serbian Latin and Cyrillic) and helper methods for opening links safely.
/// </summary>
public static class LicenseContentProvider
{
    public const string AppVersion = "3.7.0";
    public const string ReleaseDateIso = "2026-12-11";
    public const string AuthorEmail = "dare.tadija@gmail.com";
    public const string AuthorTelegramUrl = "https://t.me/Dare988";

    public static bool TryOpenExternalUri(string uri, LogService? log = null)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = uri,
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            log?.Warn($"Could not open external URI: {uri}", ex);
            return false;
        }
    }

    public static string GetLicenseText(string? languageCode)
    {
        var normalized = LocalizationService.NormalizeLanguageCode(languageCode);
        var text = TryLoadEmbeddedLicense(normalized)
                   ?? TryLoadEmbeddedLicense("en")
                   ?? FallbackLicenseEn;
        return text;
    }

    private static string? TryLoadEmbeddedLicense(string langCode)
    {
        var asm = typeof(LicenseContentProvider).Assembly;
        var resourceName = $"DareWorldRadio.Licenses.License_{langCode}.txt";
        using var stream = asm.GetManifestResourceStream(resourceName);
        if (stream is null) return null;
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var content = reader.ReadToEnd();
        return string.IsNullOrWhiteSpace(content) ? null : content;
    }

    private const string FallbackLicenseEn = $"""
END-USER SOFTWARE LICENSE AGREEMENT — DARE WORLD RADIO

Application Name: Dare World Radio
Version: {AppVersion}
Release Date: {ReleaseDateIso}
Author & Copyright Owner: Darko Tadić
Copyright: © 2026 Darko Tadić. All rights reserved.

1. Dare World Radio is the copyrighted original work of Darko Tadić.
2. Free personal and non-commercial use without registration or fees.
3. Unauthorized copying, modification, repackaging, or redistribution under another name is prohibited.
4. Copyright notices and author attribution must not be removed or altered.
5. Commercial sale or rental without prior written consent is prohibited.
6. The user is responsible for complying with applicable laws when listening to internet radio streams.
7. All radio stations and streams belong to their respective broadcasters.
8. Provided "as is" without warranty of continuous stream availability.
9. The author reserves the right to develop and release future versions.
10. Installing or using the application confirms acceptance of these terms.

Author: Darko Tadić
E-mail: {AuthorEmail}
Telegram: {AuthorTelegramUrl}
""";
}
