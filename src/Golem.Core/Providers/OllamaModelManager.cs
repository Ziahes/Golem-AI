using System.Text;
using System.Text.Json;
using Golem.Core.Models;

namespace Golem.Core.Providers;

/// <summary>Progreso de una descarga de modelo en Ollama.</summary>
public sealed record PullProgress(string Status, long? Total, long? Completed)
{
    public double? Percent => Total is > 0 && Completed is not null
        ? Math.Clamp(Completed.Value * 100.0 / Total.Value, 0, 100)
        : null;
}

/// <summary>Descarga, lista y borra modelos de una instalación de Ollama.</summary>
public sealed class OllamaModelManager
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;

    public OllamaModelManager(HttpClient http, string baseUrl)
    {
        _http = http;
        _baseUrl = baseUrl.Trim().TrimEnd('/');
    }

    public Task<IReadOnlyList<ModelInfo>> ListAsync(CancellationToken ct = default) =>
        new OllamaProvider(_http, _baseUrl).ListModelsAsync(ct);

    /// <summary>Descarga un modelo (por ejemplo "llama3.2") informando del progreso.</summary>
    public async Task PullAsync(string model, IProgress<PullProgress>? progress, CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object> { ["model"] = model, ["name"] = model, ["stream"] = true };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/pull")
        {
            Content = HttpHelpers.JsonBody(payload)
        };

        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        await response.EnsureSuccessWithDetailsAsync(ct);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;

            var error = HttpHelpers.ExtractError(root);
            if (error is not null) throw new InvalidOperationException(error);

            var status = root.GetStringOrNull("status") ?? string.Empty;
            progress?.Report(new PullProgress(status, root.GetInt64OrNull("total"), root.GetInt64OrNull("completed")));
        }
    }

    /// <summary>Borra un modelo instalado.</summary>
    public async Task DeleteAsync(string model, CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object> { ["model"] = model, ["name"] = model };
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"{_baseUrl}/api/delete")
        {
            Content = HttpHelpers.JsonBody(payload)
        };

        using var response = await _http.SendAsync(request, ct);
        await response.EnsureSuccessWithDetailsAsync(ct);
    }
}
