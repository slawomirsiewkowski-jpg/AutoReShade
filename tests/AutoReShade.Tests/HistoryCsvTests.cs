using System.Globalization;
using AutoReShade.Core.History;

namespace AutoReShade.Tests;

public class HistoryCsvTests
{
    private static readonly DateTime T0 = new(2026, 12, 18, 20, 5, 0);

    private static readonly HistoryEntry[] Entries =
    {
        new RoundEntry("coal-tower", T0.AddHours(1), TimeSpan.FromSeconds(151.4)),
        new MatchEntry("coal-tower", "the-macmillan-estate", T0, T0.AddMinutes(11).AddSeconds(3)),
        new SessionEntry(T0.AddMinutes(-5), T0.AddHours(2)),
    };

    private static string Export(CultureInfo culture)
    {
        using var writer = new StringWriter();
        HistoryCsv.Write(writer, Entries, id => id == "coal-tower" ? "Coal Tower" : "?", id => id == "the-macmillan-estate" ? "The MacMillan Estate" : "?", culture);
        return writer.ToString();
    }

    [Fact]
    public void WritesOneRowPerEntryOldestFirst()
    {
        var lines = Export(CultureInfo.GetCultureInfo("en-US")).TrimEnd().Split(Environment.NewLine);

        Assert.Equal(new[]
        {
            "Type,Date,Start,Length,Map,Realm",
            "Play session,2026-12-18,20:00:00,2:05:00,,",
            "Match,2026-12-18,20:05:00,0:11:03,Coal Tower,The MacMillan Estate",
            "1v1 round,2026-12-18,21:05:00,0:02:31.4,Coal Tower,",
        }, lines);
    }

    [Fact]
    public void UsesTheListSeparatorOfTheWindowsLanguage() =>
        Assert.StartsWith("Type;Date;Start;Length;Map;Realm", Export(CultureInfo.GetCultureInfo("pl-PL")));

    [Fact]
    public void QuotesAFieldThatContainsTheSeparator()
    {
        using var writer = new StringWriter();
        HistoryCsv.Write(writer, new HistoryEntry[] { new MatchEntry("x", "y", T0, null) }, _ => "Map, with comma", _ => "Realm \"quoted\"", CultureInfo.GetCultureInfo("en-US"));

        Assert.EndsWith("\"Map, with comma\",\"Realm \"\"quoted\"\"\"", writer.ToString().TrimEnd());
    }
}
