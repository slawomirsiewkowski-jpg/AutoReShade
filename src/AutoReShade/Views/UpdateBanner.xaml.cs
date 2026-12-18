using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using AutoReShade.Core;
using AutoReShade.Core.Localization;
using AutoReShade.Core.Updates;
using AutoReShade.Services;

namespace AutoReShade.Views;

/// <summary>"Version X is available [Update]" in the window header; hidden while there is nothing to install.</summary>
public partial class UpdateBanner : UserControl
{
    private UpdateService? _updates;

    public UpdateBanner() => InitializeComponent();

    public void Attach(UpdateService updates)
    {
        _updates = updates;
        updates.Changed += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        var release = _updates?.Available;
        Visibility = release is null ? Visibility.Collapsed : Visibility.Visible;
        if (release is null || _updates is null) return;

        TitleText.Text = _updates.IsInstalling
            ? Loc.F("Update.Downloading", release.Version.ToString(3))
            : Loc.F("Update.Available", release.Version.ToString(3));
        UpdateButton.IsEnabled = !_updates.IsInstalling;
    }

    private async void OnUpdate(object sender, RoutedEventArgs e)
    {
        if (_updates is null) return;
        try
        {
            await _updates.InstallAsync();
        }
        catch (UpdateException ex)
        {
            MessageBox.Show(Window.GetWindow(this), ex.Message, Loc.T("Update.Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnOpenReleaseNotes(object sender, RoutedEventArgs e)
    {
        var page = _updates?.Available?.PageUrl;
        if (page is null) return;
        try
        {
            Process.Start(new ProcessStartInfo(page.ToString()) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            Log.Warn($"Could not open {page}: {ex.Message}");
        }
    }
}
