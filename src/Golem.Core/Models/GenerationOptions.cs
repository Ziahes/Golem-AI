namespace Golem.Core.Models;

/// <summary>
/// Parámetros de generación que se envían al motor.
/// <paramref name="ContextSize"/>: tamaño de contexto en tokens (0 = el predeterminado del motor).
/// </summary>
public sealed record GenerationOptions(
    double Temperature = 0.7,
    int ContextSize = 0,
    IReadOnlyList<ToolDefinition>? Tools = null);

/// <summary>
/// Datos de rendimiento que el motor devuelve al terminar una respuesta (si los da).
/// El proveedor los rellena durante la generación.
/// </summary>
public sealed class GenerationStats
{
    /// <summary>Tokens generados en la respuesta.</summary>
    public int? CompletionTokens { get; set; }

    /// <summary>Tokens que ocupaba la conversación enviada (instrucciones + historial).</summary>
    public int? PromptTokens { get; set; }

    /// <summary>Tiempo que el motor dedicó a generar (sin contar la carga del modelo).</summary>
    public TimeSpan? GenerationTime { get; set; }

    /// <summary>Herramientas que la IA ha pedido usar en esta respuesta.</summary>
    public List<ToolCall> ToolCalls { get; } = new();

    /// <summary>El modelo no admite herramientas y se respondió sin ellas.</summary>
    public bool ToolsUnsupported { get; set; }
}

/// <summary>Un modelo disponible en el motor.</summary>
public sealed record ModelInfo(string Id, long? SizeBytes = null);
