namespace Golem.Core.Models;

/// <summary>Tipo de motor al que se conecta Golem.</summary>
public enum ProviderKind
{
    /// <summary>API nativa de Ollama (/api/tags, /api/chat).</summary>
    Ollama,

    /// <summary>
    /// Cualquier servidor con API compatible con OpenAI (/v1/models, /v1/chat/completions):
    /// LM Studio, llama.cpp server, LocalAI, vLLM, KoboldCpp, Jan, text-generation-webui...
    /// </summary>
    OpenAiCompatible
}

/// <summary>Una conexión configurada por el usuario hacia un motor de IA.</summary>
public sealed class ConnectionProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "New connection";
    public ProviderKind Kind { get; set; } = ProviderKind.Ollama;

    /// <summary>
    /// URL base. Ollama: http://localhost:11434 — Compatibles con OpenAI: incluye /v1,
    /// por ejemplo http://localhost:1234/v1
    /// </summary>
    public string BaseUrl { get; set; } = "http://localhost:11434";

    /// <summary>Clave opcional (algunos servidores la piden).</summary>
    public string? ApiKey { get; set; }

    public override string ToString() => Name;
}
