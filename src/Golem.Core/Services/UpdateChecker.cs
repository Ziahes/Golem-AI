using System.Net.Http.Headers;
using System.Text.Json;
using Golem.Core.Providers;

namespace Golem.Core.Services;

/// <summary>Resultado de buscar actualizaciones en GitHub.</summary>
public sealed record UpdateInfo(string LatestTag, string ReleaseUrl, bool IsNewer);

/// <summary>Comprueba en GitHub si hay una versión de Golem más reciente que la instalada.</summary>
public static class UpdateChecker
{
    public const string Repository = "Ziahes/Golem-AI";
    public const string ReleasesUrl = $"https://github.com/{Repository}/releases";

    public static async Task<UpdateInfo> CheckAsync(HttpClient http, Version current, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repository}/releases/latest");
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Golem-AI", Normalize(current).ToString()));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        using var response = await http.SendAsync(request, ct);
        await response.EnsureSuccessWithDetailsAsync(ct);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        var tag = doc.RootElement.GetStringOrNull("tag_name") ?? string.Empty;
        var url = doc.RootElement.GetStringOrNull("html_url") ?? ReleasesUrl;

        var isNewer = Version.TryParse(tag.TrimStart('v', 'V'), out var latest)
                      && Normalize(latest) > Normalize(current);

        return new UpdateInfo(tag, url, isNewer);
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));
}
