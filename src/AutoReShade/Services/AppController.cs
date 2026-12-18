using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using AutoReShade.Core;
using AutoReShade.Core.Game;
using AutoReShade.Core.History;
using AutoReShade.Core.Localization;
using AutoReShade.Core.Maps;
using AutoReShade.Core.ReShade;
using AutoReShade.Core.Settings;
using AutoReShade.Core.Streaming;
using AutoReShade.Native;
using AutoReShade.Overlay;
using AutoReShade.Views;

namespace AutoReShade.Services;

public enum MapSource
{
    Detected,
    Manual,
}

/// <summary>Connects everything: game watching, map detection, ReShade presets, the overlay, hotkeys and settings.</summary>
public sealed class AppController : IDisposable
{
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private bool _warnedFullscreenThisSession;
    private MainWindow? _mainWindow;
    private MapPickerWindow? _picker;
    private bool _exiting;

    public AppController(AppPaths paths)
    {
        Paths = paths;
        Store = new SettingsStore(paths.SettingsFile);
        Settings = Store.Load();
        Translations = Translations.Load(paths.LanguagesDir, out var languageError);
        if (languageError is not null) Log.Warn($"Language file could not be read: {languageError}");
        Loc.Use(Translations, Translations.Resolve(Settings.Language, CultureInfo.CurrentUICulture));
        Catalog = MapCatalog.LoadWithCustom(paths.CustomMapsFile, out var customError);
        CustomMapsError = customError;
        if (customError is not null) Log.Warn(customError);

        Game = new GameMonitor();
        Presets = new PresetSwitcher(() => Settings, Game);
        Overlay = new OverlayWindow();
        new WindowInteropHelper(Overlay).EnsureHandle();
        Detection = new DetectionService(paths, () => Settings, Game, Catalog, () => Overlay.ScreenArea);
        Hotkeys = new HotkeyManager();
        Tray = new TrayIcon(ShowSettings, PickMap, ToggleOverlay, Exit);
        HistoryStore = new HistoryStore(paths.HistoryFile);
        History = new HistoryRecorder(HistoryStore, () => DateTime.Now);
        Obs = new ObsOutputService(new ObsOutputWriter(paths.ObsDir), () => Settings);
        Stopwatch = new StopwatchService(() => Settings, Game, CurrentMonitor, SettingsChanged);
        Updates = new UpdateService(() => CurrentMap is not null && MatchEndedAt is null, Tray.ShowBalloon, Exit);

        _saveTimer.Tick += (_, _) => FlushSettings();
        Game.Changed += OnGameChanged;
        Game.Tick += OnTick;
        Detection.MapConfirmed += map => Dispatch(() => SelectMap(map, MapSource.Detected));
        Detection.MatchEnded += () => Dispatch(EndMatch);
        Stopwatch.RoundSaved += time => History.RoundSaved(CurrentMap?.Id, time);
        Detection.FrameProcessed += _ => Dispatch(RaiseStateChanged);
        Presets.StateChanged += RaiseStateChanged;
        Overlay.Adjusted += OnOverlayAdjusted;
        Overlay.AdjustFinished += () =>
        {
            SettingsChanged();
            RaiseStateChanged();
        };
    }

    public AppPaths Paths { get; }
    public SettingsStore Store { get; }
    public AppSettings Settings { get; }
    public Translations Translations { get; }
    public MapCatalog Catalog { get; private set; }
    public string? CustomMapsError { get; private set; }
    public GameMonitor Game { get; }
    public DetectionService Detection { get; }
    public PresetSwitcher Presets { get; }
    public OverlayWindow Overlay { get; }
    public HotkeyManager Hotkeys { get; }
    public TrayIcon Tray { get; }
    public UpdateService Updates { get; }
    public StopwatchService Stopwatch { get; }
    public ObsOutputService Obs { get; }
    public HistoryStore HistoryStore { get; }
    public HistoryRecorder History { get; }

    public MapInfo? CurrentMap { get; private set; }
    public MapSource CurrentMapSource { get; private set; }
    public DateTime? CurrentMapTime { get; private set; }

    /// <summary>When the results screen or the lobby ended the last match; null while a map is active or before that.</summary>
    public DateTime? MatchEndedAt { get; private set; }

    public bool UserWantsClock { get; private set; } = true;
    public ApplyResult? LastReShadeResult { get; private set; }
    public bool GameRestartNeeded { get; private set; }
    public WindowModeReading DisplayModeSetting { get; private set; } = new(WindowModeSetting.Unknown, null);

    /// <summary>Raised on the UI thread whenever something shown in the main window may have changed.</summary>
    public event Action? StateChanged;

    public void Start(bool showWindow)
    {
        Paths.EnsureCreated();
        WriteClocksReadme();
        AutoDetectReShadeFolder();
        RegisterHotkeys();
        Game.Start();
        Detection.Start();
        Updates.Start();
        SyncReShade();
        DisplayModeSetting = GameWindowSettings.Read();

        if (showWindow) ShowSettings();
        else Tray.ShowBalloon(Loc.T("Tray.RunningTitle"), Loc.T("Tray.RunningText"));

        if (Settings.CheckWindowMode && DisplayModeSetting.Mode == WindowModeSetting.Fullscreen)
            ShowFullscreenWarning();
        RaiseStateChanged();
    }

    // ---------------------------------------------------------------- maps

    public void SelectMap(MapInfo map, MapSource source)
    {
        CurrentMap = map;
        CurrentMapSource = source;
        CurrentMapTime = DateTime.Now;
        MatchEndedAt = null;
        if (source == MapSource.Manual) Detection.SetCurrentMap(map);

        var clock = Settings.ResolveClock(map);
        Obs.Update(map, clock);
        History.MapSelected(map.Id, map.RealmId);
        if (!Overlay.SetClock(clock) && clock is not null)
            Tray.ShowBalloon(Loc.T("Tray.ClockMissingTitle"), Loc.F("Tray.ClockMissingText", map.DisplayName, clock));
        if (Settings.Overlay.ShowMapNameNotification)
            Overlay.ShowToast(source == MapSource.Manual ? Loc.F("Overlay.ChosenManually", map.DisplayName) : map.DisplayName);

        if (Settings.PresetSwitchingEnabled)
            Presets.Request(Settings.ResolvePreset(map));

        Tray.SetTooltip($"AutoReShade - {map.DisplayName}");
        RaiseStateChanged();
    }

    /// <summary>The match is over: hide the clock until the next map loads and optionally go back to the default preset.</summary>
    private void EndMatch()
    {
        CurrentMap = null;
        CurrentMapTime = null;
        MatchEndedAt = DateTime.Now;
        Overlay.SetClock(null);
        Obs.Update(null, null);
        History.MatchEnded();
        if (Settings.PresetSwitchingEnabled)
            Presets.Request(Settings.ResolveAfterMatchPreset());
        Tray.SetTooltip(Loc.T("Tray.MatchOverTooltip"));
        RaiseStateChanged();
    }

    /// <summary>Re-applies clock and preset of the current map (after the player changed its assignments).</summary>
    public void RefreshCurrentMap()
    {
        if (CurrentMap is null) return;
        Overlay.SetClock(Settings.ResolveClock(CurrentMap));
        Obs.Update(CurrentMap, Settings.ResolveClock(CurrentMap));
        if (Settings.PresetSwitchingEnabled) Presets.Request(Settings.ResolvePreset(CurrentMap));
        RaiseStateChanged();
    }

    public void ReloadMapList()
    {
        Catalog = MapCatalog.LoadWithCustom(Paths.CustomMapsFile, out var error);
        CustomMapsError = error;
        Detection.ReloadCatalog(Catalog);
        if (CurrentMap is not null) CurrentMap = Catalog.FindMap(CurrentMap.Id);
        RaiseStateChanged();
    }

    public void PickMap()
    {
        if (_picker is { IsVisible: true })
        {
            _picker.Activate();
            return;
        }
        _picker = new MapPickerWindow(Catalog, CurrentMap);
        _picker.MapChosen += map =>
        {
            SelectMap(map, MapSource.Manual);
            var game = Game.Current;
            if (game.IsRunning && game.Window != IntPtr.Zero) Win32.SetForegroundWindow(game.Window);
        };
        _picker.Show();
        _picker.Activate();
    }

    // ---------------------------------------------------------------- overlay

    public void ToggleOverlay()
    {
        UserWantsClock = !UserWantsClock;
        Tray.SetOverlayChecked(UserWantsClock);
        if (UserWantsClock && !Overlay.HasClock && CurrentMap is null)
            Overlay.ShowToast(Loc.T("Overlay.NoMapYet"));
        RefreshOverlay();
        RaiseStateChanged();
    }

    public void ToggleAdjustOverlay()
    {
        if (Overlay.IsAdjusting)
        {
            Overlay.EndAdjust();
            return;
        }
        var hint = Loc.F("Overlay.AdjustHint", HotkeySuffix(Settings.Hotkeys.MoveOverlay));
        Overlay.BeginAdjust(hint);
        RefreshOverlay();
        Overlay.Activate();
    }

    public void ResetOverlayPosition()
    {
        var defaults = new OverlaySettings();
        Settings.Overlay.X = defaults.X;
        Settings.Overlay.Y = defaults.Y;
        Settings.Overlay.Size = defaults.Size;
        SettingsChanged();
        RefreshOverlay();
    }

    private static string HotkeySuffix(string? hotkey) => string.IsNullOrWhiteSpace(hotkey) ? string.Empty : Loc.F("Overlay.OrHotkey", hotkey);

    private void OnOverlayAdjusted(double x, double y, double size)
    {
        Settings.Overlay.X = x;
        Settings.Overlay.Y = y;
        Settings.Overlay.Size = size;
        RefreshOverlay();
        RaiseStateChanged();
    }

    public void RefreshOverlay() =>
        Overlay.Refresh(Settings.Overlay, CurrentMonitor(), Game.Current.IsForeground, UserWantsClock);

    /// <summary>The monitor the game is on, or the primary monitor when the game is not running.</summary>
    public Win32.RECT CurrentMonitor()
    {
        var game = Game.Current;
        return game.IsRunning && game.Window != IntPtr.Zero
            ? Win32.MonitorBounds(Win32.MonitorFromWindow(game.Window, Win32.MONITOR_DEFAULTTONEAREST))
            : Win32.PrimaryMonitorBounds();
    }

    // ---------------------------------------------------------------- game

    private void OnTick()
    {
        RefreshOverlay();
        Presets.Tick();
    }

    private void OnGameChanged(GameSnapshot previous, GameSnapshot current)
    {
        if (!previous.IsRunning && current.IsRunning)
        {
            Log.Info("Dead by Daylight started");
            History.GameStarted();
            // ReShade starts with its own last preset, and the first map must be detected again.
            Presets.Reset();
            Detection.SetCurrentMap(null);
            _warnedFullscreenThisSession = false;
            GameRestartNeeded = false;
            DisplayModeSetting = GameWindowSettings.Read();
        }
        else if (previous.IsRunning && !current.IsRunning)
        {
            Log.Info("Dead by Daylight closed");
            History.GameClosed();
            Presets.Reset();
            DisplayModeSetting = GameWindowSettings.Read();
        }

        if (current.Mode == RuntimeWindowMode.ExclusiveFullscreen && Settings.CheckWindowMode && !_warnedFullscreenThisSession
            && DisplayModeSetting.Mode != WindowModeSetting.WindowedFullscreen)
        {
            _warnedFullscreenThisSession = true;
            ShowFullscreenWarning();
        }
        RaiseStateChanged();
    }

    public static string FullscreenHelp => Loc.T("Mode.Help");

    private void ShowFullscreenWarning()
    {
        Log.Warn("Game is in fullscreen mode; showing help");
        var owner = _mainWindow is { IsVisible: true } ? _mainWindow : null;
        if (owner is not null) MessageBox.Show(owner, FullscreenHelp, Loc.T("Mode.ChangeTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
        else MessageBox.Show(FullscreenHelp, Loc.T("Mode.ChangeTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    // ---------------------------------------------------------------- settings & ReShade

    /// <summary>Call after any settings change. Saving and ReShade.ini updates are batched.</summary>
    public void SettingsChanged()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void FlushSettings()
    {
        _saveTimer.Stop();
        SyncReShade();
        try
        {
            Store.Save(Settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not save settings", ex);
        }
        RaiseStateChanged();
    }

    public void SyncReShade()
    {
        var dir = Settings.ReShadeDirectory;
        if (!Settings.PresetSwitchingEnabled || string.IsNullOrWhiteSpace(dir))
        {
            LastReShadeResult = null;
            return;
        }

        var shortcuts = Settings.BuildShortcuts();
        if (shortcuts is null)
        {
            LastReShadeResult = new ApplyResult(false, false, Loc.F("ReShade.TooManyPresets", ShortcutKeyPool.Slots.Count));
            return;
        }
        if (shortcuts.Count == 0)
        {
            LastReShadeResult = new ApplyResult(true, false, Loc.T("ReShade.NoneAssigned"));
            return;
        }

        var result = ReShadeConfigurator.Apply(dir, shortcuts);
        LastReShadeResult = result;
        if (result.Changed)
        {
            Log.Info(result.Message);
            if (Game.Current.IsRunning)
            {
                GameRestartNeeded = true;
                Tray.ShowBalloon(Loc.T("Tray.RestartGameTitle"), Loc.T("Tray.RestartGameText"));
            }
        }
        else if (!result.Success)
        {
            Log.Warn(result.Message);
        }
    }

    public void AutoDetectReShadeFolder(bool force = false)
    {
        if (!force && !string.IsNullOrWhiteSpace(Settings.ReShadeDirectory)) return;
        var found = ReShadeLocator.FindInstallations().FirstOrDefault(i => i.ReShadeVersion is not null && i.HasIni)
                    ?? ReShadeLocator.FindInstallations().FirstOrDefault();
        if (found is null) return;
        Settings.ReShadeDirectory = found.Directory;
        Log.Info($"Found ReShade folder {found.Directory} (ReShade {found.ReShadeVersion ?? "?"})");
        SettingsChanged();
    }

    public void RegisterHotkeys()
    {
        Hotkeys.Set(new (string, string?, Action)[]
        {
            (Loc.T("Hotkeys.ToggleOverlay"), Settings.Hotkeys.ToggleOverlay, ToggleOverlay),
            (Loc.T("Hotkeys.MoveOverlay"), Settings.Hotkeys.MoveOverlay, ToggleAdjustOverlay),
            (Loc.T("Hotkeys.PickMap"), Settings.Hotkeys.PickMap, PickMap),
            (Loc.T("Hotkeys.StopwatchStartStop"), Settings.Hotkeys.StopwatchStartStop, Stopwatch.StartStop),
            (Loc.T("Hotkeys.StopwatchNextRound"), Settings.Hotkeys.StopwatchNextRound, Stopwatch.NextRound),
        });
        foreach (var (name, error) in Hotkeys.Errors) Log.Warn($"Hotkey \"{name}\": {error}");
    }

    private void WriteClocksReadme()
    {
        var readme = Path.Combine(Paths.ClocksDir, "README.txt");
        if (File.Exists(readme)) return;
        try
        {
            File.WriteAllText(readme,
                Loc.T("Clocks.Readme"));
        }
        catch (IOException)
        {
        }
    }

    // ---------------------------------------------------------------- windows

    public void ShowSettings()
    {
        if (_mainWindow is null)
        {
            _mainWindow = new MainWindow(this);
            _mainWindow.Closing += (_, e) =>
            {
                if (_exiting) return;
                e.Cancel = true;
                _mainWindow.Hide();
                FlushSettings();
                Tray.ShowBalloon(Loc.T("Tray.StillRunningTitle"), Loc.T("Tray.StillRunningText"));
            };
        }
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized) _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    public void Exit()
    {
        _exiting = true;
        FlushSettings();
        _mainWindow?.Close();
        Application.Current.Shutdown();
    }

    private void RaiseStateChanged() => StateChanged?.Invoke();

    private static void Dispatch(Action action) =>
        Application.Current?.Dispatcher.BeginInvoke(action, DispatcherPriority.Normal);

    public void Dispose()
    {
        Detection.Dispose();
        Hotkeys.Dispose();
        Game.Dispose();
        Tray.Dispose();
        Updates.Dispose();
        Stopwatch.Dispose();
        History.Close();
        Overlay.Close();
    }
}
