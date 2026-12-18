using System.Text.Json;

namespace AutoReShade.Core.History;

/// <summary>The play history file: one JSON object per line, only ever appended to.</summary>
public sealed class HistoryStore(string path)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public void Append(HistoryEntry entry)
    {
        if (Path.GetDirectoryName(path) is { Length: > 0 } folder) Directory.CreateDirectory(folder);
        File.AppendAllText(path, JsonSerializer.Serialize(entry, Options) + "\n");
    }

    public IReadOnlyList<HistoryEntry> Load()
    {
        if (!File.Exists(path)) return Array.Empty<HistoryEntry>();
        var entries = new List<HistoryEntry>();
        var damaged = 0;
        foreach (var line in File.ReadLines(path).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            try
            {
                if (JsonSerializer.Deserialize<HistoryEntry>(line, Options) is { } entry) entries.Add(entry);
            }
            catch (JsonException)
            {
                damaged++;
            }
        }
        if (damaged > 0) Log.Warn($"Skipped {damaged} damaged line(s) in {path}");
        return entries;
    }
}
