using System.Globalization;
using Avalonia.Data.Converters;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Maps semantic toolbar item keys to their compact display glyph. The view model keeps
/// transport-independent keys and accessible labels; this converter supplies the visual
/// shorthand without coupling the view model to presentation glyphs.
/// </summary>
public sealed class ToolbarGlyphConverter : IValueConverter
{
    public static readonly ToolbarGlyphConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return (value as string) switch
        {
            "bold" => "B",
            "italic" => "I",
            "underline" => "U",
            "strikethrough" => "S",
            "code" => "</>",
            null => string.Empty,
            _ => value,
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
