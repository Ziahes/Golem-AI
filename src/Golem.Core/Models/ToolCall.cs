namespace Golem.Core.Models;

/// <summary>Una herramienta que la IA pide usar, con sus argumentos en JSON.</summary>
public sealed class ToolCall
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Arguments { get; set; } = "{}";
}

/// <summary>Una herramienta que se ofrece a la IA. <see cref="Parameters"/> es un esquema JSON.</summary>
public sealed record ToolDefinition(string Name, string Description, object Parameters);
