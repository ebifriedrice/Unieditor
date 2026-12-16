using System.Globalization;
using Avalonia.Data.Converters;
using Unieditor.Core.Documents;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Maps a link card kind (the node type string) to the glyph shown in the thumbnail fallback
/// or the short label shown in the kind badge. Pass the converter parameter "label" for a
/// readable label; without a parameter the semantic glyph is returned.
/// </summary>
public sealed class LinkCardKindConverter : IValueConverter
{
    public static readonly LinkCardKindConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var kind = value as string;
        return string.Equals(parameter as string, "label", StringComparison.Ordinal)
            ? GetLabel(kind)
            : GetGlyph(kind);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    public static string GetGlyph(string? kind)
    {
        return kind switch
        {
            BlockTypes.Video => "▶",
            BlockTypes.Pdf => "PDF",
            BlockTypes.Bookmark => "↗",
            _ => "↗",
        };
    }

    public static string GetLabel(string? kind)
    {
        return kind switch
        {
            BlockTypes.Video => "Video",
            BlockTypes.Pdf => "PDF",
            BlockTypes.Bookmark => "Link",
            _ => "Link",
        };
    }
}
