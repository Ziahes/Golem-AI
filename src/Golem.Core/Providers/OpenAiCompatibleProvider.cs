using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Golem.Core.Models;

namespace Golem.Core.Providers;

/// <summary>
/// Proveedor para cualquier servidor con API compatible con OpenAI:
/// LM Studio, llama.cpp server, LocalAI, vLLM, KoboldCpp, Jan, text-generation-webui...
/// </summary>
public sealed class OpenAiCompatibleProvider : IChatProvider
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string? _apiKey;

    public OpenAiCompatibleProvider(HttpClient http, string baseUrl, string? apiKey)
    {
        _http = http;
        _baseUrl = baseUrl.Trim().TrimEnd('/');
        _apiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
    }

    public async Task<IReadOnlyList<ModelInfo>> ListModelsAsync(CancellationToken ct = default)
    {
        using var request = CreateRequest(HttpMethod.Get, "models");
        using var response = await _http.SendAsync(request, ct);
        await response.EnsureSuccessWithDetailsAsync(ct);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        var result = new List<ModelInfo>();
        if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var model in data.EnumerateArray())
            {
                var id = model.GetStringOrNull("id");
                if (!string.IsNullOrWhiteSpace(id)) result.Add(new ModelInfo(id));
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
        // Se pide al servidor el recuento de tokens; si no lo admite, se repite sin pedirlo.
        var response = await SendChatRequestAsync(model, messages, options, includeUsage: true, ct);
        if (IsRejected(response))
        {
            response.Dispose();
            response = await SendChatRequestAsync(model, messages, options, includeUsage: false, ct);
        }

        // Si aún lo rechaza y se ofrecían herramientas, el modelo no las admite: se repite sin ellas.
        if (IsRejected(response) && options.Tools is { Count: > 0 })
        {
            response.Dispose();
            options = options with { Tools = null };
            if (stats is not null) stats.ToolsUnsupported = true;
            response = await SendChatRequestAsync(model, messages, options, includeUsage: false, ct);
        }

        using var _ = response;
        await response.EnsureSuccessWithDetailsAsync(ct);

        // Las herramientas llegan troceadas: se van juntando por su índice.
        var pendingCalls = new SortedDictionary<int, (string? Id, string? Name, StringBuilder Arguments)>();
        var thinking = false;

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        // Server-Sent Events: líneas "data: {...}" terminadas con "data: [DONE]".
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;

            var data = line[5..].Trim();
            if (data.Length == 0) continue;
            if (data == "[DONE]") break;

            var (chunk, thought) = ParseEvent(data, stats, pendingCalls);
            // Razonamiento aparte (reasoning_content / reasoning): se envuelve en <think>…</think>.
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
        }
        if (thinking) yield return "</think>\n\n";

        if (stats is not null)
        {
            foreach (var (id, name, arguments) in pendingCalls.Values)
            {
                if (string.IsNullOrEmpty(name)) continue;
                stats.ToolCalls.Add(new ToolCall
                {
                    Id = string.IsNullOrEmpty(id) ? HttpHelpers.NewToolCallId() : id,
                    Name = name,
                    Arguments = arguments.Length == 0 ? "{}" : arguments.ToString()
                });
            }
        }
    }

    private static bool IsRejected(HttpResponseMessage response) =>
        response.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.UnprocessableEntity;

    private async Task<HttpResponseMessage> SendChatRequestAsync(
        string model,
        IReadOnlyList<ChatMessage> messages,
        GenerationOptions options,
        bool includeUsage,
        CancellationToken ct)
    {
        var payload = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["stream"] = true,
            ["temperature"] = options.Temperature,
            ["messages"] = messages.Select(ToOpenAiMessage).ToArray()
        };
        if (includeUsage)
            payload["stream_options"] = new Dictionary<string, object> { ["include_usage"] = true };
        if (options.Tools is { Count: > 0 } tools)
            payload["tools"] = HttpHelpers.ToApiTools(tools);

        using var request = CreateRequest(HttpMethod.Post, "chat/completions");
        request.Content = HttpHelpers.JsonBody(payload);
        return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
    }

    private static Dictionary<string, object> ToOpenAiMessage(ChatMessage message)
    {
        var images = message.Attachments?.Where(a => a.IsImage).ToList();
        object content = message.Content;

        // Con imágenes, el contenido es una lista de partes: texto + imágenes como data URL.
        if (images is { Count: > 0 })
        {
            var parts = new List<object> { new Dictionary<string, object> { ["type"] = "text", ["text"] = message.Content } };
            parts.AddRange(images.Select(image => new Dictionary<string, object>
            {
                ["type"] = "image_url",
                ["image_url"] = new Dictionary<string, object>
                {
                    ["url"] = $"data:{image.MimeType ?? "image/png"};base64,{image.ImageBase64}"
                }
            }));
            content = parts;
        }

        var result = new Dictionary<string, object> { ["role"] = message.Role.ToApiString(), ["content"] = content };

        if (message.ToolCalls is { Count: > 0 } calls)
            result["tool_calls"] = calls.Select(c => new Dictionary<string, object>
            {
                ["id"] = c.Id,
                ["type"] = "function",
                ["function"] = new Dictionary<string, object> { ["name"] = c.Name, ["arguments"] = c.Arguments }
            }).ToArray();

        if (message.Role == ChatRole.Tool && message.ToolCallId is not null)
            result["tool_call_id"] = message.ToolCallId;

        return result;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, $"{_baseUrl}/{path}");
        if (_apiKey is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        return request;
    }

    private static (string? Content, string? Thinking) ParseEvent(string json, GenerationStats? stats,
        SortedDictionary<int, (string? Id, string? Name, StringBuilder Arguments)> pendingCalls)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var error = HttpHelpers.ExtractError(root);
        if (error is not null) throw new InvalidOperationException(error);

        // El recuento de tokens suele llegar en el último evento, a veces sin "choices".
        if (stats is not null
            && root.TryGetProperty("usage", out var usage)
            && usage.ValueKind == JsonValueKind.Object)
        {
            if (usage.GetInt64OrNull("completion_tokens") is { } tokens)
                stats.CompletionTokens = (int)tokens;
            if (usage.GetInt64OrNull("prompt_tokens") is { } promptTokens)
                stats.PromptTokens = (int)promptTokens;
        }

        if (!root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
            return (null, null);

        if (!choices[0].TryGetProperty("delta", out var delta)) return (null, null);

        if (delta.TryGetProperty("tool_calls", out var calls) && calls.ValueKind == JsonValueKind.Array)
        {
            foreach (var call in calls.EnumerateArray())
            {
                var index = (int)(call.GetInt64OrNull("index") ?? pendingCalls.Count);
                if (!pendingCalls.TryGetValue(index, out var pending))
                    pending = (null, null, new StringBuilder());

                pending.Id ??= call.GetStringOrNull("id");
                if (call.TryGetProperty("function", out var function))
                {
                    pending.Name ??= function.GetStringOrNull("name");
                    pending.Arguments.Append(function.GetStringOrNull("arguments"));
                }
                pendingCalls[index] = pending;
            }
        }

        return (delta.GetStringOrNull("content"),
            delta.GetStringOrNull("reasoning_content") ?? delta.GetStringOrNull("reasoning"));
    }
}
