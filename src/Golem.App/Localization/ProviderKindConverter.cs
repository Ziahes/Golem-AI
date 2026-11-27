using System.Globalization;
using Avalonia.Data.Converters;
using Golem.Core.Models;

namespace Golem.App.Localization;

/// <summary>Muestra el tipo de motor con un nombre legible y traducido.</summary>
public sealed class ProviderKindConverter : IValueConverter
{
    public static ProviderKindConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        ProviderKind.Ollama => Loc.T("ProviderOllama"),
        ProviderKind.OpenAiCompatible => Loc.T("ProviderOpenAi"),
        _ => value?.ToString()
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
