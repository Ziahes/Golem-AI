using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;

namespace Golem.App.Services;

/// <summary>Abre enlaces en el navegador predeterminado.</summary>
public static class LinkHelper
{
    public static async Task OpenAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
            await window.Launcher.LaunchUriAsync(uri);
    }
}
