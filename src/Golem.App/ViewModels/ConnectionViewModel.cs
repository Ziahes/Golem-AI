using CommunityToolkit.Mvvm.ComponentModel;
using Golem.App.Localization;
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

    public string UrlHint => Loc.T(Kind == ProviderKind.Ollama ? "UrlHintOllama" : "UrlHintOpenAi");

    public ConnectionProfile ToModel() => new()
    {
        Id = Id,
        Name = string.IsNullOrWhiteSpace(Name) ? Loc.T("UnnamedConnection") : Name.Trim(),
        Kind = Kind,
        BaseUrl = BaseUrl.Trim(),
        ApiKey = string.IsNullOrWhiteSpace(ApiKey) ? null : ApiKey.Trim()
    };
}
