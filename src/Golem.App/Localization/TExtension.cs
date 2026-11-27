using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace Golem.App.Localization;

/// <summary>
/// Extensión XAML para textos traducidos: <c>Text="{i18n:T Send}"</c>.
/// Devuelve un enlace al servicio de idioma, de modo que el texto cambia al cambiar de idioma.
/// </summary>
public sealed class TExtension : MarkupExtension
{
    public TExtension()
    {
    }

    public TExtension(string key)
    {
        Key = key;
    }

    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]")
        {
            Source = Loc.Instance,
            Mode = BindingMode.OneWay
        };
}
