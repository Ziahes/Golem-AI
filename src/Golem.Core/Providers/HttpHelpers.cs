using System.Text;
using System.Text.Json;

namespace Golem.Core.Providers;

internal static class HttpHelpers
{
    public static StringContent JsonBody(object payload) =>
        new(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

    /// <summary>Como EnsureSuccessStatusCode, pero incluye el mensaje de error del servidor.</summary>
    public static async Task EnsureSuccessWithDetailsAsync(this HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        string body;
        try
        {
            body = await response.Content.ReadAsStringAsync(ct);
        }
        catch
        {
            body = string.Empty;
        }

        var detail = ExtractError(body) ?? body;
        if (detail.Length > 400) detail = detail[..400] + "…";

        throw new HttpRequestException(
            $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}. {detail}".Trim(),
            null,
            response.StatusCode);
    }

    /// <summary>Intenta sacar el texto de error de respuestas tipo {"error": "..."} o {"error": {"message": "..."}}.</summary>
    public static string? ExtractError(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return ExtractError(doc.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string? ExtractError(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("error", out var error))
            return null;

        return error.ValueKind switch
        {
            JsonValueKind.String => error.GetString(),
            JsonValueKind.Object when error.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String
                => msg.GetString(),
            _ => error.ToString()
        };
    }

    /// <summary>Herramientas en el formato que esperan Ollama y OpenAI.</summary>
    public static object[] ToApiTools(IEnumerable<Golem.Core.Models.ToolDefinition> tools) => tools
        .Select(t => (object)new Dictionary<string, object>
        {
            ["type"] = "function",
            ["function"] = new Dictionary<string, object>
            {
                ["name"] = t.Name,
                ["description"] = t.Description,
                ["parameters"] = t.Parameters
            }
        })
        .ToArray();

    /// <summary>¿El error indica que el modelo no admite herramientas?</summary>
    public static bool IsToolsUnsupported(HttpRequestException ex) =>
        ex.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.UnprocessableEntity
            or System.Net.HttpStatusCode.InternalServerError
        && ex.Message.Contains("tool", StringComparison.OrdinalIgnoreCase);

    /// <summary>Convierte el JSON de argumentos en un objeto que se serializa tal cual.</summary>
    public static JsonElement ParseArguments(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var empty = JsonDocument.Parse("{}");
            return empty.RootElement.Clone();
        }
    }

    public static string NewToolCallId() => "call_" + Guid.NewGuid().ToString("N")[..12];

    public static string? GetStringOrNull(this JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public static long? GetInt64OrNull(this JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out var number)
            ? number
            : null;
}
