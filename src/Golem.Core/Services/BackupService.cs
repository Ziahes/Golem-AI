using System.IO.Compression;

namespace Golem.Core.Services;

/// <summary>
/// Copias de seguridad de todo Golem en un solo archivo .zip: ajustes (con conexiones, perfiles y
/// proyectos), memoria y conversaciones.
/// </summary>
public static class BackupService
{
    public const string Extension = "golem-backup.zip";

    private static readonly string[] RootFiles = ["settings.json", "memory.json"];
    private const string ConversationsFolder = "conversations";

    /// <summary>Crea la copia en <paramref name="destination"/>.</summary>
    public static void Create(string destination, string? dataDirectory = null)
    {
        var dir = dataDirectory ?? AppPaths.DataDirectory;
        var temp = destination + ".tmp";
        if (File.Exists(temp)) File.Delete(temp);

        using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
        {
            foreach (var name in RootFiles)
            {
                var path = Path.Combine(dir, name);
                if (File.Exists(path)) zip.CreateEntryFromFile(path, name);
            }

            var conversations = Path.Combine(dir, ConversationsFolder);
            if (Directory.Exists(conversations))
                foreach (var file in Directory.EnumerateFiles(conversations, "*.json"))
                    zip.CreateEntryFromFile(file, $"{ConversationsFolder}/{Path.GetFileName(file)}");
        }

        File.Move(temp, destination, overwrite: true);
    }

    /// <summary>¿Parece una copia de Golem? (tiene ajustes o conversaciones)</summary>
    public static bool IsBackup(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            return zip.Entries.Any(e => e.FullName == "settings.json"
                                        || e.FullName.StartsWith(ConversationsFolder + "/", StringComparison.Ordinal));
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>
    /// Sustituye los datos actuales por los de la copia. Antes guarda lo que hubiera en
    /// "backups/antes-de-restaurar-….zip" dentro de la carpeta de datos. Devuelve esa ruta.
    /// </summary>
    public static string Restore(string source, string? dataDirectory = null)
    {
        var dir = dataDirectory ?? AppPaths.DataDirectory;
        if (!IsBackup(source)) throw new InvalidDataException("Not a Golem backup.");

        var safety = Path.Combine(dir, "backups", $"before-restore-{DateTime.Now:yyyyMMdd-HHmmss}.{Extension}");
        Directory.CreateDirectory(Path.GetDirectoryName(safety)!);
        Create(safety, dir);

        // Se borra lo actual y se extrae la copia (solo los archivos que Golem conoce).
        foreach (var name in RootFiles)
        {
            var path = Path.Combine(dir, name);
            if (File.Exists(path)) File.Delete(path);
        }
        var conversations = Path.Combine(dir, ConversationsFolder);
        Directory.CreateDirectory(conversations);
        foreach (var file in Directory.EnumerateFiles(conversations, "*.json"))
            File.Delete(file);

        using var zip = ZipFile.OpenRead(source);
        foreach (var entry in zip.Entries)
        {
            var isRoot = RootFiles.Contains(entry.FullName);
            var isConversation = entry.FullName.StartsWith(ConversationsFolder + "/", StringComparison.Ordinal)
                                 && entry.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                                 && !entry.Name.Contains("..");
            if (!isRoot && !isConversation) continue;

            var target = isRoot ? Path.Combine(dir, entry.FullName) : Path.Combine(conversations, entry.Name);
            entry.ExtractToFile(target, overwrite: true);
        }

        return safety;
    }
}
