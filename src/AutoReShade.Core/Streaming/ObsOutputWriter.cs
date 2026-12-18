using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace AutoReShade.Core.Streaming;

/// <summary>
/// Writes the current map's clock (clock.png) and name (map.txt) to a folder, for OBS image and text sources,
/// which reload a file when it changes. Each file is written next to the target and then moved over it,
/// so OBS never reads a half-written file.
/// </summary>
public sealed class ObsOutputWriter(string folder)
{
    private const string TempSuffix = ".tmp";
    private const int ReplaceAttempts = 3;
    private static readonly TimeSpan ReplaceRetryDelay = TimeSpan.FromMilliseconds(50);
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public string MapFile => Path.Combine(folder, "map.txt");
    public string ClockFile => Path.Combine(folder, "clock.png");

    public void ShowMap(string mapName, string? clockPath)
    {
        Directory.CreateDirectory(folder);
        WriteClock(clockPath);
        WriteText(mapName);
    }

    public void Clear()
    {
        Directory.CreateDirectory(folder);
        WriteClock(null);
        WriteText(string.Empty);
    }

    private void WriteText(string text)
    {
        var temp = MapFile + TempSuffix;
        File.WriteAllText(temp, text, Utf8NoBom);
        Replace(temp, MapFile);
    }

    private void WriteClock(string? clockPath)
    {
        var temp = ClockFile + TempSuffix;
        if (!TryWriteClockImage(clockPath, temp)) WriteEmptyImage(temp);
        Replace(temp, ClockFile);
    }

    private static bool TryWriteClockImage(string? clockPath, string target)
    {
        if (string.IsNullOrWhiteSpace(clockPath) || !File.Exists(clockPath)) return false;
        try
        {
            if (Path.GetExtension(clockPath).Equals(".png", StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(clockPath, target, overwrite: true);
                // A copy keeps the original's time, and OBS reloads only when the time changes.
                File.SetLastWriteTimeUtc(target, DateTime.UtcNow);
                return true;
            }
            using var image = Image.FromFile(clockPath);
            image.Save(target, ImageFormat.Png);
            return true;
        }
        catch (Exception ex) when (ex is IOException or OutOfMemoryException or ArgumentException or ExternalException)
        {
            // GDI+ reports an unreadable image as OutOfMemoryException.
            Log.Warn($"Could not write the clock for OBS from {clockPath}: {ex.Message}");
            return false;
        }
    }

    private static void WriteEmptyImage(string target)
    {
        using var transparent = new Bitmap(1, 1, PixelFormat.Format32bppArgb);
        transparent.SetPixel(0, 0, Color.Transparent);
        transparent.Save(target, ImageFormat.Png);
    }

    /// <summary>OBS may be reading the old file at that very moment; try again briefly before giving up.</summary>
    private static void Replace(string temp, string target)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temp, target, overwrite: true);
                return;
            }
            catch (IOException) when (attempt < ReplaceAttempts)
            {
                Thread.Sleep(ReplaceRetryDelay);
            }
        }
    }
}
