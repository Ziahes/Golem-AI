using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.App.Localization;
using Golem.App.Services;
using Golem.App.Themes;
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
    private readonly MemoryStore _memory = new();
    private readonly AppSettings _settings;
    private CancellationTokenSource? _generationCts;
    private string? _pendingModel;

    public MainWindowViewModel(SettingsService settingsService, ConversationStore store)
    {
        _settingsService = settingsService;
        _store = store;
        _settings = _settingsService.Load();

        // El idioma y el tema se aplican antes de crear nada que se muestre.
        Loc.Instance.SetLanguage(_settings.Language);
        ThemeManager.Apply(_settings.Theme);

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

        RefreshGroups();
        SelectedConversation = Conversations.FirstOrDefault(c => c.ShowRow) ?? Conversations[0];

        // Bienvenida la primera vez. Quien ya tenía conversaciones (versiones anteriores) no la ve.
        if (!_settings.OnboardingDone)
        {
            if (Conversations.Any(c => c.HasMessages))
            {
                _settings.OnboardingDone = true;
                TryRun(() => _settingsService.Save(_settings));
            }
            else
            {
                OpenWelcome();
            }
        }
        SelectedConnection = Connections.FirstOrDefault(c => c.Id == _settings.ActiveConnectionId)
                             ?? Connections.FirstOrDefault();
    }

    // ───────────────────────── Conversaciones ─────────────────────────

    public ObservableCollection<ConversationViewModel> Conversations { get; } = new();

    [ObservableProperty]
    private ConversationViewModel? _selectedConversation;

    partial void OnSelectedConversationChanged(ConversationViewModel? value)
    {
        CompactError = null;
        UpdateContextUsage();
        UpdateProjectInfo();
        // Si la conversación usaba un modelo que sigue disponible, se recupera.
        if (value?.Model is { } model && Models.Contains(model))
            SelectedModel = model;
    }

    [RelayCommand]
    private void NewConversation() => StartConversation(ActiveProfile);

    /// <summary>Empieza una conversación con un perfil (o reutiliza la vacía que ya hubiera).</summary>
    private void StartConversation(Profile? profile, string? project = null)
    {
        // No se acumulan conversaciones vacías.
        var conversation = Conversations.FirstOrDefault(c => !c.HasMessages);
        if (conversation is null)
        {
            conversation = Track(ConversationViewModel.CreateNew());
            Conversations.Insert(0, conversation);
        }
        conversation.Folder = project;
        RefreshGroups();
        ExpandGroup(conversation.GroupKey);

        if (profile is not null)
        {
            conversation.ProfileId = profile.Id;
            _settings.ActiveProfileId = profile.Id;
            RebuildProfileOptions();
        }
        ApplyProfileInfo(conversation);
        SelectedConversation = conversation;

        // Modelo preferido: el del proyecto manda sobre el del perfil (si está disponible).
        var preferred = ProjectFor(conversation)?.PreferredModel ?? profile?.PreferredModel;
        if (preferred is not null && Models.Contains(preferred))
            SelectedModel = preferred;
    }

    // ───── Proyectos ─────

    /// <summary>Ajustes del proyecto de una conversación (si está en uno).</summary>
    private ProjectSettings? ProjectFor(ConversationViewModel conversation) =>
        conversation.Folder is { } name ? FindProject(name) : null;

    private ProjectSettings? FindProject(string name) =>
        _settings.Projects.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase));

    private void StartConversationInProject(string project) => StartConversation(ActiveProfile, project);

    [ObservableProperty]
    private bool _isProjectEditorOpen;

    private string _projectOriginalName = string.Empty;

    [ObservableProperty]
    private string _projectName = string.Empty;

    [ObservableProperty]
    private string _projectInstructions = string.Empty;

    [ObservableProperty]
    private string _projectModel = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProjectWorkspace))]
    private string? _projectWorkspace;

    public bool HasProjectWorkspace => !string.IsNullOrEmpty(ProjectWorkspace);

    [ObservableProperty]
    private bool _projectWebAccess;

    private void OpenProjectEditor(string name)
    {
        var project = FindProject(name);
        _projectOriginalName = name;
        ProjectName = name;
        ProjectInstructions = project?.Instructions ?? string.Empty;
        ProjectModel = project?.PreferredModel ?? string.Empty;
        ProjectWorkspace = project?.WorkspaceFolder;
        ProjectWebAccess = project?.WebAccess ?? false;
        IsProjectEditorOpen = true;
    }

    /// <summary>La vista elige la carpeta de trabajo del proyecto con el selector del sistema.</summary>
    public void SetProjectWorkspace(string path) => ProjectWorkspace = path;

    [RelayCommand]
    private void ClearProjectWorkspace() => ProjectWorkspace = null;

    [RelayCommand]
    private void CloseProjectEditor() => IsProjectEditorOpen = false;

    [RelayCommand]
    private void SaveProject()
    {
        var name = ProjectName.ReplaceLineEndings(" ").Trim();
        if (name.Length == 0) name = _projectOriginalName;

        // Renombrar: se cambia en todas sus conversaciones y en el estado plegado.
        if (!string.Equals(name, _projectOriginalName, StringComparison.CurrentCulture))
        {
            foreach (var conversation in Conversations.Where(c =>
                         string.Equals(c.Folder, _projectOriginalName, StringComparison.CurrentCultureIgnoreCase)))
            {
                conversation.Folder = name;
                SaveIfStarted(conversation);
            }
            if (_settings.CollapsedGroups.Remove("folder:" + _projectOriginalName))
                _settings.CollapsedGroups.Add("folder:" + name);
        }

        _settings.Projects.RemoveAll(p =>
            string.Equals(p.Name, _projectOriginalName, StringComparison.CurrentCultureIgnoreCase)
            || string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase));
        _settings.Projects.Add(new ProjectSettings
        {
            Name = name,
            Instructions = ProjectInstructions.Trim(),
            PreferredModel = string.IsNullOrWhiteSpace(ProjectModel) ? null : ProjectModel.Trim(),
            WorkspaceFolder = ProjectWorkspace,
            WebAccess = ProjectWebAccess
        });
        TryRun(() => _settingsService.Save(_settings));

        IsProjectEditorOpen = false;
        RefreshGroups();
        UpdateProjectInfo();
    }

    /// <summary>Lo que el proyecto de la conversación actual le añade (para el aviso bajo el cuadro).</summary>
    public string ProjectInfo => SelectedConversation is { } c && ProjectFor(c) is { } p
        ? string.Join(" · ", new[]
        {
            p.Instructions.Length > 0 ? Loc.T("ProjectHasInstructions") : null,
            p.PreferredModel,
            p.WorkspaceFolder is { } w ? "📂 " + Path.GetFileName(w.TrimEnd('\\', '/')) : null,
            p.WebAccess ? "🌐" : null
        }.OfType<string>())
        : string.Empty;

    public bool HasProjectInfo => SelectedConversation?.HasFolder == true;
    public string ProjectChipText => SelectedConversation?.Folder is { } name ? "📁 " + name : string.Empty;

    private void UpdateProjectInfo()
    {
        OnPropertyChanged(nameof(ProjectInfo));
        OnPropertyChanged(nameof(HasProjectInfo));
        OnPropertyChanged(nameof(ProjectChipText));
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
        conversation.PinToggled += TogglePin;
        conversation.NewInProjectRequested += c => { if (c.Folder is { } name) StartConversationInProject(name); };
        conversation.EditProjectRequested += c => { if (c.Folder is { } name) OpenProjectEditor(name); };
        conversation.MessageVersionChanged += c =>
        {
            SaveIfStarted(c);
            if (c == SelectedConversation) UpdateContextUsage();
        };
        conversation.MoveToFolderRequested += OpenFolderPicker;
        return conversation;
    }

    // ───── Fijar y carpetas ─────

    private const string PinnedGroup = "pinned";
    private const string RecentGroup = "recent";

    /// <summary>Carpetas que existen (las que tienen alguna conversación).</summary>
    public IReadOnlyList<string> Folders => Conversations
        .Where(c => c.HasFolder)
        .Select(c => c.Folder!)
        .Distinct(StringComparer.CurrentCultureIgnoreCase)
        .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    public bool HasFolders => Conversations.Any(c => c.HasFolder);

    private static int GroupRank(ConversationViewModel c) => c.IsPinned ? 0 : c.HasFolder ? 1 : 2;

    /// <summary>
    /// Ordena la lista por grupos (fijadas, carpetas, recientes) conservando el orden dentro
    /// de cada grupo, y decide qué elemento muestra la cabecera de cada grupo.
    /// </summary>
    private void RefreshGroups()
    {
        var selected = SelectedConversation;
        var ordered = Conversations
            .OrderBy(GroupRank)
            .ThenBy(c => c.Folder ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            var current = Conversations.IndexOf(ordered[i]);
            if (current != i) Conversations.Move(current, i);
        }
        if (selected is not null && SelectedConversation != selected) SelectedConversation = selected;

        var searching = SearchText.Trim().Length > 0;
        // Sin fijadas ni carpetas no hacen falta cabeceras: la lista se ve como siempre.
        var useHeaders = Conversations.Any(c => c.IsPinned || c.HasFolder);

        foreach (var group in Conversations.GroupBy(c => c.GroupKey))
        {
            var collapsed = !searching && _settings.CollapsedGroups.Contains(group.Key);
            var visible = group.Where(c => c.MatchesSearch).ToList();
            foreach (var conversation in group)
            {
                conversation.IsGroupCollapsed = collapsed;
                conversation.GroupCount = visible.Count;
                conversation.ShowRow = conversation.MatchesSearch && !(useHeaders && collapsed);
                conversation.ShowGroupHeader = useHeaders && visible.Count > 0 && conversation == visible[0];
                if (!conversation.ShowGroupHeader) continue;

                if (group.Key == PinnedGroup)
                {
                    conversation.GroupIcon = "📌";
                    conversation.GroupTitle = Loc.T("PinnedGroup");
                }
                else if (group.Key == RecentGroup)
                {
                    conversation.GroupIcon = "🕑";
                    conversation.GroupTitle = Loc.T("RecentGroup");
                }
                else
                {
                    conversation.GroupIcon = "📁";
                    conversation.GroupTitle = conversation.Folder!;
                }
            }
        }
        OnPropertyChanged(nameof(Folders));
        OnPropertyChanged(nameof(HasFolders));
    }

    /// <summary>Pliega o despliega un grupo de la barra lateral.</summary>
    [RelayCommand]
    private void ToggleGroup(ConversationViewModel? conversation)
    {
        if (conversation is null) return;
        var key = conversation.GroupKey;
        if (!_settings.CollapsedGroups.Remove(key)) _settings.CollapsedGroups.Add(key);
        RefreshGroups();
        TryRun(() => _settingsService.Save(_settings));
    }

    private void ExpandGroup(string key)
    {
        if (_settings.CollapsedGroups.Remove(key))
        {
            RefreshGroups();
            TryRun(() => _settingsService.Save(_settings));
        }
    }

    private void TogglePin(ConversationViewModel conversation)
    {
        conversation.IsPinned = !conversation.IsPinned;
        PlaceAtTopOfGroup(conversation);
        SaveIfStarted(conversation);
    }

    /// <summary>La lleva arriba de su grupo y se asegura de que el grupo esté desplegado.</summary>
    private void PlaceAtTopOfGroup(ConversationViewModel conversation)
    {
        var index = Conversations.IndexOf(conversation);
        if (index > 0) Conversations.Move(index, 0);
        _settings.CollapsedGroups.Remove(conversation.GroupKey);
        RefreshGroups();
        SelectedConversation = conversation;
    }

    private void SaveIfStarted(ConversationViewModel conversation)
    {
        if (conversation.HasMessages) TryRun(() => _store.Save(conversation.ToModel()));
    }

    // Selector de carpeta (capa encima de la ventana)

    [ObservableProperty]
    private bool _isFolderPickerOpen;

    [ObservableProperty]
    private ConversationViewModel? _folderTarget;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateFolderCommand))]
    private string _newFolderName = string.Empty;

    /// <summary>Avisa a la vista para que ponga el foco en el cuadro de nueva carpeta.</summary>
    public event EventHandler? FolderPickerOpened;

    private void OpenFolderPicker(ConversationViewModel conversation)
    {
        FolderTarget = conversation;
        NewFolderName = string.Empty;
        OnPropertyChanged(nameof(Folders));
        OnPropertyChanged(nameof(HasFolders));
        IsFolderPickerOpen = true;
        FolderPickerOpened?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ChooseFolder(string? folder) => MoveTargetTo(folder);

    [RelayCommand]
    private void RemoveFromFolder() => MoveTargetTo(null);

    private bool CanCreateFolder() => NewFolderName.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanCreateFolder))]
    private void CreateFolder()
    {
        var name = NewFolderName.ReplaceLineEndings(" ").Trim();
        if (name.Length == 0) return;
        // Si ya existe con otras mayúsculas, se usa la existente.
        name = Folders.FirstOrDefault(f => string.Equals(f, name, StringComparison.CurrentCultureIgnoreCase)) ?? name;
        MoveTargetTo(name);
    }

    [RelayCommand]
    private void CloseFolderPicker()
    {
        IsFolderPickerOpen = false;
        FolderTarget = null;
    }

    private void MoveTargetTo(string? folder)
    {
        if (FolderTarget is { } conversation)
        {
            conversation.Folder = string.IsNullOrWhiteSpace(folder) ? null : folder;
            PlaceAtTopOfGroup(conversation);
            SaveIfStarted(conversation);
            UpdateProjectInfo();
        }
        CloseFolderPicker();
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

        RefreshGroups();
        if (SelectedConversation is null || SelectedConversation == conversation)
        {
            var visible = Conversations.Where(c => c.ShowRow).ToList();
            SelectedConversation = visible.Count > 0
                ? visible[Math.Clamp(index, 0, visible.Count - 1)]
                : Conversations[0];
        }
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
        ApplySearch();
        PlaceAtTopOfGroup(copy);
        if (copy.HasMessages) TryRun(() => _store.Save(copy.ToModel()));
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
            // Herramientas: una línea con lo que hizo Golem.
            if (message.IsTool)
            {
                text.AppendLine();
                text.AppendLine($"> {(message.IsToolError ? "✕" : "✓")} {message.ToolDisplay}");
                continue;
            }

            text.AppendLine();
            text.AppendLine("---");
            text.AppendLine();
            text.AppendLine(message.IsUser ? $"### {Loc.T("ExportYou")}" : "### Golem");
            text.AppendLine();
            foreach (var attachment in message.Attachments)
                text.AppendLine(attachment.IsImage ? $"🖼️ `{attachment.Name}`" : $"📎 `{attachment.Name}`");
            if (message.HasAttachments) text.AppendLine();
            text.AppendLine((message.IsAssistant ? message.AnswerText : message.Content).Trim());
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
        RefreshGroups();
    }

    // ───────────────────────── Conexión y modelos ─────────────────────────

    public ObservableCollection<ConnectionProfile> Connections { get; } = new();
    public ObservableCollection<string> Models { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyCanExecuteChangedFor(nameof(CompactCommand))]
    [NotifyPropertyChangedFor(nameof(CurrentModelLabel))]
    [NotifyPropertyChangedFor(nameof(ConnectionBadge))]
    private ConnectionProfile? _selectedConnection;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyCanExecuteChangedFor(nameof(CompactCommand))]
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
    [NotifyCanExecuteChangedFor(nameof(CompactCommand))]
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

        // Compactación automática: si con este mensaje se pasaría del límite, se resume antes.
        if (_settings.AutoCompact && _settings.ContextSize > 0 && CanCompactConversation(conversation))
        {
            var incoming = EstimateTokens(text) + attachments.Sum(a => EstimateTokens(a));
            var limit = _settings.ContextSize * Math.Clamp(_settings.AutoCompactPercent, 30, 95) / 100;
            if (EstimateContextTokens(conversation) + incoming > limit)
                await CompactConversationAsync(conversation, connection, model);
        }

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

        // La respuesta anterior no se pierde: queda como versión y se puede volver a ella con ‹ ›.
        var previousVersions = message.AllVersions();
        conversation.Messages.Remove(message);
        await GenerateReplyAsync(conversation, connection, SelectedModel, previousVersions);
    }

    /// <summary>Máximo de rondas seguidas de herramientas en una misma respuesta.</summary>
    private const int MaxToolRounds = 15;

    private async Task GenerateReplyAsync(ConversationViewModel conversation, ConnectionProfile connection, string model,
        List<MessageVersion>? previousVersions = null)
    {
        conversation.ConnectionId = connection.Id;
        conversation.Model = model;
        MoveToTop(conversation);

        _generationCts = new CancellationTokenSource();
        var ct = _generationCts.Token;
        IsBusy = true;

        // Con carpeta de trabajo o búsqueda web, la IA puede pedir herramientas; Golem las ejecuta y la IA sigue.
        var toolbox = ToolboxFor(conversation);
        MessageViewModel? finalReply = null;

        try
        {
            for (var round = 0; ; round++)
            {
                var tools = toolbox is not null && round < MaxToolRounds ? toolbox : null;
                var reply = await StreamReplyAsync(conversation, connection, model, tools, ct);
                finalReply = reply;
                if (reply.IsError || !reply.HasToolCalls || toolbox is null) break;

                await RunToolsAsync(conversation, reply, toolbox, ct);
                if (ct.IsCancellationRequested) break;

                // Se guarda el progreso entre rondas.
                if (Conversations.Contains(conversation))
                    TryRun(() => _store.Save(conversation.ToModel()));
            }
        }
        finally
        {
            // Al regenerar, la respuesta nueva se suma a las anteriores como una versión más.
            if (previousVersions is { Count: > 0 } && finalReply is { IsError: false })
            {
                finalReply.AttachPreviousVersions(previousVersions);
            }
            else if (previousVersions is { Count: > 0 } && finalReply is { IsError: true } failed)
            {
                // Si falla al regenerar, se recupera la respuesta que había (el error se queda debajo).
                var last = previousVersions[^1];
                var restored = new MessageViewModel(new ChatMessage(ChatRole.Assistant, last.Content)
                {
                    CreatedAt = last.CreatedAt,
                    TokensPerSecond = last.TokensPerSecond,
                    DurationSeconds = last.DurationSeconds,
                    ContextTokens = last.ContextTokens,
                    ThinkingSeconds = last.ThinkingSeconds,
                    Versions = previousVersions,
                    VersionIndex = previousVersions.Count - 1
                });
                var index = conversation.Messages.IndexOf(failed);
                if (index >= 0) conversation.Messages.Insert(index, restored);
            }

            IsBusy = false;
            _generationCts.Dispose();
            _generationCts = null;

            conversation.UpdatedAt = DateTime.Now;

            // Si se borró la conversación mientras respondía, no se vuelve a guardar.
            if (Conversations.Contains(conversation))
                TryRun(() => _store.Save(conversation.ToModel()));

            UpdateContextUsage();
        }
    }

    /// <summary>Pide una respuesta al modelo y la va mostrando según llega.</summary>
    private async Task<MessageViewModel> StreamReplyAsync(ConversationViewModel conversation,
        ConnectionProfile connection, string model, AgentToolbox? toolbox, CancellationToken ct)
    {
        var history = BuildHistory(conversation);
        var reply = new MessageViewModel(ChatRole.Assistant, string.Empty) { IsStreaming = true };
        conversation.Messages.Add(reply);

        if (_quickAskPending)
        {
            _quickAskPending = false;
            QuickReply = reply;
        }

        var stats = new GenerationStats();
        var stopwatch = Stopwatch.StartNew();
        TimeSpan? firstChunkAt = null;
        var chunkCount = 0;

        try
        {
            var provider = ProviderFactory.Create(connection, Http);
            // Los modelos que ya dijeron que no admiten herramientas no las vuelven a recibir.
            var offerTools = toolbox is not null && !_modelsWithoutTools.Contains(ModelKey(connection, model));
            var options = new GenerationOptions(_settings.Temperature, _settings.ContextSize,
                offerTools ? toolbox!.Definitions : null);

            await foreach (var chunk in provider.StreamChatAsync(model, history, options, stats, ct))
            {
                firstChunkAt ??= stopwatch.Elapsed;
                chunkCount++;
                reply.Content += chunk;
            }

            stopwatch.Stop();

            if (stats.ToolCalls.Count > 0)
                reply.ToolCalls = stats.ToolCalls.ToList();

            if (stats.ToolsUnsupported) _modelsWithoutTools.Add(ModelKey(connection, model));
            if (toolbox is { HasUserTools: true } && (stats.ToolsUnsupported || !offerTools))
                reply.Content = (reply.Content.TrimEnd() + "\n\n_" + Loc.T("ToolsUnsupported") + "_").TrimStart();

            if (string.IsNullOrWhiteSpace(reply.Content) && !reply.HasToolCalls)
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

                // Contexto real usado, si el motor lo indica (entrada + salida).
                if (stats.PromptTokens is { } promptTokens)
                    reply.ContextTokens = promptTokens + (stats.CompletionTokens ?? chunkCount);

                // El aviso solo cuando la respuesta es definitiva (no pide más herramientas).
                if (!reply.HasToolCalls)
                    ReplyCompleted?.Invoke(conversation, reply);
            }
        }
        catch (OperationCanceledException)
        {
            reply.ToolCalls = null;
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
        }

        return reply;
    }

    // ───────────────────────── Carpeta de trabajo y herramientas ─────────────────────────

    /// <summary>Modelos que han respondido que no admiten herramientas (durante esta sesión).</summary>
    private readonly HashSet<string> _modelsWithoutTools = new();

    private static string ModelKey(ConnectionProfile connection, string model) => connection.Id + "|" + model;

    /// <summary>
    /// Todas las herramientas de la conversación, o null si no tiene ninguna. La carpeta de trabajo
    /// y la búsqueda web pueden venir de la propia conversación o de su proyecto.
    /// </summary>
    private AgentToolbox? ToolboxFor(ConversationViewModel conversation)
    {
        var project = ProjectFor(conversation);
        var folder = conversation.HasWorkspace ? conversation.WorkspaceFolder : project?.WorkspaceFolder;
        var workspace = !string.IsNullOrEmpty(folder) && Directory.Exists(folder) ? new WorkspaceTools(folder) : null;
        var web = conversation.WebAccess || project?.WebAccess == true ? new WebTools(Http) : null;
        var memory = _settings.MemoryEnabled ? new MemoryTools(_memory) : null;
        return workspace is null && web is null && memory is null ? null : new AgentToolbox(workspace, web, memory);
    }

    [RelayCommand]
    private void ToggleWebAccess()
    {
        if (SelectedConversation is not { } conversation) return;
        conversation.WebAccess = !conversation.WebAccess;
        SaveIfStarted(conversation);
    }

    /// <summary>La vista elige la carpeta con el selector del sistema y la pasa aquí.</summary>
    public void SetWorkspace(string path)
    {
        if (SelectedConversation is not { } conversation) return;
        conversation.WorkspaceFolder = path;
        SaveIfStarted(conversation);
    }

    [RelayCommand]
    private void ClearWorkspace()
    {
        if (SelectedConversation is not { } conversation) return;
        conversation.WorkspaceFolder = null;
        SaveIfStarted(conversation);
    }

    /// <summary>Ejecuta las herramientas que pidió la IA, pidiendo permiso si hace falta.</summary>
    private async Task RunToolsAsync(ConversationViewModel conversation, MessageViewModel reply,
        AgentToolbox toolbox, CancellationToken ct)
    {
        foreach (var call in reply.ToolCalls!)
        {
            var (display, preview) = DescribeTool(call, toolbox.Workspace);
            var message = new MessageViewModel(ChatRole.Tool, string.Empty)
            {
                ToolCallId = call.Id,
                ToolName = call.Name,
                ToolDisplay = display,
                IsToolRunning = true
            };
            conversation.Messages.Add(message);

            ToolResult result;
            if (ct.IsCancellationRequested)
            {
                result = new ToolResult(false, "The user stopped the operation.");
            }
            else if (WorkspaceTools.IsModifying(call.Name) && _settings.ConfirmFileChanges)
            {
                message.ToolPreview = preview;
                var approved = await message.WaitForApprovalAsync(ct);
                if (approved)
                {
                    message.IsAwaitingApproval = false;
                    result = await SafeExecuteAsync(toolbox, call, ct);
                }
                else
                {
                    result = new ToolResult(false, "The user rejected this operation. Do not try it again unless the user asks.");
                    message.ToolDisplay = $"{display} — {Loc.T("ToolRejected")}";
                }
            }
            else
            {
                result = await SafeExecuteAsync(toolbox, call, ct);
            }

            message.ToolPreview = null;
            message.Content = result.Output;
            message.IsToolError = !result.Success;
            message.IsToolRunning = false;
        }
    }

    /// <summary>Ejecuta una herramienta sin que un fallo inesperado corte la conversación.</summary>
    private static async Task<ToolResult> SafeExecuteAsync(AgentToolbox toolbox, ToolCall call, CancellationToken ct)
    {
        try
        {
            return await toolbox.ExecuteAsync(call, ct);
        }
        catch (OperationCanceledException)
        {
            return new ToolResult(false, "The user stopped the operation.");
        }
        catch (Exception ex)
        {
            return new ToolResult(false, "Error: " + ex.Message);
        }
    }

    /// <summary>Texto para el usuario y, en las escrituras, lo que se va a escribir.</summary>
    private static (string Display, string? Preview) DescribeTool(ToolCall call, WorkspaceTools? workspace)
    {
        var args = new ToolArguments(call.Arguments);
        string Show(string? path) => string.IsNullOrWhiteSpace(path) || path.Trim() is "." or "/" or "\\"
            ? $"/ ({Path.GetFileName(workspace?.Root ?? string.Empty)})"
            : path.Trim();

        switch (call.Name)
        {
            case WorkspaceTools.ListDirectory:
                return ("📂 " + Loc.T("ToolList", Show(args.String("path"))), null);
            case WorkspaceTools.ReadFile:
                return ("📄 " + Loc.T("ToolRead", Show(args.String("path"))), null);
            case WorkspaceTools.WriteFile:
            {
                var path = args.String("path");
                var exists = false;
                try
                {
                    exists = path is not null && workspace is not null && File.Exists(workspace.Resolve(path));
                }
                catch
                {
                    // Ruta fuera de la carpeta: la herramienta lo rechazará.
                }
                var label = exists ? Loc.T("ToolReplace", Show(path)) : Loc.T("ToolCreate", Show(path));
                return ((exists ? "✏️ " : "📝 ") + label, Truncate(args.String("content")));
            }
            case WorkspaceTools.EditFile:
                return ("✏️ " + Loc.T("ToolEdit", Show(args.String("path"))),
                    Truncate($"- {args.String("old_text")}\n+ {args.String("new_text")}"));
            case WorkspaceTools.CreateDirectory:
                return ("📁 " + Loc.T("ToolMkdir", Show(args.String("path"))), null);
            case WorkspaceTools.MovePath:
                return ("🔀 " + Loc.T("ToolMove", Show(args.String("source")), Show(args.String("destination"))), null);
            case WorkspaceTools.SearchFiles:
                return ("🔎 " + Loc.T("ToolSearchFiles", args.String("query") ?? string.Empty), null);
            case WorkspaceTools.RunCommand:
            {
                var command = args.String("command") ?? string.Empty;
                var firstLine = command.ReplaceLineEndings("\n").Split('\n')[0];
                if (firstLine.Length > 80) firstLine = firstLine[..80] + "…";
                return ("⌨️ " + Loc.T("ToolRunCommand", WorkspaceTools.ShellName, firstLine), command);
            }
            case WebTools.WebSearch:
                return ("🌐 " + Loc.T("ToolWebSearch", args.String("query") ?? string.Empty), null);
            case MemoryTools.Remember:
                return ("🧠 " + Loc.T("ToolRemember", args.String("fact") ?? string.Empty), null);
            case MemoryTools.Forget:
                return ("🧠 " + Loc.T("ToolForget", args.String("memory") ?? string.Empty), null);
            case WebTools.GetWeather:
                return ("🌦️ " + Loc.T("ToolWeather", args.String("place") ?? string.Empty), null);
            case WebTools.FetchUrl:
                return ("🔗 " + Loc.T("ToolFetchUrl", args.String("url") ?? string.Empty), null);
            case WorkspaceTools.DeletePath:
                return ("🗑️ " + Loc.T("ToolDelete", Show(args.String("path"))), null);
            default:
                return ("🛠️ " + Loc.T("ToolUnknown", call.Name), null);
        }
    }

    private static string? Truncate(string? text, int maxLines = 80)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        return lines.Length <= maxLines ? text : string.Join('\n', lines.Take(maxLines)) + "\n…";
    }

    /// <summary>Avisa de que ha terminado una respuesta (para la notificación).</summary>
    public event Action<ConversationViewModel, MessageViewModel>? ReplyCompleted;

    // ───────────────────────── Contexto y compactación ─────────────────────────

    public static IReadOnlyList<ContextOption> ContextOptions { get; } =
    [
        new(0, "auto"), new(4096, "4K"), new(8192, "8K"), new(16384, "16K"),
        new(32768, "32K"), new(65536, "64K"), new(131072, "128K")
    ];

    [ObservableProperty]
    private int _contextUsedTokens;

    [ObservableProperty]
    private double _contextPercent;

    [ObservableProperty]
    private string _contextLabel = string.Empty;

    [ObservableProperty]
    private bool _hasContextLimit;

    [ObservableProperty]
    private bool _isContextHigh;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private bool _isCompacting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCompactError))]
    private string? _compactError;

    public bool HasCompactError => !string.IsNullOrEmpty(CompactError);

    /// <summary>Estimación sencilla: unos 4 caracteres por token.</summary>
    private static int EstimateTokens(string? text) => string.IsNullOrEmpty(text) ? 0 : text.Length / 4 + 1;

    private static int EstimateTokens(Attachment attachment) => attachment.IsImage ? 768 : EstimateTokens(attachment.Content);

    /// <summary>Contexto que ocupa la conversación: la cifra real del motor si la hay, o una estimación.</summary>
    private int EstimateContextTokens(ConversationViewModel conversation)
    {
        var start = conversation.LastSummaryIndex;
        var messages = conversation.Messages;

        // Última respuesta (posterior al resumen) con la cifra real del motor.
        for (var i = messages.Count - 1; i > start; i--)
        {
            if (messages[i].ContextTokens is { } exact)
            {
                var after = messages.Skip(i + 1).Sum(m => EstimateTokens(m.Content) + m.Attachments.Sum(a => EstimateTokens(a)));
                return exact + after;
            }
        }

        var total = EstimateTokens(ProfileFor(conversation)?.Instructions);
        if (start >= 0) total += EstimateTokens(messages[start].Content);
        total += messages.Skip(start + 1)
            .Where(m => !m.IsSummary && !m.IsError)
            .Sum(m => EstimateTokens(m.Content) + m.Attachments.Sum(a => EstimateTokens(a)));
        return total;
    }

    /// <summary>Actualiza el contador de contexto que se ve bajo la barra de escritura.</summary>
    private void UpdateContextUsage()
    {
        CompactCommand.NotifyCanExecuteChanged();

        if (SelectedConversation is not { HasMessages: true } conversation)
        {
            ContextUsedTokens = 0;
            ContextLabel = string.Empty;
            ContextPercent = 0;
            IsContextHigh = false;
            return;
        }

        var used = EstimateContextTokens(conversation);
        var limit = _settings.ContextSize;
        ContextUsedTokens = used;
        HasContextLimit = limit > 0;
        ContextPercent = limit > 0 ? Math.Clamp(used * 100.0 / limit, 0, 100) : 0;
        IsContextHigh = limit > 0 && ContextPercent >= Math.Clamp(_settings.AutoCompactPercent, 30, 95);
        ContextLabel = limit > 0
            ? Loc.T("ContextUsage", FormatTokens(used), FormatTokens(limit))
            : Loc.T("ContextUsageNoLimit", FormatTokens(used));
    }

    private static string FormatTokens(int tokens) =>
        tokens >= 1000 ? $"{tokens / 1000.0:0.#}K" : tokens.ToString();

    private bool CanCompactConversation(ConversationViewModel conversation) =>
        conversation.Messages.Skip(conversation.LastSummaryIndex + 1).Count(m => !m.IsError) >= 2;

    private bool CanCompact() =>
        !IsBusy
        && SelectedConversation is { } conversation
        && CanCompactConversation(conversation)
        && SelectedConnection is not null
        && !string.IsNullOrEmpty(SelectedModel);

    [RelayCommand(CanExecute = nameof(CanCompact))]
    private async Task CompactAsync()
    {
        if (SelectedConversation is { } conversation && SelectedConnection is { } connection && SelectedModel is { } model)
            await CompactConversationAsync(conversation, connection, model);
    }

    /// <summary>
    /// Pide al modelo un resumen de la conversación y lo guarda dentro de ella.
    /// A partir de ahí solo se envía a la IA el resumen y lo que venga después.
    /// </summary>
    private async Task<bool> CompactConversationAsync(ConversationViewModel conversation, ConnectionProfile connection, string model)
    {
        var history = BuildHistory(conversation);
        history.Add(new ChatMessage(ChatRole.User, Loc.T("CompactPrompt")));

        _generationCts = new CancellationTokenSource();
        IsBusy = true;
        IsCompacting = true;
        CompactError = null;

        try
        {
            var provider = ProviderFactory.Create(connection, Http);
            var options = new GenerationOptions(0.3, _settings.ContextSize);
            var summary = new StringBuilder();

            await foreach (var chunk in provider.StreamChatAsync(model, history, options, null, _generationCts.Token))
                summary.Append(chunk);

            var text = MessageViewModel.SplitReasoning(summary.ToString()).Answer.Trim();
            if (text.Length == 0) throw new InvalidOperationException(Loc.T("ReplyEmpty"));

            conversation.Messages.Add(new MessageViewModel(ChatRole.System, text) { IsSummary = true });
            conversation.UpdatedAt = DateTime.Now;
            if (Conversations.Contains(conversation))
                TryRun(() => _store.Save(conversation.ToModel()));
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            CompactError = Loc.T("CompactFailed", ex.Message);
            return false;
        }
        finally
        {
            IsBusy = false;
            IsCompacting = false;
            _generationCts.Dispose();
            _generationCts = null;
            UpdateContextUsage();
        }
    }

    // ───────────────────────── Pregunta rápida (Ctrl+Alt+G) ─────────────────────────

    private bool _quickAskPending;

    [ObservableProperty]
    private string _quickText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuickReply))]
    private MessageViewModel? _quickReply;

    public bool HasQuickReply => QuickReply is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuickError))]
    private string? _quickError;

    public bool HasQuickError => !string.IsNullOrEmpty(QuickError);

    /// <summary>Envía la pregunta rápida en una conversación nueva con el perfil activo.</summary>
    public async Task AskQuickAsync()
    {
        var text = QuickText.Trim();
        if (text.Length == 0 || IsBusy) return;

        if (SelectedConnection is null || string.IsNullOrEmpty(SelectedModel))
        {
            QuickError = Loc.T("QuickNoModel");
            return;
        }

        QuickError = null;
        QuickText = string.Empty;
        StartConversation(ActiveProfile);
        InputText = text;

        _quickAskPending = true;
        await SendCommand.ExecuteAsync(null);
        _quickAskPending = false;
    }

    [RelayCommand(CanExecute = nameof(IsBusy))]
    private void Stop() => _generationCts?.Cancel();

    private List<ChatMessage> BuildHistory(ConversationViewModel conversation)
    {
        var history = new List<ChatMessage>();

        var instructions = ProfileFor(conversation)?.Instructions ?? _settings.SystemPrompt;
        if (!string.IsNullOrWhiteSpace(instructions))
            history.Add(new ChatMessage(ChatRole.System, instructions));

        // Instrucciones del proyecto, además de las del perfil.
        if (ProjectFor(conversation) is { Instructions.Length: > 0 } project)
            history.Add(new ChatMessage(ChatRole.System, Loc.T("ProjectPreamble", project.Name) + "\n\n" + project.Instructions));

        // Si la conversación se compactó, solo se envía el último resumen y lo que vino después.
        var lastSummary = conversation.LastSummaryIndex;
        if (lastSummary >= 0)
            history.Add(new ChatMessage(ChatRole.System,
                Loc.T("SummaryPreamble") + "\n\n" + conversation.Messages[lastSummary].Content));

        // Con herramientas, la IA sabe que puede usarlas (archivos, comandos, internet).
        if (ToolboxFor(conversation) is { } toolbox)
            history.Add(new ChatMessage(ChatRole.System, toolbox.SystemInstructions));

        history.AddRange(conversation.Messages
            .Skip(lastSummary + 1)
            .Where(m => !m.IsSummary && !m.IsError && !m.IsStreaming && !m.IsToolRunning
                        && (!string.IsNullOrEmpty(m.Content) || m.HasAttachments || m.HasToolCalls || m.IsTool))
            .Select(m =>
            {
                if (m.IsTool)
                    return new ChatMessage(ChatRole.Tool, m.Content) { ToolCallId = m.ToolCallId, ToolName = m.ToolName };

                var images = m.Attachments.Where(a => a.IsImage).ToList();
                return new ChatMessage(m.Role, ComposeForModel(m))
                {
                    Attachments = images.Count > 0 ? images : null,
                    ToolCalls = m.HasToolCalls ? m.ToolCalls : null
                };
            }));

        return history;
    }

    /// <summary>Texto que recibe la IA: el contenido de cada adjunto seguido del mensaje.</summary>
    private static string ComposeForModel(MessageViewModel message)
    {
        // A la IA no se le reenvía su propio razonamiento, solo la respuesta.
        if (!message.HasAttachments) return message.IsAssistant ? message.AnswerText : message.Content;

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
        RefreshGroups(); // vuelve a colocarla dentro de su grupo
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

        EditContextSize = ContextOptions.FirstOrDefault(o => o.Value == _settings.ContextSize) ?? ContextOptions[2];
        EditTheme = ThemeManager.Find(_settings.Theme);
        EditMemoryEnabled = _settings.MemoryEnabled;
        EditableMemories.Clear();
        foreach (var item in _memory.Items)
            EditableMemories.Add(new MemoryItemViewModel(item));
        NewMemoryText = string.Empty;
        EditAutoCompact = _settings.AutoCompact;
        EditConfirmFileChanges = _settings.ConfirmFileChanges;
        EditAutoCompactPercent = _settings.AutoCompactPercent;
        EditKeepInTray = _settings.KeepInTray;
        EditQuickAskHotkey = _settings.QuickAskHotkey;
        EditNotifyOnReply = _settings.NotifyOnReply;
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

    public bool HasUpdate => AvailableUpdate is { IsNewer: true } && !IsDownloadingUpdate;

    /// <summary>Golem puede actualizarse solo (si no, el botón abre la página de descargas).</summary>
    private bool CanSelfUpdate => AvailableUpdate is { } update
                                  && AppUpdater.AssetFor(update, _installKind) is not null;

    public string UpdateButtonText => AvailableUpdate is null
        ? string.Empty
        : Loc.T(CanSelfUpdate ? "UpdateInstall" : "UpdateDownload", AvailableUpdate.LatestTag);

    private readonly InstallKind _installKind = AppUpdater.DetectInstallKind();
    private CancellationTokenSource? _updateCts;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdate))]
    private bool _isDownloadingUpdate;

    [ObservableProperty]
    private double _updateProgress;

    /// <summary>La actualización está lista: la app debe lanzarla y cerrarse.</summary>
    public event Action<Action>? UpdateReadyToInstall;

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
    private async Task OpenUpdateAsync()
    {
        if (AvailableUpdate is not { } update) return;

        var asset = AppUpdater.AssetFor(update, _installKind);
        if (asset is null)
        {
            // Sin actualización automática posible: se abre la página del release.
            await LinkHelper.OpenAsync(update.ReleaseUrl);
            return;
        }

        IsDownloadingUpdate = true;
        UpdateProgress = 0;
        UpdateStatus = Loc.T("UpdateDownloading", 0);
        _updateCts = new CancellationTokenSource();

        try
        {
            var destination = AppUpdater.DownloadPathFor(asset, _installKind);
            var progress = new Progress<double>(value =>
            {
                UpdateProgress = value * 100;
                UpdateStatus = Loc.T("UpdateDownloading", (int)(value * 100));
            });
            await AppUpdater.DownloadAsync(Http, asset, destination, progress, _updateCts.Token);

            UpdateStatus = Loc.T("UpdateInstalling");
            UpdateReadyToInstall?.Invoke(() => AppUpdater.Launch(destination, _installKind));
        }
        catch (OperationCanceledException)
        {
            UpdateStatus = Loc.T("UpdateCancelled");
        }
        catch (Exception ex)
        {
            UpdateStatus = Loc.T("UpdateFailed", ex.Message);
        }
        finally
        {
            IsDownloadingUpdate = false;
            _updateCts?.Dispose();
            _updateCts = null;
        }
    }

    [RelayCommand]
    private void CancelUpdate() => _updateCts?.Cancel();

    public ObservableCollection<ProfileEditorViewModel> EditableProfiles { get; } = new();

    [ObservableProperty]
    private ContextOption _editContextSize = ContextOptions[2];

    [ObservableProperty]
    private bool _editAutoCompact;

    [ObservableProperty]
    private bool _editConfirmFileChanges = true;

    // ───── Memoria (pestaña de Ajustes) ─────

    [ObservableProperty]
    private bool _editMemoryEnabled = true;

    public ObservableCollection<MemoryItemViewModel> EditableMemories { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddMemoryCommand))]
    private string _newMemoryText = string.Empty;

    private bool CanAddMemory() => NewMemoryText.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanAddMemory))]
    private void AddMemory()
    {
        EditableMemories.Add(new MemoryItemViewModel(new MemoryItem { Text = NewMemoryText.Trim() }));
        NewMemoryText = string.Empty;
    }

    [RelayCommand]
    private void RemoveMemory(MemoryItemViewModel? item)
    {
        if (item is not null) EditableMemories.Remove(item);
    }

    /// <summary>Tema elegido en Ajustes (se aplica al momento para verlo).</summary>
    [ObservableProperty]
    private GolemThemeInfo? _editTheme;

    partial void OnEditThemeChanged(GolemThemeInfo? value)
    {
        if (value is not null && IsSettingsOpen) ThemeManager.Apply(value.Id);
    }

    [ObservableProperty]
    private double _editAutoCompactPercent;

    [ObservableProperty]
    private bool _editKeepInTray;

    [ObservableProperty]
    private bool _editQuickAskHotkey;

    [ObservableProperty]
    private bool _editNotifyOnReply;

    // Valores en uso (los lee la aplicación para la bandeja, el atajo y los avisos).
    public bool KeepInTray => _settings.KeepInTray;
    public bool QuickAskHotkey => _settings.QuickAskHotkey;
    public bool NotifyOnReply => _settings.NotifyOnReply;

    /// <summary>Se avisa al guardar los ajustes (la aplicación aplica bandeja y atajo).</summary>
    public event EventHandler? SettingsSaved;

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
    private void CancelSettings()
    {
        // El tema se prueba en vivo: al cancelar se vuelve al guardado.
        ThemeManager.Apply(_settings.Theme);
        IsSettingsOpen = false;
    }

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
        RefreshGroups(); // títulos de los grupos en el nuevo idioma

        _settings.Profiles = EditableProfiles.Select(p => p.ToModel()).ToList();
        if (_settings.Profiles.Count == 0)
            _settings.Profiles = ProfileDefaults.Create(_settings.SystemPrompt);
        Profiles.Clear();
        foreach (var profile in _settings.Profiles)
            Profiles.Add(profile);
        RebuildProfileOptions();
        foreach (var conversation in Conversations)
            ApplyProfileInfo(conversation);

        _settings.ContextSize = EditContextSize.Value;
        _settings.AutoCompact = EditAutoCompact;
        _settings.ConfirmFileChanges = EditConfirmFileChanges;
        _settings.Theme = EditTheme?.Id ?? ThemeManager.DefaultId;
        _settings.MemoryEnabled = EditMemoryEnabled;
        TryRun(() => _memory.ReplaceAll(EditableMemories.Select(m => m.ToModel())));
        _settings.AutoCompactPercent = (int)Math.Round(EditAutoCompactPercent);
        _settings.KeepInTray = EditKeepInTray;
        _settings.QuickAskHotkey = EditQuickAskHotkey;
        _settings.NotifyOnReply = EditNotifyOnReply;
        OnPropertyChanged(nameof(KeepInTray));
        OnPropertyChanged(nameof(QuickAskHotkey));
        OnPropertyChanged(nameof(NotifyOnReply));
        UpdateContextUsage();

        Connections.Clear();
        foreach (var connection in _settings.Connections)
            Connections.Add(connection);

        SelectedConnection = Connections.FirstOrDefault(c => c.Id == activeId) ?? Connections.FirstOrDefault();

        TryRun(() => _settingsService.Save(_settings));
        IsSettingsOpen = false;
        SettingsSaved?.Invoke(this, EventArgs.Empty);
    }

    // ───────────────────────── Guardado ─────────────────────────

    /// <summary>Se llama al cerrar la aplicación.</summary>
    public void SaveAll()
    {
        // Tras restaurar una copia no se guarda nada: se sobrescribiría lo restaurado.
        if (_restored) return;

        _generationCts?.Cancel();
        WriteEverything();
    }

    private void WriteEverything()
    {
        TryRun(() => _settingsService.Save(_settings));
        foreach (var conversation in Conversations.Where(c => c.HasMessages))
            TryRun(() => _store.Save(conversation.ToModel()));
    }

    // ───────────────────────── Bienvenida ─────────────────────────

    [ObservableProperty]
    private WelcomeViewModel? _welcome;

    [ObservableProperty]
    private bool _isWelcomeOpen;

    private string _languageBeforeWelcome = "es";

    [RelayCommand]
    private void ShowWelcome()
    {
        IsSettingsOpen = false;
        OpenWelcome();
    }

    private void OpenWelcome()
    {
        _languageBeforeWelcome = _settings.Language ?? Loc.Languages[0].Code;
        Welcome = new WelcomeViewModel(Http, _settings.Connections, _languageBeforeWelcome, FinishWelcome);
        IsWelcomeOpen = true;
    }

    private void FinishWelcome(ConnectionProfile? connection, string? model)
    {
        var language = Welcome?.LanguageCode ?? _settings.Language;
        IsWelcomeOpen = false;
        Welcome = null;

        _settings.OnboardingDone = true;
        _settings.Language = language;

        // Si se cambió el idioma la primera vez, los perfiles de serie se crean en el idioma nuevo.
        if (language != _languageBeforeWelcome && !Conversations.Any(c => c.HasMessages))
        {
            _settings.Profiles = ProfileDefaults.Create(_settings.SystemPrompt);
            Profiles.Clear();
            foreach (var profile in _settings.Profiles) Profiles.Add(profile);
            _settings.ActiveProfileId = null;
            RebuildProfileOptions();
            foreach (var conversation in Conversations) ApplyProfileInfo(conversation);
        }
        RefreshGroups();
        OnPropertyChanged(nameof(CurrentVersionLabel));

        // Motor y modelo elegidos.
        if (model is not null) _pendingModel = model;
        if (connection is not null && Connections.FirstOrDefault(c => c.Id == connection.Id) is { } chosen)
        {
            if (chosen == SelectedConnection) _ = RefreshModelsAsync();
            else SelectedConnection = chosen;
        }
        else
        {
            _ = RefreshModelsAsync();
        }

        TryRun(() => _settingsService.Save(_settings));
    }

    // ───────────────────────── Copias de seguridad e importación ─────────────────────────

    private bool _restored;
    private string? _pendingRestore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDataStatus))]
    private string? _dataStatus;

    public bool HasDataStatus => !string.IsNullOrEmpty(DataStatus);

    public static string DataDirectory => AppPaths.DataDirectory;

    public static string SuggestedBackupName => $"Golem-{DateTime.Now:yyyy-MM-dd}.{BackupService.Extension}";

    /// <summary>Pide a la app que se reinicie (tras restaurar una copia).</summary>
    public event EventHandler? RestartRequested;

    /// <summary>Guarda todo en un archivo .zip.</summary>
    public async Task CreateBackupAsync(string path)
    {
        try
        {
            WriteEverything();
            await Task.Run(() => BackupService.Create(path));
            DataStatus = Loc.T("BackupCreated", Path.GetFileName(path));
        }
        catch (Exception ex)
        {
            DataStatus = Loc.T("BackupFailed", ex.Message);
        }
    }

    [ObservableProperty]
    private bool _isRestoreConfirmOpen;

    /// <summary>Comprueba el archivo y pide confirmación antes de restaurar.</summary>
    public void RequestRestore(string path)
    {
        if (IsBusy)
        {
            DataStatus = Loc.T("RestoreBusy");
            return;
        }
        if (!BackupService.IsBackup(path))
        {
            DataStatus = Loc.T("RestoreInvalid");
            return;
        }
        _pendingRestore = path;
        IsRestoreConfirmOpen = true;
    }

    [RelayCommand]
    private void CancelRestore()
    {
        IsRestoreConfirmOpen = false;
        _pendingRestore = null;
    }

    [RelayCommand]
    private void ConfirmRestore()
    {
        IsRestoreConfirmOpen = false;
        if (_pendingRestore is not { } path) return;

        try
        {
            WriteEverything(); // lo actual queda en la copia de seguridad previa
            BackupService.Restore(path);
            _restored = true;
            RestartRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            DataStatus = Loc.T("RestoreFailed", ex.Message);
        }
        _pendingRestore = null;
    }

    /// <summary>Importa conversaciones de ChatGPT u Open WebUI a un proyecto con el nombre del origen.</summary>
    public async Task ImportChatsAsync(string path)
    {
        try
        {
            var result = await Task.Run(() => ChatImporter.Import(path));
            if (result.Conversations.Count == 0)
            {
                DataStatus = Loc.T("ImportEmpty");
                return;
            }

            foreach (var conversation in result.Conversations)
            {
                TryRun(() => _store.Save(conversation));
                Conversations.Add(Track(new ConversationViewModel(conversation)));
            }

            ApplySearch(); // también reordena los grupos
            DataStatus = Loc.T("ImportDone", result.Conversations.Count, result.Source);
        }
        catch (Exception ex)
        {
            DataStatus = Loc.T("ImportFailed", ex.Message);
        }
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

/// <summary>Una opción del selector de tamaño de contexto.</summary>
public sealed record ContextOption(int Value, string Label)
{
    public override string ToString() => Value == 0 ? Loc.T("ContextAuto") : Label;
}
