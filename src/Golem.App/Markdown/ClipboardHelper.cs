using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;

namespace Golem.App.Markdown;

/// <summary>Acceso sencillo al portapapeles desde cualquier parte de la aplicación.</summary>
public static class ClipboardHelper
{
    public static async Task CopyAsync(string text)
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window }
            && window.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }
}
