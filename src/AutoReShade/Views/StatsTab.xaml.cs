using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using AutoReShade.Core.Duel;
using AutoReShade.Core.History;
using AutoReShade.Core.Localization;
using AutoReShade.Services;
using Microsoft.Win32;

namespace AutoReShade.Views;

/// <summary>The "Statistics" tab: maps, realms, match lengths, play time and 1v1 records for a chosen period.</summary>
public partial class StatsTab : UserControl
{
    private const int WeekDays = 7;

    private AppController? _app;

    public StatsTab() => InitializeComponent();

    public sealed record MapRow(string Name, int Matches, string Average, string Longest, string Shortest);

    public sealed record RealmRow(string Name, int Matches);

    public sealed record DuelRow(string Name, int Rounds, string Longest, string Shortest);

    public void Attach(AppController app)
    {
        _app = app;
        PeriodBox.SelectedIndex = 0;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) Refresh();
        };
    }

    private IReadOnlyList<HistoryEntry> AllEntries(AppController app) => app.HistoryStore.Load().Concat(app.History.Pending()).ToList();

    private DateTime PeriodStart() => PeriodBox.SelectedIndex switch
    {
        0 => DateTime.Today,
        1 => DateTime.Today.AddDays(1 - WeekDays),
        _ => DateTime.MinValue,
    };

    private void Refresh()
    {
        if (_app is null) return;
        var stats = HistoryStats.Compute(AllEntries(_app), PeriodStart(), DateTime.Now);

        MatchesText.Text = stats.Matches > 0 ? Loc.F("Stats.MatchesValue", stats.Matches) : Loc.T("Stats.Nothing");
        MatchLengthText.Text = stats.AverageMatch is { } average ? Loc.F("Stats.AverageMatch", Length(average)) : string.Empty;
        MatchRangeText.Text = stats.LongestMatch is { } longest && stats.ShortestMatch is { } shortest
            ? Loc.F("Stats.LongestShortest", Length(longest), Length(shortest))
            : string.Empty;
        PlayTimeText.Text = Loc.F("Stats.PlayTimeValue", $"{(int)stats.PlayTime.TotalHours}:{stats.PlayTime.Minutes:00} h", stats.Sessions);
        PerHourText.Text = stats.MatchesPerHour is { } perHour ? Loc.F("Stats.PerHour", perHour) : string.Empty;
        BusiestHourText.Text = stats.BusiestHour is { } hour ? Loc.F("Stats.BusiestHour", hour, (hour + 1) % 24) : string.Empty;

        MapsList.ItemsSource = stats.Maps.Select(m => new MapRow(MapName(m.MapId), m.Matches, Length(m.Average), Length(m.Longest), Length(m.Shortest))).ToList();
        RealmsList.ItemsSource = stats.Realms.Select(r => new RealmRow(RealmName(r.RealmId), r.Matches)).ToList();
        DuelsList.ItemsSource = stats.Duels.Select(d => new DuelRow(
            d.MapId is null ? Loc.T("Stats.NoMap") : MapName(d.MapId), d.Rounds, DuelFormatter.FormatTime(d.Longest), DuelFormatter.FormatTime(d.Shortest))).ToList();
    }

    private string MapName(string? id) => _app?.Catalog.FindMap(id)?.DisplayName ?? id ?? string.Empty;

    private string RealmName(string? id) => _app?.Catalog.FindRealm(id)?.DisplayName ?? id ?? string.Empty;

    /// <summary>"11:03", or "1:02:03" past an hour; empty when unknown.</summary>
    private static string Length(TimeSpan? time) => time switch
    {
        null => string.Empty,
        { TotalHours: >= 1 } t => $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}",
        { } t => $"{(int)t.TotalMinutes}:{t.Seconds:00}",
    };

    private void OnPeriodChanged(object sender, SelectionChangedEventArgs e) => Refresh();

    private void OnExport(object sender, RoutedEventArgs e)
    {
        if (_app is null) return;
        var dialog = new SaveFileDialog
        {
            FileName = $"{Loc.T("Stats.ExportFileName")} {DateTime.Now:yyyy-MM-dd}.csv",
            Filter = $"{Loc.T("Dialog.Csv")}|*.csv",
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;

        var entries = AllEntries(_app);
        try
        {
            // Excel needs the byte order mark to read Polish and other accented letters correctly.
            using var writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            HistoryCsv.Write(writer, entries, MapName, RealmName, CultureInfo.CurrentCulture);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(Window.GetWindow(this), Loc.F("Stats.ExportFailed", ex.Message), "AutoReShade", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        MessageBox.Show(Window.GetWindow(this), Loc.F("Stats.Exported", entries.Count, dialog.FileName), "AutoReShade", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
