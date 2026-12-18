using AutoReShade.Core.History;

namespace AutoReShade.Tests;

public sealed class HistoryRecorderTests : IDisposable
{
    private static readonly DateTime T0 = new(2026, 12, 18, 20, 0, 0);
    private readonly string _dir = Directory.CreateTempSubdirectory("autoreshade-recorder-").FullName;
    private readonly HistoryStore _store;
    private readonly HistoryRecorder _recorder;
    private DateTime _now = T0;

    public HistoryRecorderTests()
    {
        _store = new HistoryStore(Path.Combine(_dir, "history.jsonl"));
        _recorder = new HistoryRecorder(_store, () => _now);
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private void At(int minutes) => _now = T0.AddMinutes(minutes);

    [Fact]
    public void RecordsAMatchFromLoadingScreenToItsEnd()
    {
        _recorder.MapSelected("coal-tower", "the-macmillan-estate");
        At(11);
        _recorder.MatchEnded();

        Assert.Equal(new MatchEntry("coal-tower", "the-macmillan-estate", T0, T0.AddMinutes(11)), Assert.Single(_store.Load()));
    }

    [Fact]
    public void AMatchWhoseEndWasMissedIsKeptWithoutALength()
    {
        _recorder.MapSelected("coal-tower", "the-macmillan-estate");
        At(20);
        _recorder.MapSelected("gas-heaven", "autohaven-wreckers");

        Assert.Equal(new MatchEntry("coal-tower", "the-macmillan-estate", T0, null), Assert.Single(_store.Load()));
    }

    [Fact]
    public void ChoosingTheSameMapAgainDoesNotStartANewMatch()
    {
        _recorder.MapSelected("coal-tower", "the-macmillan-estate");
        At(2);
        _recorder.MapSelected("coal-tower", "the-macmillan-estate");
        At(10);
        _recorder.MatchEnded();

        Assert.Equal(T0, Assert.IsType<MatchEntry>(Assert.Single(_store.Load())).Start);
    }

    [Fact]
    public void RecordsTheTimeTheGameWasRunning()
    {
        _recorder.GameStarted();
        At(90);
        _recorder.GameClosed();

        Assert.Equal(new SessionEntry(T0, T0.AddMinutes(90)), Assert.Single(_store.Load()));
    }

    [Fact]
    public void ShowsTheRunningSessionAndMatchBeforeTheyAreWritten()
    {
        _recorder.GameStarted();
        At(5);
        _recorder.MapSelected("coal-tower", "the-macmillan-estate");
        At(8);

        var pending = _recorder.Pending().ToList();

        Assert.Empty(_store.Load());
        Assert.Contains(new SessionEntry(T0, T0.AddMinutes(8)), pending);
        Assert.Contains(new MatchEntry("coal-tower", "the-macmillan-estate", T0.AddMinutes(5), null), pending);
    }

    [Fact]
    public void ClosingWritesWhateverIsStillOpen()
    {
        _recorder.GameStarted();
        _recorder.MapSelected("coal-tower", "the-macmillan-estate");
        _recorder.RoundSaved("coal-tower", TimeSpan.FromSeconds(95));
        At(30);

        _recorder.Close();

        var entries = _store.Load();
        Assert.Contains(new RoundEntry("coal-tower", T0, TimeSpan.FromSeconds(95)), entries);
        Assert.Contains(new MatchEntry("coal-tower", "the-macmillan-estate", T0, null), entries);
        Assert.Contains(new SessionEntry(T0, T0.AddMinutes(30)), entries);
    }
}
