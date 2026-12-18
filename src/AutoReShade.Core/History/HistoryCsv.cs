using System.Globalization;
using AutoReShade.Core.Localization;

namespace AutoReShade.Core.History;

/// <summary>The play history as CSV for Excel: one row per match, session and 1v1 round, oldest first.</summary>
public static class HistoryCsv
{
    private sealed record Row(DateTime Start, string Type, string Length, string Map, string Realm);

    public static void Write(TextWriter writer, IEnumerable<HistoryEntry> entries, Func<string?, string> mapName, Func<string?, string> realmName, CultureInfo culture)
    {
        var separator = culture.TextInfo.ListSeparator;
        writer.WriteLine(Line(separator, Loc.T("Csv.Type"), Loc.T("Csv.Date"), Loc.T("Csv.Start"), Loc.T("Csv.Length"), Loc.T("Csv.Map"), Loc.T("Csv.Realm")));
        foreach (var row in entries.Select(e => ToRow(e, mapName, realmName)).OrderBy(r => r.Start))
        {
            var date = row.Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var start = row.Start.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            writer.WriteLine(Line(separator, row.Type, date, start, row.Length, row.Map, row.Realm));
        }
    }

    private static Row ToRow(HistoryEntry entry, Func<string?, string> mapName, Func<string?, string> realmName) => entry switch
    {
        MatchEntry m => new Row(m.Start, Loc.T("Csv.Match"), Length(m.Duration, false), mapName(m.MapId), realmName(m.RealmId)),
        SessionEntry s => new Row(s.Start, Loc.T("Csv.Session"), Length(s.End - s.Start, false), string.Empty, string.Empty),
        RoundEntry r => new Row(r.At, Loc.T("Csv.Round"), Length(r.Time, true), r.MapId is null ? string.Empty : mapName(r.MapId), string.Empty),
        _ => throw new ArgumentOutOfRangeException(nameof(entry), entry, "Unknown history entry."),
    };

    private static string Length(TimeSpan? time, bool withTenths)
    {
        if (time is not { } t) return string.Empty;
        var text = $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
        return withTenths ? $"{text}.{t.Milliseconds / 100}" : text;
    }

    private static string Line(string separator, params string[] fields) =>
        string.Join(separator, fields.Select(f => Quote(f, separator)));

    private static string Quote(string field, string separator) =>
        field.Contains(separator) || field.Contains('"') || field.Contains('\n')
            ? $"\"{field.Replace("\"", "\"\"")}\""
            : field;
}
