using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.App.Localization;
using Golem.App.Services;
using Golem.Core.Models;
using Golem.Core.Providers;

namespace Golem.App.ViewModels;

/// <summary>Pestaña "Modelos" de Ajustes: descargar y borrar modelos de Ollama.</summary>
public partial class ModelManagerViewModel : ViewModelBase
{
    private readonly HttpClient _http;
    private CancellationTokenSource? _pullCts;

    public ModelManagerViewModel(HttpClient http)
    {
        _http = http;
    }

    /// <summary>Se avisa cuando cambian los modelos instalados en una conexión.</summary>
    public event Action<ConnectionProfile>? ModelsChanged;

    public static string[] Suggestions { get; } =
        ["llama3.2", "qwen2.5", "gemma3", "mistral", "phi4", "deepseek-r1", "llava"];

    public ObservableCollection<ConnectionProfile> OllamaConnections { get; } = new();
    public ObservableCollection<InstalledModelViewModel> InstalledModels { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PullCommand))]
    private ConnectionProfile? _selectedConnection;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasListMessage))]
    private string? _listMessage;

    public bool HasListMessage => !string.IsNullOrEmpty(ListMessage);
    public bool HasOllama => OllamaConnections.Count > 0;

    // ───────────── Descarga ─────────────

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PullCommand))]
    private string _pullName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PullCommand))]
    private bool _isPulling;

    [ObservableProperty]
    private double _pullPercent;

    [ObservableProperty]
    private bool _pullHasPercent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPullStatus))]
    private string? _pullStatus;

    public bool HasPullStatus => !string.IsNullOrEmpty(PullStatus);

    /// <summary>Prepara la pestaña con las conexiones de Ollama configuradas.</summary>
    public void Load(IEnumerable<ConnectionProfile> connections, ConnectionProfile? preferred)
    {
        OllamaConnections.Clear();
        foreach (var connection in connections.Where(c => c.Kind == ProviderKind.Ollama))
            OllamaConnections.Add(connection);
        OnPropertyChanged(nameof(HasOllama));

        var target = OllamaConnections.FirstOrDefault(c => c.Id == preferred?.Id) ?? OllamaConnections.FirstOrDefault();
        if (target == SelectedConnection)
            _ = RefreshAsync();
        else
            SelectedConnection = target;
    }

    partial void OnSelectedConnectionChanged(ConnectionProfile? value) => _ = RefreshAsync();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        InstalledModels.Clear();
        ListMessage = null;
        if (SelectedConnection is not { } connection) return;

        IsLoading = true;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var models = await new OllamaModelManager(_http, connection.BaseUrl).ListAsync(timeout.Token);
            if (connection != SelectedConnection) return;

            foreach (var model in models)
                InstalledModels.Add(new InstalledModelViewModel(model, DeleteModelAsync));

            if (models.Count == 0) ListMessage = Loc.T("ModelsEmpty");
        }
        catch (Exception)
        {
            if (connection == SelectedConnection) ListMessage = Loc.T("ModelsOffline");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void UseSuggestion(string? name)
    {
        if (!string.IsNullOrWhiteSpace(name)) PullName = name;
    }

    [RelayCommand]
    private Task OpenCatalogAsync() => LinkHelper.OpenAsync("https://ollama.com/library");

    private bool CanPull() => !IsPulling && SelectedConnection is not null && !string.IsNullOrWhiteSpace(PullName);

    [RelayCommand(CanExecute = nameof(CanPull))]
    private async Task PullAsync()
    {
        if (SelectedConnection is not { } connection) return;
        var name = PullName.Trim();

        IsPulling = true;
        PullPercent = 0;
        PullHasPercent = false;
        PullStatus = Loc.T("ModelsPullStarting", name);
        _pullCts = new CancellationTokenSource();

        var progress = new Progress<PullProgress>(p =>
        {
            if (p.Percent is { } percent)
            {
                PullHasPercent = true;
                PullPercent = percent;
                PullStatus = Loc.T("ModelsPulling", name, percent);
            }
            else if (!string.IsNullOrEmpty(p.Status))
            {
                PullStatus = $"{name}: {p.Status}";
            }
        });

        try
        {
            await new OllamaModelManager(_http, connection.BaseUrl).PullAsync(name, progress, _pullCts.Token);
            PullStatus = Loc.T("ModelsPullDone", name);
            PullName = string.Empty;
            ModelsChanged?.Invoke(connection);
            await RefreshAsync();
        }
        catch (OperationCanceledException)
        {
            PullStatus = Loc.T("ModelsPullCancelled", name);
        }
        catch (Exception ex)
        {
            PullStatus = Loc.T("ModelsPullFailed", ex.Message);
        }
        finally
        {
            IsPulling = false;
            PullHasPercent = false;
            _pullCts.Dispose();
            _pullCts = null;
        }
    }

    [RelayCommand]
    private void CancelPull() => _pullCts?.Cancel();

    private async Task DeleteModelAsync(InstalledModelViewModel model)
    {
        if (SelectedConnection is not { } connection) return;

        try
        {
            await new OllamaModelManager(_http, connection.BaseUrl).DeleteAsync(model.Name);
            InstalledModels.Remove(model);
            PullStatus = Loc.T("ModelsDeleted", model.Name);
            if (InstalledModels.Count == 0) ListMessage = Loc.T("ModelsEmpty");
            ModelsChanged?.Invoke(connection);
        }
        catch (Exception ex)
        {
            model.IsConfirmingDelete = false;
            PullStatus = Loc.T("ModelsDeleteFailed", ex.Message);
        }
    }
}

/// <summary>Un modelo instalado en Ollama, con su botón de borrar (que pide confirmación).</summary>
public partial class InstalledModelViewModel : ViewModelBase
{
    private readonly Func<InstalledModelViewModel, Task> _delete;

    public InstalledModelViewModel(ModelInfo model, Func<InstalledModelViewModel, Task> delete)
    {
        Name = model.Id;
        SizeLabel = model.SizeBytes is { } bytes ? FormatSize(bytes) : string.Empty;
        _delete = delete;
    }

    public string Name { get; }
    public string SizeLabel { get; }

    [ObservableProperty]
    private bool _isConfirmingDelete;

    [ObservableProperty]
    private bool _isDeleting;

    [RelayCommand]
    private void AskDelete() => IsConfirmingDelete = true;

    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    [RelayCommand]
    private async Task ConfirmDeleteAsync()
    {
        IsDeleting = true;
        await _delete(this);
        IsDeleting = false;
    }

    private static string FormatSize(long bytes) => bytes >= 1L << 30
        ? $"{bytes / (double)(1L << 30):0.0} GB"
        : $"{bytes / (double)(1L << 20):0} MB";
}
