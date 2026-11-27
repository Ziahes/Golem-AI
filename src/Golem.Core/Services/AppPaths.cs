namespace Golem.Core.Services;

/// <summary>Rutas donde Golem guarda sus datos (Windows: %APPDATA%\Golem-AI).</summary>
public static class AppPaths
{
    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Golem-AI");

    /// <summary>Escribe un archivo de forma segura: primero a .tmp y luego lo reemplaza.</summary>
    internal static void WriteAllTextAtomic(string path, string content)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, content);
        File.Move(tmp, path, overwrite: true);
    }
}
