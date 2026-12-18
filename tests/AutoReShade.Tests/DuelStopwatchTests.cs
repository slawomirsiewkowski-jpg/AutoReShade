using AutoReShade.Core.Duel;

namespace AutoReShade.Tests;

public class DuelStopwatchTests
{
    /// <summary>A clock the test moves by hand.</summary>
    private sealed class ManualClock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Advance(TimeSpan by) => _ticks += by.Ticks;
    }

    private readonly ManualClock _clock = new();
    private readonly DuelStopwatch _watch;

    public DuelStopwatchTests() => _watch = new DuelStopwatch(_clock);

    [Fact]
    public void MeasuresTimeBetweenStartAndStop()
    {
        _watch.StartStop();
        _clock.Advance(TimeSpan.FromSeconds(90));
        _watch.StartStop();
        _clock.Advance(TimeSpan.FromSeconds(30));

        Assert.False(_watch.IsRunning);
        Assert.Equal(TimeSpan.FromSeconds(90), _watch.Elapsed);
    }

    [Fact]
    public void StartingAgainContinuesTheSameRound()
    {
        Run(TimeSpan.FromSeconds(10));
        Run(TimeSpan.FromSeconds(5));

        Assert.Equal(TimeSpan.FromSeconds(15), _watch.Elapsed);
        Assert.Empty(_watch.Rounds);
    }

    [Fact]
    public void NextRoundSavesTheTimeAndStartsFromZero()
    {
        Run(TimeSpan.FromSeconds(151));

        _watch.NextRound();

        Assert.Equal(new[] { TimeSpan.FromSeconds(151) }, _watch.Rounds);
        Assert.Equal(TimeSpan.Zero, _watch.Elapsed);
        Assert.False(_watch.IsRunning);
    }

    [Fact]
    public void NextRoundWhileRunningStopsFirst()
    {
        _watch.StartStop();
        _clock.Advance(TimeSpan.FromSeconds(20));

        _watch.NextRound();
        _clock.Advance(TimeSpan.FromSeconds(20));

        Assert.Equal(new[] { TimeSpan.FromSeconds(20) }, _watch.Rounds);
        Assert.Equal(TimeSpan.Zero, _watch.Elapsed);
    }

    [Fact]
    public void NextRoundWithNothingToSaveClearsEverything()
    {
        Run(TimeSpan.FromSeconds(30));
        _watch.NextRound();
        Assert.True(_watch.IsUsed);

        _watch.NextRound();

        Assert.Empty(_watch.Rounds);
        Assert.False(_watch.IsUsed);
    }

    [Fact]
    public void ResetClearsARunningStopwatch()
    {
        Run(TimeSpan.FromSeconds(30));
        _watch.NextRound();
        _watch.StartStop();

        _watch.Reset();

        Assert.False(_watch.IsRunning);
        Assert.False(_watch.IsUsed);
        Assert.Equal(TimeSpan.Zero, _watch.Elapsed);
    }

    private void Run(TimeSpan duration)
    {
        _watch.StartStop();
        _clock.Advance(duration);
        _watch.StartStop();
    }
}
