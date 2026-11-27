using System.Text.Json;
using Golem.Core.Models;

namespace Golem.Core.Services;

/// <summary>Carga y guarda los ajustes en settings.json.</summary>
public sealed class SettingsService
{
    private readonly string _path;

    public SettingsService(string? dataDirectory = null)
    {
        var dir = dataDirectory ?? AppPaths.DataDirectory;
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "settings.json");
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), GolemJson.Options);
                if (settings is not null)
                {
                    settings.EnsureDefaults();
                    return settings;
                }
            }
        }
        catch (Exception)
        {
            // Archivo dañado: se guarda una copia y se arranca con los valores por defecto.
            TryBackupCorruptFile();
        }

        return AppSettings.CreateDefault();
    }

    public void Save(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, GolemJson.Options);
        AppPaths.WriteAllTextAtomic(_path, json);
    }

    private void TryBackupCorruptFile()
    {
        try
        {
            File.Copy(_path, _path + ".broken", overwrite: true);
        }
        catch
        {
            // Si ni siquiera se puede copiar, no hay nada más que hacer.
        }
    }
}
