using System.Text;
using Golem.Core.Models;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Golem.Core.Services;

/// <summary>Lee archivos adjuntos (texto, código, PDF...) y extrae su contenido como texto.</summary>
public static class AttachmentReader
{
    /// <summary>Máximo de caracteres por archivo, para no desbordar el contexto del modelo.</summary>
    public const int MaxCharacters = 120_000;

    /// <summary>Tamaño máximo de una imagen adjunta.</summary>
    public const long MaxImageBytes = 15 * 1024 * 1024;

    /// <summary>Imágenes admitidas y su tipo MIME.</summary>
    public static readonly IReadOnlyDictionary<string, string> ImageTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
        [".bmp"] = "image/bmp"
    };

    public static IEnumerable<string> ImageExtensions => ImageTypes.Keys.Select(k => k.TrimStart('.'));

    /// <summary>Extensiones que se ofrecen en el selector de archivos.</summary>
    public static readonly string[] SupportedExtensions =
    [
        "txt", "md", "markdown", "pdf", "csv", "tsv", "json", "xml", "yaml", "yml", "toml", "ini", "log",
        "html", "htm", "css", "js", "ts", "jsx", "tsx", "cs", "csproj", "xaml", "axaml", "py", "java",
        "kt", "c", "h", "cpp", "hpp", "go", "rs", "rb", "php", "swift", "lua", "sql", "sh", "ps1", "bat",
        "cmd", "r", "dart", "vue", "svelte", "gradle", "cfg", "conf", "env", "gitignore", "dockerfile"
    ];

    public static Attachment Read(string path)
    {
        var name = Path.GetFileName(path);

        if (ImageTypes.TryGetValue(Path.GetExtension(path), out var mime))
        {
            var info = new FileInfo(path);
            if (info.Length > MaxImageBytes)
                throw new InvalidDataException($"Image larger than {MaxImageBytes / (1024 * 1024)} MB");

            return new Attachment
            {
                Name = name,
                ImageBase64 = Convert.ToBase64String(File.ReadAllBytes(path)),
                MimeType = mime
            };
        }

        var text = Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase)
            ? ReadPdf(path)
            : ReadText(path);

        var truncated = text.Length > MaxCharacters;
        if (truncated) text = text[..MaxCharacters];

        return new Attachment { Name = name, Content = text.Trim(), Truncated = truncated };
    }

    private static string ReadPdf(string path)
    {
        var text = new StringBuilder();
        using var document = PdfDocument.Open(path);
        foreach (var page in document.GetPages())
        {
            text.AppendLine(ContentOrderTextExtractor.GetText(page));
            text.AppendLine();
            if (text.Length > MaxCharacters) break;
        }
        return text.ToString();
    }

    private static string ReadText(string path)
    {
        var bytes = File.ReadAllBytes(path);

        // Un archivo con bytes nulos no es texto (imagen, ejecutable, zip...).
        var sample = bytes.AsSpan(0, Math.Min(bytes.Length, 8000));
        if (sample.IndexOf((byte)0) >= 0)
            throw new NotSupportedException("Binary file");

        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
