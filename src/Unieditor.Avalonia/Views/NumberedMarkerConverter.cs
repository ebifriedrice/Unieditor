using System.Globalization;
using Avalonia.Data.Converters;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Formats a numbered list item's ordinal as the gutter marker text, for example <c>1.</c>.
/// </summary>
public sealed class NumberedMarkerConverter : IValueConverter
{
    public static readonly NumberedMarkerConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is int ordinal ? ordinal.ToString(culture) + "." : string.Empty;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
