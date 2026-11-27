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

        foreach (var message in model.Messages)
            Messages.Add(new MessageViewModel(message));

        Messages.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasMessages));
            UpdateLastAssistant();
        };
        UpdateLastAssistant();
    }

    /// <summary>Marca cuál es la última respuesta, que es la única que se puede regenerar.</summary>
    private void UpdateLastAssistant()
    {
        var last = Messages.Count > 0 ? Messages[^1] : null;
        foreach (var message in Messages)
            message.IsLastAssistant = message == last && message.IsAssistant;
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
        Messages = Messages
            .Where(m => !m.IsError && !string.IsNullOrEmpty(m.Content))
            .Select(m => m.ToModel())
            .ToList()
    };
}
