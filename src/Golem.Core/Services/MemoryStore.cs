using System.Text.Json;
using Golem.Core.Models;

namespace Golem.Core.Services;

/// <summary>Guarda la memoria de Golem en memory.json.</summary>
public sealed class MemoryStore
{
    private readonly string _path;
    private readonly object _lock = new();
    private List<MemoryItem> _items;

    public MemoryStore(string? dataDirectory = null)
    {
        var dir = dataDirectory ?? AppPaths.DataDirectory;
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "memory.json");
        _items = Load();
    }

    /// <summary>Se avisa cuando cambia la memoria (por la IA o por el usuario).</summary>
    public event Action? Changed;

    public IReadOnlyList<MemoryItem> Items
    {
        get { lock (_lock) return _items.ToList(); }
    }

    public string FilePath => _path;

    public MemoryItem Add(string text)
    {
        var item = new MemoryItem { Text = text.Trim() };
        lock (_lock)
        {
            _items.Add(item);
            Save();
        }
        Changed?.Invoke();
        return item;
    }

    /// <summary>Borra los recuerdos cuyo id coincida o cuyo texto contenga el dado. Devuelve los borrados.</summary>
    public List<MemoryItem> Remove(string idOrText)
    {
        var key = idOrText.Trim();
        List<MemoryItem> removed;
        lock (_lock)
        {
            removed = _items.Where(i => string.Equals(i.Id, key, StringComparison.OrdinalIgnoreCase)).ToList();
            if (removed.Count == 0 && key.Length >= 3)
                removed = _items.Where(i => i.Text.Contains(key, StringComparison.CurrentCultureIgnoreCase)).ToList();
            if (removed.Count == 0) return removed;

            _items = _items.Except(removed).ToList();
            Save();
        }
        Changed?.Invoke();
        return removed;
    }

    /// <summary>Sustituye toda la memoria (al guardar desde Ajustes o al restaurar una copia).</summary>
    public void ReplaceAll(IEnumerable<MemoryItem> items)
    {
        lock (_lock)
        {
            _items = items.Where(i => !string.IsNullOrWhiteSpace(i.Text)).ToList();
            Save();
        }
        Changed?.Invoke();
    }

    private List<MemoryItem> Load()
    {
        try
        {
            if (File.Exists(_path))
                return JsonSerializer.Deserialize<List<MemoryItem>>(File.ReadAllText(_path), GolemJson.Options) ?? new();
        }
        catch (Exception)
        {
            // Archivo dañado: se empieza sin memoria (el original se queda donde está).
        }
        return new();
    }

    private void Save() => AppPaths.WriteAllTextAtomic(_path, JsonSerializer.Serialize(_items, GolemJson.Options));
}

/// <summary>Herramientas para que la IA guarde y olvide datos del usuario.</summary>
public sealed class MemoryTools
{
    public const string Remember = "remember";
    public const string Forget = "forget";

    private readonly MemoryStore _store;

    public MemoryTools(MemoryStore store) => _store = store;

    public static IReadOnlyList<ToolDefinition> Definitions { get; } =
    [
        new(Remember,
            "Save a lasting fact about the user to your long-term memory, so you know it in future conversations.",
            new Dictionary<string, object>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object>
                {
                    ["fact"] = new Dictionary<string, object>
                    {
                        ["type"] = "string",
                        ["description"] = "The fact, as one short sentence in the user's language, e.g. \"Se llama Antoine y programa en C#\"."
                    }
                },
                ["required"] = new[] { "fact" }
            }),
        new(Forget,
            "Remove something from your long-term memory when the user asks you to forget it or it is no longer true.",
            new Dictionary<string, object>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object>
                {
                    ["memory"] = new Dictionary<string, object>
                    {
                        ["type"] = "string",
                        ["description"] = "The id of the memory (shown in brackets) or a piece of its text."
                    }
                },
                ["required"] = new[] { "memory" }
            })
    ];

    /// <summary>Lo que la IA sabe del usuario y cuándo debe guardar algo nuevo.</summary>
    public string SystemInstructions
    {
        get
        {
            var items = _store.Items;
            var known = items.Count == 0
                ? "You don't remember anything about the user yet."
                : "What you remember about the user:\n" + string.Join('\n', items.Select(i => $"- [{i.Id}] {i.Text}"));

            return known + "\n\n" +
                   "Use what you remember naturally, only when it is relevant. " +
                   "Call remember when the user asks you to remember something, or shares a lasting fact about themselves " +
                   "(name, job, projects, preferences about how you should answer). Do not save trivial, temporary or very " +
                   "sensitive details (health, finances, passwords) unless the user explicitly asks. Do not save something you already remember. " +
                   "Call forget when the user asks you to forget something or a memory is no longer true.";
        }
    }

    public ToolResult Execute(ToolCall call)
    {
        var args = new ToolArguments(call.Arguments);
        switch (call.Name)
        {
            case Remember:
            {
                var fact = args.String("fact")?.Trim();
                if (string.IsNullOrEmpty(fact)) return new ToolResult(false, "Error: missing required argument \"fact\".");
                if (_store.Items.Any(i => string.Equals(i.Text, fact, StringComparison.CurrentCultureIgnoreCase)))
                    return new ToolResult(true, "Already remembered.");
                var item = _store.Add(fact);
                return new ToolResult(true, $"Saved to memory [{item.Id}].");
            }
            case Forget:
            {
                var key = args.String("memory")?.Trim();
                if (string.IsNullOrEmpty(key)) return new ToolResult(false, "Error: missing required argument \"memory\".");
                var removed = _store.Remove(key);
                return removed.Count == 0
                    ? new ToolResult(false, "No memory matched.")
                    : new ToolResult(true, "Forgot: " + string.Join("; ", removed.Select(r => r.Text)));
            }
            default:
                return new ToolResult(false, $"Unknown tool: {call.Name}");
        }
    }
}
