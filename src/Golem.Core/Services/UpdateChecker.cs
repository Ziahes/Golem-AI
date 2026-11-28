using System.Net.Http.Headers;
using System.Text.Json;
using Golem.Core.Providers;

namespace Golem.Core.Services;

/// <summary>Un archivo descargable de un release.</summary>
public sealed record UpdateAsset(string Name, string Url, long Size);

/// <summary>Resultado de buscar actualizaciones en GitHub.</summary>
public sealed record UpdateInfo(
    string LatestTag,
    string ReleaseUrl,
    bool IsNewer,
    UpdateAsset? Installer = null,
    UpdateAsset? Portable = null,
    UpdateAsset? LinuxPortable = null);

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

        // Archivos del release: el instalador (Golem-Setup-…-win-x64.exe) y el portable (Golem-v…-win-x64.exe).
        UpdateAsset? installer = null, portable = null, linux = null;
        if (doc.RootElement.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.GetStringOrNull("name");
                var download = asset.GetStringOrNull("browser_download_url");
                if (name is null || download is null) continue;

                var item = new UpdateAsset(name, download, asset.GetInt64OrNull("size") ?? 0);
                if (name.StartsWith("Golem-v", StringComparison.OrdinalIgnoreCase)
                    && name.EndsWith("-linux-x64", StringComparison.OrdinalIgnoreCase))
                {
                    linux = item;
                    continue;
                }
                if (!name.EndsWith("-win-x64.exe", StringComparison.OrdinalIgnoreCase)) continue;

                if (name.StartsWith("Golem-Setup-", StringComparison.OrdinalIgnoreCase)) installer = item;
                else if (name.StartsWith("Golem-v", StringComparison.OrdinalIgnoreCase)) portable = item;
            }
        }

        return new UpdateInfo(tag, url, isNewer, installer, portable, linux);
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));
}
