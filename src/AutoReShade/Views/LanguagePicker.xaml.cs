using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using AutoReShade.Core.Localization;
using AutoReShade.Services;

namespace AutoReShade.Views;

/// <summary>Language choice on the General tab. The new language shows after a restart, which it offers to do.</summary>
public partial class LanguagePicker : UserControl
{
    private AppController? _app;
    private bool _loading;

    public LanguagePicker() => InitializeComponent();

    public void Attach(AppController app)
    {
        _app = app;
        var options = new List<LanguageInfo> { new(Translations.Automatic, Loc.T("General.LanguageAuto")) };
        options.AddRange(app.Translations.Languages);

        _loading = true;
        LanguageBox.ItemsSource = options;
        LanguageBox.SelectedItem = options.FirstOrDefault(o => o.Code == app.Settings.Language) ?? options[0];
        _loading = false;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _app is null || LanguageBox.SelectedItem is not LanguageInfo choice) return;
        _app.Settings.Language = choice.Code;
        _app.FlushSettings();

        var newLanguage = _app.Translations.Resolve(choice.Code, CultureInfo.CurrentUICulture);
        if (newLanguage == Loc.Language || Environment.ProcessPath is not { } exePath) return;
        var question = _app.Translations.Get(newLanguage, "General.LanguageRestart");
        if (MessageBox.Show(Window.GetWindow(this), question, "AutoReShade", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        AppRestarter.StartNewCopy(exePath, AppRestarter.RestartArgument);
        _app.Exit();
    }
}
