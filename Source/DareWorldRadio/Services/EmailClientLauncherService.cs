// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.IO;
using System.Text;
using DareWorldRadio.Models;
using Microsoft.Win32;

namespace DareWorldRadio.Services;

public sealed record EmailComposePayload(
    string Recipient,
    string Subject,
    string Body,
    string MailtoUrl);

public sealed record EmailClientLaunchResult(
    bool Success,
    bool ClientNotFound,
    ProposalEmailClient Client,
    string? ResolvedExecutablePath = null,
    string? ErrorMessage = null);

/// <summary>
/// Launches the user-selected Windows email client (Default Windows Mail app, Microsoft Outlook — classic or New Outlook,
/// or Mozilla Thunderbird) with a pre-filled UTF-8 station proposal message.
/// </summary>
public sealed class EmailClientLauncherService
{
    private readonly LogService? _log;
    private readonly Func<string?> _classicOutlookResolver;
    private readonly Func<string?> _newOutlookResolver;
    private readonly Func<string?> _thunderbirdResolver;
    private readonly Func<ProcessStartInfo, bool> _processStarter;
    private readonly Func<string, string> _draftEmlWriter;

    public EmailClientLauncherService(
        LogService? log = null,
        Func<string?>? classicOutlookResolver = null,
        Func<string?>? newOutlookResolver = null,
        Func<string?>? thunderbirdResolver = null,
        Func<ProcessStartInfo, bool>? processStarter = null,
        Func<string, string>? draftEmlWriter = null)
    {
        _log = log;
        _classicOutlookResolver = classicOutlookResolver ?? FindClassicOutlookExecutable;
        _newOutlookResolver = newOutlookResolver ?? FindNewOutlookExecutable;
        _thunderbirdResolver = thunderbirdResolver ?? FindThunderbirdExecutable;
        _processStarter = processStarter ?? StartProcessDefault;
        _draftEmlWriter = draftEmlWriter ?? WriteTempDraftEml;
    }

    public static EmailComposePayload BuildProposalPayload(StationSubmissionDraft draft) => new(
        Recipient: StationProblemReportService.AdminContactEmail,
        Subject: GitHubSubmissionService.BuildProposalEmailSubject(draft),
        Body: GitHubSubmissionService.BuildProposalEmailBody(draft),
        MailtoUrl: GitHubSubmissionService.BuildZeroGitHubMailtoUrl(draft));

    public EmailClientLaunchResult Launch(ProposalEmailClient client, EmailComposePayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        return client switch
        {
            ProposalEmailClient.MicrosoftOutlook => LaunchOutlook(payload),
            ProposalEmailClient.MozillaThunderbird => LaunchThunderbird(payload),
            _ => LaunchDefaultWindowsMail(payload)
        };
    }

    private EmailClientLaunchResult LaunchDefaultWindowsMail(EmailComposePayload payload)
    {
        var psi = new ProcessStartInfo
        {
            FileName = payload.MailtoUrl,
            UseShellExecute = true
        };
        try
        {
            var started = _processStarter(psi);
            return started
                ? new EmailClientLaunchResult(true, false, ProposalEmailClient.DefaultWindows)
                : new EmailClientLaunchResult(false, false, ProposalEmailClient.DefaultWindows, null, "Default Windows mail handler did not start.");
        }
        catch (Exception ex)
        {
            _log?.Warn("Could not open default Windows email client via mailto.", ex);
            return new EmailClientLaunchResult(false, false, ProposalEmailClient.DefaultWindows, null, ex.Message);
        }
    }

    private EmailClientLaunchResult LaunchOutlook(EmailComposePayload payload)
    {
        // 1. Prefer Classic Microsoft Outlook (OUTLOOK.EXE) which supports /c ipm.note /m natively
        var classicPath = _classicOutlookResolver();
        if (!string.IsNullOrWhiteSpace(classicPath))
        {
            var psi = new ProcessStartInfo
            {
                FileName = classicPath,
                UseShellExecute = false
            };
            foreach (var arg in BuildClassicOutlookArgumentList(payload))
            {
                psi.ArgumentList.Add(arg);
            }

            try
            {
                var started = _processStarter(psi);
                return started
                    ? new EmailClientLaunchResult(true, false, ProposalEmailClient.MicrosoftOutlook, classicPath)
                    : new EmailClientLaunchResult(false, false, ProposalEmailClient.MicrosoftOutlook, classicPath, "Classic Microsoft Outlook did not start.");
            }
            catch (Exception ex)
            {
                _log?.Warn($"Could not start Classic Outlook at {classicPath}.", ex);
                return new EmailClientLaunchResult(false, false, ProposalEmailClient.MicrosoftOutlook, classicPath, ex.Message);
            }
        }

        // 2. Fall back to New Outlook for Windows (olk.exe) using an X-Unsent UTF-8 .eml draft file
        var newOutlookPath = _newOutlookResolver();
        if (!string.IsNullOrWhiteSpace(newOutlookPath))
        {
            try
            {
                var emlContent = BuildDraftEmlContent(payload);
                var emlPath = _draftEmlWriter(emlContent);
                var psi = new ProcessStartInfo
                {
                    FileName = newOutlookPath,
                    UseShellExecute = false
                };
                psi.ArgumentList.Add(emlPath);
                var started = _processStarter(psi);
                return started
                    ? new EmailClientLaunchResult(true, false, ProposalEmailClient.MicrosoftOutlook, newOutlookPath)
                    : new EmailClientLaunchResult(false, false, ProposalEmailClient.MicrosoftOutlook, newOutlookPath, "New Outlook did not start.");
            }
            catch (Exception ex)
            {
                _log?.Warn($"Could not start New Outlook at {newOutlookPath}.", ex);
                return new EmailClientLaunchResult(false, false, ProposalEmailClient.MicrosoftOutlook, newOutlookPath, ex.Message);
            }
        }

        return new EmailClientLaunchResult(
            Success: false,
            ClientNotFound: true,
            Client: ProposalEmailClient.MicrosoftOutlook,
            ResolvedExecutablePath: null,
            ErrorMessage: "Microsoft Outlook was not found on this computer.");
    }

    private EmailClientLaunchResult LaunchThunderbird(EmailComposePayload payload)
    {
        var thunderbirdPath = _thunderbirdResolver();
        if (string.IsNullOrWhiteSpace(thunderbirdPath))
        {
            return new EmailClientLaunchResult(
                Success: false,
                ClientNotFound: true,
                Client: ProposalEmailClient.MozillaThunderbird,
                ResolvedExecutablePath: null,
                ErrorMessage: "Mozilla Thunderbird was not found on this computer.");
        }

        var psi = new ProcessStartInfo
        {
            FileName = thunderbirdPath,
            UseShellExecute = false
        };
        foreach (var arg in BuildThunderbirdArgumentList(payload))
        {
            psi.ArgumentList.Add(arg);
        }

        try
        {
            var started = _processStarter(psi);
            return started
                ? new EmailClientLaunchResult(true, false, ProposalEmailClient.MozillaThunderbird, thunderbirdPath)
                : new EmailClientLaunchResult(false, false, ProposalEmailClient.MozillaThunderbird, thunderbirdPath, "Mozilla Thunderbird did not start.");
        }
        catch (Exception ex)
        {
            _log?.Warn($"Could not start Mozilla Thunderbird at {thunderbirdPath}.", ex);
            return new EmailClientLaunchResult(false, false, ProposalEmailClient.MozillaThunderbird, thunderbirdPath, ex.Message);
        }
    }

    /// <summary>
    /// Builds Classic Outlook arguments: /c ipm.note /m "recipient?subject=...&amp;body=..."
    /// </summary>
    public static IReadOnlyList<string> BuildClassicOutlookArgumentList(EmailComposePayload payload)
    {
        var mailto = (payload.MailtoUrl ?? string.Empty).Trim();
        var withoutScheme = mailto.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
            ? mailto["mailto:".Length..]
            : $"{payload.Recipient}?subject={Uri.EscapeDataString(payload.Subject)}&body={Uri.EscapeDataString(payload.Body)}";
        return ["/c", "ipm.note", "/m", withoutScheme];
    }

    /// <summary>
    /// Builds Mozilla Thunderbird arguments using UTF-8 percent-encoded mailto: URI so diacritics and Cyrillic never corrupt on Windows.
    /// </summary>
    public static IReadOnlyList<string> BuildThunderbirdArgumentList(EmailComposePayload payload)
    {
        var mailto = !string.IsNullOrWhiteSpace(payload.MailtoUrl)
            ? payload.MailtoUrl.Trim()
            : $"mailto:{payload.Recipient}?subject={Uri.EscapeDataString(payload.Subject)}&body={Uri.EscapeDataString(payload.Body)}";
        return ["-osint", "-compose", mailto];
    }

    /// <summary>
    /// Builds an RFC 5322 + RFC 2047 UTF-8 draft .eml message with X-Unsent: 1 for New Outlook (olk.exe).
    /// </summary>
    public static string BuildDraftEmlContent(EmailComposePayload payload)
    {
        var recipient = SanitizeHeaderValue(payload.Recipient);
        var subjectB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload.Subject ?? string.Empty));
        var bodyNormalized = (payload.Body ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        var bodyB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(bodyNormalized), Base64FormattingOptions.InsertLineBreaks);

        var sb = new StringBuilder();
        sb.Append("X-Unsent: 1\r\n");
        sb.Append("To: ").Append(recipient).Append("\r\n");
        sb.Append("Subject: =?UTF-8?B?").Append(subjectB64).Append("?=\r\n");
        sb.Append("MIME-Version: 1.0\r\n");
        sb.Append("Content-Type: text/plain; charset=utf-8\r\n");
        sb.Append("Content-Transfer-Encoding: base64\r\n");
        sb.Append("\r\n");
        sb.Append(bodyB64).Append("\r\n");
        return sb.ToString();
    }

    public static string? ExtractExecutableFromCommand(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return null;
        var expanded = Environment.ExpandEnvironmentVariables(commandLine.Trim());
        if (expanded.StartsWith('"'))
        {
            var closing = expanded.IndexOf('"', 1);
            if (closing > 1)
            {
                return expanded[1..closing].Trim();
            }
        }

        var exeIdx = expanded.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIdx > 0)
        {
            return expanded[..(exeIdx + 4)].Trim();
        }

        var firstSpace = expanded.IndexOf(' ');
        return (firstSpace > 0 ? expanded[..firstSpace] : expanded).Trim();
    }

    public static string? FindClassicOutlookExecutable()
    {
        var regPath = TryReadAppPathFromRegistry("OUTLOOK.EXE")
            ?? TryReadMailClientCommandFromRegistry("Microsoft Outlook");
        if (!string.IsNullOrWhiteSpace(regPath) && File.Exists(regPath))
            return regPath;

        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var candidates = new[]
        {
            Path.Combine(pf, "Microsoft Office", "root", "Office16", "OUTLOOK.EXE"),
            Path.Combine(pf86, "Microsoft Office", "root", "Office16", "OUTLOOK.EXE"),
            Path.Combine(pf, "Microsoft Office", "Office16", "OUTLOOK.EXE"),
            Path.Combine(pf86, "Microsoft Office", "Office16", "OUTLOOK.EXE"),
            Path.Combine(pf, "Microsoft Office", "root", "Office15", "OUTLOOK.EXE"),
            Path.Combine(pf86, "Microsoft Office", "root", "Office15", "OUTLOOK.EXE"),
            Path.Combine(pf, "Microsoft Office", "Office15", "OUTLOOK.EXE"),
            Path.Combine(pf86, "Microsoft Office", "Office15", "OUTLOOK.EXE"),
            Path.Combine(pf, "Microsoft Office", "Office14", "OUTLOOK.EXE"),
            Path.Combine(pf86, "Microsoft Office", "Office14", "OUTLOOK.EXE")
        };

        foreach (var path in candidates)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                return path;
        }

        return TryFindOnPath("OUTLOOK.EXE");
    }

    public static string? FindNewOutlookExecutable()
    {
        var regPath = TryReadAppPathFromRegistry("olk.exe");
        if (!string.IsNullOrWhiteSpace(regPath) && File.Exists(regPath))
            return regPath;

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            var aliasPath = Path.Combine(localAppData, "Microsoft", "WindowsApps", "olk.exe");
            if (File.Exists(aliasPath))
                return aliasPath;
        }

        return TryFindOnPath("olk.exe");
    }

    public static string? FindThunderbirdExecutable()
    {
        var regPath = TryReadAppPathFromRegistry("thunderbird.exe")
            ?? TryReadMailClientCommandFromRegistry("Mozilla Thunderbird");
        if (!string.IsNullOrWhiteSpace(regPath) && File.Exists(regPath))
            return regPath;

        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        var candidates = new[]
        {
            Path.Combine(pf, "Mozilla Thunderbird", "thunderbird.exe"),
            Path.Combine(pf86, "Mozilla Thunderbird", "thunderbird.exe"),
            Path.Combine(localAppData, "Mozilla Thunderbird", "thunderbird.exe")
        };

        foreach (var path in candidates)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                return path;
        }

        return TryFindOnPath("thunderbird.exe");
    }

    private static string? TryReadAppPathFromRegistry(string exeName)
    {
        var subKey = $@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{exeName}";
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using var key = root.OpenSubKey(subKey);
                var raw = key?.GetValue(null) as string;
                var candidate = ExtractExecutableFromCommand(raw);
                if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                    return candidate;
            }
            catch { }
        }

        try
        {
            using var key32 = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\{exeName}");
            var raw = key32?.GetValue(null) as string;
            var candidate = ExtractExecutableFromCommand(raw);
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                return candidate;
        }
        catch { }

        return null;
    }

    private static string? TryReadMailClientCommandFromRegistry(string clientKeyName)
    {
        var subKeys = new[]
        {
            $@"SOFTWARE\Clients\Mail\{clientKeyName}\shell\open\command",
            $@"SOFTWARE\WOW6432Node\Clients\Mail\{clientKeyName}\shell\open\command"
        };

        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            foreach (var sub in subKeys)
            {
                try
                {
                    using var key = root.OpenSubKey(sub);
                    var raw = key?.GetValue(null) as string;
                    var candidate = ExtractExecutableFromCommand(raw);
                    if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                        return candidate;
                }
                catch { }
            }
        }

        return null;
    }

    private static string? TryFindOnPath(string exeName)
    {
        try
        {
            var pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrWhiteSpace(pathEnv)) return null;
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(dir.Trim(), exeName);
                if (File.Exists(candidate))
                    return candidate;
            }
        }
        catch { }

        return null;
    }

    private static bool StartProcessDefault(ProcessStartInfo psi)
    {
        using var proc = Process.Start(psi);
        return proc is not null || psi.UseShellExecute;
    }

    private static string WriteTempDraftEml(string emlContent)
    {
        var dir = Path.Combine(Path.GetTempPath(), "DareWorldRadio");
        Directory.CreateDirectory(dir);
        var filePath = Path.Combine(dir, $"station-proposal-{Guid.NewGuid():N}.eml");
        File.WriteAllText(filePath, emlContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return filePath;
    }

    private static string SanitizeHeaderValue(string? value) =>
        (value ?? string.Empty).Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
}
