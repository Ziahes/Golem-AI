namespace Golem.Core.Models;

/// <summary>Parámetros de generación que se envían al motor.</summary>
public sealed record GenerationOptions(double Temperature = 0.7);

/// <summary>Un modelo disponible en el motor.</summary>
public sealed record ModelInfo(string Id, long? SizeBytes = null);
