namespace Golem.Core.Models;

/// <summary>Un archivo adjunto a un mensaje: su nombre y el texto extraído.</summary>
public sealed class Attachment
{
    public string Name { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;

    /// <summary>El archivo era demasiado grande y solo se envía una parte.</summary>
    public bool Truncated { get; set; }
}
