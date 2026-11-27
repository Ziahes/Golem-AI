using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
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

        foreach (var message in model.Messages)
            Messages.Add(new MessageViewModel(message.Role, message.Content, message.CreatedAt));

        Messages.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasMessages));
    }

    public string Id { get; }
    public DateTime CreatedAt { get; }
    public string? ConnectionId { get; set; }
    public string? Model { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDefaultTitle))]
    private string _title;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UpdatedLabel))]
    private DateTime _updatedAt;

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
        Messages = Messages
            .Where(m => !m.IsError && !string.IsNullOrEmpty(m.Content))
            .Select(m => m.ToModel())
            .ToList()
    };
}
