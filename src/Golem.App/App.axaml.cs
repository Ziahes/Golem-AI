using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using Golem.App.Localization;
using Golem.App.Services;
using Golem.App.ViewModels;
using Golem.App.Views;
using Golem.Core.Services;

namespace Golem.App;

public partial class App : Application
{
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private MainWindowViewModel? _viewModel;
    private MainWindow? _mainWindow;
    private QuickAskWindow? _quickAskWindow;
    private TrayIcon? _trayIcon;
    private GlobalHotkey? _hotkey;
    private bool _exiting;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            _viewModel = new MainWindowViewModel(new SettingsService(), new ConversationStore());
            _mainWindow = new MainWindow { DataContext = _viewModel };

            // La aplicación solo se cierra con "Salir" (o al cerrar la ventana si la bandeja está desactivada).
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Al arrancar con Windows (--tray) se queda en la bandeja sin abrir la ventana.
            var startInTray = desktop.Args?.Contains("--tray", StringComparer.OrdinalIgnoreCase) == true
                              && _viewModel.KeepInTray;
            if (!startInTray)
                desktop.MainWindow = _mainWindow;
            desktop.ShutdownRequested += (_, _) => _viewModel.SaveAll();
            desktop.Exit += (_, _) =>
            {
                _viewModel.SaveAll();
                _hotkey?.Dispose();
                _trayIcon?.Dispose();
            };

            _mainWindow.Closing += OnMainWindowClosing;
            _viewModel.ReplyCompleted += OnReplyCompleted;
            _viewModel.SettingsSaved += (_, _) => ApplySystemSettings();
            _viewModel.UpdateReadyToInstall += OnUpdateReady;
            _viewModel.RestartRequested += (_, _) =>
            {
                // Se abre una instancia nueva (que espera a que esta se cierre) y se sale.
                if (Environment.ProcessPath is { } exe)
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        exe, AppUpdater.WaitPidArgument + Environment.ProcessId) { UseShellExecute = false });
                ExitApplication();
            };

            ApplySystemSettings();
        }

        base.OnFrameworkInitializationCompleted();
    }

    // ───────────────────────── Bandeja y atajo global ─────────────────────────

    /// <summary>Aplica los ajustes de bandeja y atajo (al arrancar y al guardar los ajustes).</summary>
    private void ApplySystemSettings()
    {
        if (_viewModel is null) return;

        // El icono de la bandeja se vuelve a crear para que el menú salga en el idioma actual.
        _trayIcon?.Dispose();
        _trayIcon = null;
        if (_viewModel.KeepInTray || _viewModel.QuickAskHotkey)
            _trayIcon = CreateTrayIcon();
        else
            TrayIcon.SetIcons(this, new TrayIcons());

        _hotkey?.Dispose();
        _hotkey = null;
        if (_viewModel.QuickAskHotkey)
        {
            _hotkey = new GlobalHotkey(() => Dispatcher.UIThread.Post(ShowQuickAsk));
            if (!_hotkey.Start() && OperatingSystem.IsWindows())
                _viewModel.StatusDetail = Loc.T("HotkeyUnavailable");
        }
    }

    private TrayIcon CreateTrayIcon()
    {
        var open = new NativeMenuItem(Loc.T("TrayOpen"));
        open.Click += (_, _) => ShowMainWindow();

        // El atajo global solo existe en Windows.
        var quick = new NativeMenuItem(Loc.T("TrayQuick") + (OperatingSystem.IsWindows() ? "   Ctrl+Alt+G" : string.Empty));
        quick.Click += (_, _) => ShowQuickAsk();

        var exit = new NativeMenuItem(Loc.T("TrayExit"));
        exit.Click += (_, _) => ExitApplication();

        var tray = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Golem/Assets/golem.ico"))),
            ToolTipText = "Golem",
            Menu = new NativeMenu { Items = { open, quick, new NativeMenuItemSeparator(), exit } },
            IsVisible = true
        };
        tray.Clicked += (_, _) => ShowMainWindow();

        TrayIcon.SetIcons(this, new TrayIcons { tray });
        return tray;
    }

    private void OnMainWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_exiting) return;

        if (_viewModel?.KeepInTray == true)
        {
            // Se oculta en la bandeja en lugar de cerrarse.
            e.Cancel = true;
            _mainWindow?.Hide();
        }
        else
        {
            ExitApplication();
        }
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null) return;

        if (_desktop is not null) _desktop.MainWindow ??= _mainWindow;
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void ShowQuickAsk()
    {
        if (_viewModel is null) return;

        if (_quickAskWindow is null)
        {
            _quickAskWindow = new QuickAskWindow { DataContext = _viewModel };
            _quickAskWindow.OpenMainRequested += (_, _) =>
            {
                _quickAskWindow.Hide();
                ShowMainWindow();
            };
        }

        _quickAskWindow.ShowAndFocus();
    }

    /// <summary>Lanza la nueva versión (instalador o ejecutable) y cierra esta.</summary>
    private void OnUpdateReady(Action launch)
    {
        if (_viewModel is null) return;
        try
        {
            _viewModel.SaveAll();
            launch();
            ExitApplication();
        }
        catch (Exception ex)
        {
            _viewModel.UpdateStatus = Loc.T("UpdateFailed", ex.Message);
        }
    }

    private void ExitApplication()
    {
        _exiting = true;
        _quickAskWindow?.Close();
        _desktop?.Shutdown();
    }

    // ───────────────────────── Avisos ─────────────────────────

    /// <summary>Si Golem no está en primer plano, avisa de que la respuesta ha terminado.</summary>
    private void OnReplyCompleted(ConversationViewModel conversation, MessageViewModel reply)
    {
        if (_viewModel is not { NotifyOnReply: true }) return;
        if (_mainWindow is { IsActive: true }) return;
        if (_quickAskWindow is { IsVisible: true }) return;

        var title = conversation.HasDefaultTitle ? Loc.T("UntitledConversation") : conversation.Title;
        var preview = reply.AnswerText.ReplaceLineEndings(" ").Trim();
        if (preview.Length > 140) preview = preview[..140] + "…";

        var notification = new NotificationWindow(title, preview);
        notification.Clicked += (_, _) =>
        {
            _viewModel.SelectedConversation = conversation;
            ShowMainWindow();
        };
        notification.Show();
    }
}
