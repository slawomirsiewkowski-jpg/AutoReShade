using System.Windows.Threading;
using AutoReShade.Core.Duel;
using AutoReShade.Core.Settings;
using AutoReShade.Native;
using AutoReShade.Overlay;

namespace AutoReShade.Services;

/// <summary>The 1v1 stopwatch: its hotkey actions, and keeping its window up to date.</summary>
public sealed class StopwatchService : IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(100);

    private readonly DispatcherTimer _timer = new() { Interval = RefreshInterval };
    private readonly StopwatchWindow _window = new();
    private readonly Func<AppSettings> _settings;
    private readonly GameMonitor _game;
    private readonly Func<Win32.RECT> _monitor;
    private readonly Action _settingsChanged;

    public StopwatchService(Func<AppSettings> settings, GameMonitor game, Func<Win32.RECT> monitor, Action settingsChanged)
    {
        _settings = settings;
        _game = game;
        _monitor = monitor;
        _settingsChanged = settingsChanged;
        _timer.Tick += (_, _) => Refresh();
        _window.Adjusted += OnAdjusted;
        _window.AdjustFinished += () =>
        {
            _settingsChanged();
            UpdateTimer();
            Changed?.Invoke();
        };
    }

    public DuelStopwatch Watch { get; } = new(TimeProvider.System);

    public bool IsAdjusting => _window.IsAdjusting;

    /// <summary>Raised when rounds or the move mode change, for the stopwatch tab.</summary>
    public event Action? Changed;

    /// <summary>Raised when "next round" saved a round, with its time.</summary>
    public event Action<TimeSpan>? RoundSaved;

    public void StartStop() => Apply(Watch.StartStop);

    public void NextRound()
    {
        var savedBefore = Watch.Rounds.Count;
        Apply(Watch.NextRound);
        if (Watch.Rounds.Count > savedBefore) RoundSaved?.Invoke(Watch.Rounds[^1]);
    }

    public void Reset() => Apply(Watch.Reset);

    public void ToggleAdjust()
    {
        if (_window.IsAdjusting)
        {
            _window.EndAdjust();
            return;
        }
        _window.BeginAdjust();
        Apply(() => { });
        _window.Activate();
    }

    /// <summary>Shows or hides the stopwatch now, e.g. after its settings changed.</summary>
    public void Refresh()
    {
        var settings = _settings();
        var game = _game.Current;
        var isAllowedOnScreen = !settings.Overlay.OnlyWhenGameFocused || game.IsForeground;
        _window.Refresh(Watch, settings.Stopwatch, _monitor(), isAllowedOnScreen);
    }

    private void Apply(Action change)
    {
        change();
        UpdateTimer();
        Refresh();
        Changed?.Invoke();
    }

    private void UpdateTimer()
    {
        if (Watch.IsUsed || _window.IsAdjusting) _timer.Start();
        else _timer.Stop();
    }

    private void OnAdjusted(double centreX, double top, double size)
    {
        var settings = _settings().Stopwatch;
        settings.X = centreX;
        settings.Y = top;
        settings.Size = size;
        Refresh();
    }

    public void Dispose()
    {
        _timer.Stop();
        _window.Close();
    }
}
