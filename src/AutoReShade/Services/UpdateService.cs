using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Windows.Threading;
using AutoReShade.Core;
using AutoReShade.Core.Updates;

namespace AutoReShade.Services;

/// <summary>
/// Looks for a newer AutoReShade on GitHub shortly after start and then every few hours,
/// and installs it when the user clicks Update: download, verify, swap the exe, restart.
/// </summary>
public sealed class UpdateService : IDisposable
{
    /// <summary>Passed to the new copy so it waits for this one to close instead of quitting as a second instance.</summary>
    public const string UpdatedArgument = "--updated";

    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan HttpTimeout = TimeSpan.FromMinutes(5);

    private readonly HttpClient _http = new() { Timeout = HttpTimeout };
    private readonly DispatcherTimer _timer = new() { Interval = FirstCheckDelay };
    private readonly UpdateChecker _checker;
    private readonly Func<bool> _isMatchActive;
    private readonly Action<string, string> _notify;
    private readonly Action _exitApp;

    public UpdateService(Func<bool> isMatchActive, Action<string, string> notify, Action exitApp)
    {
        _checker = new UpdateChecker(_http, CurrentVersion);
        _isMatchActive = isMatchActive;
        _notify = notify;
        _exitApp = exitApp;
        _timer.Tick += async (_, _) =>
        {
            _timer.Interval = CheckInterval;
            await CheckAsync();
        };
    }

    public static Version CurrentVersion => typeof(UpdateService).Assembly.GetName().Version ?? new Version(0, 0, 0);

    /// <summary>A newer release, once one has been found.</summary>
    public ReleaseInfo? Available { get; private set; }

    public bool IsInstalling { get; private set; }

    /// <summary>Raised on the UI thread when <see cref="Available"/> or <see cref="IsInstalling"/> changes.</summary>
    public event Action? Changed;

    public void Start() => _timer.Start();

    /// <summary>Downloads and installs <see cref="Available"/>, then restarts AutoReShade. Throws <see cref="UpdateException"/> with a message for the user.</summary>
    public async Task InstallAsync()
    {
        var release = Available ?? throw new UpdateException("There is no update to install.");
        if (_isMatchActive()) throw new UpdateException("Finish the current match first. AutoReShade restarts for a few seconds while it updates.");
        var exePath = Environment.ProcessPath ?? throw new UpdateException("Could not find AutoReShade.exe. Please download the new version from GitHub.");

        SetInstalling(true);
        try
        {
            await new UpdateInstaller(_http).InstallAsync(release, exePath, CancellationToken.None);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            Log.Error("Update failed", ex);
            throw new UpdateException($"The update could not be installed: {ex.Message}", ex);
        }
        finally
        {
            SetInstalling(false);
        }

        Log.Info($"Updated to {release.Version}; restarting");
        Process.Start(new ProcessStartInfo(exePath, UpdatedArgument) { UseShellExecute = false });
        _exitApp();
    }

    private async Task CheckAsync()
    {
        try
        {
            var release = await _checker.CheckAsync(CancellationToken.None);
            if (release is null || release.Version == Available?.Version) return;
            Available = release;
            Log.Info($"AutoReShade {release.Version} is available");
            _notify($"AutoReShade {release.Version} is available", "Open AutoReShade and click Update.");
            Changed?.Invoke();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            Log.Warn($"Could not check for updates: {ex.Message}");
        }
    }

    private void SetInstalling(bool value)
    {
        IsInstalling = value;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _timer.Stop();
        _http.Dispose();
    }
}
