namespace AutoReShade.Core.History;

public sealed record MapStat(string MapId, int Matches, TimeSpan? Average, TimeSpan? Longest, TimeSpan? Shortest);

public sealed record RealmStat(string RealmId, int Matches);

public sealed record DuelStat(string? MapId, int Rounds, TimeSpan Longest, TimeSpan Shortest);

public sealed record StatsSummary(
    int Matches,
    TimeSpan? AverageMatch,
    TimeSpan? LongestMatch,
    TimeSpan? ShortestMatch,
    TimeSpan PlayTime,
    int Sessions,
    double? MatchesPerHour,
    int? BusiestHour,
    IReadOnlyList<MapStat> Maps,
    IReadOnlyList<RealmStat> Realms,
    IReadOnlyList<DuelStat> Duels);

/// <summary>Statistics for the history from a given moment until now.</summary>
public static class HistoryStats
{
    /// <summary>Below this much play time "matches per hour" would be a wild guess.</summary>
    private static readonly TimeSpan MinPlayTimeForRate = TimeSpan.FromMinutes(30);

    public static StatsSummary Compute(IEnumerable<HistoryEntry> entries, DateTime from, DateTime now)
    {
        var list = entries.ToList();
        var matches = list.OfType<MatchEntry>().Where(m => m.Start >= from && m.Start <= now).ToList();
        var lengths = matches.Select(m => m.Duration).OfType<TimeSpan>().ToList();
        var (playTime, sessions) = PlayTime(list.OfType<SessionEntry>(), from, now);

        return new StatsSummary(
            matches.Count,
            Average(lengths),
            lengths.Count > 0 ? lengths.Max() : null,
            lengths.Count > 0 ? lengths.Min() : null,
            playTime,
            sessions,
            playTime >= MinPlayTimeForRate ? matches.Count / playTime.TotalHours : null,
            matches.Count > 0 ? matches.GroupBy(m => m.Start.Hour).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key : null,
            MapStats(matches),
            matches.GroupBy(m => m.RealmId).Select(g => new RealmStat(g.Key, g.Count())).OrderByDescending(r => r.Matches).ThenBy(r => r.RealmId).ToList(),
            DuelStats(list.OfType<RoundEntry>().Where(r => r.At >= from && r.At <= now)));
    }

    private static (TimeSpan Total, int Count) PlayTime(IEnumerable<SessionEntry> sessions, DateTime from, DateTime now)
    {
        var total = TimeSpan.Zero;
        var count = 0;
        foreach (var session in sessions)
        {
            var start = session.Start < from ? from : session.Start;
            var end = session.End > now ? now : session.End;
            if (end <= start) continue;
            total += end - start;
            count++;
        }
        return (total, count);
    }

    private static List<MapStat> MapStats(IEnumerable<MatchEntry> matches) =>
        matches.GroupBy(m => m.MapId)
            .Select(g =>
            {
                var lengths = g.Select(m => m.Duration).OfType<TimeSpan>().ToList();
                return new MapStat(g.Key, g.Count(), Average(lengths), lengths.Count > 0 ? lengths.Max() : null, lengths.Count > 0 ? lengths.Min() : null);
            })
            .OrderByDescending(m => m.Matches).ThenBy(m => m.MapId)
            .ToList();

    private static List<DuelStat> DuelStats(IEnumerable<RoundEntry> rounds) =>
        rounds.GroupBy(r => r.MapId)
            .Select(g => new DuelStat(g.Key, g.Count(), g.Max(r => r.Time), g.Min(r => r.Time)))
            .OrderByDescending(d => d.Rounds).ThenBy(d => d.MapId)
            .ToList();

    private static TimeSpan? Average(IReadOnlyCollection<TimeSpan> times) =>
        times.Count > 0 ? TimeSpan.FromTicks((long)times.Average(t => t.Ticks)) : null;
}
