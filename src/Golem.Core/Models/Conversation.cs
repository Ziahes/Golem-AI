namespace Golem.Core.Models;

/// <summary>Una conversación guardada en disco.</summary>
public sealed class Conversation
{
    public const string DefaultTitle = "Nueva conversación";

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = DefaultTitle;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    /// <summary>Conexión usada por última vez en esta conversación.</summary>
    public string? ConnectionId { get; set; }

    /// <summary>Modelo usado por última vez en esta conversación.</summary>
    public string? Model { get; set; }

    public List<ChatMessage> Messages { get; set; } = new();
}
