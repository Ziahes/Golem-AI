using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Golem.Core.Models;

namespace Golem.Core.Services;

/// <summary>Resultado de ejecutar una herramienta: lo que se devuelve a la IA.</summary>
public sealed record ToolResult(bool Success, string Output);

/// <summary>Argumentos de una herramienta ya leídos del JSON.</summary>
public sealed class ToolArguments
{
    private readonly Dictionary<string, JsonElement> _values = new(StringComparer.OrdinalIgnoreCase);

    public ToolArguments(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return;
            foreach (var property in doc.RootElement.EnumerateObject())
                _values[property.Name] = property.Value.Clone();
        }
        catch (JsonException)
        {
            // Argumentos mal formados: las herramientas avisarán de lo que falte.
        }
    }

    public string? String(string name) => _values.TryGetValue(name, out var value)
        ? value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => value.ToString()
        }
        : null;

    public bool Bool(string name) => _values.TryGetValue(name, out var value)
        && (value.ValueKind == JsonValueKind.True
            || value.ValueKind == JsonValueKind.String && bool.TryParse(value.GetString(), out var parsed) && parsed);
}

/// <summary>
/// Herramientas de archivos que se ofrecen a la IA. Todo queda limitado a la carpeta de trabajo:
/// cualquier ruta que salga de ella se rechaza.
/// </summary>
public sealed class WorkspaceTools
{
    public const string ListDirectory = "list_directory";
    public const string ReadFile = "read_file";
    public const string WriteFile = "write_file";
    public const string EditFile = "edit_file";
    public const string CreateDirectory = "create_directory";
    public const string MovePath = "move_path";
    public const string DeletePath = "delete_path";
    public const string SearchFiles = "search_files";
    public const string RunCommand = "run_command";

    private const int MaxReadChars = 100_000;
    private const int MaxListEntries = 300;
    private const int MaxListDepth = 4;
    private const int MaxSearchMatches = 100;
    private const long MaxSearchFileSize = 2 * 1024 * 1024;
    private const int MaxCommandOutput = 20_000;
    private static readonly string[] SkippedFolders = [".git", "node_modules", ".vs", "bin", "obj"];

    private readonly string _root;

    public WorkspaceTools(string root)
    {
        _root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public string Root => _root;

    /// <summary>¿La herramienta cambia algo en el disco? (las que pueden necesitar confirmación)</summary>
    public static bool IsModifying(string name) =>
        name is WriteFile or EditFile or CreateDirectory or MovePath or DeletePath or RunCommand;

    /// <summary>Intérprete de comandos del sistema (PowerShell en Windows, bash en el resto).</summary>
    public static string ShellName => OperatingSystem.IsWindows() ? "PowerShell" : "bash";

    public static IReadOnlyList<ToolDefinition> Definitions { get; } =
    [
        new(ListDirectory,
            "List the files and folders inside a folder of the workspace.",
            Schema(new()
            {
                ["path"] = Prop("string", "Folder relative to the workspace root. Use \".\" for the root."),
                ["recursive"] = Prop("boolean", "Also list subfolders (up to 4 levels).")
            })),
        new(ReadFile,
            "Read the full text content of a file in the workspace.",
            Schema(new() { ["path"] = Prop("string", "File path relative to the workspace root.") }, "path")),
        new(WriteFile,
            "Create a new file or completely replace an existing file with the given content. Parent folders are created automatically.",
            Schema(new()
            {
                ["path"] = Prop("string", "File path relative to the workspace root."),
                ["content"] = Prop("string", "The complete content of the file.")
            }, "path", "content")),
        new(EditFile,
            "Edit an existing file by replacing one exact piece of text with new text. old_text must appear exactly once in the file. Read the file first.",
            Schema(new()
            {
                ["path"] = Prop("string", "File path relative to the workspace root."),
                ["old_text"] = Prop("string", "The exact text to replace, including whitespace."),
                ["new_text"] = Prop("string", "The text to put in its place.")
            }, "path", "old_text", "new_text")),
        new(CreateDirectory,
            "Create a folder (and any missing parent folders) in the workspace.",
            Schema(new() { ["path"] = Prop("string", "Folder path relative to the workspace root.") }, "path")),
        new(MovePath,
            "Move or rename a file or folder inside the workspace.",
            Schema(new()
            {
                ["source"] = Prop("string", "Current path relative to the workspace root."),
                ["destination"] = Prop("string", "New path relative to the workspace root.")
            }, "source", "destination")),
        new(DeletePath,
            "Delete a file or folder in the workspace (it goes to the recycle bin).",
            Schema(new() { ["path"] = Prop("string", "Path relative to the workspace root.") }, "path")),
        new(SearchFiles,
            "Search for a text in the files of the workspace and return the matching lines with their file and line number.",
            Schema(new()
            {
                ["query"] = Prop("string", "Text to search for (case-insensitive)."),
                ["path"] = Prop("string", "Folder to search in, relative to the workspace root. Defaults to the root."),
                ["file_pattern"] = Prop("string", "Optional file name pattern, for example \"*.cs\" or \"*.md\".")
            }, "query")),
        new(RunCommand,
            $"Run a {ShellName} command in the workspace folder and return its output. Use it to build or run code, use git, or other tasks the file tools cannot do. Commands must not wait for user input.",
            Schema(new()
            {
                ["command"] = Prop("string", $"The {ShellName} command to run."),
                ["timeout_seconds"] = Prop("integer", "Maximum time to wait, in seconds (default 60, maximum 300).")
            }, "command"))
    ];

    /// <summary>Texto que se añade a las instrucciones para que la IA sepa que puede usar las herramientas.</summary>
    public string SystemInstructions =>
        $"You have access to a workspace folder on the user's computer: \"{_root}\". " +
        "Use the provided tools to list, read, search, create, edit, move and delete files and folders inside it whenever the user asks you to work with files. " +
        $"You can also run {ShellName} commands in that folder. " +
        "All paths are relative to the workspace root. Do not just show file contents in the chat when the user asks you to create or change a file: use the tools. " +
        "Before editing a file, read it. After using tools, briefly tell the user what you did.";

    /// <summary>Ejecuta una herramienta (los comandos, de forma asíncrona y cancelable).</summary>
    public Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken ct) =>
        call.Name == RunCommand
            ? RunCommandAsync(new ToolArguments(call.Arguments), ct)
            : Task.Run(() => Execute(call), ct);

    public ToolResult Execute(ToolCall call)
    {
        var args = new ToolArguments(call.Arguments);
        try
        {
            return call.Name switch
            {
                ListDirectory => List(args.String("path") ?? ".", args.Bool("recursive")),
                ReadFile => Read(Required(args, "path")),
                WriteFile => Write(Required(args, "path"), args.String("content") ?? string.Empty),
                EditFile => Edit(Required(args, "path"), Required(args, "old_text", allowEmpty: false),
                    args.String("new_text") ?? string.Empty),
                CreateDirectory => MakeDirectory(Required(args, "path")),
                MovePath => Move(Required(args, "source"), Required(args, "destination")),
                DeletePath => Delete(Required(args, "path")),
                SearchFiles => Search(Required(args, "query"), args.String("path") ?? ".", args.String("file_pattern")),
                _ => new ToolResult(false, $"Unknown tool: {call.Name}")
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or InvalidOperationException or NotSupportedException)
        {
            return new ToolResult(false, "Error: " + ex.Message);
        }
    }

    // ───────────────────────── Rutas ─────────────────────────

    /// <summary>Convierte una ruta relativa en absoluta y comprueba que no sale de la carpeta de trabajo.</summary>
    public string Resolve(string relative)
    {
        var trimmed = relative.Trim().Trim('"');
        if (trimmed is "" or "." or "/" or "\\") return _root;

        // "/notas.txt" se entiende como relativa a la carpeta de trabajo, no a la raíz del disco.
        if (!Path.IsPathFullyQualified(trimmed)) trimmed = trimmed.TrimStart('/', '\\');

        var full = Path.GetFullPath(Path.IsPathFullyQualified(trimmed) ? trimmed : Path.Combine(_root, trimmed));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!string.Equals(full, _root, comparison)
            && !full.StartsWith(_root + Path.DirectorySeparatorChar, comparison))
            throw new InvalidOperationException($"The path \"{relative}\" is outside the workspace folder.");

        return full;
    }

    /// <summary>Ruta relativa para mostrar (con barras normales).</summary>
    public string Relative(string full)
    {
        var relative = Path.GetRelativePath(_root, full).Replace('\\', '/');
        return relative == "." ? "/" : relative;
    }

    private static string Required(ToolArguments args, string name, bool allowEmpty = false)
    {
        var value = args.String(name);
        if (value is null || (!allowEmpty && value.Length == 0))
            throw new ArgumentException($"Missing required argument \"{name}\".");
        return value;
    }

    // ───────────────────────── Herramientas ─────────────────────────

    private ToolResult List(string path, bool recursive)
    {
        var folder = Resolve(path);
        if (!Directory.Exists(folder)) return new ToolResult(false, $"Error: folder \"{path}\" does not exist.");

        var lines = new List<string>();
        var truncated = false;

        void Walk(string current, int depth)
        {
            var info = new DirectoryInfo(current);
            foreach (var entry in info.EnumerateFileSystemInfos().OrderBy(e => e is FileInfo).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (lines.Count >= MaxListEntries)
                {
                    truncated = true;
                    return;
                }

                var indent = new string(' ', depth * 2);
                if (entry is DirectoryInfo dir)
                {
                    lines.Add($"{indent}{dir.Name}/");
                    if (recursive && depth + 1 < MaxListDepth && !SkippedFolders.Contains(dir.Name, StringComparer.OrdinalIgnoreCase))
                        Walk(dir.FullName, depth + 1);
                }
                else if (entry is FileInfo file)
                {
                    lines.Add($"{indent}{file.Name} ({FormatSize(file.Length)})");
                }
            }
        }

        Walk(folder, 0);
        if (lines.Count == 0) return new ToolResult(true, $"The folder \"{Relative(folder)}\" is empty.");
        if (truncated) lines.Add($"… (stopped after {MaxListEntries} entries)");
        return new ToolResult(true, $"Contents of \"{Relative(folder)}\":\n" + string.Join('\n', lines));
    }

    private ToolResult Read(string path)
    {
        var file = Resolve(path);
        if (!File.Exists(file)) return new ToolResult(false, $"Error: file \"{path}\" does not exist.");

        var text = File.ReadAllText(file);
        if (text.Contains('\0')) return new ToolResult(false, $"Error: \"{path}\" is a binary file and cannot be read as text.");

        if (text.Length > MaxReadChars)
            return new ToolResult(true, text[..MaxReadChars] + $"\n… (file truncated: showing the first {MaxReadChars} of {text.Length} characters)");
        return new ToolResult(true, text);
    }

    private ToolResult Write(string path, string content)
    {
        var file = Resolve(path);
        if (Directory.Exists(file)) return new ToolResult(false, $"Error: \"{path}\" is a folder.");

        var existed = File.Exists(file);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content, new UTF8Encoding(false));
        return new ToolResult(true, $"{(existed ? "Replaced" : "Created")} \"{Relative(file)}\" ({FormatSize(new FileInfo(file).Length)}).");
    }

    private ToolResult Edit(string path, string oldText, string newText)
    {
        var file = Resolve(path);
        if (!File.Exists(file)) return new ToolResult(false, $"Error: file \"{path}\" does not exist.");

        var text = File.ReadAllText(file);

        // Si el archivo usa saltos de línea de Windows y el modelo escribió "\n", se adaptan.
        if (!text.Contains(oldText) && text.Contains("\r\n"))
        {
            oldText = oldText.Replace("\r\n", "\n").Replace("\n", "\r\n");
            newText = newText.Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        var count = CountOccurrences(text, oldText);
        if (count == 0) return new ToolResult(false, $"Error: old_text was not found in \"{path}\". Read the file and copy the text exactly.");
        if (count > 1) return new ToolResult(false, $"Error: old_text appears {count} times in \"{path}\". Include more surrounding text so it is unique.");

        var index = text.IndexOf(oldText, StringComparison.Ordinal);
        File.WriteAllText(file, text[..index] + newText + text[(index + oldText.Length)..], new UTF8Encoding(false));
        return new ToolResult(true, $"Edited \"{Relative(file)}\".");
    }

    private ToolResult MakeDirectory(string path)
    {
        var folder = Resolve(path);
        if (File.Exists(folder)) return new ToolResult(false, $"Error: \"{path}\" is an existing file.");
        var existed = Directory.Exists(folder);
        Directory.CreateDirectory(folder);
        return new ToolResult(true, existed ? $"The folder \"{Relative(folder)}\" already existed." : $"Created folder \"{Relative(folder)}\".");
    }

    private ToolResult Move(string source, string destination)
    {
        var from = Resolve(source);
        var to = Resolve(destination);
        if (from == Root) return new ToolResult(false, "Error: the workspace folder itself cannot be moved.");
        if (File.Exists(to) || Directory.Exists(to)) return new ToolResult(false, $"Error: \"{destination}\" already exists.");

        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        if (File.Exists(from)) File.Move(from, to);
        else if (Directory.Exists(from)) Directory.Move(from, to);
        else return new ToolResult(false, $"Error: \"{source}\" does not exist.");

        return new ToolResult(true, $"Moved \"{Relative(from)}\" to \"{Relative(to)}\".");
    }

    private ToolResult Delete(string path)
    {
        var target = Resolve(path);
        if (target == Root) return new ToolResult(false, "Error: the workspace folder itself cannot be deleted.");
        if (!File.Exists(target) && !Directory.Exists(target)) return new ToolResult(false, $"Error: \"{path}\" does not exist.");

        var recycled = RecycleBin.Send(target);
        return new ToolResult(true, recycled
            ? $"Deleted \"{Relative(target)}\" (moved to the recycle bin)."
            : $"Deleted \"{Relative(target)}\" permanently (no recycle bin available).");
    }

    private ToolResult Search(string query, string path, string? pattern)
    {
        var folder = Resolve(path);
        if (!Directory.Exists(folder)) return new ToolResult(false, $"Error: folder \"{path}\" does not exist.");

        var options = new EnumerationOptions { RecurseSubdirectories = false, IgnoreInaccessible = true };
        var filePattern = string.IsNullOrWhiteSpace(pattern) ? "*" : pattern.Trim();
        var matches = new List<string>();
        var truncated = false;

        void Walk(string current)
        {
            foreach (var file in Directory.EnumerateFiles(current, filePattern, options))
            {
                if (matches.Count >= MaxSearchMatches) { truncated = true; return; }
                var info = new FileInfo(file);
                if (info.Length > MaxSearchFileSize) continue;

                string[] lines;
                try
                {
                    lines = File.ReadAllLines(file);
                }
                catch (IOException)
                {
                    continue;
                }
                if (lines.Any(l => l.Contains('\0'))) continue; // binario

                for (var i = 0; i < lines.Length && matches.Count < MaxSearchMatches; i++)
                {
                    if (!lines[i].Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
                    var text = lines[i].Trim();
                    if (text.Length > 200) text = text[..200] + "…";
                    matches.Add($"{Relative(file)}:{i + 1}: {text}");
                }
            }

            foreach (var dir in Directory.EnumerateDirectories(current, "*", options))
            {
                if (matches.Count >= MaxSearchMatches) { truncated = true; return; }
                if (!SkippedFolders.Contains(Path.GetFileName(dir), StringComparer.OrdinalIgnoreCase))
                    Walk(dir);
            }
        }

        Walk(folder);
        if (matches.Count == 0) return new ToolResult(true, $"No matches for \"{query}\".");
        if (truncated) matches.Add($"… (stopped after {MaxSearchMatches} matches)");
        return new ToolResult(true, string.Join('\n', matches));
    }

    private async Task<ToolResult> RunCommandAsync(ToolArguments args, CancellationToken ct)
    {
        var command = args.String("command");
        if (string.IsNullOrWhiteSpace(command)) return new ToolResult(false, "Error: missing required argument \"command\".");

        var seconds = int.TryParse(args.String("timeout_seconds"), out var t) ? Math.Clamp(t, 5, 300) : 60;

        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("powershell.exe")
            {
                ArgumentList = { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", command }
            }
            : new ProcessStartInfo("/bin/bash") { ArgumentList = { "-lc", command } };
        start.WorkingDirectory = _root;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.RedirectStandardInput = true;
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.StandardOutputEncoding = Encoding.UTF8;
        start.StandardErrorEncoding = Encoding.UTF8;

        using var process = new Process { StartInfo = start };
        var output = new StringBuilder();
        void Append(string? line)
        {
            if (line is null) return;
            lock (output)
            {
                if (output.Length < MaxCommandOutput) output.AppendLine(line);
            }
        }
        process.OutputDataReceived += (_, e) => Append(e.Data);
        process.ErrorDataReceived += (_, e) => Append(e.Data);

        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            return new ToolResult(false, $"Error: could not start {ShellName}: {ex.Message}");
        }

        process.StandardInput.Close(); // sin entrada: un comando que pida datos termina en vez de quedarse esperando
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        var timedOut = false;
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            timedOut = !ct.IsCancellationRequested;
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Ya había terminado.
            }
        }

        string text;
        lock (output) text = output.ToString().TrimEnd();
        if (text.Length >= MaxCommandOutput) text += "\n… (output truncated)";
        if (text.Length == 0) text = "(no output)";

        if (ct.IsCancellationRequested) return new ToolResult(false, "The user stopped the command.\n" + text);
        if (timedOut) return new ToolResult(false, $"The command did not finish in {seconds} seconds and was stopped.\n{text}");

        var code = process.ExitCode;
        return new ToolResult(code == 0, $"Exit code {code}\n{text}");
    }

    // ───────────────────────── Utilidades ─────────────────────────

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
            count++;
        return count;
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / (1024.0 * 1024):0.#} MB"
    };

    private static Dictionary<string, object> Prop(string type, string description) =>
        new() { ["type"] = type, ["description"] = description };

    private static Dictionary<string, object> Schema(Dictionary<string, object> properties, params string[] required) =>
        new()
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = required
        };
}

/// <summary>Envía archivos y carpetas a la papelera de reciclaje de Windows.</summary>
public static class RecycleBin
{
    /// <summary>Devuelve true si fue a la papelera y false si hubo que borrarlo del todo.</summary>
    public static bool Send(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            // En Linux se usa la papelera del escritorio (gio trash); si no está, se borra.
            if (TryGioTrash(path)) return true;
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
            else File.Delete(path);
            return false;
        }

        var operation = new ShFileOpStruct
        {
            wFunc = FoDelete,
            pFrom = path + "\0\0",
            fFlags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi
        };

        var result = SHFileOperation(ref operation);
        if (result != 0 || operation.fAnyOperationsAborted)
            throw new IOException($"Could not move \"{path}\" to the recycle bin (code {result}).");
        return true;
    }

    private static bool TryGioTrash(string path)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("gio") { ArgumentList = { "trash", path }, UseShellExecute = false, CreateNoWindow = true });
            if (process is null) return false;
            process.WaitForExit(10_000);
            return process.HasExited && process.ExitCode == 0 && !File.Exists(path) && !Directory.Exists(path);
        }
        catch
        {
            return false;
        }
    }

    private const uint FoDelete = 0x0003;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref ShFileOpStruct fileOp);
}
