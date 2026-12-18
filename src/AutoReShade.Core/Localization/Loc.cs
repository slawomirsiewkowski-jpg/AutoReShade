using System.Globalization;

namespace AutoReShade.Core.Localization;

/// <summary>
/// The texts in the language the user chose. Set once at start (<see cref="Use"/>);
/// until then, and in tests, everything is English.
/// </summary>
public static class Loc
{
    private static Translations? _translations;

    public static string Language { get; private set; } = Translations.English;

    public static void Use(Translations translations, string language)
    {
        _translations = translations;
        Language = language;
    }

    public static string T(string key) => (_translations ??= Translations.Load(null, out _)).Get(Language, key);

    /// <summary>A text with {0}, {1}... filled in.</summary>
    public static string F(string key, params object?[] args) => string.Format(CultureInfo.CurrentCulture, T(key), args);
}
