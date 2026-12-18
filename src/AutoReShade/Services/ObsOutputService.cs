using AutoReShade.Core;
using AutoReShade.Core.Maps;
using AutoReShade.Core.Settings;
using AutoReShade.Core.Streaming;

namespace AutoReShade.Services;

/// <summary>
/// Keeps the OBS files in step with the current map while the option is on.
/// Writing happens off the UI thread, one write after another, so the newest state always wins.
/// </summary>
public sealed class ObsOutputService(ObsOutputWriter writer, Func<AppSettings> settings)
{
    private readonly object _gate = new();
    private Task _queue = Task.CompletedTask;

    public string Folder => Path.GetDirectoryName(writer.MapFile) ?? string.Empty;

    /// <summary>Shows the map (or clears the files when there is none), if the option is on.</summary>
    public void Update(MapInfo? map, string? clockPath)
    {
        if (!settings().Streaming.WriteObsFiles) return;
        if (map is null) Enqueue(writer.Clear);
        else Enqueue(() => writer.ShowMap(map.DisplayName, clockPath));
    }

    /// <summary>The option was just turned off: empty the files so a stream does not keep an old clock.</summary>
    public void TurnedOff() => Enqueue(writer.Clear);

    private void Enqueue(Action write)
    {
        lock (_gate)
            _queue = _queue.ContinueWith(_ => Run(write), TaskScheduler.Default);
    }

    private static void Run(Action write)
    {
        try
        {
            write();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Could not write the OBS files: {ex.Message}");
        }
    }
}
