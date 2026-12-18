using System.Security.Cryptography;

namespace AutoReShade.Core.Updates;

/// <summary>
/// Downloads a release next to the running exe, checks it against GitHub's SHA-256, then swaps the files.
/// Windows lets a running exe be renamed, so the old one is moved to "AutoReShade.exe.old" and deleted on the next start.
/// </summary>
public sealed class UpdateInstaller(HttpClient http)
{
    private const string DownloadSuffix = ".download";
    private const string OldSuffix = ".old";

    public async Task InstallAsync(ReleaseInfo release, string exePath, CancellationToken cancellationToken)
    {
        var downloadPath = exePath + DownloadSuffix;
        try
        {
            await DownloadAsync(release.DownloadUrl, downloadPath, cancellationToken);
            Verify(downloadPath, release.Sha256);
            Swap(exePath, downloadPath);
        }
        finally
        {
            File.Delete(downloadPath);
        }
    }

    public static void CleanUpOldVersion(string exePath)
    {
        try
        {
            File.Delete(exePath + OldSuffix);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Could not delete the previous version: {ex.Message}");
        }
    }

    private async Task DownloadAsync(Uri url, string path, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var file = File.Create(path);
        await response.Content.CopyToAsync(file, cancellationToken);
    }

    private static void Verify(string path, string expectedSha256)
    {
        using var file = File.OpenRead(path);
        var isProgram = file.ReadByte() == 'M' && file.ReadByte() == 'Z';
        file.Position = 0;
        var actual = Convert.ToHexStringLower(SHA256.HashData(file));
        if (!isProgram || actual != expectedSha256)
            throw new UpdateException("The downloaded file is damaged. Nothing was changed; please try again later.");
    }

    private static void Swap(string exePath, string downloadPath)
    {
        var oldPath = exePath + OldSuffix;
        File.Delete(oldPath);
        File.Move(exePath, oldPath);
        try
        {
            File.Move(downloadPath, exePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            File.Move(oldPath, exePath);
            throw new UpdateException($"Could not replace AutoReShade.exe: {ex.Message}", ex);
        }
    }
}
