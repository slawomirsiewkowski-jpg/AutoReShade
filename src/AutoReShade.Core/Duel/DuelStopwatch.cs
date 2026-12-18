namespace AutoReShade.Core.Duel;

/// <summary>
/// Stopwatch for 1v1s, driven by two hotkeys: start/stop, and "next round",
/// which saves the stopped time as a round (pressed again with nothing to save, it clears everything).
/// </summary>
public sealed class DuelStopwatch(TimeProvider clock)
{
    private readonly List<TimeSpan> _rounds = new();
    private TimeSpan _stoppedTotal;
    private long? _runningSince;

    public bool IsRunning => _runningSince is not null;

    /// <summary>Time of the current round so far.</summary>
    public TimeSpan Elapsed => _runningSince is { } since ? _stoppedTotal + clock.GetElapsedTime(since) : _stoppedTotal;

    /// <summary>Saved rounds, oldest first.</summary>
    public IReadOnlyList<TimeSpan> Rounds => _rounds;

    /// <summary>False until the stopwatch is first started, and again after it is cleared.</summary>
    public bool IsUsed => IsRunning || _stoppedTotal > TimeSpan.Zero || _rounds.Count > 0;

    public void StartStop()
    {
        if (IsRunning)
        {
            Stop();
            return;
        }
        _runningSince = clock.GetTimestamp();
    }

    public void NextRound()
    {
        Stop();
        if (_stoppedTotal == TimeSpan.Zero)
        {
            Reset();
            return;
        }
        _rounds.Add(_stoppedTotal);
        _stoppedTotal = TimeSpan.Zero;
    }

    public void Reset()
    {
        _rounds.Clear();
        _stoppedTotal = TimeSpan.Zero;
        _runningSince = null;
    }

    private void Stop()
    {
        if (_runningSince is not { } since) return;
        _stoppedTotal += clock.GetElapsedTime(since);
        _runningSince = null;
    }
}
