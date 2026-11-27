using System.Text.Json;
using Golem.Core.Models;

namespace Golem.Core.Services;

/// <summary>Guarda cada conversación como un archivo JSON en la carpeta "conversations".</summary>
public sealed class ConversationStore
{
    private readonly string _directory;

    public ConversationStore(string? dataDirectory = null)
    {
        _directory = Path.Combine(dataDirectory ?? AppPaths.DataDirectory, "conversations");
        Directory.CreateDirectory(_directory);
    }

    /// <summary>Carga todas las conversaciones, de la más reciente a la más antigua.</summary>
    public IReadOnlyList<Conversation> LoadAll()
    {
        var result = new List<Conversation>();
        foreach (var file in Directory.EnumerateFiles(_directory, "*.json"))
        {
            try
            {
                var conversation = JsonSerializer.Deserialize<Conversation>(File.ReadAllText(file), GolemJson.Options);
                if (conversation is not null) result.Add(conversation);
            }
            catch (Exception)
            {
                // Un archivo dañado no debe impedir cargar el resto.
            }
        }

        return result.OrderByDescending(c => c.UpdatedAt).ToList();
    }

    public void Save(Conversation conversation)
    {
        var json = JsonSerializer.Serialize(conversation, GolemJson.Options);
        AppPaths.WriteAllTextAtomic(PathFor(conversation.Id), json);
    }

    public void Delete(string id)
    {
        var path = PathFor(id);
        if (File.Exists(path)) File.Delete(path);
    }

    private string PathFor(string id)
    {
        // El id lo genera Golem (Guid), pero se limpia por seguridad.
        var safe = string.Concat(id.Where(char.IsLetterOrDigit));
        return Path.Combine(_directory, safe + ".json");
    }
}
