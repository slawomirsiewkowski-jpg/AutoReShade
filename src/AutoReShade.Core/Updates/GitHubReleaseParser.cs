using System.Text.Json;
using System.Text.RegularExpressions;

namespace AutoReShade.Core.Updates;

/// <summary>Reads GitHub's "latest release" answer. Anything unexpected means "no usable update".</summary>
public static partial class GitHubReleaseParser
{
    public const string Repository = "slawomirsiewkowski-jpg/AutoReShade";
    public const string AssetName = "AutoReShade.exe";
    private const string DownloadPrefix = "https://github.com/" + Repository + "/releases/download/";
    private const string PagePrefix = "https://github.com/" + Repository + "/releases/";

    public static ReleaseInfo? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;

        var version = ParseVersion(GetString(root, "tag_name"));
        var page = GetString(root, "html_url");
        if (version is null || page is null || !page.StartsWith(PagePrefix, StringComparison.Ordinal)) return null;

        var asset = FindExeAsset(root);
        if (asset is null) return null;
        var (url, sha256, size) = asset.Value;
        return new ReleaseInfo(version, new Uri(url), new Uri(page), sha256, size);
    }

    /// <summary>"v1.2.3" or "1.2.3" as major.minor.patch; null for anything else.</summary>
    public static Version? ParseVersion(string? tag)
    {
        var match = tag is null ? null : TagPattern().Match(tag);
        if (match is null || !match.Success) return null;
        return new Version(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value));
    }

    private static (string Url, string Sha256, long Size)? FindExeAsset(JsonElement root)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        foreach (var asset in assets.EnumerateArray())
        {
            if (GetString(asset, "name") != AssetName) continue;
            var url = GetString(asset, "browser_download_url");
            var digest = DigestPattern().Match(GetString(asset, "digest") ?? "");
            var hasSize = asset.TryGetProperty("size", out var size) && size.ValueKind == JsonValueKind.Number;
            if (url is null || !url.StartsWith(DownloadPrefix, StringComparison.Ordinal) || !digest.Success || !hasSize) return null;
            return (url, digest.Groups[1].Value.ToLowerInvariant(), size.GetInt64());
        }
        return null;
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    [GeneratedRegex(@"^v?(\d+)\.(\d+)\.(\d+)$")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"^sha256:([0-9a-fA-F]{64})$")]
    private static partial Regex DigestPattern();
}
