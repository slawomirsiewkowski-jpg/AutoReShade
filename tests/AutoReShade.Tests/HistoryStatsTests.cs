using AutoReShade.Core.History;

namespace AutoReShade.Tests;

public class HistoryStatsTests
{
    private static readonly DateTime Day = new(2026, 12, 18);
    private static readonly DateTime Now = Day.AddHours(23);

    private static MatchEntry Match(string map, string realm, int startHour, int startMinute, int? minutes) =>
        new(map, realm, Day.AddHours(startHour).AddMinutes(startMinute), minutes is { } m ? Day.AddHours(startHour).AddMinutes(startMinute + m) : null);

    private static readonly HistoryEntry[] History =
    {
        new MatchEntry("gas-heaven", "autohaven-wreckers", Day.AddDays(-3), Day.AddDays(-3).AddMinutes(9)),
        Match("coal-tower", "the-macmillan-estate", 20, 0, 10),
        Match("coal-tower", "the-macmillan-estate", 20, 15, 14),
        Match("shelter-woods", "the-macmillan-estate", 21, 0, null),
        Match("gas-heaven", "autohaven-wreckers", 21, 20, 6),
        new SessionEntry(Day.AddHours(-1), Day.AddHours(1)),
        new SessionEntry(Day.AddHours(20), Day.AddHours(22)),
        new RoundEntry("coal-tower", Day.AddHours(22), TimeSpan.FromSeconds(151)),
        new RoundEntry("coal-tower", Day.AddHours(22).AddMinutes(5), TimeSpan.FromSeconds(125)),
        new RoundEntry(null, Day.AddHours(22).AddMinutes(9), TimeSpan.FromSeconds(80)),
    };

    private static StatsSummary Today() => HistoryStats.Compute(History, Day, Now);

    [Fact]
    public void CountsMapsAndRealmsOfThePeriodMostPlayedFirst()
    {
        var stats = Today();

        Assert.Equal(4, stats.Matches);
        Assert.Equal(new[] { ("coal-tower", 2), ("gas-heaven", 1), ("shelter-woods", 1) }, stats.Maps.Select(m => (m.MapId, m.Matches)));
        Assert.Equal(new[] { ("the-macmillan-estate", 3), ("autohaven-wreckers", 1) }, stats.Realms.Select(r => (r.RealmId, r.Matches)));
    }

    [Fact]
    public void MeasuresMatchLengthsWhereTheEndWasSeen()
    {
        var stats = Today();

        Assert.Equal(TimeSpan.FromMinutes(10), stats.AverageMatch);
        Assert.Equal(TimeSpan.FromMinutes(14), stats.LongestMatch);
        Assert.Equal(TimeSpan.FromMinutes(6), stats.ShortestMatch);
        var coalTower = stats.Maps.Single(m => m.MapId == "coal-tower");
        Assert.Equal(TimeSpan.FromMinutes(12), coalTower.Average);
        Assert.Null(stats.Maps.Single(m => m.MapId == "shelter-woods").Average);
    }

    [Fact]
    public void CountsOnlyThePlayTimeInsideThePeriod()
    {
        var stats = Today();

        Assert.Equal(TimeSpan.FromHours(3), stats.PlayTime);
        Assert.Equal(2, stats.Sessions);
        Assert.Equal(4 / 3.0, stats.MatchesPerHour!.Value, 3);
        Assert.Equal(20, stats.BusiestHour);
    }

    [Fact]
    public void KeepsTheLongestAndShortest1v1RoundPerMap()
    {
        var duels = Today().Duels;

        var coalTower = duels.Single(d => d.MapId == "coal-tower");
        Assert.Equal((2, TimeSpan.FromSeconds(151), TimeSpan.FromSeconds(125)), (coalTower.Rounds, coalTower.Longest, coalTower.Shortest));
        Assert.Contains(duels, d => d.MapId is null && d.Rounds == 1);
    }

    [Fact]
    public void AnEmptyHistoryHasNothingToShow()
    {
        var stats = HistoryStats.Compute(Array.Empty<HistoryEntry>(), Day, Now);

        Assert.Equal(0, stats.Matches);
        Assert.Null(stats.AverageMatch);
        Assert.Null(stats.MatchesPerHour);
        Assert.Null(stats.BusiestHour);
        Assert.Empty(stats.Maps);
    }
}
