using Golem.Core.Models;

namespace Golem.Core.Providers;

/// <summary>Crea el proveedor adecuado para cada conexión.</summary>
public static class ProviderFactory
{
    public static IChatProvider Create(ConnectionProfile profile, HttpClient http) => profile.Kind switch
    {
        ProviderKind.Ollama => new OllamaProvider(http, profile.BaseUrl),
        ProviderKind.OpenAiCompatible => new OpenAiCompatibleProvider(http, profile.BaseUrl, profile.ApiKey),
        _ => throw new NotSupportedException($"Tipo de motor no soportado: {profile.Kind}")
    };
}
