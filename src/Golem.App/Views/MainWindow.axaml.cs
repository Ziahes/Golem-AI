using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Input;
using Avalonia.Interactivity;
using System.Text;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Golem.App.Localization;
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

        // Renombrar conversaciones: Enter guarda, Esc cancela y al salir del cuadro también se guarda.
        AddHandler(KeyDownEvent, OnRenameKeyDown, RoutingStrategies.Tunnel);
        AddHandler(LostFocusEvent, OnRenameLostFocus);
        DataContextChanged += OnDataContextChanged;

        Opened += (_, _) => _inputBox.Focus();
    }

    static MainWindow()
    {
        // Cuando aparece el cuadro de renombrar, recibe el foco con el texto seleccionado.
        IsVisibleProperty.Changed.AddClassHandler<TextBox>((box, _) =>
        {
            if (!box.IsVisible || !box.Classes.Contains("rename")) return;
            // Pequeña espera para que el menú contextual termine de cerrarse antes de dar el foco.
            DispatcherTimer.RunOnce(() =>
            {
                box.Focus();
                box.SelectAll();
            }, TimeSpan.FromMilliseconds(60));
        });
    }

    private void OnRenameKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is null || e.Source is not TextBox { DataContext: ConversationViewModel conversation } box
            || !box.Classes.Contains("rename")) return;

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            _viewModel.ConfirmRename(conversation);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _viewModel.CancelRename(conversation);
        }
    }

    private void OnRenameLostFocus(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not null && e.Source is TextBox { DataContext: ConversationViewModel conversation } box
            && box.Classes.Contains("rename"))
            _viewModel.ConfirmRename(conversation);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.ModelChosen -= OnModelChosen;
            _viewModel.ExportRequested -= OnExportRequested;
        }

        _viewModel = DataContext as MainWindowViewModel;

        if (_viewModel is not null)
        {
            _viewModel.ModelChosen += OnModelChosen;
            _viewModel.ExportRequested += OnExportRequested;
        }
    }

    /// <summary>Pregunta dónde guardar y exporta la conversación a un archivo Markdown.</summary>
    private async void OnExportRequested(ConversationViewModel conversation)
    {
        if (_viewModel is null) return;

        try
        {
            var title = conversation.HasDefaultTitle ? Loc.T("UntitledConversation") : conversation.Title;
            var invalid = Path.GetInvalidFileNameChars();
            var fileName = new string(title.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
            if (fileName.Length == 0) fileName = "Golem";

            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Loc.T("ExportTitle"),
                SuggestedFileName = fileName + ".md",
                DefaultExtension = "md",
                FileTypeChoices = [new FilePickerFileType("Markdown") { Patterns = ["*.md"] }]
            });
            if (file is null) return;

            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            await writer.WriteAsync(_viewModel.BuildMarkdown(conversation));
        }
        catch (Exception ex)
        {
            _viewModel.ReportError(Loc.T("ExportError", ex.Message));
        }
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
