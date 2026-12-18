namespace AutoReShade.Core.History;

/// <summary>Turns what the app sees (game started, map shown, match over, 1v1 round saved) into history entries.</summary>
public sealed class HistoryRecorder(HistoryStore store, Func<DateTime> now)
{
    private MatchEntry? _match;
    private DateTime? _sessionStart;

    public void GameStarted() => _sessionStart ??= now();

    public void GameClosed()
    {
        CloseMatch(null);
        CloseSession();
    }

    public void MapSelected(string mapId, string realmId)
    {
        if (_match?.MapId == mapId) return;
        CloseMatch(null);
        _match = new MatchEntry(mapId, realmId, now(), null);
    }

    public void MatchEnded() => CloseMatch(now());

    public void RoundSaved(string? mapId, TimeSpan time) => Write(new RoundEntry(mapId, now(), time));

    /// <summary>The app is closing: write the match and session that are still open.</summary>
    public void Close() => GameClosed();

    /// <summary>The session and match in progress, not written yet, so statistics include them.</summary>
    public IEnumerable<HistoryEntry> Pending()
    {
        if (_sessionStart is { } start) yield return new SessionEntry(start, now());
        if (_match is { } match) yield return match;
    }

    private void CloseMatch(DateTime? end)
    {
        if (_match is not { } match) return;
        _match = null;
        Write(match with { End = end });
    }

    private void CloseSession()
    {
        if (_sessionStart is not { } start) return;
        _sessionStart = null;
        var end = now();
        if (end > start) Write(new SessionEntry(start, end));
    }

    private void Write(HistoryEntry entry)
    {
        try
        {
            store.Append(entry);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Could not save play history: {ex.Message}");
        }
    }
}
