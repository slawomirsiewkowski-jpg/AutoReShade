using System.Net;
using AutoReShade.Core.Updates;

namespace AutoReShade.Tests;

public class UpdateCheckerTests
{
    private static readonly string ReleaseJson = File.ReadAllText(Path.Combine("Fixtures", "github", "latest-release.json"));

    [Fact]
    public async Task OffersANewerVersion()
    {
        var handler = FakeHttpHandler.Returning(HttpStatusCode.OK, ReleaseJson);
        var checker = new UpdateChecker(new HttpClient(handler), new Version(1, 0, 3, 0));

        var update = await checker.CheckAsync(CancellationToken.None);

        Assert.Equal(new Version(1, 0, 4), update?.Version);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://api.github.com/repos/slawomirsiewkowski-jpg/AutoReShade/releases/latest", request.RequestUri?.ToString());
        Assert.Contains("AutoReShade", request.Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData(1, 0, 4, 0)]
    [InlineData(1, 1, 0, 0)]
    public async Task StaysQuietWhenAlreadyUpToDate(int major, int minor, int build, int revision)
    {
        var checker = new UpdateChecker(new HttpClient(FakeHttpHandler.Returning(HttpStatusCode.OK, ReleaseJson)), new Version(major, minor, build, revision));

        Assert.Null(await checker.CheckAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReportsAServerError()
    {
        var checker = new UpdateChecker(new HttpClient(FakeHttpHandler.Returning(HttpStatusCode.InternalServerError, "")), new Version(1, 0, 3, 0));

        await Assert.ThrowsAsync<HttpRequestException>(() => checker.CheckAsync(CancellationToken.None));
    }
}
