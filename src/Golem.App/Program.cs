using Avalonia;
using Golem.App.Services;

namespace Golem.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Tras una actualización: se espera a que se cierre la versión anterior y se borra.
        AppUpdater.WaitForPreviousInstance(args);
        AppUpdater.CleanupPreviousVersion();

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // También lo usa el diseñador visual de Avalonia.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
