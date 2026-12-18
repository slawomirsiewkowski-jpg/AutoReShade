using AutoReShade.Core.Duel;

namespace AutoReShade.Tests;

public class DuelFormatterTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Theory]
    [InlineData(0, "0:00.0")]
    [InlineData(151.49, "2:31.4")]
    [InlineData(59.99, "0:59.9")]
    [InlineData(3723.5, "1:02:03.5")]
    public void FormatsLikeAStopwatch(double seconds, string expected) =>
        Assert.Equal(expected, DuelFormatter.FormatTime(S(seconds)));

    [Fact]
    public void ListsRoundsWithNumbers() =>
        Assert.Equal("R1 2:05.0   R2 2:31.4", DuelFormatter.RoundsLine(new[] { S(125), S(151.4) }));

    [Fact]
    public void ListsOnlyTheLastFourRounds() =>
        Assert.Equal("R3 0:03.0   R4 0:04.0   R5 0:05.0   R6 0:06.0", DuelFormatter.RoundsLine(new[] { S(1), S(2), S(3), S(4), S(5), S(6) }));

    [Fact]
    public void ComparesTheCurrentRoundWithThePreviousOne() =>
        Assert.Equal("Round 2 is 0:26.4 longer", DuelFormatter.Comparison(new[] { S(125) }, S(151.4)));

    [Fact]
    public void ComparesTheLastTwoSavedRoundsWhenTheCurrentOneIsEmpty() =>
        Assert.Equal("Round 3 is 0:10.0 shorter", DuelFormatter.Comparison(new[] { S(100), S(60), S(50) }, TimeSpan.Zero));

    [Fact]
    public void SaysWhenRoundsAreEqual() =>
        Assert.Equal("Rounds 1 and 2 are equal", DuelFormatter.Comparison(new[] { S(60) }, S(60)));

    [Fact]
    public void HasNothingToCompareWithOneTime()
    {
        Assert.Null(DuelFormatter.Comparison(Array.Empty<TimeSpan>(), S(60)));
        Assert.Null(DuelFormatter.Comparison(new[] { S(60) }, TimeSpan.Zero));
    }
}
