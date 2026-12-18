using System.Security.Cryptography;
using System.Text;
using AutoReShade.Core.Updates;

namespace AutoReShade.Tests;

public sealed class UpdateInstallerTests : IDisposable
{
    private static readonly byte[] OldExe = Encoding.ASCII.GetBytes("MZ old version");
    private static readonly byte[] NewExe = Encoding.ASCII.GetBytes("MZ new version");

    private readonly string _dir = Directory.CreateTempSubdirectory("autoreshade-update-").FullName;
    private string ExePath => Path.Combine(_dir, "AutoReShade.exe");

    public UpdateInstallerTests() => File.WriteAllBytes(ExePath, OldExe);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static ReleaseInfo ReleaseOf(byte[] content) => new(
        new Version(1, 0, 4),
        new Uri("https://github.com/slawomirsiewkowski-jpg/AutoReShade/releases/download/v1.0.4/AutoReShade.exe"),
        new Uri("https://github.com/slawomirsiewkowski-jpg/AutoReShade/releases/tag/v1.0.4"),
        Convert.ToHexStringLower(SHA256.HashData(content)),
        content.Length);

    private UpdateInstaller InstallerServing(byte[] download) => new(new HttpClient(FakeHttpHandler.Returning(download)));

    [Fact]
    public async Task ReplacesTheExeAndKeepsTheOldOneAside()
    {
        await InstallerServing(NewExe).InstallAsync(ReleaseOf(NewExe), ExePath, CancellationToken.None);

        Assert.Equal(NewExe, File.ReadAllBytes(ExePath));
        Assert.Equal(OldExe, File.ReadAllBytes(ExePath + ".old"));
        Assert.Equal(2, Directory.GetFiles(_dir).Length);
    }

    [Fact]
    public async Task RefusesADamagedDownload()
    {
        var damaged = Encoding.ASCII.GetBytes("MZ damaged");

        await Assert.ThrowsAsync<UpdateException>(() => InstallerServing(damaged).InstallAsync(ReleaseOf(NewExe), ExePath, CancellationToken.None));

        Assert.Equal(OldExe, File.ReadAllBytes(ExePath));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task RefusesAFileThatIsNotAProgram()
    {
        var notAnExe = Encoding.ASCII.GetBytes("<html>not found</html>");

        await Assert.ThrowsAsync<UpdateException>(() => InstallerServing(notAnExe).InstallAsync(ReleaseOf(notAnExe), ExePath, CancellationToken.None));

        Assert.Equal(OldExe, File.ReadAllBytes(ExePath));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void CleanUpRemovesTheOldVersion()
    {
        File.WriteAllBytes(ExePath + ".old", OldExe);

        UpdateInstaller.CleanUpOldVersion(ExePath);

        Assert.False(File.Exists(ExePath + ".old"));
        Assert.True(File.Exists(ExePath));
    }
}
