using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Golem.App.ViewModels;

namespace Golem.App.Views;

public partial class MainWindow : Window
{
    private readonly ScrollViewer _chatScroll;
    private readonly TextBox _inputBox;
    private bool _followBottom = true;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);

        _chatScroll = this.FindControl<ScrollViewer>("ChatScroll")!;
        _inputBox = this.FindControl<TextBox>("InputBox")!;

        // "Tunnel" para recibir la tecla antes de que el TextBox inserte el salto de línea.
        _inputBox.AddHandler(KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel);
        _chatScroll.ScrollChanged += OnChatScrollChanged;

        Opened += (_, _) => _inputBox.Focus();
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers.HasFlag(KeyModifiers.Shift)) return;

        e.Handled = true;
        if (DataContext is MainWindowViewModel vm && vm.SendCommand.CanExecute(null))
        {
            _followBottom = true;
            vm.SendCommand.Execute(null);
        }
    }

    /// <summary>
    /// Baja automáticamente mientras llega la respuesta, salvo que el usuario
    /// haya subido para leer algo anterior.
    /// </summary>
    private void OnChatScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (e.ExtentDelta.Y != 0)
        {
            if (_followBottom) _chatScroll.ScrollToEnd();
            return;
        }

        if (e.OffsetDelta.Y != 0)
        {
            var distanceToBottom = _chatScroll.Extent.Height - _chatScroll.Viewport.Height - _chatScroll.Offset.Y;
            _followBottom = distanceToBottom < 40;
        }
    }
}
