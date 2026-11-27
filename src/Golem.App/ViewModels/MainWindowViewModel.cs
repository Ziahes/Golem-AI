using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.App.Localization;
using Golem.App.Services;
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
    private string? _pendingModel;

    public MainWindowViewModel(SettingsService settingsService, ConversationStore store)
    {
        _settingsService = settingsService;
        _store = store;
        _settings = _settingsService.Load();

        // El idioma se aplica antes de crear nada que muestre texto.
        Loc.Instance.SetLanguage(_settings.Language);

        // Perfiles: la primera vez se crean los predeterminados en el idioma de la interfaz.
        if (_settings.Profiles.Count == 0)
        {
            _settings.Profiles = ProfileDefaults.Create(_settings.SystemPrompt);
            TryRun(() => _settingsService.Save(_settings));
        }
        foreach (var profile in _settings.Profiles)
            Profiles.Add(profile);
        RebuildProfileOptions();

        ModelManager = new ModelManagerViewModel(Http);
        ModelManager.ModelsChanged += connection =>
        {
            if (connection.Id == SelectedConnection?.Id) _ = RefreshModelsAsync();
        };

        PendingAttachments.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasPendingAttachments));
            SendCommand.NotifyCanExecuteChanged();
        };
        _statusText = Loc.T("StatusNotConnected");

        foreach (var connection in _settings.Connections)
            Connections.Add(connection);

        foreach (var conversation in _store.LoadAll())
            Conversations.Add(Track(new ConversationViewModel(conversation)));

        if (Conversations.Count == 0)
            Conversations.Add(Track(ConversationViewModel.CreateNew()));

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
    private void NewConversation() => StartConversation(ActiveProfile);

    /// <summary>Empieza una conversación con un perfil (o reutiliza la vacía que ya hubiera).</summary>
    private void StartConversation(Profile? profile)
    {
        // No se acumulan conversaciones vacías.
        var conversation = Conversations.FirstOrDefault(c => !c.HasMessages);
        if (conversation is null)
        {
            conversation = Track(ConversationViewModel.CreateNew());
            Conversations.Insert(0, conversation);
        }

        if (profile is not null)
        {
            conversation.ProfileId = profile.Id;
            _settings.ActiveProfileId = profile.Id;
            RebuildProfileOptions();
        }
        ApplyProfileInfo(conversation);
        SelectedConversation = conversation;

        // Si el perfil tiene un modelo preferido y está disponible, se selecciona.
        if (profile?.PreferredModel is { } preferred && Models.Contains(preferred))
            SelectedModel = preferred;
    }

    // ───── Perfiles ─────

    public ObservableCollection<Profile> Profiles { get; } = new();
    public ObservableCollection<ProfileOptionViewModel> ProfileOptions { get; } = new();

    /// <summary>Avisa a la vista de que se ha elegido un perfil (para cerrar el menú).</summary>
    public event EventHandler? ProfileChosen;

    public Profile? ActiveProfile =>
        Profiles.FirstOrDefault(p => p.Id == _settings.ActiveProfileId) ?? Profiles.FirstOrDefault();

    private Profile? ProfileFor(ConversationViewModel conversation) =>
        Profiles.FirstOrDefault(p => p.Id == conversation.ProfileId) ?? ActiveProfile;

    private void ApplyProfileInfo(ConversationViewModel conversation)
    {
        var profile = ProfileFor(conversation);
        conversation.ProfileIcon = profile?.Icon ?? "🪨";
        conversation.ProfileName = profile?.Name ?? "Golem";
    }

    private void RebuildProfileOptions()
    {
        ProfileOptions.Clear();
        var active = ActiveProfile;
        foreach (var profile in Profiles)
            ProfileOptions.Add(new ProfileOptionViewModel(profile, profile == active, ChooseProfile));
    }

    private void ChooseProfile(Profile profile)
    {
        ProfileChosen?.Invoke(this, EventArgs.Empty);
        StartConversation(profile);
    }

    /// <summary>Escucha las acciones del menú contextual de una conversación.</summary>
    private ConversationViewModel Track(ConversationViewModel conversation)
    {
        ApplyProfileInfo(conversation);
        conversation.DuplicateRequested += DuplicateConversation;
        conversation.ExportRequested += c => ExportRequested?.Invoke(c);
        conversation.DeleteRequested += c => RequestDelete(c);
        return conversation;
    }

    // ───── Borrar (con confirmación) ─────

    [ObservableProperty]
    private bool _isDeleteConfirmOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeleteConfirmText))]
    private ConversationViewModel? _pendingDelete;

    public string DeleteConfirmText => PendingDelete is null
        ? string.Empty
        : Loc.T("ConfirmDeleteText", PendingDelete.HasDefaultTitle ? Loc.T("UntitledConversation") : PendingDelete.Title);

    [RelayCommand]
    private void RequestDelete(ConversationViewModel? conversation)
    {
        if (conversation is null) return;

        // Una conversación vacía se borra sin preguntar: no hay nada que perder.
        if (!conversation.HasMessages)
        {
            DeleteConversation(conversation);
            return;
        }

        PendingDelete = conversation;
        IsDeleteConfirmOpen = true;
    }

    [RelayCommand]
    private void ConfirmDelete()
    {
        IsDeleteConfirmOpen = false;
        if (PendingDelete is { } conversation) DeleteConversation(conversation);
        PendingDelete = null;
    }

    [RelayCommand]
    private void CancelDelete()
    {
        IsDeleteConfirmOpen = false;
        PendingDelete = null;
    }

    private void DeleteConversation(ConversationViewModel conversation)
    {
        if (IsBusy && conversation == SelectedConversation)
            _generationCts?.Cancel();

        var index = Conversations.IndexOf(conversation);
        Conversations.Remove(conversation);
        TryRun(() => _store.Delete(conversation.Id));

        if (Conversations.Count == 0)
            Conversations.Add(Track(ConversationViewModel.CreateNew()));

        if (SelectedConversation is null || SelectedConversation == conversation)
            SelectedConversation = Conversations[Math.Clamp(index, 0, Conversations.Count - 1)];
    }

    /// <summary>Guarda el nuevo nombre de una conversación (Enter o clic fuera).</summary>
    public void ConfirmRename(ConversationViewModel conversation)
    {
        if (!conversation.IsRenaming) return;
        conversation.IsRenaming = false;

        var title = conversation.EditTitle.ReplaceLineEndings(" ").Trim();
        if (title.Length == 0 || title == conversation.Title) return;

        conversation.Title = title;
        if (conversation.HasMessages)
            TryRun(() => _store.Save(conversation.ToModel()));
    }

    /// <summary>Descarta el cambio de nombre (Esc).</summary>
    public void CancelRename(ConversationViewModel conversation) => conversation.IsRenaming = false;

    // ───── Duplicar ─────

    private void DuplicateConversation(ConversationViewModel source)
    {
        var model = source.ToModel();
        model.Id = Guid.NewGuid().ToString("N");
        model.Title = (source.HasDefaultTitle ? Loc.T("UntitledConversation") : source.Title) + Loc.T("CopySuffix");
        model.CreatedAt = model.UpdatedAt = DateTime.Now;

        var copy = Track(new ConversationViewModel(model));
        Conversations.Insert(0, copy);
        SelectedConversation = copy;
        if (copy.HasMessages) TryRun(() => _store.Save(copy.ToModel()));
        ApplySearch();
    }

    // ───── Exportar ─────

    /// <summary>La vista muestra el diálogo de guardar y escribe el archivo.</summary>
    public event Action<ConversationViewModel>? ExportRequested;

    /// <summary>Convierte una conversación en un documento Markdown.</summary>
    public string BuildMarkdown(ConversationViewModel conversation)
    {
        var title = conversation.HasDefaultTitle ? Loc.T("UntitledConversation") : conversation.Title;
        var text = new StringBuilder();
        text.AppendLine($"# {title}");
        text.AppendLine();

        var details = conversation.UpdatedAt.ToString("g");
        if (!string.IsNullOrEmpty(conversation.Model)) details += $" · {conversation.Model}";
        text.AppendLine($"_{Loc.T("ExportedFrom", details)}_");

        foreach (var message in conversation.Messages.Where(m => !string.IsNullOrWhiteSpace(m.Content)))
        {
            text.AppendLine();
            text.AppendLine("---");
            text.AppendLine();
            text.AppendLine(message.IsUser ? $"### {Loc.T("ExportYou")}" : "### Golem");
            text.AppendLine();
            foreach (var attachment in message.Attachments)
                text.AppendLine(attachment.IsImage ? $"🖼️ `{attachment.Name}`" : $"📎 `{attachment.Name}`");
            if (message.HasAttachments) text.AppendLine();
            text.AppendLine(message.Content.Trim());
        }

        return text.ToString();
    }

    public void ReportError(string message) => StatusDetail = message;

    // ───── Buscar ─────

    [ObservableProperty]
    private string _searchText = string.Empty;

    partial void OnSearchTextChanged(string value) => ApplySearch();

    private void ApplySearch()
    {
        var query = SearchText.Trim();
        var untitled = Loc.T("UntitledConversation");
        foreach (var conversation in Conversations)
            conversation.MatchesSearch = query.Length == 0 || conversation.Matches(query, untitled);
    }

    // ───────────────────────── Conexión y modelos ─────────────────────────

    public ObservableCollection<ConnectionProfile> Connections { get; } = new();
    public ObservableCollection<string> Models { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyPropertyChangedFor(nameof(CurrentModelLabel))]
    [NotifyPropertyChangedFor(nameof(ConnectionBadge))]
    private ConnectionProfile? _selectedConnection;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyPropertyChangedFor(nameof(CurrentModelLabel))]
    [NotifyPropertyChangedFor(nameof(ConnectionBadge))]
    private string? _selectedModel;

    /// <summary>Texto del botón del robot: motor y modelo en uso.</summary>
    public string CurrentModelLabel => SelectedConnection is not null && !string.IsNullOrEmpty(SelectedModel)
        ? $"{SelectedConnection.Name} · {SelectedModel}"
        : Loc.T("ChooseModel");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionBadge))]
    private bool _isConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionBadge))]
    private bool _isConnecting;

    /// <summary>Texto del indicador de conexión de arriba a la derecha.</summary>
    public string ConnectionBadge
    {
        get
        {
            var name = SelectedConnection?.Name ?? string.Empty;
            if (IsConnecting) return Loc.T("StatusConnecting", name);
            return Loc.T(IsConnected ? "BadgeConnected" : "StatusNotConnected");
        }
    }

    [ObservableProperty]
    private string _statusText;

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
        var previousModel = _pendingModel ?? SelectedConversation?.Model ?? SelectedModel ?? _settings.LastModel;
        _pendingModel = null;

        Models.Clear();
        IsConnected = false;
        StatusDetail = null;

        if (connection is null)
        {
            IsConnecting = false;
            StatusText = Loc.T("StatusNoConnection");
            return;
        }

        StatusText = Loc.T("StatusConnecting", connection.Name);
        IsConnecting = true;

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
                ? Loc.T("StatusNoModels", connection.Name)
                : Loc.T("StatusModels", connection.Name, models.Count);
            StatusDetail = connection.BaseUrl;

            SelectedModel = previousModel is not null && Models.Contains(previousModel)
                ? previousModel
                : Models.FirstOrDefault();
        }
        catch (Exception ex)
        {
            if (connection != SelectedConnection) return;

            StatusText = Loc.T("StatusFailed", connection.Name);
            StatusDetail = ex is OperationCanceledException
                ? Loc.T("StatusTimeout", connection.BaseUrl)
                : $"{connection.BaseUrl}\n{ex.Message}";
        }
        finally
        {
            if (connection == SelectedConnection) IsConnecting = false;
        }
    }

    // ───────────────────────── Selector de modelos (botón del robot) ─────────────────────────

    public ObservableCollection<ModelGroupViewModel> ModelGroups { get; } = new();

    /// <summary>Avisa a la vista de que se ha elegido un modelo (para cerrar el menú).</summary>
    public event EventHandler? ModelChosen;

    [RelayCommand]
    private async Task LoadModelPickerAsync()
    {
        ModelGroups.Clear();
        var groups = Connections.Select(c => new ModelGroupViewModel(c)).ToList();
        foreach (var group in groups)
            ModelGroups.Add(group);

        await Task.WhenAll(groups.Select(LoadModelGroupAsync));
    }

    private async Task LoadModelGroupAsync(ModelGroupViewModel group)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var provider = ProviderFactory.Create(group.Connection, Http);
            var models = await provider.ListModelsAsync(timeout.Token);

            foreach (var model in models)
            {
                var isActive = group.Connection == SelectedConnection && model.Id == SelectedModel;
                group.Models.Add(new ModelChoiceViewModel(group.Connection, model.Id, isActive, ChooseModel));
            }

            group.IsOnline = true;
            group.Message = models.Count == 0 ? Loc.T("PickerNoModels") : null;
        }
        catch (Exception)
        {
            group.IsOnline = false;
            group.Message = Loc.T("PickerOffline");
        }
        finally
        {
            group.IsLoading = false;
        }
    }

    private void ChooseModel(ModelChoiceViewModel choice)
    {
        ModelChosen?.Invoke(this, EventArgs.Empty);

        if (choice.Connection == SelectedConnection)
        {
            SelectedModel = choice.Model;
            return;
        }

        // Al cambiar de conexión se recargan sus modelos; después se selecciona el elegido.
        _pendingModel = choice.Model;
        SelectedConnection = choice.Connection;
    }

    // ───────────────────────── Adjuntos ─────────────────────────

    public ObservableCollection<Attachment> PendingAttachments { get; } = new();
    public bool HasPendingAttachments => PendingAttachments.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAttachmentError))]
    private string? _attachmentError;

    public bool HasAttachmentError => !string.IsNullOrEmpty(AttachmentError);

    /// <summary>Lee los archivos elegidos y los deja listos para enviar con el próximo mensaje.</summary>
    public async Task AddAttachmentsAsync(IEnumerable<string> paths)
    {
        var errors = new List<string>();
        foreach (var path in paths)
        {
            try
            {
                var attachment = await Task.Run(() => AttachmentReader.Read(path));
                PendingAttachments.Add(attachment);
            }
            catch (Exception ex)
            {
                errors.Add(Loc.T("AttachError", Path.GetFileName(path),
                    ex is NotSupportedException ? Loc.T("AttachNotText") : ex.Message));
            }
        }
        AttachmentError = errors.Count == 0 ? null : string.Join("\n", errors);
    }

    /// <summary>Copia la última respuesta de Golem (Ctrl+Shift+C).</summary>
    public void CopyLastResponse()
    {
        var last = SelectedConversation?.Messages.LastOrDefault(m => m.IsAssistant && !m.IsStreaming);
        last?.CopyCommand.Execute(null);
    }

    [RelayCommand]
    private void RemoveAttachment(Attachment? attachment)
    {
        if (attachment is not null) PendingAttachments.Remove(attachment);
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
        && (!string.IsNullOrWhiteSpace(InputText) || PendingAttachments.Count > 0)
        && SelectedConnection is not null
        && !string.IsNullOrEmpty(SelectedModel);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        var text = InputText.Trim();
        if ((text.Length == 0 && PendingAttachments.Count == 0)
            || SelectedConnection is null || string.IsNullOrEmpty(SelectedModel)) return;

        if (SelectedConversation is null) NewConversation();
        var conversation = SelectedConversation!;
        var connection = SelectedConnection;
        var model = SelectedModel;

        var attachments = PendingAttachments.ToList();
        PendingAttachments.Clear();
        AttachmentError = null;
        InputText = string.Empty;

        conversation.Messages.Add(new MessageViewModel(ChatRole.User, text, attachments: attachments));
        if (conversation.HasDefaultTitle)
            conversation.Title = MakeTitle(text.Length > 0 ? text : attachments[0].Name);

        await GenerateReplyAsync(conversation, connection, model);
    }

    /// <summary>
    /// Envía de nuevo un mensaje editado: se borra todo lo que venía después
    /// y Golem responde otra vez desde ese punto.
    /// </summary>
    [RelayCommand]
    private async Task SubmitEditAsync(MessageViewModel? message)
    {
        if (message is null || IsBusy || SelectedConversation is not { } conversation) return;

        var index = conversation.Messages.IndexOf(message);
        var text = message.EditText.Trim();
        if (index < 0 || text.Length == 0) return;

        for (var i = conversation.Messages.Count - 1; i > index; i--)
            conversation.Messages.RemoveAt(i);

        message.Content = text;
        message.IsEditing = false;

        if (SelectedConnection is { } connection && !string.IsNullOrEmpty(SelectedModel))
        {
            await GenerateReplyAsync(conversation, connection, SelectedModel);
        }
        else
        {
            conversation.UpdatedAt = DateTime.Now;
            TryRun(() => _store.Save(conversation.ToModel()));
        }
    }

    /// <summary>Vuelve a generar la última respuesta de la conversación.</summary>
    [RelayCommand]
    private async Task RegenerateAsync(MessageViewModel? message)
    {
        if (message is null || IsBusy) return;
        if (SelectedConversation is not { } conversation || conversation.Messages.LastOrDefault() != message) return;
        if (SelectedConnection is not { } connection || string.IsNullOrEmpty(SelectedModel)) return;

        conversation.Messages.Remove(message);
        await GenerateReplyAsync(conversation, connection, SelectedModel);
    }

    private async Task GenerateReplyAsync(ConversationViewModel conversation, ConnectionProfile connection, string model)
    {
        var history = BuildHistory(conversation);
        var reply = new MessageViewModel(ChatRole.Assistant, string.Empty) { IsStreaming = true };
        conversation.Messages.Add(reply);

        conversation.ConnectionId = connection.Id;
        conversation.Model = model;
        MoveToTop(conversation);

        _generationCts = new CancellationTokenSource();
        IsBusy = true;

        var stats = new GenerationStats();
        var stopwatch = Stopwatch.StartNew();
        TimeSpan? firstChunkAt = null;
        var chunkCount = 0;

        try
        {
            var provider = ProviderFactory.Create(connection, Http);
            var options = new GenerationOptions(_settings.Temperature);

            await foreach (var chunk in provider.StreamChatAsync(model, history, options, stats, _generationCts.Token))
            {
                firstChunkAt ??= stopwatch.Elapsed;
                chunkCount++;
                reply.Content += chunk;
            }

            stopwatch.Stop();

            if (string.IsNullOrWhiteSpace(reply.Content))
            {
                reply.Content = Loc.T("ReplyEmpty");
            }
            else
            {
                // Tokens: los que diga el motor o, si no los da, una estimación por trozos recibidos.
                var tokens = stats.CompletionTokens ?? chunkCount;
                var generationTime = stats.GenerationTime
                                     ?? stopwatch.Elapsed - (firstChunkAt ?? TimeSpan.Zero);

                if (tokens > 0 && generationTime.TotalSeconds > 0)
                {
                    reply.TokensPerSecond = Math.Round(tokens / generationTime.TotalSeconds, 1);
                    reply.DurationSeconds = Math.Round(stopwatch.Elapsed.TotalSeconds, 1);
                }
            }
        }
        catch (OperationCanceledException)
        {
            reply.Content = string.IsNullOrEmpty(reply.Content)
                ? Loc.T("ReplyStopped")
                : reply.Content + "\n\n" + Loc.T("ReplyStopped");
        }
        catch (Exception ex)
        {
            reply.IsError = true;
            reply.Content = Loc.T("ReplyError", connection.Name, ex.Message);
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

        var instructions = ProfileFor(conversation)?.Instructions ?? _settings.SystemPrompt;
        if (!string.IsNullOrWhiteSpace(instructions))
            history.Add(new ChatMessage(ChatRole.System, instructions));

        history.AddRange(conversation.Messages
            .Where(m => !m.IsError && !m.IsStreaming && (!string.IsNullOrEmpty(m.Content) || m.HasAttachments))
            .Select(m =>
            {
                var images = m.Attachments.Where(a => a.IsImage).ToList();
                return new ChatMessage(m.Role, ComposeForModel(m)) { Attachments = images.Count > 0 ? images : null };
            }));

        return history;
    }

    /// <summary>Texto que recibe la IA: el contenido de cada adjunto seguido del mensaje.</summary>
    private static string ComposeForModel(MessageViewModel message)
    {
        if (!message.HasAttachments) return message.Content;

        var text = new StringBuilder();
        foreach (var attachment in message.Attachments.Where(a => !a.IsImage))
        {
            text.AppendLine(Loc.T("AttachmentHeader", attachment.Name));
            text.AppendLine("```");
            text.AppendLine(attachment.Content);
            if (attachment.Truncated) text.AppendLine(Loc.T("AttachmentTruncated"));
            text.AppendLine("```");
            text.AppendLine();
        }
        text.Append(message.Content);
        return text.ToString();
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

    /// <summary>Pestaña activa de Ajustes (0 = General, 1 = Conexiones, 2 = Comportamiento).</summary>
    [ObservableProperty]
    private int _settingsTabIndex;

    public ObservableCollection<ConnectionViewModel> EditableConnections { get; } = new();

    [ObservableProperty]
    private string _editSystemPrompt = string.Empty;

    [ObservableProperty]
    private double _editTemperature;

    [ObservableProperty]
    private LanguageOption _editLanguage = Loc.Languages[0];

    [RelayCommand]
    private void OpenSettings()
    {
        EditableConnections.Clear();
        foreach (var connection in _settings.Connections)
            EditableConnections.Add(new ConnectionViewModel(connection));

        EditSystemPrompt = _settings.SystemPrompt;
        EditableProfiles.Clear();
        foreach (var profile in _settings.Profiles)
            EditableProfiles.Add(new ProfileEditorViewModel(profile));
        EditTemperature = _settings.Temperature;
        EditLanguage = Loc.OptionFor(Loc.Instance.Language);
        SettingsTabIndex = 0;
        ModelManager.Load(Connections, SelectedConnection);
        IsSettingsOpen = true;
    }

    /// <summary>Abre Ajustes directamente en la pestaña "Modelos" (desde el menú del robot).</summary>
    [RelayCommand]
    private void OpenModelManager()
    {
        ModelChosen?.Invoke(this, EventArgs.Empty);
        OpenSettings();
        SettingsTabIndex = 2;
    }

    public ModelManagerViewModel ModelManager { get; }

    // ───────────────────────── Actualizaciones ─────────────────────────

    public static Version CurrentVersion { get; } =
        typeof(MainWindowViewModel).Assembly.GetName().Version ?? new Version(0, 0, 0);

    public string CurrentVersionLabel => Loc.T("CurrentVersion", $"{CurrentVersion.Major}.{CurrentVersion.Minor}.{Math.Max(CurrentVersion.Build, 0)}");

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckUpdatesCommand))]
    private bool _isCheckingUpdates;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdateStatus))]
    private string? _updateStatus;

    public bool HasUpdateStatus => !string.IsNullOrEmpty(UpdateStatus);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdate))]
    private UpdateInfo? _availableUpdate;

    public bool HasUpdate => AvailableUpdate is { IsNewer: true };
    public string UpdateButtonText => AvailableUpdate is null ? string.Empty : Loc.T("UpdateDownload", AvailableUpdate.LatestTag);

    partial void OnAvailableUpdateChanged(UpdateInfo? value) => OnPropertyChanged(nameof(UpdateButtonText));

    private bool CanCheckUpdates() => !IsCheckingUpdates;

    [RelayCommand(CanExecute = nameof(CanCheckUpdates))]
    private async Task CheckUpdatesAsync()
    {
        IsCheckingUpdates = true;
        AvailableUpdate = null;
        UpdateStatus = Loc.T("CheckingUpdates");

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var update = await UpdateChecker.CheckAsync(Http, CurrentVersion, timeout.Token);
            AvailableUpdate = update;
            UpdateStatus = update.IsNewer ? Loc.T("UpdateAvailable", update.LatestTag) : Loc.T("UpToDate");
        }
        catch (Exception ex)
        {
            UpdateStatus = Loc.T("UpdateFailed", ex is OperationCanceledException ? "timeout" : ex.Message);
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    [RelayCommand]
    private Task OpenUpdateAsync() => LinkHelper.OpenAsync(AvailableUpdate?.ReleaseUrl ?? UpdateChecker.ReleasesUrl);

    public ObservableCollection<ProfileEditorViewModel> EditableProfiles { get; } = new();

    [RelayCommand]
    private void AddProfile() =>
        EditableProfiles.Add(new ProfileEditorViewModel(new Profile { Icon = "✨", Name = Loc.T("NewProfileName") }));

    [RelayCommand]
    private void RemoveProfile(ProfileEditorViewModel? profile)
    {
        // Siempre debe quedar al menos un perfil.
        if (profile is not null && EditableProfiles.Count > 1) EditableProfiles.Remove(profile);
    }

    [RelayCommand]
    private void CancelSettings() => IsSettingsOpen = false;

    [RelayCommand]
    private void AddConnection() =>
        EditableConnections.Add(new ConnectionViewModel(new ConnectionProfile
        {
            Name = Loc.T("NewConnectionName"),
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
        _settings.Language = EditLanguage.Code;
        Loc.Instance.SetLanguage(_settings.Language);

        _settings.Profiles = EditableProfiles.Select(p => p.ToModel()).ToList();
        if (_settings.Profiles.Count == 0)
            _settings.Profiles = ProfileDefaults.Create(_settings.SystemPrompt);
        Profiles.Clear();
        foreach (var profile in _settings.Profiles)
            Profiles.Add(profile);
        RebuildProfileOptions();
        foreach (var conversation in Conversations)
            ApplyProfileInfo(conversation);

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
            StatusDetail = Loc.T("SaveError", ex.Message);
        }
    }
}
