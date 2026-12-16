using System.Globalization;
using Avalonia.Data.Converters;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Produces the empty-heading placeholder copy for a heading level, for example <c>Heading 1</c>.
/// </summary>
public sealed class HeadingPlaceholderConverter : IValueConverter
{
    public static readonly HeadingPlaceholderConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var level = value is int candidate ? Math.Clamp(candidate, 1, 6) : 1;
        return $"Heading {level}";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
