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
        if (response.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.UnprocessableEntity)
        {
            response.Dispose();
            response = await SendChatRequestAsync(model, messages, options, includeUsage: false, ct);
        }

        using var _ = response;
        await response.EnsureSuccessWithDetailsAsync(ct);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        // Server-Sent Events: líneas "data: {...}" terminadas con "data: [DONE]".
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;

            var data = line[5..].Trim();
            if (data.Length == 0) continue;
            if (data == "[DONE]") yield break;

            var chunk = ParseEvent(data, stats);
            if (!string.IsNullOrEmpty(chunk)) yield return chunk;
        }
    }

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

        return new Dictionary<string, object> { ["role"] = message.Role.ToApiString(), ["content"] = content };
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, $"{_baseUrl}/{path}");
        if (_apiKey is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        return request;
    }

    private static string? ParseEvent(string json, GenerationStats? stats)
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
            return null;

        return choices[0].TryGetProperty("delta", out var delta)
            ? delta.GetStringOrNull("content")
            : null;
    }
}
