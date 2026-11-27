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
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["stream"] = true,
            ["temperature"] = options.Temperature,
            ["messages"] = messages
                .Select(m => new Dictionary<string, string> { ["role"] = m.Role.ToApiString(), ["content"] = m.Content })
                .ToArray()
        };

        using var request = CreateRequest(HttpMethod.Post, "chat/completions");
        request.Content = HttpHelpers.JsonBody(payload);

        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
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

            var (chunk, done) = ParseEvent(data);
            if (!string.IsNullOrEmpty(chunk)) yield return chunk;
            if (done) yield break;
        }
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, $"{_baseUrl}/{path}");
        if (_apiKey is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        return request;
    }

    private static (string? Chunk, bool Done) ParseEvent(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var error = HttpHelpers.ExtractError(root);
        if (error is not null) throw new InvalidOperationException(error);

        if (!root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
            return (null, false);

        var choice = choices[0];
        string? chunk = null;
        if (choice.TryGetProperty("delta", out var delta))
            chunk = delta.GetStringOrNull("content");

        var done = choice.GetStringOrNull("finish_reason") is not null;
        return (chunk, done);
    }
}
