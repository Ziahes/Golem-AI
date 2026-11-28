using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.App.Localization;
using Golem.App.Markdown;
using Avalonia.Threading;
using Golem.Core.Models;

namespace Golem.App.ViewModels;

/// <summary>Un mensaje tal y como se muestra en el chat.</summary>
public partial class MessageViewModel : ViewModelBase
{
    public MessageViewModel(ChatRole role, string content, DateTime? createdAt = null,
        IReadOnlyList<Attachment>? attachments = null)
    {
        Role = role;
        _content = content;
        CreatedAt = createdAt ?? DateTime.Now;
        Attachments = attachments ?? [];
        UpdateReasoning();
    }

    public MessageViewModel(ChatMessage model)
        : this(model.Role, model.Content, model.CreatedAt, model.Attachments)
    {
        _tokensPerSecond = model.TokensPerSecond;
        _durationSeconds = model.DurationSeconds;
        ContextTokens = model.ContextTokens;
        IsSummary = model.IsSummary;
        ToolCalls = model.ToolCalls;
        ToolCallId = model.ToolCallId;
        ToolName = model.ToolName;
        _toolDisplay = model.ToolDisplay ?? string.Empty;
        _isToolError = model.ToolFailed;
        _thinkingSeconds = model.ThinkingSeconds;
        if (model.Versions is { Count: > 1 } versions)
        {
            _versions = versions.ToList();
            _versionIndex = Math.Clamp(model.VersionIndex, 0, versions.Count - 1);
        }
        UpdateReasoning();
    }

    public ChatRole Role { get; }
    public DateTime CreatedAt { get; }

    /// <summary>Es un resumen creado al compactar la conversación.</summary>
    public bool IsSummary { get; init; }

    /// <summary>Contexto total usado al generar esta respuesta, si el motor lo indicó.</summary>
    public int? ContextTokens { get; set; }

    /// <summary>Mensaje anterior a un resumen: se ve atenuado y ya no se envía a la IA.</summary>
    [ObservableProperty]
    private bool _isCompacted;

    /// <summary>Archivos adjuntos (solo mensajes del usuario).</summary>
    public IReadOnlyList<Attachment> Attachments { get; }
    public bool HasAttachments => Attachments.Count > 0;

    // ───────────── Herramientas (archivos) ─────────────

    /// <summary>Respuestas de la IA: herramientas que pidió usar.</summary>
    public List<ToolCall>? ToolCalls { get; set; }
    public bool HasToolCalls => ToolCalls is { Count: > 0 };

    /// <summary>Mensajes de herramienta: a qué petición responden y qué herramienta es.</summary>
    public string? ToolCallId { get; init; }
    public string? ToolName { get; init; }

    public bool IsTool => Role == ChatRole.Tool;

    /// <summary>Lo que ve el usuario, p. ej. "Crear archivo notas.md".</summary>
    [ObservableProperty]
    private string _toolDisplay = string.Empty;

    /// <summary>Contenido que se va a escribir (se enseña al pedir permiso).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasToolPreview))]
    private string? _toolPreview;

    public bool HasToolPreview => IsAwaitingApproval && !string.IsNullOrEmpty(ToolPreview);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolIcon))]
    private bool _isToolError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasToolPreview))]
    [NotifyPropertyChangedFor(nameof(ToolIcon))]
    private bool _isAwaitingApproval;

    /// <summary>Se está ejecutando (o esperando) la herramienta.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolIcon))]
    private bool _isToolRunning;

    public string ToolIcon => IsAwaitingApproval ? "❔" : IsToolRunning ? "⏳" : IsToolError ? "✕" : "✓";

    private TaskCompletionSource<bool>? _approval;

    /// <summary>Muestra los botones Permitir/Rechazar y espera la respuesta del usuario.</summary>
    public Task<bool> WaitForApprovalAsync(CancellationToken ct)
    {
        _approval = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        IsAwaitingApproval = true;
        // Si se pulsa Detener mientras espera, cuenta como rechazado.
        ct.Register(() => Dispatcher.UIThread.Post(() => Answer(false)));
        return _approval.Task;
    }

    [RelayCommand]
    private void Approve() => Answer(true);

    [RelayCommand]
    private void Reject() => Answer(false);

    private void Answer(bool approved)
    {
        IsAwaitingApproval = false;
        _approval?.TrySetResult(approved);
        _approval = null;
    }

    public bool IsUser => Role == ChatRole.User;
    public bool IsAssistant => Role == ChatRole.Assistant;
    public string TimeLabel => CreatedAt.ToString("HH:mm");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowThinking))]
    [NotifyPropertyChangedFor(nameof(ShowMarkdown))]
    [NotifyPropertyChangedFor(nameof(ShowBubble))]
    [NotifyPropertyChangedFor(nameof(ShowActions))]
    private string _content;

    partial void OnContentChanged(string value) => UpdateReasoning();

    // ───────────── Razonamiento (<think>…</think>) ─────────────

    /// <summary>Lo que el modelo "pensó" antes de responder.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasThinking))]
    private string _thinkingText = string.Empty;

    /// <summary>La respuesta sin el razonamiento: es lo que se muestra, se copia y se reenvía a la IA.</summary>
    [ObservableProperty]
    private string _answerText = string.Empty;

    /// <summary>El modelo sigue razonando (aún no ha cerrado &lt;/think&gt;).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThinkingLabel))]
    [NotifyPropertyChangedFor(nameof(ShowThinking))]
    private bool _isReasoning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThinkingChevron))]
    private bool _isThinkingExpanded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThinkingLabel))]
    private double? _thinkingSeconds;

    public bool HasThinking => !string.IsNullOrWhiteSpace(ThinkingText) || IsReasoning;
    public string ThinkingChevron => IsThinkingExpanded ? "▾" : "▸";

    public string ThinkingLabel => IsReasoning
        ? Loc.T("Reasoning")
        : ThinkingSeconds is { } seconds ? Loc.T("ReasonedFor", Math.Max(1, Math.Round(seconds))) : Loc.T("ReasoningDone");

    [RelayCommand]
    private void ToggleThinking() => IsThinkingExpanded = !IsThinkingExpanded;

    /// <summary>Separa el razonamiento de la respuesta.</summary>
    public static (string Thinking, string Answer, bool Open) SplitReasoning(string content)
    {
        const string open = "<think>", close = "</think>";
        var trimmed = content.TrimStart();

        if (trimmed.StartsWith(open, StringComparison.OrdinalIgnoreCase))
        {
            var end = trimmed.IndexOf(close, StringComparison.OrdinalIgnoreCase);
            return end < 0
                ? (trimmed[open.Length..].Trim(), string.Empty, true)
                : (trimmed[open.Length..end].Trim(), trimmed[(end + close.Length)..].TrimStart(), false);
        }

        // Algunas plantillas (Qwen3, DeepSeek) ponen el <think> en la petición: solo llega el cierre.
        var onlyClose = content.IndexOf(close, StringComparison.OrdinalIgnoreCase);
        if (onlyClose >= 0)
            return (content[..onlyClose].Trim(), content[(onlyClose + close.Length)..].TrimStart(), false);

        return (string.Empty, content, false);
    }

    private void UpdateReasoning()
    {
        if (!IsAssistant)
        {
            AnswerText = Content;
            return;
        }

        var (thinking, answer, open) = SplitReasoning(Content);
        var wasReasoning = IsReasoning;
        ThinkingText = thinking;
        AnswerText = answer;
        IsReasoning = open;

        // Al cerrar el razonamiento se apunta cuánto ha tardado.
        if (wasReasoning && !open && IsStreaming)
            ThinkingSeconds = (DateTime.Now - CreatedAt).TotalSeconds;
    }

    // ───────────── Versiones (al regenerar) ─────────────

    private List<MessageVersion>? _versions;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VersionLabel))]
    [NotifyPropertyChangedFor(nameof(HasVersions))]
    private int _versionIndex;

    public bool HasVersions => _versions is { Count: > 1 };
    public string VersionLabel => HasVersions ? $"{VersionIndex + 1}/{_versions!.Count}" : string.Empty;

    /// <summary>Se avisa al cambiar de versión (para guardar la conversación).</summary>
    public event Action<MessageViewModel>? VersionChanged;

    /// <summary>La respuesta actual como versión.</summary>
    private MessageVersion Snapshot() => new()
    {
        Content = Content,
        CreatedAt = CreatedAt,
        TokensPerSecond = TokensPerSecond,
        DurationSeconds = DurationSeconds,
        ContextTokens = ContextTokens,
        ThinkingSeconds = ThinkingSeconds
    };

    /// <summary>Todas las versiones, con la actual al día.</summary>
    public List<MessageVersion> AllVersions()
    {
        if (_versions is not { Count: > 0 }) return [Snapshot()];
        var list = _versions.ToList();
        list[VersionIndex] = Snapshot();
        return list;
    }

    /// <summary>Añade las respuestas anteriores delante de esta (al terminar de regenerar).</summary>
    public void AttachPreviousVersions(List<MessageVersion> previous)
    {
        _versions = previous.Append(Snapshot()).ToList();
        VersionIndex = _versions.Count - 1;
        OnPropertyChanged(nameof(HasVersions));
        OnPropertyChanged(nameof(VersionLabel));
        PreviousVersionCommand.NotifyCanExecuteChanged();
        NextVersionCommand.NotifyCanExecuteChanged();
    }

    private bool CanGoPrevious() => HasVersions && VersionIndex > 0 && !IsStreaming;
    private bool CanGoNext() => HasVersions && VersionIndex < _versions!.Count - 1 && !IsStreaming;

    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private void PreviousVersion() => ShowVersion(VersionIndex - 1);

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void NextVersion() => ShowVersion(VersionIndex + 1);

    private void ShowVersion(int index)
    {
        if (_versions is null || index < 0 || index >= _versions.Count) return;

        _versions[VersionIndex] = Snapshot();
        var version = _versions[index];
        VersionIndex = index;
        TokensPerSecond = version.TokensPerSecond;
        DurationSeconds = version.DurationSeconds;
        ContextTokens = version.ContextTokens;
        ThinkingSeconds = version.ThinkingSeconds;
        Content = version.Content;

        PreviousVersionCommand.NotifyCanExecuteChanged();
        NextVersionCommand.NotifyCanExecuteChanged();
        VersionChanged?.Invoke(this);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowThinking))]
    [NotifyPropertyChangedFor(nameof(ShowMarkdown))]
    [NotifyPropertyChangedFor(nameof(ShowActions))]
    [NotifyPropertyChangedFor(nameof(ShowBubble))]
    [NotifyCanExecuteChangedFor(nameof(PreviousVersionCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextVersionCommand))]
    private bool _isStreaming;

    [ObservableProperty]
    private bool _isError;

    /// <summary>Es la última respuesta de la conversación (solo esa se puede regenerar).</summary>
    [ObservableProperty]
    private bool _isLastAssistant;

    /// <summary>Se acaba de copiar: muestra el icono de confirmación un momento.</summary>
    [ObservableProperty]
    private bool _justCopied;

    // ───────────── Estadísticas de la respuesta ─────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatsLabel))]
    [NotifyPropertyChangedFor(nameof(HasStats))]
    private double? _tokensPerSecond;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatsLabel))]
    [NotifyPropertyChangedFor(nameof(HasStats))]
    private double? _durationSeconds;

    public bool HasStats => TokensPerSecond is not null && DurationSeconds is not null;

    /// <summary>Ejemplo: "42,3 tokens/s · 3,1 s".</summary>
    public string StatsLabel => HasStats
        ? Loc.T("StatsFormat", TokensPerSecond!.Value, DurationSeconds!.Value)
        : string.Empty;

    // ───────────── Edición de mensajes del usuario ─────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowUserActions))]
    [NotifyPropertyChangedFor(nameof(ShowContent))]
    private bool _isEditing;

    [ObservableProperty]
    private string _editText = string.Empty;

    [RelayCommand]
    private void StartEdit()
    {
        EditText = Content;
        IsEditing = true;
    }

    [RelayCommand]
    private void CancelEdit() => IsEditing = false;

    // ───────────── Visibilidad ─────────────

    /// <summary>Las respuestas de Golem se muestran con formato Markdown.</summary>
    public bool ShowMarkdown => (IsAssistant || IsSummary) && !ShowThinking;

    /// <summary>Mensaje del usuario como texto, salvo mientras se edita.</summary>
    public bool ShowContent => IsUser && !IsEditing;

    /// <summary>Botones bajo la respuesta (copiar, regenerar) cuando ya ha terminado.</summary>
    public bool ShowActions => IsAssistant && !IsStreaming && ShowBubble;

    /// <summary>
    /// La burbuja se oculta en los mensajes de herramienta (tienen su propia tarjeta) y en las
    /// respuestas que solo pedían usar herramientas, sin texto.
    /// </summary>
    public bool ShowBubble => !IsTool && !(IsAssistant && !IsStreaming && HasToolCalls && string.IsNullOrWhiteSpace(Content));

    /// <summary>Botones bajo los mensajes del usuario (copiar, editar).</summary>
    public bool ShowUserActions => IsUser && !IsEditing;

    /// <summary>Se muestra "pensando…" mientras el modelo aún no ha enviado nada.</summary>
    public bool ShowThinking => IsStreaming && string.IsNullOrEmpty(Content) && !IsReasoning;

    [RelayCommand]
    private async Task CopyAsync()
    {
        await ClipboardHelper.CopyAsync(IsAssistant ? AnswerText : Content);
        JustCopied = true;
        await Task.Delay(1500);
        JustCopied = false;
    }

    public ChatMessage ToModel() => new(Role, Content)
    {
        CreatedAt = CreatedAt,
        TokensPerSecond = TokensPerSecond,
        DurationSeconds = DurationSeconds,
        ContextTokens = ContextTokens,
        IsSummary = IsSummary,
        Attachments = HasAttachments ? Attachments.ToList() : null,
        ToolCalls = HasToolCalls ? ToolCalls : null,
        ToolCallId = ToolCallId,
        ToolName = ToolName,
        ToolDisplay = IsTool ? ToolDisplay : null,
        ToolFailed = IsToolError,
        ThinkingSeconds = ThinkingSeconds,
        Versions = HasVersions ? AllVersions() : null,
        VersionIndex = HasVersions ? VersionIndex : 0
    };
}
