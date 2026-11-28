using System.IO.Compression;
using System.Text.Json;
using Golem.Core.Models;

namespace Golem.Core.Services;

/// <summary>Resultado de importar: las conversaciones y de dónde venían.</summary>
public sealed record ImportResult(string Source, IReadOnlyList<Conversation> Conversations);

/// <summary>
/// Importa conversaciones exportadas desde ChatGPT (conversations.json o el .zip de la exportación)
/// y desde Open WebUI ("Exportar todos los chats", un .json).
/// </summary>
public static class ChatImporter
{
    public const string ChatGpt = "ChatGPT";
    public const string OpenWebUi = "Open WebUI";

    public static ImportResult Import(string path)
    {
        var json = ReadJson(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Open WebUI a veces exporta un solo chat como objeto en vez de lista.
        var items = root.ValueKind == JsonValueKind.Array ? root.EnumerateArray().ToList() : new List<JsonElement> { root };
        if (items.Count == 0) return new ImportResult(string.Empty, []);

        if (items[0].TryGetProperty("mapping", out _))
            return new ImportResult(ChatGpt, items.Select(FromChatGpt).OfType<Conversation>().ToList());

        if (items[0].TryGetProperty("chat", out _) || items[0].TryGetProperty("history", out _))
            return new ImportResult(OpenWebUi, items.Select(FromOpenWebUi).OfType<Conversation>().ToList());

        throw new InvalidDataException("Unknown format.");
    }

    private static string ReadJson(string path)
    {
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return File.ReadAllText(path);

        // Exportación de ChatGPT: un .zip con conversations.json dentro.
        using var zip = ZipFile.OpenRead(path);
        var entry = zip.Entries.FirstOrDefault(e => e.Name.Equals("conversations.json", StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException("conversations.json not found in the zip.");
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    // ───────────────────────── ChatGPT ─────────────────────────

    private static Conversation? FromChatGpt(JsonElement item)
    {
        if (!item.TryGetProperty("mapping", out var mapping) || mapping.ValueKind != JsonValueKind.Object) return null;

        // La conversación es un árbol (por las ediciones): se sigue la rama visible desde current_node hacia arriba.
        var nodeId = Str(item, "current_node");
        var chain = new List<JsonElement>();
        var guard = 0;
        while (nodeId is not null && mapping.TryGetProperty(nodeId, out var node) && guard++ < 100_000)
        {
            chain.Add(node);
            nodeId = Str(node, "parent");
        }
        chain.Reverse();

        var messages = new List<ChatMessage>();
        foreach (var node in chain)
        {
            if (!node.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object) continue;
            var role = message.TryGetProperty("author", out var author) ? Str(author, "role") : null;
            if (role is not ("user" or "assistant")) continue;
            if (message.TryGetProperty("metadata", out var meta) && meta.ValueKind == JsonValueKind.Object
                && meta.TryGetProperty("is_visually_hidden_from_conversation", out var hidden) && hidden.ValueKind == JsonValueKind.True)
                continue;

            var text = ChatGptText(message);
            if (string.IsNullOrWhiteSpace(text)) continue;

            messages.Add(new ChatMessage(role == "user" ? ChatRole.User : ChatRole.Assistant, text.Trim())
            {
                CreatedAt = FromUnix(Num(message, "create_time")) ?? DateTime.Now
            });
        }

        return Build(Str(item, "title"), FromUnix(Num(item, "create_time")), FromUnix(Num(item, "update_time")), messages, ChatGpt);
    }

    private static string ChatGptText(JsonElement message)
    {
        if (!message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Object) return string.Empty;

        // Texto normal: "parts" es una lista de cadenas (las imágenes son objetos y se saltan).
        if (content.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array)
            return string.Join("\n\n", parts.EnumerateArray()
                .Where(p => p.ValueKind == JsonValueKind.String)
                .Select(p => p.GetString())
                .Where(p => !string.IsNullOrWhiteSpace(p)));

        // Código y otros tipos guardan el texto en "text".
        return Str(content, "text") ?? string.Empty;
    }

    // ───────────────────────── Open WebUI ─────────────────────────

    private static Conversation? FromOpenWebUi(JsonElement item)
    {
        var chat = item.TryGetProperty("chat", out var c) && c.ValueKind == JsonValueKind.Object ? c : item;
        var messages = new List<ChatMessage>();

        IEnumerable<JsonElement> source = [];
        if (chat.TryGetProperty("messages", out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0)
        {
            source = list.EnumerateArray();
        }
        else if (chat.TryGetProperty("history", out var history) && history.TryGetProperty("messages", out var map)
                 && map.ValueKind == JsonValueKind.Object)
        {
            // Árbol como en ChatGPT: desde currentId hacia arriba por parentId.
            var chain = new List<JsonElement>();
            var id = Str(history, "currentId");
            var guard = 0;
            while (id is not null && map.TryGetProperty(id, out var node) && guard++ < 100_000)
            {
                chain.Add(node);
                id = Str(node, "parentId");
            }
            chain.Reverse();
            source = chain;
        }

        foreach (var message in source)
        {
            var role = Str(message, "role");
            if (role is not ("user" or "assistant")) continue;
            var text = Str(message, "content");
            if (string.IsNullOrWhiteSpace(text)) continue;

            messages.Add(new ChatMessage(role == "user" ? ChatRole.User : ChatRole.Assistant, text.Trim())
            {
                CreatedAt = FromUnix(Num(message, "timestamp")) ?? DateTime.Now
            });
        }

        var title = Str(item, "title") ?? Str(chat, "title");
        return Build(title, FromUnix(Num(item, "created_at")), FromUnix(Num(item, "updated_at")), messages, OpenWebUi);
    }

    // ───────────────────────── Utilidades ─────────────────────────

    private static Conversation? Build(string? title, DateTime? created, DateTime? updated, List<ChatMessage> messages, string source)
    {
        if (messages.Count == 0) return null;
        return new Conversation
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = string.IsNullOrWhiteSpace(title) ? Conversation.DefaultTitle : title.Trim(),
            CreatedAt = created ?? messages[0].CreatedAt,
            UpdatedAt = updated ?? messages[^1].CreatedAt,
            Folder = source, // van a un proyecto con el nombre del origen
            Messages = messages
        };
    }

    private static string? Str(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static double? Num(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : null;

    /// <summary>Fechas Unix en segundos o milisegundos (Open WebUI usa a veces nanosegundos).</summary>
    private static DateTime? FromUnix(double? value)
    {
        if (value is not { } v || v <= 0) return null;
        while (v > 1e11) v /= 1000; // ms, µs o ns → s
        try
        {
            return DateTimeOffset.FromUnixTimeMilliseconds((long)(v * 1000)).LocalDateTime;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
