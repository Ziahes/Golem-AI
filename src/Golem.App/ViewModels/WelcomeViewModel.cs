using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.App.Localization;
using Golem.App.Services;
using Golem.Core.Models;
using Golem.Core.Providers;

namespace Golem.App.ViewModels;

/// <summary>Un motor encontrado (o no) al buscar en este equipo.</summary>
public sealed record EngineStatus(ConnectionProfile Connection, bool IsOnline, int ModelCount)
{
    public string Name => Connection.Name;
    public string StatusText => IsOnline
        ? Loc.T("WelcomeEngineOnline", ModelCount)
        : Loc.T("WelcomeEngineOffline");
}

/// <summary>Un modelo recomendado para descargar la primera vez.</summary>
public sealed record SuggestedModel(string Name, string SizeLabel, string DescriptionKey, bool Recommended)
{
    public string Description => Loc.T(DescriptionKey);
}

/// <summary>Pantalla de bienvenida: idioma, motor, primer modelo y lo básico de Golem.</summary>
public partial class WelcomeViewModel : ViewModelBase
{
    private const int LastStep = 3;
    private readonly HttpClient _http;
    private readonly IReadOnlyList<ConnectionProfile> _connections;
    private readonly Action<ConnectionProfile?, string?> _finish;
    private CancellationTokenSource? _pullCts;

    public WelcomeViewModel(HttpClient http, IReadOnlyList<ConnectionProfile> connections, string languageCode,
        Action<ConnectionProfile?, string?> finish)
    {
        _http = http;
        _connections = connections;
        _finish = finish;
        _selectedLanguage = Loc.OptionFor(languageCode);
    }

    // ───────────── Pasos ─────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStepLanguage), nameof(IsStepEngine), nameof(IsStepModel), nameof(IsStepTips),
        nameof(CanGoBack), nameof(NextText), nameof(StepLabel))]
    private int _step;

    public bool IsStepLanguage => Step == 0;
    public bool IsStepEngine => Step == 1;
    public bool IsStepModel => Step == 2;
    public bool IsStepTips => Step == 3;
    public bool CanGoBack => Step > 0;
    public string NextText => Loc.T(Step == LastStep ? "WelcomeStart" : "WelcomeNext");
    public string StepLabel => Loc.T("WelcomeStep", Step + 1, LastStep + 1);

    [RelayCommand]
    private async Task NextAsync()
    {
        if (Step == LastStep)
        {
            _pullCts?.Cancel();
            _finish(SelectedEngine?.Connection, SelectedModel);
            return;
        }

        Step++;
        if (IsStepEngine && Engines.Count == 0) await DetectAsync();
        if (IsStepModel) await LoadModelsAsync();
    }

    [RelayCommand]
    private void Back()
    {
        if (Step > 0) Step--;
    }

    [RelayCommand]
    private void Skip()
    {
        _pullCts?.Cancel();
        _finish(SelectedEngine?.Connection, SelectedModel);
    }

    // ───────────── Idioma ─────────────

    [ObservableProperty]
    private LanguageOption _selectedLanguage;

    public IReadOnlyList<LanguageOption> Languages => Loc.Languages;

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        Loc.Instance.SetLanguage(value.Code);
        OnPropertyChanged(nameof(NextText));
        OnPropertyChanged(nameof(StepLabel));
    }

    public string LanguageCode => SelectedLanguage.Code;

    // ───────────── Motor ─────────────

    public ObservableCollection<EngineStatus> Engines { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEngine), nameof(NoEngine))]
    private EngineStatus? _selectedEngine;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoEngine))]
    private bool _isDetecting;

    public bool HasEngine => SelectedEngine is { IsOnline: true };
    public bool NoEngine => !IsDetecting && !HasEngine;

    [RelayCommand]
    private async Task DetectAsync()
    {
        IsDetecting = true;
        Engines.Clear();

        var checks = _connections.Select(async connection =>
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                var models = await ProviderFactory.Create(connection, _http).ListModelsAsync(timeout.Token);
                return new EngineStatus(connection, true, models.Count);
            }
            catch
            {
                return new EngineStatus(connection, false, 0);
            }
        });
        var results = await Task.WhenAll(checks);

        // Primero los que responden, y entre ellos Ollama.
        foreach (var engine in results.OrderByDescending(e => e.IsOnline)
                     .ThenByDescending(e => e.Connection.Kind == ProviderKind.Ollama))
            Engines.Add(engine);

        SelectedEngine = Engines.FirstOrDefault(e => e.IsOnline);
        IsDetecting = false;
    }

    [RelayCommand]
    private Task OpenOllamaDownloadAsync() => LinkHelper.OpenAsync("https://ollama.com/download");

    // ───────────── Modelo ─────────────

    public ObservableCollection<string> Models { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasModels), nameof(ShowSuggestions), nameof(ShowLoadInEngine))]
    private bool _modelsLoaded;

    [ObservableProperty]
    private string? _selectedModel;

    public bool HasModels => Models.Count > 0;
    public bool IsOllama => SelectedEngine?.Connection.Kind == ProviderKind.Ollama;
    public bool ShowSuggestions => ModelsLoaded && HasEngine && !HasModels && IsOllama;
    public bool ShowLoadInEngine => ModelsLoaded && HasEngine && !HasModels && !IsOllama;

    public static IReadOnlyList<SuggestedModel> Suggestions { get; } =
    [
        new("qwen3:8b", "5.2 GB", "WelcomeModelQwen3", true),
        new("llama3.2:3b", "2.0 GB", "WelcomeModelLlama", false),
        new("gemma3:4b", "3.3 GB", "WelcomeModelGemma", false)
    ];

    private async Task LoadModelsAsync()
    {
        ModelsLoaded = false;
        Models.Clear();
        if (SelectedEngine is { IsOnline: true } engine)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                foreach (var model in await ProviderFactory.Create(engine.Connection, _http).ListModelsAsync(timeout.Token))
                    Models.Add(model.Id);
            }
            catch
            {
                // Se queda sin lista: se ofrecen las sugerencias.
            }
        }
        SelectedModel ??= Models.FirstOrDefault();
        if (SelectedModel is not null && !Models.Contains(SelectedModel)) SelectedModel = Models.FirstOrDefault();
        OnPropertyChanged(nameof(IsOllama));
        ModelsLoaded = true;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PullCommand))]
    private bool _isPulling;

    [ObservableProperty]
    private double _pullPercent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPullStatus))]
    private string? _pullStatus;

    public bool HasPullStatus => !string.IsNullOrEmpty(PullStatus);

    private bool CanPull() => !IsPulling;

    [RelayCommand(CanExecute = nameof(CanPull))]
    private async Task PullAsync(SuggestedModel? suggestion)
    {
        if (suggestion is null || SelectedEngine is not { } engine) return;

        IsPulling = true;
        PullPercent = 0;
        PullStatus = Loc.T("ModelsPullStarting", suggestion.Name);
        _pullCts = new CancellationTokenSource();

        var progress = new Progress<PullProgress>(p =>
        {
            if (p.Percent is not { } percent) return;
            PullPercent = percent;
            PullStatus = Loc.T("ModelsPulling", suggestion.Name, percent);
        });

        try
        {
            await new OllamaModelManager(_http, engine.Connection.BaseUrl).PullAsync(suggestion.Name, progress, _pullCts.Token);
            PullStatus = Loc.T("ModelsPullDone", suggestion.Name);
            SelectedModel = suggestion.Name;
            await LoadModelsAsync();
            SelectedModel = Models.FirstOrDefault(m => m.StartsWith(suggestion.Name, StringComparison.OrdinalIgnoreCase))
                            ?? Models.FirstOrDefault();
            OnPropertyChanged(nameof(HasModels));
            OnPropertyChanged(nameof(ShowSuggestions));
        }
        catch (OperationCanceledException)
        {
            PullStatus = Loc.T("ModelsPullCancelled", suggestion.Name);
        }
        catch (Exception ex)
        {
            PullStatus = Loc.T("ModelsPullFailed", ex.Message);
        }
        finally
        {
            IsPulling = false;
            _pullCts?.Dispose();
            _pullCts = null;
        }
    }

    [RelayCommand]
    private void CancelPull() => _pullCts?.Cancel();
}
