namespace Golem.Core.Models;

/// <summary>Un mensaje de la conversación.</summary>
public sealed class ChatMessage
{
    public ChatRole Role { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>Velocidad de la respuesta (solo respuestas de la IA).</summary>
    public double? TokensPerSecond { get; set; }

    /// <summary>Duración total de la respuesta en segundos (solo respuestas de la IA).</summary>
    public double? DurationSeconds { get; set; }

    /// <summary>Archivos adjuntos al mensaje (su texto se envía a la IA junto al mensaje).</summary>
    public List<Attachment>? Attachments { get; set; }

    /// <summary>Contexto total usado al generar esta respuesta (entrada + salida), si el motor lo indicó.</summary>
    public int? ContextTokens { get; set; }

    /// <summary>
    /// Es un resumen creado al compactar: sustituye a los mensajes anteriores
    /// cuando se envía la conversación a la IA.
    /// </summary>
    public bool IsSummary { get; set; }

    public ChatMessage()
    {
    }

    public ChatMessage(ChatRole role, string content)
    {
        Role = role;
        Content = content;
    }
}
