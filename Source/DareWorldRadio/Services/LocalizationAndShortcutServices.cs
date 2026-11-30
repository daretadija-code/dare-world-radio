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
        if (Enum.TryParse<Key>(keyToken, true, out var parsedKey) && parsedKey != Key.None)
        {
            key = parsedKey;
            return true;
        }

        // Support single digit keys "0"-"9"
        if (keyToken.Length == 1 && char.IsDigit(keyToken[0]))
        {
            if (Enum.TryParse<Key>("D" + keyToken, out parsedKey))
            {
                key = parsedKey;
                return true;
            }
        }

        return false;
    }

    public static string Format(ModifierKeys modifiers, Key key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    public static bool Matches(System.Windows.Input.KeyEventArgs e, string? gestureText)
    {
        if (!TryParse(gestureText, out var expectedMod, out var expectedKey))
            return false;

        var actualKey = e.Key == Key.System ? e.SystemKey : e.Key;
        return actualKey == expectedKey && Keyboard.Modifiers == expectedMod;
    }
}
