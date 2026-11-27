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
    private readonly Button _modelButton;
    private MainWindowViewModel? _viewModel;
    private bool _followBottom = true;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);

        _chatScroll = this.FindControl<ScrollViewer>("ChatScroll")!;
        _inputBox = this.FindControl<TextBox>("InputBox")!;
        _modelButton = this.FindControl<Button>("ModelButton")!;

        // "Tunnel" para recibir la tecla antes de que el TextBox inserte el salto de línea.
        _inputBox.AddHandler(KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel);
        _chatScroll.ScrollChanged += OnChatScrollChanged;

        _modelButton.Click += OnModelButtonClick;
        DataContextChanged += OnDataContextChanged;

        Opened += (_, _) => _inputBox.Focus();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null) _viewModel.ModelChosen -= OnModelChosen;
        _viewModel = DataContext as MainWindowViewModel;
        if (_viewModel is not null) _viewModel.ModelChosen += OnModelChosen;
    }

    /// <summary>Al abrir el menú del robot se cargan los motores y sus modelos.</summary>
    private void OnModelButtonClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null || _modelButton.Flyout is not Flyout flyout || !flyout.IsOpen) return;

        // El menú vive en una ventana emergente: se le pasa el contexto de datos de forma explícita.
        if (flyout.Content is Control content) content.DataContext = _viewModel;
        _viewModel.LoadModelPickerCommand.Execute(null);
    }

    private void OnModelChosen(object? sender, EventArgs e)
    {
        _modelButton.Flyout?.Hide();
        _inputBox.Focus();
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
