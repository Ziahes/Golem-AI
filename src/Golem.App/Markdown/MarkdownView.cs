using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Golem.App.Markdown;

/// <summary>
/// Muestra texto Markdown. Mientras la respuesta llega en tiempo real, el redibujado se
/// agrupa (como mucho cada 80 ms) para que la interfaz siga fluida.
/// </summary>
public sealed class MarkdownView : Decorator
{
    public static readonly StyledProperty<string?> MarkdownProperty =
        AvaloniaProperty.Register<MarkdownView, string?>(nameof(Markdown));

    private readonly DispatcherTimer _renderTimer = new() { Interval = TimeSpan.FromMilliseconds(80) };

    public MarkdownView()
    {
        _renderTimer.Tick += (_, _) =>
        {
            _renderTimer.Stop();
            Render();
        };
    }

    public string? Markdown
    {
        get => GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != MarkdownProperty) return;

        if (Child is null)
            Render();
        else if (!_renderTimer.IsEnabled)
            _renderTimer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _renderTimer.Stop();
    }

    private void Render()
    {
        var text = Markdown ?? string.Empty;
        try
        {
            Child = MarkdownRenderer.Render(text);
        }
        catch (Exception)
        {
            // Si algo no se puede interpretar, se muestra el texto tal cual.
            Child = new SelectableTextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 14
            };
        }
    }
}
