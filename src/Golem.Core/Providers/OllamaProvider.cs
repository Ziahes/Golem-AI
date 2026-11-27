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

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/chat")
        {
            Content = HttpHelpers.JsonBody(payload)
        };

        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        await response.EnsureSuccessWithDetailsAsync(ct);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        // Ollama envía una línea JSON por cada trozo (NDJSON).
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            var (chunk, done) = ParseLine(line, stats);
            if (!string.IsNullOrEmpty(chunk)) yield return chunk;
            if (done) yield break;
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

        return result;
    }

    private static (string? Chunk, bool Done) ParseLine(string line, GenerationStats? stats)
    {
        using var doc = JsonDocument.Parse(line);
        var root = doc.RootElement;

        var error = HttpHelpers.ExtractError(root);
        if (error is not null) throw new InvalidOperationException(error);

        string? chunk = null;
        if (root.TryGetProperty("message", out var message))
            chunk = message.GetStringOrNull("content");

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

        return (chunk, done);
    }
}
