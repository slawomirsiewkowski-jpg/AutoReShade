using AutoReShade.Core.History;

namespace AutoReShade.Tests;

public sealed class HistoryStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("autoreshade-history-").FullName;
    private string FilePath => Path.Combine(_dir, "history.jsonl");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void KeepsMatchesSessionsAndRounds()
    {
        var start = new DateTime(2026, 12, 18, 22, 0, 0);
        var entries = new HistoryEntry[]
        {
            new MatchEntry("coal-tower", "the-macmillan-estate", start, start.AddMinutes(11)),
            new MatchEntry("gas-heaven", "autohaven-wreckers", start.AddMinutes(15), null),
            new SessionEntry(start, start.AddHours(2)),
            new RoundEntry("coal-tower", start.AddMinutes(30), TimeSpan.FromSeconds(151.4)),
        };
        var store = new HistoryStore(FilePath);

        foreach (var entry in entries) store.Append(entry);

        Assert.Equal(entries, new HistoryStore(FilePath).Load());
    }

    [Fact]
    public void SkipsADamagedLine()
    {
        var store = new HistoryStore(FilePath);
        store.Append(new SessionEntry(new DateTime(2026, 12, 18, 20, 0, 0), new DateTime(2026, 12, 18, 21, 0, 0)));
        File.AppendAllText(FilePath, "{ damaged\n");

        Assert.Single(store.Load());
    }

    [Fact]
    public void NoFileMeansNoHistory() => Assert.Empty(new HistoryStore(FilePath).Load());
}
