using System.Drawing;
using System.Drawing.Imaging;
using AutoReShade.Core.Streaming;

namespace AutoReShade.Tests;

public sealed class ObsOutputWriterTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("autoreshade-obs-").FullName;
    private readonly ObsOutputWriter _writer;

    public ObsOutputWriterTests() => _writer = new ObsOutputWriter(Path.Combine(_dir, "obs"));

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string MakeImage(string name, ImageFormat format, int width = 20, int height = 22)
    {
        var path = Path.Combine(_dir, name);
        using var bitmap = new Bitmap(width, height);
        bitmap.Save(path, format);
        return path;
    }

    private static Size ImageSize(string path)
    {
        using var image = Image.FromFile(path);
        return image.Size;
    }

    [Fact]
    public void WritesTheMapNameAndCopiesItsPngClock()
    {
        var clock = MakeImage("Coal Tower.png", ImageFormat.Png);

        _writer.ShowMap("Coal Tower", clock);

        Assert.Equal("Coal Tower", File.ReadAllText(_writer.MapFile));
        Assert.Equal(File.ReadAllBytes(clock), File.ReadAllBytes(_writer.ClockFile));
    }

    [Fact]
    public void TheClockFileGetsANewTimeSoObsNoticesTheChange()
    {
        var clock = MakeImage("Coal Tower.png", ImageFormat.Png);
        var longAgo = new DateTime(2026, 10, 5, 13, 2, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(clock, longAgo);

        _writer.ShowMap("Coal Tower", clock);

        Assert.True(File.GetLastWriteTimeUtc(_writer.ClockFile) > longAgo.AddDays(1));
    }

    [Fact]
    public void TurnsAJpgClockIntoPng()
    {
        var clock = MakeImage("Gas Heaven.jpg", ImageFormat.Jpeg);

        _writer.ShowMap("Gas Heaven", clock);

        using var image = Image.FromFile(_writer.ClockFile);
        Assert.Equal(ImageFormat.Png, image.RawFormat);
        Assert.Equal(new Size(20, 22), image.Size);
    }

    [Fact]
    public void AMapWithoutAClockGetsAnEmptyImage()
    {
        _writer.ShowMap("Hartshorne Mall", Path.Combine(_dir, "missing.png"));

        Assert.Equal("Hartshorne Mall", File.ReadAllText(_writer.MapFile));
        Assert.Equal(new Size(1, 1), ImageSize(_writer.ClockFile));
    }

    [Fact]
    public void ADamagedClockImageGetsAnEmptyImage()
    {
        var damaged = Path.Combine(_dir, "Damaged.jpg");
        File.WriteAllText(damaged, "not an image");

        _writer.ShowMap("Gas Heaven", damaged);

        Assert.Equal(new Size(1, 1), ImageSize(_writer.ClockFile));
    }

    [Fact]
    public void ClearEmptiesBothFiles()
    {
        _writer.ShowMap("Coal Tower", MakeImage("Coal Tower.png", ImageFormat.Png));

        _writer.Clear();

        Assert.Equal(string.Empty, File.ReadAllText(_writer.MapFile));
        Assert.Equal(new Size(1, 1), ImageSize(_writer.ClockFile));
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(_writer.MapFile)!).Length);
    }
}
