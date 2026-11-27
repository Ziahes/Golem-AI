using Golem.Core.Models;

namespace Golem.Core.Providers;

/// <summary>
/// Contrato común para todos los motores de IA. Para añadir un motor nuevo basta con
/// implementar esta interfaz y registrarlo en <see cref="ProviderFactory"/>.
/// </summary>
public interface IChatProvider
{
    /// <summary>Devuelve los modelos instalados/disponibles en el motor.</summary>
    Task<IReadOnlyList<ModelInfo>> ListModelsAsync(CancellationToken ct = default);

    /// <summary>Envía la conversación y devuelve la respuesta en trozos según se genera.</summary>
    IAsyncEnumerable<string> StreamChatAsync(
        string model,
        IReadOnlyList<ChatMessage> messages,
        GenerationOptions options,
        CancellationToken ct = default);
}
