using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.Core.Models;
using Golem.Core.Providers;
using Golem.Core.Services;

namespace Golem.App.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    // Sin límite de tiempo: las respuestas largas pueden tardar minutos.
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    private readonly SettingsService _settingsService;
    private readonly ConversationStore _store;
    private readonly AppSettings _settings;
    private CancellationTokenSource? _generationCts;

    public MainWindowViewModel(SettingsService settingsService, ConversationStore store)
    {
        _settingsService = settingsService;
        _store = store;
        _settings = _settingsService.Load();

        foreach (var connection in _settings.Connections)
            Connections.Add(connection);

        foreach (var conversation in _store.LoadAll())
            Conversations.Add(new ConversationViewModel(conversation));

        if (Conversations.Count == 0)
            Conversations.Add(ConversationViewModel.CreateNew());

        SelectedConversation = Conversations[0];
        SelectedConnection = Connections.FirstOrDefault(c => c.Id == _settings.ActiveConnectionId)
                             ?? Connections.FirstOrDefault();
    }

    // ───────────────────────── Conversaciones ─────────────────────────

    public ObservableCollection<ConversationViewModel> Conversations { get; } = new();

    [ObservableProperty]
    private ConversationViewModel? _selectedConversation;

    partial void OnSelectedConversationChanged(ConversationViewModel? value)
    {
        // Si la conversación usaba un modelo que sigue disponible, se recupera.
        if (value?.Model is { } model && Models.Contains(model))
            SelectedModel = model;
    }

    [RelayCommand]
    private void NewConversation()
    {
        // No se acumulan conversaciones vacías.
        var empty = Conversations.FirstOrDefault(c => !c.HasMessages);
        if (empty is not null)
        {
            SelectedConversation = empty;
            return;
        }

        var conversation = ConversationViewModel.CreateNew();
        Conversations.Insert(0, conversation);
        SelectedConversation = conversation;
    }

    [RelayCommand]
    private void DeleteConversation(ConversationViewModel? conversation)
    {
        if (conversation is null) return;

        if (IsBusy && conversation == SelectedConversation)
            _generationCts?.Cancel();

        var index = Conversations.IndexOf(conversation);
        Conversations.Remove(conversation);
        TryRun(() => _store.Delete(conversation.Id));

        if (Conversations.Count == 0)
            Conversations.Add(ConversationViewModel.CreateNew());

        if (SelectedConversation is null || SelectedConversation == conversation)
            SelectedConversation = Conversations[Math.Clamp(index, 0, Conversations.Count - 1)];
    }

    // ───────────────────────── Conexión y modelos ─────────────────────────

    public ObservableCollection<ConnectionProfile> Connections { get; } = new();
    public ObservableCollection<string> Models { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private ConnectionProfile? _selectedConnection;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string? _selectedModel;

    [ObservableProperty]
    private bool _isConnected;

    [ObservableProperty]
    private string _statusText = "Sin conexión";

    [ObservableProperty]
    private string? _statusDetail;

    partial void OnSelectedConnectionChanged(ConnectionProfile? value)
    {
        if (value is not null) _settings.ActiveConnectionId = value.Id;
        _ = RefreshModelsAsync();
    }

    partial void OnSelectedModelChanged(string? value)
    {
        if (!string.IsNullOrEmpty(value)) _settings.LastModel = value;
    }

    [RelayCommand]
    private async Task RefreshModelsAsync()
    {
        var connection = SelectedConnection;
        var previousModel = SelectedConversation?.Model ?? SelectedModel ?? _settings.LastModel;

        Models.Clear();
        IsConnected = false;
        StatusDetail = null;

        if (connection is null)
        {
            StatusText = "Ninguna conexión seleccionada";
            return;
        }

        StatusText = $"Conectando con {connection.Name}…";

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var provider = ProviderFactory.Create(connection, Http);
            var models = await provider.ListModelsAsync(timeout.Token);

            // El usuario cambió de conexión mientras esperábamos.
            if (connection != SelectedConnection) return;

            foreach (var model in models)
                Models.Add(model.Id);

            IsConnected = true;
            StatusText = models.Count == 0
                ? $"{connection.Name} · sin modelos instalados"
                : $"{connection.Name} · {models.Count} modelo(s)";
            StatusDetail = connection.BaseUrl;

            SelectedModel = previousModel is not null && Models.Contains(previousModel)
                ? previousModel
                : Models.FirstOrDefault();
        }
        catch (Exception ex)
        {
            if (connection != SelectedConnection) return;

            StatusText = $"No se pudo conectar con {connection.Name}";
            StatusDetail = ex is OperationCanceledException
                ? $"Tiempo de espera agotado ({connection.BaseUrl}). ¿Está el motor encendido?"
                : $"{connection.BaseUrl}\n{ex.Message}";
        }
    }

    // ───────────────────────── Chat ─────────────────────────

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string _inputText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    private bool _isBusy;

    private bool CanSend() =>
        !IsBusy
        && !string.IsNullOrWhiteSpace(InputText)
        && SelectedConnection is not null
        && !string.IsNullOrEmpty(SelectedModel);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        var text = InputText.Trim();
        if (text.Length == 0 || SelectedConnection is null || string.IsNullOrEmpty(SelectedModel)) return;

        if (SelectedConversation is null) NewConversation();
        var conversation = SelectedConversation!;
        var connection = SelectedConnection;
        var model = SelectedModel;

        InputText = string.Empty;
        conversation.Messages.Add(new MessageViewModel(ChatRole.User, text));
        if (conversation.HasDefaultTitle) conversation.Title = MakeTitle(text);

        var history = BuildHistory(conversation);
        var reply = new MessageViewModel(ChatRole.Assistant, string.Empty) { IsStreaming = true };
        conversation.Messages.Add(reply);

        conversation.ConnectionId = connection.Id;
        conversation.Model = model;
        MoveToTop(conversation);

        _generationCts = new CancellationTokenSource();
        IsBusy = true;

        try
        {
            var provider = ProviderFactory.Create(connection, Http);
            var options = new GenerationOptions(_settings.Temperature);

            await foreach (var chunk in provider.StreamChatAsync(model, history, options, _generationCts.Token))
                reply.Content += chunk;

            if (string.IsNullOrWhiteSpace(reply.Content))
                reply.Content = "(El modelo no devolvió ninguna respuesta)";
        }
        catch (OperationCanceledException)
        {
            reply.Content = string.IsNullOrEmpty(reply.Content)
                ? "(Detenido)"
                : reply.Content + "\n\n(Detenido)";
        }
        catch (Exception ex)
        {
            reply.IsError = true;
            reply.Content = $"⚠ No se pudo obtener respuesta de {connection.Name}.\n{ex.Message}";
        }
        finally
        {
            reply.IsStreaming = false;
            IsBusy = false;
            _generationCts.Dispose();
            _generationCts = null;

            conversation.UpdatedAt = DateTime.Now;

            // Si se borró la conversación mientras respondía, no se vuelve a guardar.
            if (Conversations.Contains(conversation))
                TryRun(() => _store.Save(conversation.ToModel()));
        }
    }

    [RelayCommand(CanExecute = nameof(IsBusy))]
    private void Stop() => _generationCts?.Cancel();

    private List<ChatMessage> BuildHistory(ConversationViewModel conversation)
    {
        var history = new List<ChatMessage>();

        if (!string.IsNullOrWhiteSpace(_settings.SystemPrompt))
            history.Add(new ChatMessage(ChatRole.System, _settings.SystemPrompt));

        history.AddRange(conversation.Messages
            .Where(m => !m.IsError && !m.IsStreaming && !string.IsNullOrEmpty(m.Content))
            .Select(m => m.ToModel()));

        return history;
    }

    private void MoveToTop(ConversationViewModel conversation)
    {
        var index = Conversations.IndexOf(conversation);
        if (index <= 0) return;

        Conversations.Move(index, 0);
        SelectedConversation = conversation; // la lista puede perder la selección al mover
    }

    private static string MakeTitle(string text)
    {
        var firstLine = text.ReplaceLineEndings(" ").Trim();
        return firstLine.Length <= 42 ? firstLine : firstLine[..42].TrimEnd() + "…";
    }

    // ───────────────────────── Ajustes ─────────────────────────

    [ObservableProperty]
    private bool _isSettingsOpen;

    public ObservableCollection<ConnectionViewModel> EditableConnections { get; } = new();

    [ObservableProperty]
    private string _editSystemPrompt = string.Empty;

    [ObservableProperty]
    private double _editTemperature;

    [RelayCommand]
    private void OpenSettings()
    {
        EditableConnections.Clear();
        foreach (var connection in _settings.Connections)
            EditableConnections.Add(new ConnectionViewModel(connection));

        EditSystemPrompt = _settings.SystemPrompt;
        EditTemperature = _settings.Temperature;
        IsSettingsOpen = true;
    }

    [RelayCommand]
    private void CancelSettings() => IsSettingsOpen = false;

    [RelayCommand]
    private void AddConnection() =>
        EditableConnections.Add(new ConnectionViewModel(new ConnectionProfile
        {
            Name = "Nueva conexión",
            Kind = ProviderKind.OpenAiCompatible,
            BaseUrl = "http://localhost:1234/v1"
        }));

    [RelayCommand]
    private void RemoveConnection(ConnectionViewModel? connection)
    {
        if (connection is not null) EditableConnections.Remove(connection);
    }

    [RelayCommand]
    private void SaveSettings()
    {
        var activeId = SelectedConnection?.Id;

        _settings.Connections = EditableConnections
            .Select(c => c.ToModel())
            .Where(c => !string.IsNullOrWhiteSpace(c.BaseUrl))
            .ToList();
        _settings.EnsureDefaults();
        _settings.SystemPrompt = EditSystemPrompt.Trim();
        _settings.Temperature = Math.Round(EditTemperature, 2);

        Connections.Clear();
        foreach (var connection in _settings.Connections)
            Connections.Add(connection);

        SelectedConnection = Connections.FirstOrDefault(c => c.Id == activeId) ?? Connections.FirstOrDefault();

        TryRun(() => _settingsService.Save(_settings));
        IsSettingsOpen = false;
    }

    // ───────────────────────── Guardado ─────────────────────────

    /// <summary>Se llama al cerrar la aplicación.</summary>
    public void SaveAll()
    {
        _generationCts?.Cancel();
        TryRun(() => _settingsService.Save(_settings));

        foreach (var conversation in Conversations.Where(c => c.HasMessages))
            TryRun(() => _store.Save(conversation.ToModel()));
    }

    private void TryRun(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            StatusDetail = $"Error al guardar: {ex.Message}";
        }
    }
}
