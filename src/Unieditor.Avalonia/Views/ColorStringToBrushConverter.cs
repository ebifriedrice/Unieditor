using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Converts a document color attribute string such as <c>#337EA9</c> or an
/// <c>#AARRGGBB</c> translucent highlight into a brush for palette swatches. The converter
/// parses whatever value the view model supplies and owns no palette of its own, so the
/// color list stays data in the view model and the theme remains the only place that defines
/// chrome brushes.
/// </summary>
public sealed class ColorStringToBrushConverter : IValueConverter
{
    public static readonly ColorStringToBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string text &&
            !string.IsNullOrWhiteSpace(text) &&
            Color.TryParse(text, out var color))
        {
            return new SolidColorBrush(color);
        }

        return Brushes.Transparent;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
