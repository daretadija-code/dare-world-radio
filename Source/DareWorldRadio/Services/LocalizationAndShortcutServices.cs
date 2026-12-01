using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows.Input;

namespace DareWorldRadio.Services;

public sealed record LanguageOption(string Code, string NativeName)
{
    public override string ToString() => NativeName;
}

public sealed class LocalizationService : INotifyPropertyChanged
{
    public static LocalizationService Instance { get; private set; } = null!;

    public static readonly IReadOnlyList<LanguageOption> SupportedLanguages =
    [
        new("sr-Latn", "Srpski (latinica)"),
        new("sr-Cyrl", "Српски (ћирилица)"),
        new("hr", "Hrvatski"),
        new("bs", "Bosanski"),
        new("en", "English"),
        new("de", "Deutsch"),
        new("fr", "Français"),
        new("ru", "Русский")
    ];

    private readonly string _localizationDir;
    private readonly LogService _log;
    private Dictionary<string, string> _fallbackStrings = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _currentStrings = new(StringComparer.OrdinalIgnoreCase);

    public string CurrentLanguageCode { get; private set; } = "sr-Latn";

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? LanguageChanged;

    public LocalizationService(AppPaths paths, LogService log)
    {
        _localizationDir = paths.LocalizationDirectory;
        _log = log;
        Instance = this;
        _fallbackStrings = LoadFile("sr-Latn");
        _currentStrings = new Dictionary<string, string>(_fallbackStrings, StringComparer.OrdinalIgnoreCase);
    }

    public string this[string key]
    {
        get
        {
            if (_currentStrings.TryGetValue(key, out var val) && !string.IsNullOrEmpty(val))
                return val;
            if (_fallbackStrings.TryGetValue(key, out var fb) && !string.IsNullOrEmpty(fb))
                return fb;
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
        if (string.IsNullOrWhiteSpace(languageCode))
            languageCode = "sr-Latn";

        var loaded = LoadFile(languageCode);
        if (loaded.Count == 0 && !languageCode.Equals("sr-Latn", StringComparison.OrdinalIgnoreCase))
        {
            loaded = new Dictionary<string, string>(_fallbackStrings, StringComparer.OrdinalIgnoreCase);
        }

        CurrentLanguageCode = languageCode;
        _currentStrings = loaded;

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguageCode)));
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
