namespace Golem.Core.Models;

/// <summary>Una de las respuestas generadas para el mismo mensaje (al regenerar).</summary>
public sealed class MessageVersion
{
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public double? TokensPerSecond { get; set; }
    public double? DurationSeconds { get; set; }
    public int? ContextTokens { get; set; }
    public double? ThinkingSeconds { get; set; }
}
