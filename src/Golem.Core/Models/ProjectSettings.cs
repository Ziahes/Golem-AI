namespace Golem.Core.Models;

/// <summary>
/// Ajustes de un proyecto. Todas sus conversaciones los heredan: las instrucciones se suman a las
/// del perfil, y la carpeta de trabajo y la búsqueda web se usan si la conversación no tiene las suyas.
/// </summary>
public sealed class ProjectSettings
{
    public string Name { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string? PreferredModel { get; set; }
    public string? WorkspaceFolder { get; set; }
    public bool WebAccess { get; set; }
}
