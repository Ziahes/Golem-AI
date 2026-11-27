using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Golem.App.ViewModels;

namespace Golem.App.Views;

/// <summary>Ventanita de pregunta rápida (Ctrl+Alt+G).</summary>
public partial class QuickAskWindow : Window
{
    private readonly TextBox _questionBox;

    /// <summary>Se pide abrir la conversación en la ventana principal.</summary>
    public event EventHandler? OpenMainRequested;

    public QuickAskWindow()
    {
        AvaloniaXamlLoader.Load(this);

        _questionBox = this.FindControl<TextBox>("QuestionBox")!;
        this.FindControl<Button>("OpenMainButton")!.Click += (_, _) => OpenMainRequested?.Invoke(this, EventArgs.Empty);

        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);

        // Como en los lanzadores rápidos: al hacer clic en otro sitio, se oculta.
        Deactivated += (_, _) => Hide();
    }

    /// <summary>Muestra la ventana con el cursor listo para escribir.</summary>
    public void ShowAndFocus()
    {
        Show();
        Activate();
        _questionBox.Focus();
        _questionBox.SelectAll();
    }

    private async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Hide();
        }
        else if (e.Key == Key.Enter && DataContext is MainWindowViewModel vm)
        {
            e.Handled = true;
            await vm.AskQuickAsync();
        }
    }
}
