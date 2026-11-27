namespace Golem.Core.Models;

/// <summary>Quién ha escrito un mensaje dentro de una conversación.</summary>
public enum ChatRole
{
    System,
    User,
    Assistant
}

public static class ChatRoleExtensions
{
    /// <summary>Nombre del rol tal y como lo esperan las APIs (Ollama y OpenAI).</summary>
    public static string ToApiString(this ChatRole role) => role switch
    {
        ChatRole.System => "system",
        ChatRole.User => "user",
        ChatRole.Assistant => "assistant",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
    };
}
