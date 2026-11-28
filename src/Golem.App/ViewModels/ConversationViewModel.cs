using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.Core.Models;

namespace Golem.App.ViewModels;

/// <summary>Una conversación de la barra lateral con sus mensajes.</summary>
public partial class ConversationViewModel : ViewModelBase
{
    public ConversationViewModel(Conversation model)
    {
        Id = model.Id;
        CreatedAt = model.CreatedAt;
        _updatedAt = model.UpdatedAt;
        _title = model.Title;
        ConnectionId = model.ConnectionId;
        Model = model.Model;
        ProfileId = model.ProfileId;
        _isPinned = model.IsPinned;
        _folder = model.Folder;
        _workspaceFolder = model.WorkspaceFolder;
        _webAccess = model.WebAccess;

        foreach (var message in model.Messages)
        {
            var item = new MessageViewModel(message);
            item.VersionChanged += m => MessageVersionChanged?.Invoke(this);
            Messages.Add(item);
        }

        Messages.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null)
                foreach (MessageViewModel item in e.NewItems)
                    item.VersionChanged += m => MessageVersionChanged?.Invoke(this);

            OnPropertyChanged(nameof(HasMessages));
            UpdateLastAssistant();
        };
        UpdateLastAssistant();
    }

    /// <summary>Marca cuál es la última respuesta, que es la única que se puede regenerar.</summary>
    private void UpdateLastAssistant()
    {
        var last = Messages.Count > 0 ? Messages[^1] : null;
        var lastSummary = LastSummaryIndex;
        for (var i = 0; i < Messages.Count; i++)
        {
            var message = Messages[i];
            message.IsLastAssistant = message == last && message.IsAssistant;
            message.IsCompacted = i < lastSummary;
        }
    }

    /// <summary>Posición del último resumen (-1 si la conversación no se ha compactado).</summary>
    public int LastSummaryIndex
    {
        get
        {
            for (var i = Messages.Count - 1; i >= 0; i--)
                if (Messages[i].IsSummary) return i;
            return -1;
        }
    }

    public string Id { get; }
    public DateTime CreatedAt { get; }
    public string? ConnectionId { get; set; }
    public string? Model { get; set; }
    public string? ProfileId { get; set; }

    /// <summary>Icono y nombre del perfil (los rellena el ViewModel principal).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileLabel))]
    private string _profileIcon = "🪨";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileLabel))]
    private string _profileName = "Golem";

    public string ProfileLabel => $"{ProfileIcon}  {ProfileName}";

    /// <summary>Fijada arriba de la lista.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GroupKey))]
    [NotifyPropertyChangedFor(nameof(IsProjectGroup))]
    private bool _isPinned;

    /// <summary>Carpeta de la conversación (null = sin carpeta).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFolder))]
    [NotifyPropertyChangedFor(nameof(GroupKey))]
    [NotifyPropertyChangedFor(nameof(IsProjectGroup))]
    private string? _folder;

    public bool HasFolder => !string.IsNullOrEmpty(Folder);

    /// <summary>Carpeta del disco en la que la IA puede trabajar con archivos.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWorkspace))]
    [NotifyPropertyChangedFor(nameof(WorkspaceName))]
    private string? _workspaceFolder;

    public bool HasWorkspace => !string.IsNullOrEmpty(WorkspaceFolder);

    /// <summary>Búsqueda web activada en esta conversación.</summary>
    [ObservableProperty]
    private bool _webAccess;

    public string WorkspaceName => HasWorkspace
        ? Path.GetFileName(WorkspaceFolder!.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : WorkspaceFolder!
        : string.Empty;

    /// <summary>Clave del grupo en la barra lateral.</summary>
    public string GroupKey => IsPinned ? "pinned" : HasFolder ? "folder:" + Folder : "recent";

    // ── Cabecera de grupo: la muestra el primer elemento visible de cada grupo ──

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListItemVisible))]
    private bool _showGroupHeader;

    [ObservableProperty]
    private string _groupTitle = string.Empty;

    [ObservableProperty]
    private string _groupIcon = string.Empty;

    [ObservableProperty]
    private int _groupCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GroupChevron))]
    private bool _isGroupCollapsed;

    /// <summary>La fila de la conversación (no la cabecera) se ve.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListItemVisible))]
    private bool _showRow = true;

    public string GroupChevron => IsGroupCollapsed ? "▸" : "▾";

    public bool IsListItemVisible => ShowGroupHeader || ShowRow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDefaultTitle))]
    private string _title;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UpdatedLabel))]
    private DateTime _updatedAt;

    /// <summary>El título se está editando en la lista (clic derecho → Renombrar).</summary>
    [ObservableProperty]
    private bool _isRenaming;

    /// <summary>Texto que se está escribiendo mientras se renombra.</summary>
    [ObservableProperty]
    private string _editTitle = string.Empty;

    [RelayCommand]
    private void StartRename()
    {
        EditTitle = Title;
        IsRenaming = true;
    }

    /// <summary>Coincide con el texto del buscador (si está vacío, se muestran todas).</summary>
    [ObservableProperty]
    private bool _matchesSearch = true;

    // El menú contextual vive en una ventana emergente y no ve la ventana principal,
    // así que estas acciones se avisan con eventos que escucha el ViewModel principal.
    public event Action<ConversationViewModel>? DuplicateRequested;
    public event Action<ConversationViewModel>? ExportRequested;
    public event Action<ConversationViewModel>? DeleteRequested;
    public event Action<ConversationViewModel>? PinToggled;

    /// <summary>Se ha cambiado de versión en una respuesta (hay que guardar).</summary>
    public event Action<ConversationViewModel>? MessageVersionChanged;
    public event Action<ConversationViewModel>? MoveToFolderRequested;

    public event Action<ConversationViewModel>? NewInProjectRequested;
    public event Action<ConversationViewModel>? EditProjectRequested;

    /// <summary>La cabecera de este grupo es un proyecto (y no Fijadas o Recientes).</summary>
    public bool IsProjectGroup => GroupKey.StartsWith("folder:", StringComparison.Ordinal);

    [RelayCommand]
    private void NewInProject() => NewInProjectRequested?.Invoke(this);

    [RelayCommand]
    private void EditProject() => EditProjectRequested?.Invoke(this);

    [RelayCommand]
    private void TogglePin() => PinToggled?.Invoke(this);

    [RelayCommand]
    private void MoveToFolder() => MoveToFolderRequested?.Invoke(this);

    [RelayCommand]
    private void Duplicate() => DuplicateRequested?.Invoke(this);

    [RelayCommand]
    private void Export() => ExportRequested?.Invoke(this);

    [RelayCommand]
    private void Delete() => DeleteRequested?.Invoke(this);

    /// <summary>¿Coincide el título o algún mensaje con el texto buscado?</summary>
    public bool Matches(string query, string untitledName) =>
        (HasDefaultTitle ? untitledName : Title).Contains(query, StringComparison.CurrentCultureIgnoreCase)
        || Messages.Any(m => m.Content.Contains(query, StringComparison.CurrentCultureIgnoreCase));

    public ObservableCollection<MessageViewModel> Messages { get; } = new();

    public bool HasMessages => Messages.Count > 0;

    public bool HasDefaultTitle => string.IsNullOrWhiteSpace(Title);

    public string UpdatedLabel => UpdatedAt.Date == DateTime.Today
        ? UpdatedAt.ToString("HH:mm")
        : UpdatedAt.ToString("dd/MM/yyyy");

    public static ConversationViewModel CreateNew() => new(new Conversation());

    public Conversation ToModel() => new()
    {
        Id = Id,
        Title = Title,
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt,
        ConnectionId = ConnectionId,
        Model = Model,
        ProfileId = ProfileId,
        IsPinned = IsPinned,
        Folder = Folder,
        WorkspaceFolder = WorkspaceFolder,
        WebAccess = WebAccess,
        Messages = Messages
            .Where(m => !m.IsError && (!string.IsNullOrEmpty(m.Content) || m.HasAttachments || m.HasToolCalls))
            .Select(m => m.ToModel())
            .ToList()
    };
}
