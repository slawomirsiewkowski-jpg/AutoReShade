using System.Windows;
using System.Windows.Threading;
using AutoReShade.Core;
using AutoReShade.Core.Localization;
using AutoReShade.Core.Updates;
using AutoReShade.Services;

namespace AutoReShade;

public partial class App : Application
{
    private const string InstanceMutexName = @"Local\AutoReShade.SingleInstance";
    private const string ShowEventName = @"Local\AutoReShade.ShowWindow";
    private static readonly TimeSpan PreviousCopyTimeout = TimeSpan.FromSeconds(30);

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showEvent;
    private AppController? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var isUpdateRestart = e.Args.Any(a => a.Equals(UpdateService.UpdatedArgument, StringComparison.OrdinalIgnoreCase));
        _instanceMutex = new Mutex(initiallyOwned: true, InstanceMutexName, out var isFirst);
        var isRestart = isUpdateRestart || e.Args.Any(a => a.Equals(AppRestarter.RestartArgument, StringComparison.OrdinalIgnoreCase));
        if (!isFirst && isRestart) isFirst = WaitForPreviousCopyToClose(_instanceMutex);
        if (!isFirst)
        {
            // Already running: ask the running copy to show its window, then quit.
            try
            {
                using var show = EventWaitHandle.OpenExisting(ShowEventName);
                show.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
            }
            Shutdown();
            return;
        }

        var paths = AppPaths.CreateDefault();
        paths.EnsureCreated();
        Log.Initialize(paths.LogsDir);
        Log.Info($"AutoReShade {typeof(App).Assembly.GetName().Version} starting");
        if (Environment.ProcessPath is { } exePath) UpdateInstaller.CleanUpOldVersion(exePath);

        DispatcherUnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Error("Unhandled exception", args.ExceptionObject as Exception);

        _controller = new AppController(paths);
        ListenForSecondInstance();

        var minimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase)) || _controller.Settings.StartMinimized;
        _controller.Start(showWindow: !minimized);
        if (isUpdateRestart) _controller.Tray.ShowBalloon(Loc.T("Update.DoneTitle"), Loc.F("Update.DoneText", UpdateService.CurrentVersion.ToString(3)));
    }

    /// <summary>After an update or a language change the old copy is still closing; wait for it rather than quitting as a second instance.</summary>
    private static bool WaitForPreviousCopyToClose(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(PreviousCopyTimeout);
        }
        catch (AbandonedMutexException)
        {
            // The old copy exited without releasing the mutex; it is ours now.
            return true;
        }
    }

    private void ListenForSecondInstance()
    {
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var thread = new Thread(() =>
        {
            while (_showEvent.WaitOne())
                Dispatcher.BeginInvoke(() => _controller?.ShowSettings());
        })
        { IsBackground = true, Name = "AutoReShade single instance" };
        thread.Start();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unexpected error", e.Exception);
        MessageBox.Show(
            Loc.F("App.Error", e.Exception.Message, Log.FilePath),
            "AutoReShade", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        Log.Info("AutoReShade closed");
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
