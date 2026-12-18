using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using AutoReShade.Core;
using AutoReShade.Services;

namespace AutoReShade.Views;

/// <summary>The "Streaming" tab: turn the OBS files on or off and explain how to add them in OBS.</summary>
public partial class StreamingTab : UserControl
{
    private AppController? _app;
    private bool _loading;

    public StreamingTab() => InitializeComponent();

    public void Attach(AppController app)
    {
        _app = app;
        _loading = true;
        EnabledBox.IsChecked = app.Settings.Streaming.WriteObsFiles;
        _loading = false;
        FolderText.Text = app.Obs.Folder;
    }

    private void OnEnabledChanged(object sender, RoutedEventArgs e)
    {
        if (_loading || _app is null) return;
        var isOn = EnabledBox.IsChecked == true;
        _app.Settings.Streaming.WriteObsFiles = isOn;
        _app.SettingsChanged();

        var map = _app.CurrentMap;
        if (isOn) _app.Obs.Update(map, map is null ? null : _app.Settings.ResolveClock(map));
        else _app.Obs.TurnedOff();
    }

    private void OnOpenFolder(object sender, RoutedEventArgs e)
    {
        if (_app is null) return;
        var folder = _app.Obs.Folder;
        Directory.CreateDirectory(folder);
        try
        {
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            Log.Warn($"Could not open {folder}: {ex.Message}");
        }
    }
}
