using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Golem.App.Themes;

/// <summary>Un tema de colores de Golem.</summary>
public sealed class GolemThemeInfo
{
    public required string Id { get; init; }
    public required string NameKey { get; init; }
    public bool IsLight { get; init; }

    /// <summary>Colores por clave de recurso (sin el sufijo "Brush").</summary>
    public required IReadOnlyDictionary<string, string> Colors { get; init; }

    public string Name => Golem.App.Localization.Loc.T(NameKey);

    public IBrush Swatch(string key) => new SolidColorBrush(Color.Parse(Colors[key]));
    public IBrush BackgroundSwatch => Swatch("StoneDark");
    public IBrush SurfaceSwatch => Swatch("Granite");
    public IBrush RuneSwatch => Swatch("Rune");
    public IBrush TextSwatch => Swatch("TextPrimary");
}

/// <summary>
/// Aplica los temas cambiando el color de los pinceles de la aplicación. Como los pinceles son
/// los mismos objetos, todo lo que ya está en pantalla (incluido el Markdown) cambia al momento.
/// </summary>
public static class ThemeManager
{
    public const string DefaultId = "granite";

    public static IReadOnlyList<GolemThemeInfo> Themes { get; } =
    [
        new()
        {
            Id = "granite", NameKey = "ThemeGranite",
            Colors = Palette("#1C1E21", "#2B2E33", "#33373D", "#45494F", "#5A5E66", "#2F2A22",
                "#E8A33D", "#F2B65A", "#B5792A", "#E6E2DA", "#9A968E", "#D9534F", "#E46A66", "#6DBE6D", "#CC101214",
                "#3A3E45", "#17191C", "#202327", "#A8C98A", "#7D7A72", "#D98E5B")
        },
        new()
        {
            Id = "obsidian", NameKey = "ThemeObsidian",
            Colors = Palette("#0E0E10", "#17171A", "#202024", "#2E2E33", "#45454C", "#2A1614",
                "#E5533D", "#F07060", "#A93A2A", "#ECE8E4", "#8E8A86", "#E0475B", "#EA6878", "#6DBE6D", "#D9050506",
                "#26262B", "#0A0A0C", "#131316", "#A8C98A", "#6E6A66", "#E8A33D")
        },
        new()
        {
            Id = "marble", NameKey = "ThemeMarble", IsLight = true,
            Colors = Palette("#EEEAE3", "#F9F7F3", "#E6E1D8", "#D6CFC3", "#B5AC9E", "#F3E6D0",
                "#B86E12", "#CC8124", "#9A5C10", "#2A2723", "#6F6A62", "#C9302C", "#D9534F", "#3E9B3E", "#99403A30",
                "#E6E0D5", "#EAE5DC", "#DED7CB", "#4E7A2E", "#8A847A", "#B4562A")
        },
        new()
        {
            Id = "moss", NameKey = "ThemeMoss",
            Colors = Palette("#161B17", "#1F2620", "#283029", "#364036", "#4C584B", "#26301F",
                "#9ACD32", "#B0DD55", "#6E9A1E", "#E3E8DF", "#919A8D", "#D9534F", "#E46A66", "#6DBE6D", "#CC0C100D",
                "#2F382F", "#121613", "#1A201B", "#E0C27A", "#77806F", "#D98E5B")
        },
        new()
        {
            Id = "glacier", NameKey = "ThemeGlacier",
            Colors = Palette("#161B22", "#1E252E", "#27303B", "#34404D", "#4A5868", "#1D2A38",
                "#5EB8F0", "#82CAF5", "#3A86B8", "#E2E8EF", "#8E99A6", "#D9534F", "#E46A66", "#6DBE6D", "#CC0D1117",
                "#2C3642", "#10151B", "#182029", "#A8C98A", "#6F7B88", "#E8A33D")
        }
    ];

    public static string CurrentId { get; private set; } = DefaultId;

    public static GolemThemeInfo Find(string? id) =>
        Themes.FirstOrDefault(t => t.Id == id) ?? Themes[0];

    public static void Apply(string? id)
    {
        if (Application.Current is not { } app) return;
        var theme = Find(id);
        CurrentId = theme.Id;

        foreach (var (key, value) in theme.Colors)
            SetBrush(app, key + "Brush", Color.Parse(value));

        // Derivados: velo del arrastre y fondo ámbar translúcido.
        var rune = Color.Parse(theme.Colors["Rune"]);
        var stone = Color.Parse(theme.Colors["StoneDark"]);
        SetBrush(app, "RuneTintBrush", Color.FromArgb(0x33, rune.R, rune.G, rune.B));
        SetBrush(app, "DropOverlayBrush", Color.FromArgb(0xB3, stone.R, stone.G, stone.B));

        // Los controles de Fluent (casillas, listas…) siguen el modo claro u oscuro y el acento.
        var variant = theme.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;
        if (app.Styles.OfType<FluentTheme>().FirstOrDefault() is { } fluent
            && fluent.Palettes.TryGetValue(variant, out var palette))
            palette.Accent = rune;
        app.RequestedThemeVariant = variant;
    }

    /// <summary>Pincel de la aplicación (para lo que se dibuja desde código, como el Markdown).</summary>
    public static IBrush Brush(string key) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true && value is IBrush brush
            ? brush
            : Brushes.Gray;

    private static void SetBrush(Application app, string key, Color color)
    {
        if (app.Resources.TryGetValue(key, out var existing) && existing is SolidColorBrush brush)
            brush.Color = color;
        else
            app.Resources[key] = new SolidColorBrush(color);
    }

    private static Dictionary<string, string> Palette(
        string stoneDark, string granite, string graniteLight, string slate, string basalt, string warmStone,
        string rune, string runeHover, string runeDim, string textPrimary, string textMuted,
        string danger, string dangerHover, string online, string overlay,
        string inlineCode, string codeBlock, string codeHeader,
        string syntaxString, string syntaxComment, string syntaxNumber) => new()
    {
        ["StoneDark"] = stoneDark, ["Granite"] = granite, ["GraniteLight"] = graniteLight,
        ["Slate"] = slate, ["Basalt"] = basalt, ["WarmStone"] = warmStone,
        ["Rune"] = rune, ["RuneHover"] = runeHover, ["RuneDim"] = runeDim,
        ["TextPrimary"] = textPrimary, ["TextMuted"] = textMuted,
        ["Danger"] = danger, ["DangerHover"] = dangerHover, ["Online"] = online, ["Overlay"] = overlay,
        ["InlineCode"] = inlineCode, ["CodeBlock"] = codeBlock, ["CodeHeader"] = codeHeader,
        ["SyntaxString"] = syntaxString, ["SyntaxComment"] = syntaxComment, ["SyntaxNumber"] = syntaxNumber
    };
}
