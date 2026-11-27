namespace Golem.App.Localization;

/// <summary>
/// Textos de la interfaz en cada idioma. Para añadir un texto nuevo, añade la misma clave
/// en los dos diccionarios. / UI texts per language. To add a new text, add the same key
/// to both dictionaries.
/// </summary>
internal static class Strings
{
    public static readonly IReadOnlyDictionary<string, string> Es = new Dictionary<string, string>
    {
        // Barra lateral
        ["AppTagline"] = "Forjado en piedra",
        ["NewConversationButton"] = "+  Nueva conversación",
        ["UntitledConversation"] = "Nueva conversación",
        ["DeleteConversation"] = "Borrar conversación",
        ["Rename"] = "Renombrar",
        ["Duplicate"] = "Duplicar",
        ["Export"] = "Exportar a Markdown",
        ["ExportTitle"] = "Exportar conversación",
        ["ExportedFrom"] = "Exportado desde Golem · {0}",
        ["ExportYou"] = "Tú",
        ["ExportError"] = "No se pudo exportar: {0}",
        ["Delete"] = "Borrar",
        ["CopySuffix"] = " (copia)",
        ["ConfirmDeleteTitle"] = "¿Borrar esta conversación?",
        ["ConfirmDeleteText"] = "Se borrará «{0}» y no se podrá recuperar.",
        ["SearchWatermark"] = "Buscar conversaciones",
        ["EditMessage"] = "Editar mensaje",
        ["StatsFormat"] = "{0:0.0} tokens/s · {1:0.0} s",
        ["SettingsButton"] = "⚙  Ajustes",


        // Estado de la conexión
        ["StatusNotConnected"] = "Sin conexión",
        ["BadgeConnected"] = "Conectado",
        ["StatusNoConnection"] = "Ninguna conexión seleccionada",
        ["StatusConnecting"] = "Conectando con {0}…",
        ["StatusNoModels"] = "{0} · sin modelos instalados",
        ["StatusModels"] = "{0} · {1} modelo(s)",
        ["StatusFailed"] = "No se pudo conectar con {0}",
        ["StatusTimeout"] = "Tiempo de espera agotado ({0}). ¿Está el motor encendido?",
        ["SaveError"] = "Error al guardar: {0}",

        // Chat
        ["RoleUser"] = "TÚ",
        ["RoleAssistant"] = "GOLEM",
        ["Thinking"] = "Golem está pensando…",
        ["EmptyMotto"] = "Sólido. Local. Tuyo.",
        ["InputWatermark"] = "Habla con Golem",
        ["ChooseModel"] = "Elegir motor y modelo",
        ["PickerTitle"] = "MOTORES Y MODELOS",
        ["PickerLoading"] = "Buscando modelos…",
        ["PickerOffline"] = "No disponible. ¿Está encendido?",
        ["PickerNoModels"] = "Sin modelos instalados",
        ["Send"] = "Enviar",
        ["Copy"] = "Copiar",
        ["Copied"] = "Copiado",
        ["Regenerate"] = "Regenerar respuesta",
        ["Stop"] = "Detener",
        ["ReplyEmpty"] = "(El modelo no devolvió ninguna respuesta)",
        ["ReplyStopped"] = "(Detenido)",
        ["ReplyError"] = "⚠ No se pudo obtener respuesta de {0}.\n{1}",

        // Ajustes
        ["SettingsTitle"] = "Ajustes",
        ["TabGeneral"] = "General",
        ["TabConnections"] = "Conexiones",
        ["TabBehavior"] = "Comportamiento",
        ["Cancel"] = "Cancelar",
        ["Save"] = "Guardar",
        ["SectionLanguage"] = "IDIOMA",
        ["LanguageHelp"] = "Idioma de la interfaz de Golem.",
        ["ConnectionsHelp"] = "Golem puede hablar con Ollama y con cualquier motor compatible con la API de OpenAI (LM Studio, llama.cpp, LocalAI, vLLM, KoboldCpp, Jan…).",
        ["NameWatermark"] = "Nombre",
        ["UrlWatermark"] = "URL del servidor",
        ["ApiKeyWatermark"] = "Clave API (opcional)",
        ["RemoveConnection"] = "Quitar conexión",
        ["AddConnection"] = "+  Añadir conexión",
        ["NewConnectionName"] = "Nueva conexión",
        ["UnnamedConnection"] = "Sin nombre",
        ["UrlHintOllama"] = "Ejemplo: http://localhost:11434",
        ["UrlHintOpenAi"] = "Incluye /v1 — LM Studio: http://localhost:1234/v1 · llama.cpp: http://localhost:8080/v1",
        ["SystemPromptLabel"] = "Instrucciones del sistema (se envían al inicio de cada conversación)",
        ["Temperature"] = "Temperatura",
        ["TemperatureHelp"] = "Baja = respuestas más precisas y repetibles · Alta = más creativas.",
        ["ProviderOllama"] = "Ollama",
        ["ProviderOpenAi"] = "Compatible con OpenAI"
    };

    public static readonly IReadOnlyDictionary<string, string> En = new Dictionary<string, string>
    {
        // Sidebar
        ["AppTagline"] = "Forged in stone",
        ["NewConversationButton"] = "+  New conversation",
        ["UntitledConversation"] = "New conversation",
        ["DeleteConversation"] = "Delete conversation",
        ["Rename"] = "Rename",
        ["Duplicate"] = "Duplicate",
        ["Export"] = "Export to Markdown",
        ["ExportTitle"] = "Export conversation",
        ["ExportedFrom"] = "Exported from Golem · {0}",
        ["ExportYou"] = "You",
        ["ExportError"] = "Could not export: {0}",
        ["Delete"] = "Delete",
        ["CopySuffix"] = " (copy)",
        ["ConfirmDeleteTitle"] = "Delete this conversation?",
        ["ConfirmDeleteText"] = "“{0}” will be deleted and cannot be recovered.",
        ["SearchWatermark"] = "Search conversations",
        ["EditMessage"] = "Edit message",
        ["StatsFormat"] = "{0:0.0} tokens/s · {1:0.0} s",
        ["SettingsButton"] = "⚙  Settings",


        // Connection status
        ["StatusNotConnected"] = "Not connected",
        ["BadgeConnected"] = "Connected",
        ["StatusNoConnection"] = "No connection selected",
        ["StatusConnecting"] = "Connecting to {0}…",
        ["StatusNoModels"] = "{0} · no models installed",
        ["StatusModels"] = "{0} · {1} model(s)",
        ["StatusFailed"] = "Could not connect to {0}",
        ["StatusTimeout"] = "Timed out ({0}). Is the engine running?",
        ["SaveError"] = "Error while saving: {0}",

        // Chat
        ["RoleUser"] = "YOU",
        ["RoleAssistant"] = "GOLEM",
        ["Thinking"] = "Golem is thinking…",
        ["EmptyMotto"] = "Solid. Local. Yours.",
        ["InputWatermark"] = "Talk to Golem",
        ["ChooseModel"] = "Choose engine and model",
        ["PickerTitle"] = "ENGINES AND MODELS",
        ["PickerLoading"] = "Looking for models…",
        ["PickerOffline"] = "Unavailable. Is it running?",
        ["PickerNoModels"] = "No models installed",
        ["Send"] = "Send",
        ["Copy"] = "Copy",
        ["Copied"] = "Copied",
        ["Regenerate"] = "Regenerate response",
        ["Stop"] = "Stop",
        ["ReplyEmpty"] = "(The model returned no response)",
        ["ReplyStopped"] = "(Stopped)",
        ["ReplyError"] = "⚠ Could not get a response from {0}.\n{1}",

        // Settings
        ["SettingsTitle"] = "Settings",
        ["TabGeneral"] = "General",
        ["TabConnections"] = "Connections",
        ["TabBehavior"] = "Behavior",
        ["Cancel"] = "Cancel",
        ["Save"] = "Save",
        ["SectionLanguage"] = "LANGUAGE",
        ["LanguageHelp"] = "Language of the Golem interface.",
        ["ConnectionsHelp"] = "Golem can talk to Ollama and to any engine with an OpenAI-compatible API (LM Studio, llama.cpp, LocalAI, vLLM, KoboldCpp, Jan…).",
        ["NameWatermark"] = "Name",
        ["UrlWatermark"] = "Server URL",
        ["ApiKeyWatermark"] = "API key (optional)",
        ["RemoveConnection"] = "Remove connection",
        ["AddConnection"] = "+  Add connection",
        ["NewConnectionName"] = "New connection",
        ["UnnamedConnection"] = "Unnamed",
        ["UrlHintOllama"] = "Example: http://localhost:11434",
        ["UrlHintOpenAi"] = "Include /v1 — LM Studio: http://localhost:1234/v1 · llama.cpp: http://localhost:8080/v1",
        ["SystemPromptLabel"] = "System instructions (sent at the start of every conversation)",
        ["Temperature"] = "Temperature",
        ["TemperatureHelp"] = "Low = more precise, repeatable answers · High = more creative.",
        ["ProviderOllama"] = "Ollama",
        ["ProviderOpenAi"] = "OpenAI-compatible"
    };
}
