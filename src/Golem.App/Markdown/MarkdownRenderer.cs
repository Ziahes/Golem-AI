using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Golem.App.Localization;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MdBlock = Markdig.Syntax.Block;
using MdInline = Markdig.Syntax.Inlines.Inline;

namespace Golem.App.Markdown;

/// <summary>
/// Convierte texto Markdown en controles de Avalonia con el estilo de Golem:
/// títulos, párrafos, listas, citas, tablas, separadores y bloques de código resaltados.
/// </summary>
public static class MarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseEmphasisExtras()
        .UseAutoLinks()
        .Build();

    private static readonly FontFamily MonoFont = new("Cascadia Code, Cascadia Mono, Consolas, Menlo, monospace");

    private static IBrush TextBrush => Golem.App.Themes.ThemeManager.Brush("TextPrimaryBrush");
    private static IBrush MutedBrush => Golem.App.Themes.ThemeManager.Brush("TextMutedBrush");
    private static IBrush RuneBrush => Golem.App.Themes.ThemeManager.Brush("RuneBrush");
    private static IBrush RuneDimBrush => Golem.App.Themes.ThemeManager.Brush("RuneDimBrush");
    private static IBrush InlineCodeBackground => Golem.App.Themes.ThemeManager.Brush("InlineCodeBrush");
    private static IBrush CodeBlockBackground => Golem.App.Themes.ThemeManager.Brush("CodeBlockBrush");
    private static IBrush CodeHeaderBackground => Golem.App.Themes.ThemeManager.Brush("CodeHeaderBrush");
    private static IBrush LineBrush => Golem.App.Themes.ThemeManager.Brush("SlateBrush");
    private static IBrush TableHeaderBackground => Golem.App.Themes.ThemeManager.Brush("GraniteLightBrush");

    private const double BodySize = 14;

    public static Control Render(string markdown)
    {
        var document = global::Markdig.Markdown.Parse(markdown, Pipeline);
        var panel = new StackPanel { Spacing = 10 };

        foreach (var block in document)
            AddBlock(panel.Children, block);

        return panel;
    }

    // ───────────────────────── Bloques ─────────────────────────

    private static void AddBlock(Avalonia.Controls.Controls target, MdBlock block)
    {
        switch (block)
        {
            case HeadingBlock heading:
                target.Add(CreateHeading(heading));
                break;

            case ParagraphBlock paragraph:
                target.Add(TextFromInlines(paragraph.Inline));
                break;

            case FencedCodeBlock fenced:
                target.Add(CreateCodeBlock(fenced.Lines.ToString(), fenced.Info));
                break;

            case CodeBlock code:
                target.Add(CreateCodeBlock(code.Lines.ToString(), null));
                break;

            case ListBlock list:
                target.Add(CreateList(list));
                break;

            case QuoteBlock quote:
                target.Add(CreateQuote(quote));
                break;

            case ThematicBreakBlock:
                target.Add(new Rectangle { Height = 1, Fill = LineBrush, Margin = new Thickness(0, 6) });
                break;

            case Table table:
                target.Add(CreateTable(table));
                break;

            case ContainerBlock container:
                foreach (var child in container)
                    AddBlock(target, child);
                break;

            case LeafBlock leaf when leaf.Inline is not null:
                target.Add(TextFromInlines(leaf.Inline));
                break;

            case LeafBlock leaf:
                target.Add(PlainText(leaf.Lines.ToString()));
                break;
        }
    }

    private static Control CreateHeading(HeadingBlock heading)
    {
        var text = TextFromInlines(heading.Inline);
        text.FontWeight = FontWeight.Bold;
        text.FontSize = heading.Level switch
        {
            1 => 22,
            2 => 19,
            3 => 17,
            _ => 15
        };
        text.Margin = new Thickness(0, heading.Level <= 2 ? 6 : 2, 0, 0);
        return text;
    }

    private static Control CreateList(ListBlock list)
    {
        var panel = new StackPanel { Spacing = 4 };
        var number = 1;
        if (list.IsOrdered && int.TryParse(list.OrderedStart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var start))
            number = start;

        foreach (var item in list)
        {
            if (item is not ListItemBlock listItem) continue;

            var marker = new TextBlock
            {
                Text = list.IsOrdered ? $"{number++}." : "•",
                Foreground = RuneBrush,
                FontSize = BodySize,
                FontWeight = FontWeight.Bold,
                Margin = new Thickness(4, 0, 10, 0),
                MinWidth = list.IsOrdered ? 18 : 8
            };

            var content = new StackPanel { Spacing = 6 };
            foreach (var child in listItem)
                AddBlock(content.Children, child);

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(marker, 0);
            Grid.SetColumn(content, 1);
            row.Children.Add(marker);
            row.Children.Add(content);
            panel.Children.Add(row);
        }

        return panel;
    }

    private static Control CreateQuote(QuoteBlock quote)
    {
        var content = new StackPanel { Spacing = 6 };
        foreach (var child in quote)
            AddBlock(content.Children, child);

        foreach (var text in content.Children.OfType<TextBlock>())
            text.Foreground = MutedBrush;

        return new Border
        {
            BorderBrush = RuneDimBrush,
            BorderThickness = new Thickness(3, 0, 0, 0),
            Padding = new Thickness(12, 2, 0, 2),
            Child = content
        };
    }

    private static Control CreateTable(Table table)
    {
        var rows = table.OfType<TableRow>().ToList();
        var columns = rows.Count == 0 ? 0 : rows.Max(r => r.Count);

        var grid = new Grid();
        for (var c = 0; c < columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

        for (var r = 0; r < rows.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var row = rows[r];

            for (var c = 0; c < row.Count; c++)
            {
                if (row[c] is not TableCell cell) continue;

                var content = new StackPanel();
                foreach (var child in cell)
                    AddBlock(content.Children, child);

                if (row.IsHeader)
                    foreach (var text in content.Children.OfType<TextBlock>())
                        text.FontWeight = FontWeight.Bold;

                var border = new Border
                {
                    BorderBrush = LineBrush,
                    BorderThickness = new Thickness(c == 0 ? 1 : 0, r == 0 ? 1 : 0, 1, 1),
                    Background = row.IsHeader ? TableHeaderBackground : null,
                    Padding = new Thickness(10, 6),
                    Child = content
                };
                Grid.SetRow(border, r);
                Grid.SetColumn(border, c);
                grid.Children.Add(border);
            }
        }

        return new Border
        {
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = grid
        };
    }

    private static Control CreateCodeBlock(string code, string? language)
    {
        code = code.TrimEnd('\r', '\n');
        var label = string.IsNullOrWhiteSpace(language) ? "code" : language.Trim();

        var languageText = new TextBlock
        {
            Text = label,
            Foreground = MutedBrush,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };

        var copyButton = new Button
        {
            Content = Loc.T("Copy"),
            FontSize = 12,
            Padding = new Thickness(10, 3),
            Background = Brushes.Transparent,
            Foreground = MutedBrush,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            VerticalAlignment = VerticalAlignment.Center
        };
        copyButton.Classes.Add("ghost");
        copyButton.Click += async (_, _) =>
        {
            await ClipboardHelper.CopyAsync(code);
            copyButton.Content = "✓ " + Loc.T("Copied");
            DispatcherTimer.RunOnce(() => copyButton.Content = Loc.T("Copy"), TimeSpan.FromSeconds(1.5));
        };

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Background = CodeHeaderBackground
        };
        var headerBorder = new Border { Padding = new Thickness(14, 4, 6, 4), Background = CodeHeaderBackground, Child = header };
        Grid.SetColumn(languageText, 0);
        Grid.SetColumn(copyButton, 1);
        header.Children.Add(languageText);
        header.Children.Add(copyButton);

        var codeText = new SelectableTextBlock
        {
            FontFamily = MonoFont,
            FontSize = 13,
            LineHeight = 20,
            TextWrapping = TextWrapping.Wrap,
            Inlines = SyntaxHighlighter.Highlight(code, language),
            Margin = new Thickness(14, 10)
        };

        var layout = new DockPanel();
        DockPanel.SetDock(headerBorder, Dock.Top);
        layout.Children.Add(headerBorder);
        layout.Children.Add(codeText);

        return new Border
        {
            Background = CodeBlockBackground,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Child = layout
        };
    }

    // ───────────────────────── Texto en línea ─────────────────────────

    private static SelectableTextBlock TextFromInlines(ContainerInline? container)
    {
        var inlines = new InlineCollection();
        if (container is not null)
            foreach (var inline in container)
                AddInline(inlines, inline);

        return new SelectableTextBlock
        {
            Inlines = inlines,
            TextWrapping = TextWrapping.Wrap,
            FontSize = BodySize,
            LineHeight = 22,
            Foreground = TextBrush
        };
    }

    private static SelectableTextBlock PlainText(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        FontSize = BodySize,
        LineHeight = 22,
        Foreground = TextBrush
    };

    private static void AddInline(InlineCollection target, MdInline inline)
    {
        switch (inline)
        {
            case LiteralInline literal:
                target.Add(new Run(literal.Content.ToString()));
                break;

            case EmphasisInline emphasis:
            {
                Span span = emphasis.DelimiterChar == '~'
                    ? new Span { TextDecorations = TextDecorations.Strikethrough }
                    : emphasis.DelimiterCount >= 2
                        ? new Bold()
                        : new Italic();
                foreach (var child in emphasis)
                    AddInline(span.Inlines, child);
                target.Add(span);
                break;
            }

            case CodeInline code:
                target.Add(new Run(code.Content)
                {
                    FontFamily = MonoFont,
                    FontSize = 13,
                    Background = InlineCodeBackground,
                    Foreground = RuneBrush
                });
                break;

            case LinkInline { IsImage: true } image:
                target.Add(new Run($"[{image.Title ?? image.Url}]") { Foreground = MutedBrush });
                break;

            case LinkInline link:
            {
                var span = new Span { Foreground = RuneBrush, TextDecorations = TextDecorations.Underline };
                foreach (var child in link)
                    AddInline(span.Inlines, child);
                if (span.Inlines.Count == 0)
                    span.Inlines.Add(new Run(link.Url ?? string.Empty));
                target.Add(span);
                break;
            }

            case AutolinkInline autolink:
                target.Add(new Run(autolink.Url) { Foreground = RuneBrush, TextDecorations = TextDecorations.Underline });
                break;

            case LineBreakInline lineBreak:
                if (lineBreak.IsHard) target.Add(new LineBreak());
                else target.Add(new Run(" "));
                break;

            case HtmlEntityInline entity:
                target.Add(new Run(entity.Transcoded.ToString()));
                break;

            case HtmlInline html:
                target.Add(new Run(html.Tag));
                break;

            case ContainerInline container:
                foreach (var child in container)
                    AddInline(target, child);
                break;

            default:
                target.Add(new Run(inline.ToString()));
                break;
        }
    }
}
