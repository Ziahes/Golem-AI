using System.Diagnostics;
using Golem.Core.Services;
using Microsoft.Win32;

namespace Golem.App.Services;

/// <summary>Cómo está instalado Golem en este equipo.</summary>
public enum InstallKind
{
    /// <summary>No se puede actualizar solo (otro sistema o una compilación de desarrollo).</summary>
    Unsupported,
    /// <summary>Instalado con el instalador, solo para el usuario actual.</summary>
    InstalledForUser,
    /// <summary>Instalado con el instalador, para todos los usuarios.</summary>
    InstalledForAll,
    /// <summary>Ejecutable suelto.</summary>
    Portable
}

/// <summary>Descarga e instala versiones nuevas de Golem.</summary>
public static class AppUpdater
{
    // Debe coincidir con AppId de installer/golem.iss.
    private const string UninstallKey =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F1C2B7E-4A3D-4E8B-9C21-0D5A7E3F9B42}_is1";

    /// <summary>Argumento con el que la nueva versión espera a que se cierre la anterior.</summary>
    public const string WaitPidArgument = "--wait-pid=";

    public static InstallKind DetectInstallKind()
    {
        if (!(OperatingSystem.IsWindows() || OperatingSystem.IsLinux()) || Environment.ProcessPath is not { } exe)
            return InstallKind.Unsupported;

        // Con "dotnet run" o desde Visual Studio, Golem.dll está junto al ejecutable: no se toca.
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "Golem.dll")))
            return InstallKind.Unsupported;

        // En Linux solo existe la versión portable.
        if (OperatingSystem.IsLinux()) return InstallKind.Portable;

        if (OperatingSystem.IsWindows())
        {
            var folder = Path.GetDirectoryName(exe) ?? string.Empty;
            if (SameFolder(InstallLocation(RegistryHive.CurrentUser), folder)) return InstallKind.InstalledForUser;
            if (SameFolder(InstallLocation(RegistryHive.LocalMachine), folder)) return InstallKind.InstalledForAll;
        }
        return InstallKind.Portable;
    }

    private static string? InstallLocation(RegistryHive hive)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = root.OpenSubKey(UninstallKey);
            return key?.GetValue("InstallLocation") as string;
        }
        catch
        {
            return null;
        }
    }

    private static bool SameFolder(string? a, string b) =>
        !string.IsNullOrWhiteSpace(a)
        && string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'),
            StringComparison.OrdinalIgnoreCase);

    /// <summary>El archivo que hay que descargar según cómo esté instalado Golem.</summary>
    public static UpdateAsset? AssetFor(UpdateInfo update, InstallKind kind) => kind switch
    {
        InstallKind.InstalledForUser or InstallKind.InstalledForAll => update.Installer,
        InstallKind.Portable => OperatingSystem.IsLinux() ? update.LinuxPortable : update.Portable,
        _ => null
    };

    /// <summary>Dónde se guarda la descarga.</summary>
    public static string DownloadPathFor(UpdateAsset asset, InstallKind kind) =>
        kind == InstallKind.Portable
            // Junto al ejecutable, para poder cambiarlo con un simple "mover".
            ? Path.Combine(Path.GetDirectoryName(Environment.ProcessPath!)!, asset.Name + ".download")
            : Path.Combine(Path.GetTempPath(), asset.Name);

    /// <summary>Descarga un archivo informando del progreso (0 a 1).</summary>
    public static async Task DownloadAsync(HttpClient http, UpdateAsset asset, string destination,
        IProgress<double> progress, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, asset.Url);
        request.Headers.UserAgent.ParseAdd("Golem-AI");

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? asset.Size;
        var temp = destination + ".part";
        try
        {
            await using (var source = await response.Content.ReadAsStreamAsync(ct))
            await using (var target = File.Create(temp))
            {
                var buffer = new byte[81920];
                long received = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, ct)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), ct);
                    received += read;
                    if (total > 0) progress.Report((double)received / total);
                }
            }

            File.Move(temp, destination, overwrite: true);
        }
        catch
        {
            TryDelete(temp);
            throw;
        }
    }

    /// <summary>
    /// Deja lista la nueva versión y la lanza. Después, Golem debe cerrarse enseguida.
    /// </summary>
    public static void Launch(string downloaded, InstallKind kind)
    {
        var pid = Environment.ProcessId;

        if (kind == InstallKind.Portable)
        {
            // Windows permite renombrar un ejecutable en uso: el actual pasa a .old y el nuevo ocupa su sitio.
            var exe = Environment.ProcessPath!;
            var old = exe + ".old";
            TryDelete(old);
            File.Move(exe, old);
            try
            {
                File.Move(downloaded, exe);
            }
            catch
            {
                File.Move(old, exe); // se deja todo como estaba
                throw;
            }

            // En Linux el archivo descargado no tiene permiso de ejecución.
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(exe, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                                          | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                                          | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

            Process.Start(new ProcessStartInfo(exe, WaitPidArgument + pid) { UseShellExecute = false });
            return;
        }

        // Instalación silenciosa en el mismo ámbito (usuario o todos); el instalador vuelve a abrir Golem.
        var scope = kind == InstallKind.InstalledForAll ? "/ALLUSERS" : "/CURRENTUSER";
        Process.Start(new ProcessStartInfo(downloaded, $"/SILENT /SUPPRESSMSGBOXES /NORESTART /SP- {scope}")
        {
            UseShellExecute = true
        });
    }

    /// <summary>Borra el ejecutable anterior que quedó tras actualizar la versión portable.</summary>
    public static void CleanupPreviousVersion()
    {
        if (Environment.ProcessPath is { } exe) TryDelete(exe + ".old");
    }

    /// <summary>Si la arrancó la versión anterior, espera (como mucho 15 s) a que esta se cierre.</summary>
    public static void WaitForPreviousInstance(string[] args)
    {
        var arg = args.FirstOrDefault(a => a.StartsWith(WaitPidArgument, StringComparison.Ordinal));
        if (arg is null || !int.TryParse(arg[WaitPidArgument.Length..], out var pid)) return;

        try
        {
            using var previous = Process.GetProcessById(pid);
            previous.WaitForExit(TimeSpan.FromSeconds(15));
        }
        catch
        {
            // Ya se había cerrado.
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Si sigue en uso se borrará la próxima vez.
        }
    }
}
