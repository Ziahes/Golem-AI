using System.Text.RegularExpressions;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Golem.App.Markdown;

/// <summary>
/// Resaltado de sintaxis ligero para los bloques de código: palabras clave, textos,
/// comentarios y números, con los colores de Golem. No pretende ser perfecto, sino legible.
/// </summary>
public static class SyntaxHighlighter
{
    private static IBrush PlainBrush => Golem.App.Themes.ThemeManager.Brush("TextPrimaryBrush");
    private static IBrush KeywordBrush => Golem.App.Themes.ThemeManager.Brush("RuneBrush");
    private static IBrush StringBrush => Golem.App.Themes.ThemeManager.Brush("SyntaxStringBrush");
    private static IBrush CommentBrush => Golem.App.Themes.ThemeManager.Brush("SyntaxCommentBrush");
    private static IBrush NumberBrush => Golem.App.Themes.ThemeManager.Brush("SyntaxNumberBrush");

    // Comentarios con // y /* */ (C#, JS, Java, C, Go, Rust...)
    private static readonly Regex SlashTokens = new(
        @"(?<comment>//[^\n]*|/\*[\s\S]*?\*/)|(?<string>""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])*'|`[^`]*`)|(?<number>\b\d+(?:\.\d+)?\b)|(?<word>\b[A-Za-z_][A-Za-z0-9_]*\b)",
        RegexOptions.Compiled);

    // Comentarios con # (Python, Bash, PowerShell, YAML...)
    private static readonly Regex HashTokens = new(
        @"(?<comment>#[^\n]*)|(?<string>""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])*')|(?<number>\b\d+(?:\.\d+)?\b)|(?<word>\b[A-Za-z_][A-Za-z0-9_]*\b)",
        RegexOptions.Compiled);

    // Comentarios con -- (SQL, Lua)
    private static readonly Regex DashTokens = new(
        @"(?<comment>--[^\n]*)|(?<string>""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])*')|(?<number>\b\d+(?:\.\d+)?\b)|(?<word>\b[A-Za-z_][A-Za-z0-9_]*\b)",
        RegexOptions.Compiled);

    private static readonly HashSet<string> HashLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "python", "py", "bash", "sh", "shell", "zsh", "powershell", "ps1", "pwsh", "yaml", "yml",
        "toml", "ruby", "rb", "perl", "r", "dockerfile", "makefile", "ini", "conf"
    };

    private static readonly HashSet<string> DashLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "sql", "lua", "haskell", "hs"
    };

    private static readonly HashSet<string> PlainLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "text", "txt", "plaintext", "plain", "markdown", "md", "output", "log", "console"
    };

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        // C# / Java / C / C++ / JS / TS / Go / Rust / PHP / Swift / Kotlin
        "abstract", "as", "async", "await", "base", "bool", "break", "byte", "case", "catch", "char",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum",
        "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto",
        "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new",
        "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
        "readonly", "record", "ref", "return", "sbyte", "sealed", "short", "sizeof", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unsafe", "ushort",
        "using", "var", "virtual", "void", "volatile", "while", "yield", "get", "set", "init", "let",
        "function", "export", "import", "from", "extends", "implements", "package", "super", "final",
        "boolean", "undefined", "type", "declare", "module", "require", "func", "go", "chan", "defer",
        "map", "range", "select", "fn", "impl", "mut", "pub", "use", "match", "loop", "where", "trait",
        "crate", "self", "Self", "auto", "template", "typename", "nullptr", "val", "fun", "when", "echo",
        // Python / Ruby / Bash / PowerShell
        "def", "elif", "except", "lambda", "pass", "raise", "with", "not", "and", "or", "None", "True",
        "False", "global", "nonlocal", "del", "assert", "end", "then", "fi", "done", "esac", "elsif",
        "unless", "until", "begin", "rescue", "param", "foreach", "function"
    };

    private static readonly HashSet<string> SqlKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "select", "from", "where", "insert", "into", "values", "update", "set", "delete", "create",
        "table", "drop", "alter", "add", "join", "inner", "left", "right", "outer", "on", "group", "by",
        "order", "having", "limit", "offset", "as", "and", "or", "not", "null", "is", "in", "like",
        "distinct", "count", "sum", "avg", "min", "max", "primary", "key", "foreign", "references",
        "index", "view", "union", "all", "case", "when", "then", "else", "end", "exists", "between",
        "local", "function", "return", "if", "for", "while", "do", "nil", "true", "false"
    };

    public static InlineCollection Highlight(string code, string? language)
    {
        var inlines = new InlineCollection();
        var lang = language?.Trim() ?? string.Empty;

        if (code.Length == 0 || PlainLanguages.Contains(lang))
        {
            inlines.Add(new Run(code) { Foreground = PlainBrush });
            return inlines;
        }

        var regex = HashLanguages.Contains(lang) ? HashTokens
            : DashLanguages.Contains(lang) ? DashTokens
            : SlashTokens;
        var keywords = DashLanguages.Contains(lang) ? SqlKeywords : Keywords;

        var position = 0;
        foreach (Match match in regex.Matches(code))
        {
            if (match.Index > position)
                inlines.Add(new Run(code[position..match.Index]) { Foreground = PlainBrush });

            var run = new Run(match.Value);
            if (match.Groups["comment"].Success)
            {
                run.Foreground = CommentBrush;
                run.FontStyle = FontStyle.Italic;
            }
            else if (match.Groups["string"].Success)
            {
                run.Foreground = StringBrush;
            }
            else if (match.Groups["number"].Success)
            {
                run.Foreground = NumberBrush;
            }
            else
            {
                run.Foreground = keywords.Contains(match.Value) ? KeywordBrush : PlainBrush;
            }

            inlines.Add(run);
            position = match.Index + match.Length;
        }

        if (position < code.Length)
            inlines.Add(new Run(code[position..]) { Foreground = PlainBrush });

        return inlines;
    }
}
