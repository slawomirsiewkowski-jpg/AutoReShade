using AutoReShade.Core.Updates;

namespace AutoReShade.Tests;

public class GitHubReleaseParserTests
{
    private static string Fixture() => File.ReadAllText(Path.Combine("Fixtures", "github", "latest-release.json"));

    [Fact]
    public void ReadsVersionDownloadAndChecksum()
    {
        var release = GitHubReleaseParser.Parse(Fixture());

        Assert.NotNull(release);
        Assert.Equal(new Version(1, 0, 4), release.Version);
        Assert.Equal("https://github.com/slawomirsiewkowski-jpg/AutoReShade/releases/download/v1.0.4/AutoReShade.exe", release.DownloadUrl.ToString());
        Assert.Equal("https://github.com/slawomirsiewkowski-jpg/AutoReShade/releases/tag/v1.0.4", release.PageUrl.ToString());
        Assert.Equal("61ff26aaa80a5295dcc23ecd2ab63d034f29b989df73d4c22dc14a1c988d4f46", release.Sha256);
        Assert.Equal(80171891, release.Size);
    }

    [Theory]
    [InlineData("\"name\": \"AutoReShade.exe\"", "\"name\": \"AutoReShade.zip\"")]
    [InlineData("\"digest\": \"sha256:61ff", "\"digest\": \"md5:61ff")]
    [InlineData("https://github.com/slawomirsiewkowski-jpg/AutoReShade/releases/download/", "https://example.com/AutoReShade/releases/download/")]
    [InlineData("\"tag_name\": \"v1.0.4\"", "\"tag_name\": \"latest\"")]
    public void IgnoresReleasesItCannotSafelyInstall(string original, string replacement)
    {
        var json = Fixture().Replace(original, replacement);
        Assert.NotEqual(Fixture(), json);

        Assert.Null(GitHubReleaseParser.Parse(json));
    }
}
