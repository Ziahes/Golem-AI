using CommunityToolkit.Mvvm.ComponentModel;
using Golem.Core.Models;

namespace Golem.App.ViewModels;

/// <summary>Copia editable de una conexión, usada en la pantalla de ajustes.</summary>
public partial class ConnectionViewModel : ViewModelBase
{
    public static ProviderKind[] Kinds { get; } = Enum.GetValues<ProviderKind>();

    public ConnectionViewModel(ConnectionProfile profile)
    {
        Id = profile.Id;
        _name = profile.Name;
        _kind = profile.Kind;
        _baseUrl = profile.BaseUrl;
        _apiKey = profile.ApiKey ?? string.Empty;
    }

    public string Id { get; }

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UrlHint))]
    private ProviderKind _kind;

    [ObservableProperty]
    private string _baseUrl;

    [ObservableProperty]
    private string _apiKey;

    public string UrlHint => Kind == ProviderKind.Ollama
        ? "Ejemplo: http://localhost:11434"
        : "Incluye /v1 — LM Studio: http://localhost:1234/v1 · llama.cpp: http://localhost:8080/v1";

    public ConnectionProfile ToModel() => new()
    {
        Id = Id,
        Name = string.IsNullOrWhiteSpace(Name) ? "Sin nombre" : Name.Trim(),
        Kind = Kind,
        BaseUrl = BaseUrl.Trim(),
        ApiKey = string.IsNullOrWhiteSpace(ApiKey) ? null : ApiKey.Trim()
    };
}
