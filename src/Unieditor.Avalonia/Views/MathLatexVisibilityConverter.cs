using System.Globalization;
using Avalonia.Data.Converters;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Converts a LaTeX string to a boolean indicating whether it contains renderable content.
/// Two shared instances cover the complementary visibility checks used by the math block
/// view: hiding an empty formula preview and showing the placeholder instead.
/// </summary>
public sealed class MathLatexVisibilityConverter : IValueConverter
{
    public static readonly MathLatexVisibilityConverter HasContent = new(requiresContent: true);

    public static readonly MathLatexVisibilityConverter IsEmpty = new(requiresContent: false);

    private readonly bool _requiresContent;

    private MathLatexVisibilityConverter(bool requiresContent)
    {
        _requiresContent = requiresContent;
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool hasContent = value is string latex && !string.IsNullOrWhiteSpace(latex);
        return _requiresContent ? hasContent : !hasContent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
