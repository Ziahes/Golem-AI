using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace Golem.App.Views;

/// <summary>Aviso en la esquina inferior derecha cuando termina una respuesta.</summary>
public partial class NotificationWindow : Window
{
    /// <summary>Se ha hecho clic en el aviso.</summary>
    public event EventHandler? Clicked;

    public NotificationWindow()
    {
        AvaloniaXamlLoader.Load(this);
        PointerPressed += OnPointerPressed;
        Opened += (_, _) => PlaceBottomRight();

        // Se cierra solo pasados unos segundos.
        DispatcherTimer.RunOnce(Close, TimeSpan.FromSeconds(6));
    }

    public NotificationWindow(string title, string preview) : this()
    {
        this.FindControl<TextBlock>("TitleText")!.Text = title;
        this.FindControl<TextBlock>("PreviewText")!.Text = preview;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        Clicked?.Invoke(this, EventArgs.Empty);
        Close();
    }

    private void PlaceBottomRight()
    {
        if (Screens.Primary is not { } screen) return;

        var area = screen.WorkingArea;
        var scale = screen.Scaling;
        var width = (int)(Bounds.Width * scale);
        var height = (int)(Bounds.Height * scale);
        var margin = (int)(16 * scale);

        Position = new PixelPoint(area.Right - width - margin, area.Bottom - height - margin);
    }
}
