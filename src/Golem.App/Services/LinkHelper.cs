using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace Golem.App.Services;

/// <summary>Abre enlaces en el navegador predeterminado.</summary>
public static class LinkHelper
{
    public static async Task OpenAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;

        // Cualquier ventana abierta sirve (la principal puede estar oculta en la bandeja).
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            && (desktop.MainWindow ?? desktop.Windows.FirstOrDefault()) is TopLevel window
            && await window.Launcher.LaunchUriAsync(uri))
            return;

        // Sin ventanas: se abre con el sistema directamente.
        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo("xdg-open", uri.AbsoluteUri) { UseShellExecute = false });
        }
        catch
        {
            // No hay navegador disponible: no se puede hacer nada más.
        }
    }
}
