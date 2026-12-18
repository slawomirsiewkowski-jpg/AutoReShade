using System.Text.Json.Serialization;

namespace AutoReShade.Core.History;

/// <summary>One line of the play history: a match, a game session or a saved 1v1 round.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(MatchEntry), "match")]
[JsonDerivedType(typeof(SessionEntry), "session")]
[JsonDerivedType(typeof(RoundEntry), "round")]
public abstract record HistoryEntry;

/// <summary>A match from its loading screen to its results screen or lobby. End is null when the end was not seen.</summary>
public sealed record MatchEntry(string MapId, string RealmId, DateTime Start, DateTime? End) : HistoryEntry
{
    /// <summary>Longer than this means the end was missed (for example the game was left running), so the length is not counted.</summary>
    private static readonly TimeSpan LongestRealMatch = TimeSpan.FromHours(2);

    [JsonIgnore]
    public TimeSpan? Duration => End is { } end && end > Start && end - Start <= LongestRealMatch ? end - Start : null;
}

/// <summary>Time Dead by Daylight was running.</summary>
public sealed record SessionEntry(DateTime Start, DateTime End) : HistoryEntry;

/// <summary>A 1v1 stopwatch round saved with "next round", on the map shown at the time (if any).</summary>
public sealed record RoundEntry(string? MapId, DateTime At, TimeSpan Time) : HistoryEntry;
