// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;

namespace DareWorldRadio.Services;

public sealed record LanguageOption(string Code, string NativeName, bool IsRightToLeft = false)
{
    public override string ToString() => NativeName;
}

public sealed class LocalizationService : INotifyPropertyChanged
{
    public static LocalizationService Instance { get; private set; } = null!;

    public static readonly IReadOnlyList<LanguageOption> SupportedLanguages =
    [
        new("en", "English"),
        new("sr-Latn", "Srpski (latinica)"),
        new("sr-Cyrl", "Српски (ћирилица)"),
        new("de", "Deutsch"),
        new("fr", "Français"),
        new("es", "Español"),
        new("it", "Italiano"),
        new("ru", "Русский"),
        new("hr", "Hrvatski"),
        new("bs", "Bosanski"),
        new("sl", "Slovenščina"),
        new("mk", "Македонски"),
        new("sv", "Svenska"),
        new("nl", "Nederlands"),
        new("cs", "Čeština"),
        new("hu", "Magyar"),
        new("uk", "Українська"),
        new("zh-CN", "中文"),
        new("ar", "العربية", IsRightToLeft: true),
        new("ja", "日本語"),
        new("pt", "Português"),
        new("pl", "Polski"),
        new("tr", "Türkçe"),
        new("bg", "Български"),
        new("ro", "Română"),
        new("el", "Ελληνικά"),
        new("sq", "Shqip")
    ];

    private readonly string _localizationDir;
    private readonly LogService _log;
    private Dictionary<string, string> _englishFallbackStrings = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _secondaryFallbackStrings = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _currentStrings = new(StringComparer.OrdinalIgnoreCase);

    public string CurrentLanguageCode { get; private set; } = "en";
    public bool IsRightToLeft => IsRightToLeftLanguage(CurrentLanguageCode);
    public System.Windows.FlowDirection CurrentFlowDirection =>
        IsRightToLeft ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight;
    public string CurrentFontFamilyName => GetPreferredFontFamilyName(CurrentLanguageCode);
    public XmlLanguage CurrentXmlLanguage => ResolveXmlLanguage(CurrentLanguageCode);

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? LanguageChanged;

    public LocalizationService(AppPaths paths, LogService log, string? localizationDirectoryOverride = null)
    {
        _localizationDir = !string.IsNullOrWhiteSpace(localizationDirectoryOverride)
            ? localizationDirectoryOverride
            : paths.LocalizationDirectory;
        _log = log;
        Instance = this;
        _englishFallbackStrings = LoadFile("en");
        _secondaryFallbackStrings = LoadFile("sr-Latn");
        _currentStrings = _englishFallbackStrings.Count > 0
            ? new Dictionary<string, string>(_englishFallbackStrings, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(_secondaryFallbackStrings, StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsRightToLeftLanguage(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode)) return false;
        var norm = languageCode.Trim().ToLowerInvariant();
        return norm == "ar" || norm.StartsWith("ar-", StringComparison.Ordinal);
    }

    public static string GetPreferredFontFamilyName(string? languageCode)
    {
        var norm = (languageCode ?? "en").Trim().ToLowerInvariant();
        if (norm.StartsWith("zh", StringComparison.Ordinal))
            return "Microsoft YaHei UI, Microsoft YaHei, SimHei, Segoe UI";
        if (norm.StartsWith("ja", StringComparison.Ordinal))
            return "Yu Gothic UI, Meiryo UI, Meiryo, MS UI Gothic, Segoe UI";
        if (norm.StartsWith("ar", StringComparison.Ordinal))
            return "Segoe UI, Tahoma, Arial";
        return "Segoe UI, Tahoma, Arial";
    }

    public static XmlLanguage ResolveXmlLanguage(string? languageCode)
    {
        try
        {
            return XmlLanguage.GetLanguage(string.IsNullOrWhiteSpace(languageCode) ? "en" : languageCode);
        }
        catch
        {
            return XmlLanguage.GetLanguage("en");
        }
    }

    /// <summary>
    /// Detects the best matching Dare World Radio UI language from the Windows OS UI culture,
    /// handling regional variants (e.g. sr-Cyrl-RS, sr-Latn-BA, zh-Hans-CN, ar-SA, pt-BR, es-MX).
    /// Falls back to English ("en") when Windows is configured in an unsupported language.
    /// </summary>
    public static string DetectSystemLanguageCode(CultureInfo? uiCulture = null)
    {
        var culture = uiCulture ?? CultureInfo.CurrentUICulture;
        if (culture is null) return "en";

        var name = culture.Name.Trim().ToLowerInvariant();
        var twoLetter = culture.TwoLetterISOLanguageName.Trim().ToLowerInvariant();

        if (twoLetter == "sr" || name.StartsWith("sr-", StringComparison.Ordinal))
        {
            if (name.Contains("cyrl", StringComparison.Ordinal))
                return "sr-Cyrl";
            return "sr-Latn";
        }

        if (twoLetter == "zh" || name.StartsWith("zh-", StringComparison.Ordinal))
            return "zh-CN";

        return twoLetter switch
        {
            "en" => "en",
            "de" => "de",
            "fr" => "fr",
            "es" => "es",
            "it" => "it",
            "ru" => "ru",
            "hr" => "hr",
            "bs" => "bs",
            "sl" => "sl",
            "mk" => "mk",
            "sv" => "sv",
            "nl" => "nl",
            "cs" => "cs",
            "hu" => "hu",
            "uk" => "uk",
            "ar" => "ar",
            "ja" => "ja",
            "pt" => "pt",
            "pl" => "pl",
            "tr" => "tr",
            "bg" => "bg",
            "ro" => "ro",
            "el" => "el",
            "sq" => "sq",
            _ => "en"
        };
    }

    public static string NormalizeLanguageCode(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode)) return "en";
        var trimmed = languageCode.Trim();
        var exact = SupportedLanguages.FirstOrDefault(l => l.Code.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact.Code;

        try
        {
            return DetectSystemLanguageCode(CultureInfo.GetCultureInfo(trimmed));
        }
        catch
        {
            return "en";
        }
    }

    public string this[string key]
    {
        get
        {
            if (_currentStrings.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val))
                return val;
            if (_englishFallbackStrings.TryGetValue(key, out var enFb) && !string.IsNullOrWhiteSpace(enFb))
                return enFb;
            if (_secondaryFallbackStrings.TryGetValue(key, out var secFb) && !string.IsNullOrWhiteSpace(secFb))
                return secFb;
            return key;
        }
    }

    public string Format(string key, params object[] args)
    {
        var template = this[key];
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }

    public void SetLanguage(string languageCode)
    {
        var normalized = NormalizeLanguageCode(languageCode);

        var loaded = LoadFile(normalized);
        if (loaded.Count == 0 && !normalized.Equals("en", StringComparison.OrdinalIgnoreCase))
        {
            loaded = new Dictionary<string, string>(_englishFallbackStrings, StringComparer.OrdinalIgnoreCase);
        }

        CurrentLanguageCode = normalized;
        _currentStrings = loaded;

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguageCode)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRightToLeft)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentFlowDirection)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentFontFamilyName)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentXmlLanguage)));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private Dictionary<string, string> LoadFile(string code)
    {
        try
        {
            var path = Path.Combine(_localizationDir, $"{code}.json");
            if (!File.Exists(path))
            {
                _log.Warn($"Localization file not found: {path}");
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var json = File.ReadAllText(path);
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            return dict is not null
                ? new Dictionary<string, string>(dict, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to load localization file for '{code}'.", ex);
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}

public static class ShortcutParser
{
    public static bool IsModifierKey(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System;

    public static bool IsFunctionKey(Key key) =>
        key is >= Key.F1 and <= Key.F12;

    /// <summary>
    /// Validates whether a pressed key combination is safe and allowed as a customizable application shortcut.
    /// Allows Ctrl/Alt combinations and Function keys (F1-F12), rejecting reserved OS/accessibility keys.
    /// </summary>
    public static bool IsValidCustomizableShortcut(ModifierKeys modifiers, Key key, out string? rejectionKey)
    {
        rejectionKey = null;

        if (key == Key.None || IsModifierKey(key))
        {
            rejectionKey = "Shortcut_Err_ModifierRequired";
            return false;
        }

        // Reject reserved system / accessibility navigation combinations
        if ((modifiers == ModifierKeys.Alt && key is Key.F4 or Key.Tab or Key.Space or Key.Escape or Key.Left) ||
            (modifiers == ModifierKeys.Control && key is Key.Tab or Key.Escape) ||
            (modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.Tab) ||
            (modifiers == ModifierKeys.Shift && key == Key.F10) ||
            (modifiers == ModifierKeys.None && key is Key.F6 or Key.Tab or Key.Escape or Key.Enter or Key.Space))
        {
            rejectionKey = "Shortcut_Err_ReservedKey";
            return false;
        }

        var hasCtrlOrAlt = modifiers.HasFlag(ModifierKeys.Control) || modifiers.HasFlag(ModifierKeys.Alt);
        if (!hasCtrlOrAlt && !IsFunctionKey(key))
        {
            rejectionKey = "Shortcut_Err_ModifierRequired";
            return false;
        }

        return true;
    }

    public static bool TryParse(string? gestureText, out ModifierKeys modifiers, out Key key)
    {
        modifiers = ModifierKeys.None;
        key = Key.None;
        if (string.IsNullOrWhiteSpace(gestureText)) return false;

        var parts = gestureText.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;

        for (var i = 0; i < parts.Length - 1; i++)
        {
            var mod = parts[i].ToUpperInvariant();
            if (mod is "CTRL" or "CONTROL") modifiers |= ModifierKeys.Control;
            else if (mod == "ALT") modifiers |= ModifierKeys.Alt;
            else if (mod == "SHIFT") modifiers |= ModifierKeys.Shift;
            else return false;
        }

        var keyToken = parts[^1];
        if (keyToken.Length == 1 && char.IsDigit(keyToken[0]))
        {
            if (Enum.TryParse<Key>("D" + keyToken, out var digitKey))
            {
                key = digitKey;
                return true;
            }
        }

        if (Enum.TryParse<Key>(keyToken, true, out var parsedKey) && parsedKey != Key.None)
        {
            key = parsedKey;
            return true;
        }

        return false;
    }

    public static string Format(ModifierKeys modifiers, Key key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");

        var keyText = key is >= Key.D0 and <= Key.D9
            ? ((int)(key - Key.D0)).ToString()
            : key.ToString();
        parts.Add(keyText);
        return string.Join("+", parts);
    }

    public static string? Normalize(string? gestureText)
    {
        return TryParse(gestureText, out var mod, out var key)
            ? Format(mod, key)
            : null;
    }

    public static bool AreEqual(string? first, string? second)
    {
        var n1 = Normalize(first);
        var n2 = Normalize(second);
        return n1 is not null && n2 is not null && string.Equals(n1, n2, StringComparison.OrdinalIgnoreCase);
    }

    public static bool Matches(System.Windows.Input.KeyEventArgs e, string? gestureText)
    {
        if (!TryParse(gestureText, out var expectedMod, out var expectedKey))
            return false;

        var actualKey = e.Key == Key.System ? e.SystemKey : e.Key;
        return actualKey == expectedKey && Keyboard.Modifiers == expectedMod;
    }
}
