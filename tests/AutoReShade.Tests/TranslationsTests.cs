using System.Globalization;
using AutoReShade.Core.Localization;

namespace AutoReShade.Tests;

public sealed class TranslationsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("autoreshade-lang-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private Translations LoadWith(string fileName, string json)
    {
        File.WriteAllText(Path.Combine(_dir, fileName), json);
        return Translations.Load(_dir, out _);
    }

    [Fact]
    public void ComesWithEnglishAndPolish()
    {
        var translations = Translations.Load(null, out var error);

        Assert.Null(error);
        Assert.Contains(translations.Languages, l => l.Code == "en" && l.Name == "English");
        Assert.Contains(translations.Languages, l => l.Code == "pl" && l.Name == "Polski");
    }

    [Fact]
    public void AFileInTheLanguagesFolderAddsALanguageAndMissingTextsFallBackToEnglish()
    {
        var translations = LoadWith("de.json", """{ "_language": "Deutsch", "Tabs.Maps": "Karten" }""");

        Assert.Contains(translations.Languages, l => l.Code == "de" && l.Name == "Deutsch");
        Assert.Equal("Karten", translations.Get("de", "Tabs.Maps"));
        Assert.Equal(translations.Get("en", "Tabs.Hotkeys"), translations.Get("de", "Tabs.Hotkeys"));
    }

    [Fact]
    public void AnUnknownTextShowsItsKey() =>
        Assert.Equal("No.Such.Text", Translations.Load(null, out _).Get("pl", "No.Such.Text"));

    [Fact]
    public void ABrokenLanguageFileIsReportedAndIgnored()
    {
        File.WriteAllText(Path.Combine(_dir, "xx.json"), "{ broken");

        var translations = Translations.Load(_dir, out var error);

        Assert.NotNull(error);
        Assert.DoesNotContain(translations.Languages, l => l.Code == "xx");
        Assert.Contains(translations.Languages, l => l.Code == "pl");
    }

    [Fact]
    public void PolishHasExactlyTheEnglishTexts()
    {
        var translations = Translations.Load(null, out _);

        Assert.Equal(translations.Keys("en").Order(), translations.Keys("pl").Order());
    }

    [Fact]
    public void PolishKeepsEveryPlaceholder()
    {
        var translations = Translations.Load(null, out _);
        foreach (var key in translations.Keys("en"))
            Assert.True(
                Placeholders(translations.Get("en", key)).SetEquals(Placeholders(translations.Get("pl", key))),
                $"{key}: \"{translations.Get("pl", key)}\" does not use the same {{0}}, {{1}}... as English");
    }

    [Fact]
    public void EveryTextTheAppUsesExistsInEnglish()
    {
        var english = Translations.Load(null, out _).Keys("en").ToHashSet();
        var used = UsedKeys().ToList();

        Assert.True(used.Count > 150, $"only {used.Count} texts found in the sources");
        Assert.Empty(used.Where(k => !english.Contains(k)).Distinct());
    }

    private static HashSet<string> Placeholders(string text) =>
        System.Text.RegularExpressions.Regex.Matches(text, @"\{(\d+)(?::[^}]*)?\}").Select(m => m.Groups[1].Value).ToHashSet();

    private static IEnumerable<string> UsedKeys()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AutoReShade.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var pattern = new System.Text.RegularExpressions.Regex(@"Loc\.[TF]\(""([^""]+)""|\{loc:T ([A-Za-z0-9.]+)\}");
        var sources = Directory.EnumerateFiles(Path.Combine(dir.FullName, "src"), "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs") || f.EndsWith(".xaml")) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
        foreach (var file in sources)
            foreach (System.Text.RegularExpressions.Match m in pattern.Matches(File.ReadAllText(file)))
                yield return m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
    }

    [Theory]
    [InlineData(null, "pl-PL", "pl")]
    [InlineData("auto", "pl-PL", "pl")]
    [InlineData("auto", "fr-FR", "en")]
    [InlineData("en", "pl-PL", "en")]
    [InlineData("pl", "en-US", "pl")]
    [InlineData("xx", "pl-PL", "en")]
    public void PicksTheLanguage(string? setting, string windowsLanguage, string expected) =>
        Assert.Equal(expected, Translations.Load(null, out _).Resolve(setting, CultureInfo.GetCultureInfo(windowsLanguage)));
}
