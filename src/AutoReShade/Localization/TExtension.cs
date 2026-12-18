using System.Windows.Markup;
using AutoReShade.Core.Localization;

namespace AutoReShade.Localization;

/// <summary>A translated text in XAML: <c>Text="{loc:T Maps.Search}"</c>. The language is fixed at start-up.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }

    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Key);
}
