namespace Golem.Core.Models;

/// <summary>Quién ha escrito un mensaje dentro de una conversación.</summary>
public enum ChatRole
{
    System,
    User,
    Assistant,
    /// <summary>Resultado de una herramienta que pidió la IA (por ejemplo, leer un archivo).</summary>
    Tool
}

public static class ChatRoleExtensions
{
    /// <summary>Nombre del rol tal y como lo esperan las APIs (Ollama y OpenAI).</summary>
    public static string ToApiString(this ChatRole role) => role switch
    {
        ChatRole.System => "system",
        ChatRole.User => "user",
        ChatRole.Assistant => "assistant",
        ChatRole.Tool => "tool",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
    };
}
