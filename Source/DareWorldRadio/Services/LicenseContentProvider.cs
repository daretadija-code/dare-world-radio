// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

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
SOFTWARE LICENSE AND COPYRIGHT NOTICE — DARE WORLD RADIO

Application Name: Dare World Radio
Version: {AppVersion}
Release Date: {ReleaseDateIso}
Original Author & Copyright Owner: Darko Tadić – Dare
Copyright: Copyright © 2026 Darko Tadić – Dare
License: GNU General Public License v3.0 only (GPL-3.0-only)

1. Dare World Radio (Windows and Android) is the copyrighted original work of Darko Tadić – Dare.
2. Licensed under the GNU General Public License v3.0 only (GPL-3.0-only). Full text in LICENSE.
3. Distributed modified or derived versions must remain under GPL-3.0-only with full corresponding source code.
4. Removing, hiding, or altering existing copyright notices ("Darko Tadić – Dare"), LICENSE, COPYRIGHT, or NOTICE is prohibited.
5. Distributed modified versions must prominently state that they were modified and include the modification date.
6. The name "Dare World Radio" identifies the official software of Darko Tadić – Dare; unofficial forks must not misrepresent themselves as official releases.
7. Only the repository owner (@daretadija-code / Darko Tadić – Dare) approves changes to the official repositories and publishes official releases.
8. All radio stations and streams belong to their respective broadcasters; users are responsible for complying with applicable laws.
9. Provided "as is" without warranty of any kind (GNU GPL-3.0 Sections 15 and 16).
10. Legally binding terms are contained in the official GNU GPL-3.0 text (LICENSE) together with COPYRIGHT and NOTICE.

Author: Darko Tadić – Dare
E-mail: {AuthorEmail}
Telegram: {AuthorTelegramUrl}
GitHub: https://github.com/daretadija-code/dare-world-radio
""";
}
