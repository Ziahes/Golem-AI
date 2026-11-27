using System.ComponentModel;
using System.Globalization;

namespace Golem.App.Localization;

/// <summary>Un idioma disponible en el selector de Ajustes.</summary>
public sealed record LanguageOption(string Code, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// Servicio de idioma. La interfaz se enlaza a su indexador, así que al cambiar de idioma
/// todos los textos se actualizan al momento sin reiniciar.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public const string Spanish = "es";
    public const string English = "en";

    public static Loc Instance { get; } = new();

    public static IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new(Spanish, "Español"),
        new(English, "English")
    ];

    private IReadOnlyDictionary<string, string> _strings = Strings.Es;

    private Loc()
    {
    }

    public string Language { get; private set; } = Spanish;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Texto de una clave en el idioma actual (si falta, se usa el inglés).</summary>
    public string this[string key] =>
        _strings.TryGetValue(key, out var text) ? text
        : Strings.En.TryGetValue(key, out var fallback) ? fallback
        : key;

    public static string T(string key) => Instance[key];

    public static string T(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, Instance[key], args);

    public void SetLanguage(string? code)
    {
        Language = Resolve(code);
        _strings = Language == English ? Strings.En : Strings.Es;

        // "Item" e "Item[]" avisan a las vistas de que han cambiado todos los textos del indexador.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
    }

    /// <summary>
    /// Devuelve el idioma guardado o, si no hay ninguno, el del sistema
    /// (español si Windows está en español, inglés en cualquier otro caso).
    /// </summary>
    public static string Resolve(string? code) => code switch
    {
        Spanish or English => code!,
        _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Spanish ? Spanish : English
    };

    public static LanguageOption OptionFor(string code) =>
        Languages.FirstOrDefault(l => l.Code == code) ?? Languages[0];
}
