using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Golem.Core.Models;

namespace Golem.Core.Services;

/// <summary>Herramientas de internet para la IA: buscar con DuckDuckGo y leer páginas web.</summary>
public sealed partial class WebTools
{
    public const string WebSearch = "web_search";
    public const string FetchUrl = "fetch_url";
    public const string GetWeather = "get_weather";

    private const int MaxPageChars = 20_000;
    private const int MaxDownloadBytes = 3 * 1024 * 1024;
    private const string BrowserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36";

    private readonly HttpClient _http;

    public WebTools(HttpClient http) => _http = http;

    public static IReadOnlyList<ToolDefinition> Definitions { get; } =
    [
        new(WebSearch,
            "Search the internet with DuckDuckGo. Returns titles, links and short snippets. Use fetch_url afterwards to read a result in full.",
            new Dictionary<string, object>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object>
                {
                    ["query"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "What to search for." },
                    ["max_results"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "Number of results (default 6, maximum 10)." }
                },
                ["required"] = new[] { "query" }
            }),
        new(FetchUrl,
            "Download a web page and return its readable text.",
            new Dictionary<string, object>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object>
                {
                    ["url"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Full address starting with http:// or https://." }
                },
                ["required"] = new[] { "url" }
            }),
        new(GetWeather,
            "Get the current weather and the daily forecast for a place (from Open-Meteo). Always use this for weather questions.",
            new Dictionary<string, object>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object>
                {
                    ["place"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "City or place name, for example \"Madrid\"." },
                    ["days"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "Days of forecast including today (default 3, maximum 7)." }
                },
                ["required"] = new[] { "place" }
            })
    ];

    public static string SystemInstructions =>
        $"You can search the internet with web_search, read pages with fetch_url and get the weather with get_weather. " +
        $"Today is {DateTime.Now.ToString("dddd, yyyy-MM-dd", CultureInfo.InvariantCulture)} and the local time is {DateTime.Now:HH:mm}. " +
        "Use them for current events, facts you are not sure about, or when the user asks you to look something up. " +
        "Search snippets often already contain the answer. Many big sites block automated access: if a page cannot be read, " +
        "do not give up, try other results from the search instead. " +
        "For weather questions always use get_weather, and pay attention to which day the user asks about. " +
        "When you use information from the web, mention the sources (title and link).";

    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken ct)
    {
        var args = new ToolArguments(call.Arguments);
        try
        {
            return call.Name switch
            {
                WebSearch => await SearchAsync(args.String("query") ?? string.Empty,
                    int.TryParse(args.String("max_results"), out var n) ? Math.Clamp(n, 1, 10) : 6, ct),
                FetchUrl => await FetchAsync(args.String("url") ?? string.Empty, ct),
                GetWeather => await WeatherAsync(args.String("place") ?? string.Empty,
                    int.TryParse(args.String("days"), out var d) ? Math.Clamp(d, 1, 7) : 3, ct),
                _ => new ToolResult(false, $"Unknown tool: {call.Name}")
            };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ToolResult(false, "Error: the request timed out.");
        }
        catch (HttpRequestException ex)
        {
            return new ToolResult(false, "Error: " + ex.Message);
        }
    }

    // ───────────────────────── Búsqueda ─────────────────────────

    private async Task<ToolResult> SearchAsync(string query, int max, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query)) return new ToolResult(false, "Error: missing required argument \"query\".");

        // Primero la versión HTML de DuckDuckGo; si no devuelve nada, la versión "lite".
        var results = ParseHtmlResults(await PostAsync("https://html.duckduckgo.com/html/", query, ct));
        if (results.Count == 0)
            results = ParseLiteResults(await PostAsync("https://lite.duckduckgo.com/lite/", query, ct));

        if (results.Count == 0)
            return new ToolResult(false, $"No results found for \"{query}\" (DuckDuckGo may be limiting requests; try again later or rephrase).");

        var text = new StringBuilder($"Search results for \"{query}\":\n");
        var i = 1;
        foreach (var (title, url, snippet) in results.Take(max))
        {
            text.AppendLine();
            text.AppendLine($"{i++}. {title}");
            text.AppendLine($"   {url}");
            if (snippet.Length > 0) text.AppendLine($"   {snippet}");
        }
        return new ToolResult(true, text.ToString().TrimEnd());
    }

    private async Task<string> PostAsync(string endpoint, string query, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["q"] = query, ["kl"] = "wt-wt" })
        };
        request.Headers.UserAgent.ParseAdd(BrowserAgent);
        request.Headers.AcceptLanguage.ParseAdd("es-ES,es;q=0.9,en;q=0.8");

        using var response = await _http.SendAsync(request, timeout.Token);
        if (!response.IsSuccessStatusCode) return string.Empty;
        return await response.Content.ReadAsStringAsync(timeout.Token);
    }

    private static List<(string Title, string Url, string Snippet)> ParseHtmlResults(string html)
    {
        var results = new List<(string, string, string)>();
        var snippets = HtmlSnippetRegex().Matches(html).Select(m => CleanText(m.Groups[1].Value)).ToList();
        var links = HtmlLinkRegex().Matches(html);
        for (var i = 0; i < links.Count; i++)
        {
            var url = DecodeDuckUrl(links[i].Groups[1].Value);
            if (url is null) continue;
            results.Add((CleanText(links[i].Groups[2].Value), url, i < snippets.Count ? snippets[i] : string.Empty));
        }
        return results;
    }

    private static List<(string Title, string Url, string Snippet)> ParseLiteResults(string html)
    {
        var results = new List<(string, string, string)>();
        var snippets = LiteSnippetRegex().Matches(html).Select(m => CleanText(m.Groups[1].Value)).ToList();
        var links = LiteLinkRegex().Matches(html);
        for (var i = 0; i < links.Count; i++)
        {
            var url = DecodeDuckUrl(links[i].Groups[1].Value);
            if (url is null) continue;
            results.Add((CleanText(links[i].Groups[2].Value), url, i < snippets.Count ? snippets[i] : string.Empty));
        }
        return results;
    }

    /// <summary>DuckDuckGo envuelve los enlaces en "/l/?uddg=…": se saca la dirección real. Los anuncios se descartan.</summary>
    private static string? DecodeDuckUrl(string href)
    {
        href = WebUtility.HtmlDecode(href);
        if (href.StartsWith("//", StringComparison.Ordinal)) href = "https:" + href;

        if (Uri.TryCreate(href, UriKind.Absolute, out var uri) && uri.Host.EndsWith("duckduckgo.com", StringComparison.OrdinalIgnoreCase))
        {
            if (uri.AbsolutePath.StartsWith("/y.js", StringComparison.Ordinal)) return null; // anuncio
            var match = UddgRegex().Match(uri.Query);
            return match.Success ? Uri.UnescapeDataString(match.Groups[1].Value) : null;
        }

        return href.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? href : null;
    }

    // ───────────────────────── Tiempo (Open-Meteo) ─────────────────────────

    private async Task<ToolResult> WeatherAsync(string place, int days, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(place)) return new ToolResult(false, "Error: missing required argument \"place\".");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));

        // 1. Dónde está el sitio. El buscador solo entiende el nombre ("Madrid", no "Madrid, España"),
        //    así que si no encuentra nada se prueba con lo que va antes de la coma.
        var match = await FindPlaceAsync(place.Trim(), timeout.Token);
        var shortName = place.Split(',')[0].Trim();
        if (match is null && shortName != place.Trim())
            match = await FindPlaceAsync(shortName, timeout.Token);
        if (match is not { } location)
            return new ToolResult(false, $"Error: the place \"{place}\" was not found. Try only the city name.");
        var latitude = location.GetProperty("latitude").GetDouble();
        var longitude = location.GetProperty("longitude").GetDouble();
        var name = string.Join(", ", new[] { "name", "admin1", "country" }
            .Select(key => location.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null)
            .OfType<string>().Distinct());

        // 2. Tiempo actual y previsión diaria, con la zona horaria del sitio.
        var forecastUrl = "https://api.open-meteo.com/v1/forecast"
            + "?latitude=" + latitude.ToString(CultureInfo.InvariantCulture)
            + "&longitude=" + longitude.ToString(CultureInfo.InvariantCulture)
            + "&timezone=auto&forecast_days=" + days
            + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,precipitation,weather_code,wind_speed_10m"
            + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,precipitation_sum,wind_speed_10m_max";
        using var forecastRequest = new HttpRequestMessage(HttpMethod.Get, forecastUrl);
        forecastRequest.Headers.UserAgent.ParseAdd("Golem-AI");
        using var forecastResponse = await _http.SendAsync(forecastRequest, timeout.Token);
        forecastResponse.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await forecastResponse.Content.ReadAsStringAsync(timeout.Token));
        var root = doc.RootElement;

        var text = new StringBuilder($"Weather for {name} (source: Open-Meteo)\n");

        if (root.TryGetProperty("current", out var current))
        {
            var time = current.GetProperty("time").GetString();
            text.AppendLine();
            text.AppendLine($"Now ({time?.Replace('T', ' ')} local time): {Describe(current.GetProperty("weather_code").GetInt32())}, " +
                            $"{Num(current, "temperature_2m")} °C (feels like {Num(current, "apparent_temperature")} °C), " +
                            $"humidity {Num(current, "relative_humidity_2m")} %, wind {Num(current, "wind_speed_10m")} km/h, " +
                            $"precipitation {Num(current, "precipitation")} mm.");
        }

        if (root.TryGetProperty("daily", out var daily))
        {
            text.AppendLine();
            text.AppendLine("Daily forecast:");
            var dates = daily.GetProperty("time");
            var today = DateOnly.FromDateTime(DateTime.Now);
            for (var i = 0; i < dates.GetArrayLength(); i++)
            {
                var date = DateOnly.Parse(dates[i].GetString()!, CultureInfo.InvariantCulture);
                var label = date == today ? "Today" : date == today.AddDays(1) ? "Tomorrow" : date.DayOfWeek.ToString();
                text.AppendLine($"- {label}, {date:yyyy-MM-dd} ({date.DayOfWeek}): {Describe(daily.GetProperty("weather_code")[i].GetInt32())}, " +
                                $"min {Num(daily, "temperature_2m_min", i)} °C, max {Num(daily, "temperature_2m_max", i)} °C, " +
                                $"chance of rain {Num(daily, "precipitation_probability_max", i)} %, rain {Num(daily, "precipitation_sum", i)} mm, " +
                                $"wind up to {Num(daily, "wind_speed_10m_max", i)} km/h.");
            }
        }

        return new ToolResult(true, text.ToString().TrimEnd());
    }

    private async Task<JsonElement?> FindPlaceAsync(string name, CancellationToken ct)
    {
        var url = "https://geocoding-api.open-meteo.com/v1/search?count=1&language=es&format=json&name="
                  + Uri.EscapeDataString(name);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Golem-AI");
        using var response = await _http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return doc.RootElement.TryGetProperty("results", out var results)
               && results.ValueKind == JsonValueKind.Array && results.GetArrayLength() > 0
            ? results[0].Clone()
            : null;
    }

    private static string Num(JsonElement element, string property, int? index = null)
    {
        if (!element.TryGetProperty(property, out var value)) return "?";
        if (index is { } i) value = value[i];
        return value.ValueKind == JsonValueKind.Number
            ? Math.Round(value.GetDouble(), 1).ToString(CultureInfo.InvariantCulture)
            : "?";
    }

    /// <summary>Códigos de tiempo de la OMM que usa Open-Meteo.</summary>
    private static string Describe(int code) => code switch
    {
        0 => "clear sky",
        1 => "mainly clear",
        2 => "partly cloudy",
        3 => "overcast",
        45 or 48 => "fog",
        51 or 53 or 55 => "drizzle",
        56 or 57 => "freezing drizzle",
        61 => "light rain",
        63 => "rain",
        65 => "heavy rain",
        66 or 67 => "freezing rain",
        71 => "light snow",
        73 => "snow",
        75 => "heavy snow",
        77 => "snow grains",
        80 or 81 => "rain showers",
        82 => "violent rain showers",
        85 or 86 => "snow showers",
        95 => "thunderstorm",
        96 or 99 => "thunderstorm with hail",
        _ => $"weather code {code}"
    };

    // ───────────────────────── Leer páginas ─────────────────────────

    private async Task<ToolResult> FetchAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return new ToolResult(false, "Error: the address must start with http:// or https://.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        // Cabeceras como las de un navegador: algunas webs rechazan las peticiones que no las llevan.
        request.Headers.UserAgent.ParseAdd(BrowserAgent);
        request.Headers.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,application/json;q=0.8,*/*;q=0.7");
        request.Headers.AcceptLanguage.ParseAdd("es-ES,es;q=0.9,en;q=0.8");
        request.Headers.TryAddWithoutValidation("Upgrade-Insecure-Requests", "1");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Dest", "document");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Mode", "navigate");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "none");

        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized or HttpStatusCode.TooManyRequests
            or (HttpStatusCode)451 or (HttpStatusCode)999)
            return new ToolResult(false,
                $"Error: HTTP {(int)response.StatusCode}. This site blocks automated access. Try another result from the search, or answer from the search snippets.");
        if (!response.IsSuccessStatusCode)
            return new ToolResult(false, $"Error: HTTP {(int)response.StatusCode} {response.ReasonPhrase}.");

        var mediaType = response.Content.Headers.ContentType?.MediaType ?? "text/html";
        if (!mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            && !mediaType.Contains("json", StringComparison.OrdinalIgnoreCase)
            && !mediaType.Contains("xml", StringComparison.OrdinalIgnoreCase))
            return new ToolResult(false, $"Error: the page is not text ({mediaType}).");

        // Se lee como mucho unos MB para no llenar la memoria con descargas enormes.
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        var buffer = new byte[MaxDownloadBytes];
        var total = 0;
        int read;
        while (total < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(total), timeout.Token)) > 0)
            total += read;

        var encoding = Encoding.UTF8;
        try
        {
            if (response.Content.Headers.ContentType?.CharSet is { Length: > 0 } charset)
                encoding = Encoding.GetEncoding(charset.Trim('"'));
        }
        catch (ArgumentException)
        {
            // Codificación desconocida: UTF-8.
        }
        var raw = encoding.GetString(buffer, 0, total);

        string text;
        var title = string.Empty;
        if (mediaType.Contains("html", StringComparison.OrdinalIgnoreCase))
        {
            title = CleanText(TitleRegex().Match(raw).Groups[1].Value);
            text = HtmlToText(raw);
        }
        else
        {
            text = raw.Trim();
        }

        if (text.Length > MaxPageChars) text = text[..MaxPageChars] + "\n… (page truncated)";
        var header = title.Length > 0 ? $"{title}\n{uri}\n\n" : $"{uri}\n\n";
        return new ToolResult(true, header + text);
    }

    /// <summary>Convierte HTML en texto legible: quita scripts, estilos y etiquetas y respeta párrafos.</summary>
    private static string HtmlToText(string html)
    {
        var body = RemovedBlocksRegex().Replace(html, " ");
        body = BlockTagRegex().Replace(body, "\n");
        body = TagRegex().Replace(body, " ");
        body = WebUtility.HtmlDecode(body);

        var lines = body.Split('\n')
            .Select(l => SpacesRegex().Replace(l, " ").Trim())
            .Where(l => l.Length > 0);
        return string.Join('\n', lines);
    }

    private static string CleanText(string html) =>
        SpacesRegex().Replace(WebUtility.HtmlDecode(TagRegex().Replace(html, " ")), " ").Trim();

    [GeneratedRegex("""<a[^>]+class="result__a"[^>]+href="([^"]+)"[^>]*>(.*?)</a>""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex HtmlLinkRegex();

    [GeneratedRegex("""<a[^>]+class="result__snippet"[^>]*>(.*?)</a>""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex HtmlSnippetRegex();

    [GeneratedRegex("""<a[^>]+href="([^"]+)"[^>]+class=['"]result-link['"][^>]*>(.*?)</a>""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex LiteLinkRegex();

    [GeneratedRegex("""<td[^>]+class=['"]result-snippet['"][^>]*>(.*?)</td>""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex LiteSnippetRegex();

    [GeneratedRegex("uddg=([^&]+)")]
    private static partial Regex UddgRegex();

    [GeneratedRegex("<title[^>]*>(.*?)</title>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex TitleRegex();

    [GeneratedRegex("<(script|style|noscript|svg|head|nav|footer|iframe)[^>]*>.*?</\\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex RemovedBlocksRegex();

    [GeneratedRegex("<(br|/p|/div|/li|/h[1-6]|/tr|/section|/article|p|li|h[1-6])\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockTagRegex();

    [GeneratedRegex("<[^>]+>", RegexOptions.Singleline)]
    private static partial Regex TagRegex();

    [GeneratedRegex("[ \\t\\r\\f\\v\\u00A0]+")]
    private static partial Regex SpacesRegex();
}

/// <summary>
/// Junta las herramientas disponibles en una conversación (archivos y/o internet)
/// y envía cada petición de la IA a la que corresponde.
/// </summary>
public sealed class AgentToolbox
{
    public AgentToolbox(WorkspaceTools? workspace, WebTools? web, MemoryTools? memory = null)
    {
        Workspace = workspace;
        Web = web;
        Memory = memory;
    }

    public WorkspaceTools? Workspace { get; }
    public WebTools? Web { get; }
    public MemoryTools? Memory { get; }

    /// <summary>Tiene herramientas que el usuario ha activado a propósito (carpeta o internet).</summary>
    public bool HasUserTools => Workspace is not null || Web is not null;

    public IReadOnlyList<ToolDefinition> Definitions =>
        (Workspace is null ? Array.Empty<ToolDefinition>() : WorkspaceTools.Definitions)
        .Concat(Web is null ? Array.Empty<ToolDefinition>() : WebTools.Definitions)
        .Concat(Memory is null ? Array.Empty<ToolDefinition>() : MemoryTools.Definitions)
        .ToList();

    public string SystemInstructions => string.Join("\n\n",
        new[]
        {
            Workspace?.SystemInstructions,
            Web is null ? null : WebTools.SystemInstructions,
            Memory?.SystemInstructions,
            // Las instrucciones van en inglés: hay que recordar al modelo que responda en el idioma del usuario.
            "Tool results may be in English, but always reply in the same language the user writes in."
        }.OfType<string>());

    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken ct) => call.Name switch
    {
        WebTools.WebSearch or WebTools.FetchUrl or WebTools.GetWeather when Web is not null => Web.ExecuteAsync(call, ct),
        MemoryTools.Remember or MemoryTools.Forget when Memory is not null => Task.FromResult(Memory.Execute(call)),
        _ when Workspace is not null => Workspace.ExecuteAsync(call, ct),
        _ => Task.FromResult(new ToolResult(false, $"Unknown tool: {call.Name}"))
    };
}
