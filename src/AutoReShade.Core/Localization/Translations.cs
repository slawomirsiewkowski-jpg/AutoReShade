using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace AutoReShade.Core.Localization;

/// <summary>A language the app can be shown in.</summary>
public sealed record LanguageInfo(string Code, string Name);

/// <summary>
/// The app's texts in every language: built-in en.json and pl.json, plus any "xx.json" in the languages folder
/// (a file there with a built-in code replaces single texts of that language). Missing texts fall back to English.
/// </summary>
public sealed class Translations
{
    public const string English = "en";
    public const string Automatic = "auto";
    private const string NameKey = "_language";
    private static readonly string[] BuiltInCodes = { "en", "pl" };

    private readonly Dictionary<string, Dictionary<string, string>> _languages;

    private Translations(Dictionary<string, Dictionary<string, string>> languages) => _languages = languages;

    public IReadOnlyList<LanguageInfo> Languages =>
        _languages.Select(l => new LanguageInfo(l.Key, l.Value.GetValueOrDefault(NameKey, l.Key))).OrderBy(l => l.Name).ToList();

    public static Translations Load(string? customFolder, out string? error)
    {
        error = null;
        var languages = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in BuiltInCodes)
            languages[code] = Parse(ReadBuiltIn(code));

        if (customFolder is null || !Directory.Exists(customFolder)) return new Translations(languages);
        foreach (var file in Directory.EnumerateFiles(customFolder, "*.json"))
        {
            try
            {
                var code = Path.GetFileNameWithoutExtension(file);
                var texts = languages.TryGetValue(code, out var existing) ? existing : new(StringComparer.Ordinal);
                foreach (var (key, value) in Parse(File.ReadAllText(file))) texts[key] = value;
                languages[code] = texts;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                error = $"{Path.GetFileName(file)}: {ex.Message}";
            }
        }
        return new Translations(languages);
    }

    /// <summary>The text in the given language, else in English, else the key itself.</summary>
    public string Get(string language, string key)
    {
        if (_languages.TryGetValue(language, out var texts) && texts.TryGetValue(key, out var text)) return text;
        return _languages[English].TryGetValue(key, out var english) ? english : key;
    }

    /// <summary>The language to use for a setting: a known code, or "auto" (Windows' language when available, otherwise English).</summary>
    public string Resolve(string? setting, CultureInfo windowsLanguage)
    {
        if (!string.IsNullOrWhiteSpace(setting) && setting != Automatic)
            return _languages.ContainsKey(setting) ? setting : English;
        var windows = windowsLanguage.TwoLetterISOLanguageName;
        return _languages.ContainsKey(windows) ? windows : English;
    }

    public IReadOnlyCollection<string> Keys(string language) =>
        _languages.TryGetValue(language, out var texts) ? texts.Keys : Array.Empty<string>();

    private static Dictionary<string, string> Parse(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json) is { } texts
            ? new Dictionary<string, string>(texts, StringComparer.Ordinal)
            : throw new JsonException("A language file must be a JSON object of texts.");

    private static string ReadBuiltIn(string code)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"AutoReShade.lang.{code}.json")
            ?? throw new InvalidOperationException($"Built-in language {code} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
