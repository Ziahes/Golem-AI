namespace Golem.Core.Models;

/// <summary>Ajustes globales de la aplicación (se guardan en settings.json).</summary>
public sealed class AppSettings
{
    public List<ConnectionProfile> Connections { get; set; } = new();
    public string? ActiveConnectionId { get; set; }
    public string? LastModel { get; set; }
    public string SystemPrompt { get; set; } = "Eres Golem, un asistente útil, directo y fiable. Responde en el idioma del usuario.";
    public double Temperature { get; set; } = 0.7;

    /// <summary>Idioma de la interfaz ("es" o "en"). Si es null se usa el del sistema.</summary>
    public string? Language { get; set; }

    /// <summary>Perfiles disponibles (Golem, Programador, Traductor...).</summary>
    public List<Profile> Profiles { get; set; } = new();

    /// <summary>Perfil con el que se crean las conversaciones nuevas.</summary>
    public string? ActiveProfileId { get; set; }

    public static AppSettings CreateDefault()
    {
        var settings = new AppSettings();
        settings.EnsureDefaults();
        return settings;
    }

    /// <summary>Si no hay conexiones, añade las más habituales.</summary>
    public void EnsureDefaults()
    {
        if (Connections.Count > 0) return;

        Connections.Add(new ConnectionProfile
        {
            Name = "Ollama",
            Kind = ProviderKind.Ollama,
            BaseUrl = "http://localhost:11434"
        });
        Connections.Add(new ConnectionProfile
        {
            Name = "LM Studio",
            Kind = ProviderKind.OpenAiCompatible,
            BaseUrl = "http://localhost:1234/v1"
        });
        Connections.Add(new ConnectionProfile
        {
            Name = "llama.cpp",
            Kind = ProviderKind.OpenAiCompatible,
            BaseUrl = "http://localhost:8080/v1"
        });

        ActiveConnectionId ??= Connections[0].Id;
    }
}
