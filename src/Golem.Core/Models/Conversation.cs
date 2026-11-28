namespace Golem.Core.Models;

/// <summary>Una conversación guardada en disco.</summary>
public sealed class Conversation
{
    /// <summary>
    /// Título vacío = conversación sin título todavía; la interfaz muestra
    /// "Nueva conversación" / "New conversation" según el idioma.
    /// </summary>
    public const string DefaultTitle = "";

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = DefaultTitle;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    /// <summary>Conexión usada por última vez en esta conversación.</summary>
    public string? ConnectionId { get; set; }

    /// <summary>Modelo usado por última vez en esta conversación.</summary>
    public string? Model { get; set; }

    /// <summary>Perfil de la conversación (sus instrucciones se envían a la IA).</summary>
    public string? ProfileId { get; set; }

    /// <summary>Fijada arriba de la lista.</summary>
    public bool IsPinned { get; set; }

    /// <summary>Carpeta en la que está agrupada (null = sin carpeta).</summary>
    public string? Folder { get; set; }

    /// <summary>Carpeta del disco en la que la IA puede trabajar con archivos (null = sin acceso).</summary>
    public string? WorkspaceFolder { get; set; }

    /// <summary>La IA puede buscar en internet y leer páginas web en esta conversación.</summary>
    public bool WebAccess { get; set; }

    public List<ChatMessage> Messages { get; set; } = new();
}
