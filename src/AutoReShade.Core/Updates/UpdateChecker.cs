using System.Net.Http.Headers;

namespace AutoReShade.Core.Updates;

/// <summary>Asks GitHub whether a newer AutoReShade has been published. Sends nothing about the user.</summary>
public sealed class UpdateChecker(HttpClient http, Version currentVersion)
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/" + GitHubReleaseParser.Repository + "/releases/latest";

    /// <summary>The latest release if it is newer than this copy, otherwise null. Throws <see cref="HttpRequestException"/> when GitHub cannot be reached.</summary>
    public async Task<ReleaseInfo?> CheckAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("AutoReShade", Normalize(currentVersion).ToString()));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var release = GitHubReleaseParser.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return release is not null && release.Version > Normalize(currentVersion) ? release : null;
    }

    /// <summary>Assembly versions have four parts (1.0.3.0), release tags three (v1.0.3); compare them as three.</summary>
    private static Version Normalize(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));
}
