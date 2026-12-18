using System.Diagnostics;

namespace AutoReShade.Services;

/// <summary>Starts a new copy of AutoReShade that waits for this one to close (see App.OnStartup) instead of quitting as a second instance.</summary>
public static class AppRestarter
{
    /// <summary>Passed to the new copy after a change that needs a restart, such as the app language.</summary>
    public const string RestartArgument = "--restart";

    public static void StartNewCopy(string exePath, string argument) =>
        Process.Start(new ProcessStartInfo(exePath, argument) { UseShellExecute = false });
}
