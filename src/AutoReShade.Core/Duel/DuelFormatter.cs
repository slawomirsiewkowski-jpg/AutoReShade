using AutoReShade.Core.Localization;

namespace AutoReShade.Core.Duel;

/// <summary>Text shown by the 1v1 stopwatch.</summary>
public static class DuelFormatter
{
    private const int RoundsShown = 4;
    private const string RoundSeparator = "   ";

    /// <summary>"2:31.4", or "1:02:03.5" past an hour. Tenths are cut, not rounded, like a real stopwatch.</summary>
    public static string FormatTime(TimeSpan time)
    {
        var tenths = time.Milliseconds / 100;
        return time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}.{tenths}"
            : $"{(int)time.TotalMinutes}:{time.Seconds:00}.{tenths}";
    }

    /// <summary>"R1 2:05.0   R2 2:31.4" for the last few saved rounds.</summary>
    public static string RoundsLine(IReadOnlyList<TimeSpan> rounds)
    {
        var first = Math.Max(0, rounds.Count - RoundsShown);
        return string.Join(RoundSeparator, rounds.Skip(first).Select((time, i) => Loc.F("Stopwatch.RoundShort", first + i + 1, FormatTime(time))));
    }

    /// <summary>How the latest time compares with the one before it; null when there are fewer than two.</summary>
    public static string? Comparison(IReadOnlyList<TimeSpan> rounds, TimeSpan current)
    {
        var times = current > TimeSpan.Zero ? rounds.Append(current).ToList() : rounds.ToList();
        if (times.Count < 2) return null;

        var latestNumber = times.Count;
        var difference = times[^1] - times[^2];
        if (difference == TimeSpan.Zero) return Loc.F("Stopwatch.Equal", latestNumber - 1, latestNumber);
        var amount = FormatTime(difference.Duration());
        return difference > TimeSpan.Zero
            ? Loc.F("Stopwatch.Longer", latestNumber, amount)
            : Loc.F("Stopwatch.Shorter", latestNumber, amount);
    }
}
