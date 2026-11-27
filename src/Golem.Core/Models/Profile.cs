namespace Golem.Core.Models;

/// <summary>
/// Un perfil de Golem: un icono, un nombre y unas instrucciones propias
/// (por ejemplo "Programador" o "Traductor"), con un modelo preferido opcional.
/// </summary>
public sealed class Profile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Icon { get; set; } = "🪨";
    public string Name { get; set; } = string.Empty;

    /// <summary>Instrucciones del sistema que se envían al inicio de la conversación.</summary>
    public string Instructions { get; set; } = string.Empty;

    /// <summary>Modelo que se selecciona al empezar una conversación con este perfil (opcional).</summary>
    public string? PreferredModel { get; set; }
}
