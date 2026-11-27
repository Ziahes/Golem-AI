using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.App.Localization;
using Golem.App.Markdown;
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
    }

    public MessageViewModel(ChatMessage model)
        : this(model.Role, model.Content, model.CreatedAt, model.Attachments)
    {
        _tokensPerSecond = model.TokensPerSecond;
        _durationSeconds = model.DurationSeconds;
        ContextTokens = model.ContextTokens;
        IsSummary = model.IsSummary;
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

    public bool IsUser => Role == ChatRole.User;
    public bool IsAssistant => Role == ChatRole.Assistant;
    public string TimeLabel => CreatedAt.ToString("HH:mm");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowThinking))]
    [NotifyPropertyChangedFor(nameof(ShowMarkdown))]
    private string _content;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowThinking))]
    [NotifyPropertyChangedFor(nameof(ShowMarkdown))]
    [NotifyPropertyChangedFor(nameof(ShowActions))]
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
    public bool ShowActions => IsAssistant && !IsStreaming;

    /// <summary>Botones bajo los mensajes del usuario (copiar, editar).</summary>
    public bool ShowUserActions => IsUser && !IsEditing;

    /// <summary>Se muestra "pensando…" mientras el modelo aún no ha enviado nada.</summary>
    public bool ShowThinking => IsStreaming && string.IsNullOrEmpty(Content);

    [RelayCommand]
    private async Task CopyAsync()
    {
        await ClipboardHelper.CopyAsync(Content);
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
        Attachments = HasAttachments ? Attachments.ToList() : null
    };
}
