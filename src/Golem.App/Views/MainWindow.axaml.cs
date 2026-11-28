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
using Golem.Core.Services;

namespace Golem.App.Views;

public partial class MainWindow : Window
{
    private readonly ScrollViewer _chatScroll;
    private readonly TextBox _inputBox;
    private readonly Button _modelButton;
    private readonly Button _profileButton;
    private readonly TextBox _searchBox;
    private readonly Border _dropOverlay;
    private readonly TextBox _newFolderBox;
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
        _profileButton = this.FindControl<Button>("ProfileButton")!;
        _profileButton.Click += OnProfileButtonClick;
        this.FindControl<Button>("AttachButton")!.Click += OnAttachButtonClick;
        this.FindControl<Button>("WorkspaceButton")!.Click += OnWorkspaceButtonClick;
        this.FindControl<Button>("ProjectWorkspaceButton")!.Click += OnProjectWorkspaceButtonClick;
        this.FindControl<Button>("BackupButton")!.Click += OnBackupClick;
        this.FindControl<Button>("RestoreButton")!.Click += OnRestoreClick;
        this.FindControl<Button>("ImportButton")!.Click += OnImportClick;
        this.FindControl<Button>("DataFolderButton")!.Click += async (_, _) =>
        {
            try
            {
                await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(MainWindowViewModel.DataDirectory));
            }
            catch (Exception ex)
            {
                _viewModel?.ReportError(ex.Message);
            }
        };
        this.FindControl<TextBox>("NewMemoryBox")!.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || _viewModel is null) return;
            if (_viewModel.AddMemoryCommand.CanExecute(null)) _viewModel.AddMemoryCommand.Execute(null);
            e.Handled = true;
        };
        _searchBox = this.FindControl<TextBox>("SearchBox")!;
        _dropOverlay = this.FindControl<Border>("DropOverlay")!;
        _newFolderBox = this.FindControl<TextBox>("NewFolderBox")!;
        _newFolderBox.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || _viewModel is null) return;
            if (_viewModel.CreateFolderCommand.CanExecute(null)) _viewModel.CreateFolderCommand.Execute(null);
            e.Handled = true;
        };

        // Renombrar conversaciones: Enter guarda, Esc cancela y al salir del cuadro también se guarda.
        AddHandler(KeyDownEvent, OnRenameKeyDown, RoutingStrategies.Tunnel);
        AddHandler(LostFocusEvent, OnRenameLostFocus);

        // Atajos de teclado globales (después del de renombrar, que tiene prioridad).
        AddHandler(KeyDownEvent, OnShortcutKeyDown, RoutingStrategies.Tunnel);

        // Arrastrar archivos a la ventana para adjuntarlos.
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragEnterEvent, OnDragOver);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);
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
            _viewModel.ProfileChosen -= OnProfileChosen;
            _viewModel.FolderPickerOpened -= OnFolderPickerOpened;
        }

        _viewModel = DataContext as MainWindowViewModel;

        if (_viewModel is not null)
        {
            _viewModel.ModelChosen += OnModelChosen;
            _viewModel.ExportRequested += OnExportRequested;
            _viewModel.ProfileChosen += OnProfileChosen;
            _viewModel.FolderPickerOpened += OnFolderPickerOpened;
        }
    }

    // El menú contextual tarda un instante en cerrarse; después se da el foco al cuadro.
    private void OnFolderPickerOpened(object? sender, EventArgs e) =>
        DispatcherTimer.RunOnce(() => _newFolderBox.Focus(), TimeSpan.FromMilliseconds(60));

    // ───────────────────────── Atajos de teclado ─────────────────────────

    private void OnShortcutKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || _viewModel is not { } vm) return;

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        switch (e.Key)
        {
            case Key.N when ctrl && !shift:
                vm.NewConversationCommand.Execute(null);
                _inputBox.Focus();
                break;

            case Key.F when ctrl && !shift:
                _searchBox.Focus();
                _searchBox.SelectAll();
                break;

            case Key.O when ctrl && !shift:
                OnAttachButtonClick(this, new RoutedEventArgs());
                break;

            case Key.OemComma when ctrl:
                if (!vm.IsSettingsOpen) vm.OpenSettingsCommand.Execute(null);
                break;

            case Key.C when ctrl && shift:
                vm.CopyLastResponse();
                break;

            case Key.Escape when !ctrl:
                if (vm.IsRestoreConfirmOpen) vm.CancelRestoreCommand.Execute(null);
                else if (vm.IsProjectEditorOpen) vm.CloseProjectEditorCommand.Execute(null);
                else if (vm.IsFolderPickerOpen) vm.CloseFolderPickerCommand.Execute(null);
                else if (vm.IsDeleteConfirmOpen) vm.CancelDeleteCommand.Execute(null);
                else if (vm.IsSettingsOpen) vm.CancelSettingsCommand.Execute(null);
                else if (vm.IsBusy) vm.StopCommand.Execute(null);
                else return;
                break;

            default:
                return;
        }

        e.Handled = true;
    }

    // ───────────────────────── Arrastrar archivos ─────────────────────────

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var hasFiles = e.Data.Contains(DataFormats.Files);
        e.DragEffects = hasFiles ? DragDropEffects.Copy : DragDropEffects.None;
        _dropOverlay.IsVisible = hasFiles;
    }

    private void OnDragLeave(object? sender, DragEventArgs e) => _dropOverlay.IsVisible = false;

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        _dropOverlay.IsVisible = false;
        if (_viewModel is null) return;

        var paths = (e.Data.GetFiles() ?? [])
            .OfType<IStorageFile>()
            .Select(file => file.TryGetLocalPath())
            .OfType<string>()
            .ToList();

        if (paths.Count > 0)
        {
            await _viewModel.AddAttachmentsAsync(paths);
            _inputBox.Focus();
        }
    }

    /// <summary>Abre el selector de archivos y adjunta los elegidos al próximo mensaje.</summary>
    /// <summary>Elige la carpeta en la que la IA puede trabajar con archivos.</summary>
    private async void OnWorkspaceButtonClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel?.SelectedConversation is not { } conversation) return;

        try
        {
            var start = conversation.HasWorkspace
                ? await StorageProvider.TryGetFolderFromPathAsync(conversation.WorkspaceFolder!)
                : null;

            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = Loc.T("ChooseWorkspaceTitle"),
                AllowMultiple = false,
                SuggestedStartLocation = start
            });

            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
                _viewModel.SetWorkspace(path);
        }
        catch (Exception ex)
        {
            _viewModel.ReportError(ex.Message);
        }
    }

    // ───────────────────────── Copias e importación ─────────────────────────

    private async void OnBackupClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Loc.T("BackupCreate"),
                SuggestedFileName = MainWindowViewModel.SuggestedBackupName,
                DefaultExtension = "zip",
                FileTypeChoices = [new FilePickerFileType(Loc.T("BackupFilter")) { Patterns = ["*.zip"] }]
            });
            if (file?.TryGetLocalPath() is { } path) await _viewModel.CreateBackupAsync(path);
        }
        catch (Exception ex)
        {
            _viewModel.ReportError(ex.Message);
        }
    }

    private async void OnRestoreClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Loc.T("BackupRestore"),
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType(Loc.T("BackupFilter")) { Patterns = ["*.zip"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) _viewModel.RequestRestore(path);
        }
        catch (Exception ex)
        {
            _viewModel.ReportError(ex.Message);
        }
    }

    private async void OnImportClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Loc.T("ImportChats"),
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType(Loc.T("ImportFilter")) { Patterns = ["*.zip", "*.json"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) await _viewModel.ImportChatsAsync(path);
        }
        catch (Exception ex)
        {
            _viewModel.ReportError(ex.Message);
        }
    }

    /// <summary>Elige la carpeta de trabajo de un proyecto.</summary>
    private async void OnProjectWorkspaceButtonClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;

        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = Loc.T("ChooseWorkspaceTitle"),
                AllowMultiple = false
            });

            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
                _viewModel.SetProjectWorkspace(path);
        }
        catch (Exception ex)
        {
            _viewModel.ReportError(ex.Message);
        }
    }

    private async void OnAttachButtonClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;

        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Loc.T("Attach"),
                AllowMultiple = true,
                FileTypeFilter =
                [
                    new FilePickerFileType(Loc.T("AttachFilter"))
                    {
                        Patterns = AttachmentReader.SupportedExtensions
                            .Concat(AttachmentReader.ImageExtensions)
                            .Select(ext => "*." + ext)
                            .ToArray()
                    },
                    new FilePickerFileType(Loc.T("AttachImages"))
                    {
                        Patterns = AttachmentReader.ImageExtensions.Select(ext => "*." + ext).ToArray()
                    },
                    new FilePickerFileType(Loc.T("AttachAll")) { Patterns = ["*"] }
                ]
            });

            var paths = files.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
            if (paths.Count > 0) await _viewModel.AddAttachmentsAsync(paths);
        }
        catch (Exception ex)
        {
            _viewModel.AttachmentError = ex.Message;
        }
        finally
        {
            _inputBox.Focus();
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

    /// <summary>El menú de perfiles vive en una ventana emergente: se le pasa el contexto de datos.</summary>
    private void OnProfileButtonClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not null && _profileButton.Flyout is Flyout { IsOpen: true, Content: Control content })
            content.DataContext = _viewModel;
    }

    private void OnProfileChosen(object? sender, EventArgs e)
    {
        _profileButton.Flyout?.Hide();
        _inputBox.Focus();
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
