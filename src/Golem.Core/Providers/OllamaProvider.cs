using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Golem.Core.Models;

namespace Golem.Core.Providers;

/// <summary>Proveedor para la API nativa de Ollama.</summary>
public sealed class OllamaProvider : IChatProvider
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;

    public OllamaProvider(HttpClient http, string baseUrl)
    {
        _http = http;
        _baseUrl = baseUrl.Trim().TrimEnd('/');
    }

    public async Task<IReadOnlyList<ModelInfo>> ListModelsAsync(CancellationToken ct = default)
    {
        using var response = await _http.GetAsync($"{_baseUrl}/api/tags", ct);
        await response.EnsureSuccessWithDetailsAsync(ct);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        var result = new List<ModelInfo>();
        if (doc.RootElement.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array)
        {
            foreach (var model in models.EnumerateArray())
            {
                var name = model.GetStringOrNull("name") ?? model.GetStringOrNull("model");
                if (string.IsNullOrWhiteSpace(name)) continue;
                result.Add(new ModelInfo(name, model.GetInt64OrNull("size")));
            }
        }

        return result.OrderBy(m => m.Id, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        string model,
        IReadOnlyList<ChatMessage> messages,
        GenerationOptions options,
        GenerationStats? stats = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["stream"] = true,
            ["messages"] = messages.Select(ToOllamaMessage).ToArray(),
            ["options"] = BuildOptions(options)
        };
        if (options.Tools is { Count: > 0 } tools)
            payload["tools"] = HttpHelpers.ToApiTools(tools);

        HttpResponseMessage response;
        try
        {
            response = await SendAsync(payload, ct);
        }
        catch (HttpRequestException ex) when (payload.ContainsKey("tools") && HttpHelpers.IsToolsUnsupported(ex))
        {
            // El modelo no sabe usar herramientas: se responde sin ellas.
            payload.Remove("tools");
            if (stats is not null) stats.ToolsUnsupported = true;
            response = await SendAsync(payload, ct);
        }
        using var _ = response;

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        // Ollama envía una línea JSON por cada trozo (NDJSON).
        // El razonamiento puede llegar aparte ("thinking"): se envuelve en <think>…</think>
        // para que la interfaz lo trate igual que cuando el modelo lo escribe en el texto.
        var thinking = false;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            var (chunk, thought, done) = ParseLine(line, stats);
            if (!string.IsNullOrEmpty(thought))
            {
                yield return thinking ? thought : "<think>" + thought;
                thinking = true;
            }
            if (!string.IsNullOrEmpty(chunk))
            {
                yield return thinking ? "</think>\n\n" + chunk : chunk;
                thinking = false;
            }
            if (done) break;
        }
        if (thinking) yield return "</think>\n\n";
    }

    private async Task<HttpResponseMessage> SendAsync(Dictionary<string, object?> payload, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/chat")
        {
            Content = HttpHelpers.JsonBody(payload)
        };

        var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        try
        {
            await response.EnsureSuccessWithDetailsAsync(ct);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static Dictionary<string, object?> BuildOptions(GenerationOptions options)
    {
        var result = new Dictionary<string, object?> { ["temperature"] = options.Temperature };
        if (options.ContextSize > 0) result["num_ctx"] = options.ContextSize;
        return result;
    }

    private static Dictionary<string, object> ToOllamaMessage(ChatMessage message)
    {
        var result = new Dictionary<string, object>
        {
            ["role"] = message.Role.ToApiString(),
            ["content"] = message.Content
        };

        var images = message.Attachments?.Where(a => a.IsImage).Select(a => a.ImageBase64!).ToArray();
        if (images is { Length: > 0 }) result["images"] = images;

        if (message.ToolCalls is { Count: > 0 } calls)
            result["tool_calls"] = calls.Select(c => new Dictionary<string, object>
            {
                ["function"] = new Dictionary<string, object>
                {
                    ["name"] = c.Name,
                    ["arguments"] = HttpHelpers.ParseArguments(c.Arguments)
                }
            }).ToArray();

        if (message.Role == ChatRole.Tool && message.ToolName is not null)
            result["tool_name"] = message.ToolName;

        return result;
    }

    private static (string? Chunk, string? Thinking, bool Done) ParseLine(string line, GenerationStats? stats)
    {
        using var doc = JsonDocument.Parse(line);
        var root = doc.RootElement;

        var error = HttpHelpers.ExtractError(root);
        if (error is not null) throw new InvalidOperationException(error);

        string? chunk = null, thinking = null;
        if (root.TryGetProperty("message", out var message))
        {
            chunk = message.GetStringOrNull("content");
            thinking = message.GetStringOrNull("thinking");

            // Herramientas que pide el modelo (los argumentos llegan como objeto JSON).
            if (stats is not null
                && message.TryGetProperty("tool_calls", out var calls)
                && calls.ValueKind == JsonValueKind.Array)
            {
                foreach (var call in calls.EnumerateArray())
                {
                    if (!call.TryGetProperty("function", out var function)) continue;
                    var name = function.GetStringOrNull("name");
                    if (string.IsNullOrEmpty(name)) continue;

                    var arguments = function.TryGetProperty("arguments", out var args)
                        ? args.ValueKind == JsonValueKind.String ? args.GetString() ?? "{}" : args.GetRawText()
                        : "{}";
                    stats.ToolCalls.Add(new ToolCall
                    {
                        Id = call.GetStringOrNull("id") ?? HttpHelpers.NewToolCallId(),
                        Name = name,
                        Arguments = arguments
                    });
                }
            }
        }

        var done = root.TryGetProperty("done", out var d) && d.ValueKind == JsonValueKind.True;

        // El último trozo de Ollama trae los tokens generados y el tiempo (en nanosegundos).
        if (done && stats is not null)
        {
            if (root.GetInt64OrNull("prompt_eval_count") is { } promptTokens)
                stats.PromptTokens = (int)promptTokens;
            if (root.GetInt64OrNull("eval_count") is { } tokens)
                stats.CompletionTokens = (int)tokens;
            if (root.GetInt64OrNull("eval_duration") is { } nanoseconds and > 0)
                stats.GenerationTime = TimeSpan.FromTicks(nanoseconds / 100);
        }

        return (chunk, thinking, done);
    }
}
