using System.Windows;
using System.Windows.Controls;
using AutoReShade.Core.Duel;
using AutoReShade.Services;

namespace AutoReShade.Views;

/// <summary>The "1v1 stopwatch" tab: how to use it, on/off, buttons, and the saved rounds.</summary>
public partial class StopwatchTab : UserControl
{
    private AppController? _app;
    private bool _loading;

    public StopwatchTab() => InitializeComponent();

    public void Attach(AppController app)
    {
        _app = app;
        app.Stopwatch.Changed += Refresh;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) Refresh();
        };
        Refresh();
    }

    private void Refresh()
    {
        if (_app is null) return;
        var hotkeys = _app.Settings.Hotkeys;
        var watch = _app.Stopwatch.Watch;

        _loading = true;
        EnabledBox.IsChecked = _app.Settings.Stopwatch.Enabled;
        _loading = false;

        HowToText.Text =
            $"A big stopwatch for 1v1s, shown above the game while you use it. Press {KeyName(hotkeys.StopwatchStartStop)} to start and stop it. " +
            $"Press {KeyName(hotkeys.StopwatchNextRound)} to save the time as a round and start the next one from zero; press it again to clear all rounds. " +
            "You can change these keys on the Hotkeys tab.";
        StartStopButton.Content = watch.IsRunning ? "Stop" : "Start";
        MoveButton.Content = _app.Stopwatch.IsAdjusting ? "Done moving" : "Move / resize stopwatch";

        var times = watch.Rounds.Select((time, i) => $"Round {i + 1}:  {DuelFormatter.FormatTime(time)}").ToList();
        if (watch.Elapsed > TimeSpan.Zero) times.Add($"Now:  {DuelFormatter.FormatTime(watch.Elapsed)}{(watch.IsRunning ? " (running)" : "")}");
        RoundsText.Text = times.Count > 0 ? string.Join("\n", times) : "No rounds yet.";
        ComparisonText.Text = DuelFormatter.Comparison(watch.Rounds, watch.Elapsed) ?? string.Empty;
    }

    private static string KeyName(string hotkey) => string.IsNullOrWhiteSpace(hotkey) ? "its hotkey (not set)" : hotkey;

    private void OnEnabledChanged(object sender, RoutedEventArgs e)
    {
        if (_loading || _app is null) return;
        _app.Settings.Stopwatch.Enabled = EnabledBox.IsChecked == true;
        _app.SettingsChanged();
        _app.Stopwatch.Refresh();
    }

    private void OnStartStop(object sender, RoutedEventArgs e) => _app?.Stopwatch.StartStop();

    private void OnNextRound(object sender, RoutedEventArgs e) => _app?.Stopwatch.NextRound();

    private void OnReset(object sender, RoutedEventArgs e) => _app?.Stopwatch.Reset();

    private void OnMove(object sender, RoutedEventArgs e) => _app?.Stopwatch.ToggleAdjust();
}
