using System.Text.Json.Serialization;

namespace Golem.Core.Models;

/// <summary>
/// Un archivo adjunto a un mensaje. Los archivos de texto guardan su contenido en
/// <see cref="Content"/>; las imágenes, sus bytes en Base64 en <see cref="ImageBase64"/>.
/// </summary>
public sealed class Attachment
{
    public string Name { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;

    /// <summary>El archivo era demasiado grande y solo se envía una parte.</summary>
    public bool Truncated { get; set; }

    /// <summary>Imagen codificada en Base64 (solo si el adjunto es una imagen).</summary>
    public string? ImageBase64 { get; set; }

    /// <summary>Tipo de imagen, por ejemplo "image/png".</summary>
    public string? MimeType { get; set; }

    [JsonIgnore]
    public bool IsImage => !string.IsNullOrEmpty(ImageBase64);

    [JsonIgnore]
    public bool IsFile => !IsImage;
}
