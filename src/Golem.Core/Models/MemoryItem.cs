namespace Golem.Core.Models;

/// <summary>Un dato que Golem recuerda del usuario entre conversaciones.</summary>
public sealed class MemoryItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
