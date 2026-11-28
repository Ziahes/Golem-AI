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

    /// <summary>Tamaño de contexto en tokens (0 = el predeterminado del motor).</summary>
    public int ContextSize { get; set; } = 8192;

    /// <summary>Compactar automáticamente al llegar a cierto porcentaje del contexto.</summary>
    public bool AutoCompact { get; set; } = true;

    /// <summary>Porcentaje del contexto a partir del cual se compacta automáticamente.</summary>
    public int AutoCompactPercent { get; set; } = 80;

    /// <summary>Al cerrar la ventana, Golem sigue en la bandeja del sistema.</summary>
    public bool KeepInTray { get; set; } = true;

    /// <summary>Atajo global Ctrl+Alt+G para la pregunta rápida.</summary>
    public bool QuickAskHotkey { get; set; } = true;

    /// <summary>Avisar cuando termina una respuesta y Golem no está en primer plano.</summary>
    public bool NotifyOnReply { get; set; } = true;

    /// <summary>Grupos de la barra lateral que el usuario ha plegado ("pinned", "recent" o "folder:Nombre").</summary>
    public List<string> CollapsedGroups { get; set; } = new();

    /// <summary>Pedir permiso antes de que la IA cree, modifique, mueva o borre archivos.</summary>
    public bool ConfirmFileChanges { get; set; } = true;

    /// <summary>Tema de colores: granite, obsidian, marble, moss o glacier.</summary>
    public string Theme { get; set; } = "granite";

    /// <summary>Ajustes de cada proyecto (los grupos de la barra lateral), por nombre.</summary>
    public List<ProjectSettings> Projects { get; set; } = new();

    /// <summary>La IA puede recordar datos del usuario entre conversaciones.</summary>
    public bool MemoryEnabled { get; set; } = true;

    /// <summary>Ya se ha mostrado (o saltado) la pantalla de bienvenida.</summary>
    public bool OnboardingDone { get; set; }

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
