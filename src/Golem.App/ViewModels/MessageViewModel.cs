using CommunityToolkit.Mvvm.ComponentModel;
using Golem.Core.Models;

namespace Golem.App.ViewModels;

/// <summary>Un mensaje tal y como se muestra en el chat.</summary>
public partial class MessageViewModel : ViewModelBase
{
    public MessageViewModel(ChatRole role, string content, DateTime? createdAt = null)
    {
        Role = role;
        _content = content;
        CreatedAt = createdAt ?? DateTime.Now;
    }

    public ChatRole Role { get; }
    public DateTime CreatedAt { get; }

    public bool IsUser => Role == ChatRole.User;
    public bool IsAssistant => Role == ChatRole.Assistant;
    public string RoleLabel => IsUser ? "TÚ" : "GOLEM";
    public string TimeLabel => CreatedAt.ToString("HH:mm");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowThinking))]
    private string _content;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowThinking))]
    private bool _isStreaming;

    [ObservableProperty]
    private bool _isError;

    /// <summary>Se muestra "pensando…" mientras el modelo aún no ha enviado nada.</summary>
    public bool ShowThinking => IsStreaming && string.IsNullOrEmpty(Content);

    public ChatMessage ToModel() => new(Role, Content) { CreatedAt = CreatedAt };
}
