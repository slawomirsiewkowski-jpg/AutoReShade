namespace AutoReShade.Core.Updates;

/// <summary>A published AutoReShade version that can be downloaded from GitHub.</summary>
/// <param name="Sha256">Lower-case hex SHA-256 of the exe, as GitHub reports it.</param>
public sealed record ReleaseInfo(Version Version, Uri DownloadUrl, Uri PageUrl, string Sha256, long Size);
