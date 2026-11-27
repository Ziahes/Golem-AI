using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace Golem.App.Converters;

/// <summary>Convierte una imagen en Base64 en un Bitmap para mostrarla (con caché).</summary>
public sealed class Base64ImageConverter : IValueConverter
{
    public static Base64ImageConverter Instance { get; } = new();

    // La caché se libera sola cuando la cadena Base64 deja de usarse.
    private static readonly ConditionalWeakTable<string, Bitmap> Cache = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string base64 || base64.Length == 0) return null;

        if (Cache.TryGetValue(base64, out var cached)) return cached;

        try
        {
            using var stream = new MemoryStream(System.Convert.FromBase64String(base64));
            var bitmap = Bitmap.DecodeToWidth(stream, 640);
            Cache.AddOrUpdate(base64, bitmap);
            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
