using System.Text.Json;
using System.Text.Json.Serialization;

namespace Golem.Core.Services;

/// <summary>Opciones JSON compartidas para los archivos que guarda Golem.</summary>
public static class GolemJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };
}
