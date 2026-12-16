using Avalonia;
using Avalonia.Media;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Presentation;

namespace Unieditor.Avalonia.Tests;

internal static class RichTextLineTestSupport
{
    public static RichTextContent MixedContent() => new(new[]
    {
        new InlineRun("plain "),
        new InlineRun("bold", Bold: true),
        new InlineRun("italic", Italic: true),
        new InlineRun("code", Code: true),
        new InlineRun("link", Href: "https://example.com"),
        new InlineRun("color", FontColor: "#FF0000", BackgroundColor: "#00FF00"),
        new InlineRun("both", Underline: true, Strikethrough: true),
        new InlineRun("math", InlineMath: "x^2"),
    });

    public static RichTextLine CreateMeasured(RichTextContent content, double width = 600, double fontSize = 16)
    {
        var line = new RichTextLine
        {
            Content = content,
            FontSize = fontSize,
            CodeFontSize = fontSize + 2,
            LinkBrush = Brushes.Blue,
            CodeBackgroundBrush = Brushes.LightGray,
            CodeForegroundBrush = Brushes.DarkRed,
            Foreground = Brushes.Black,
        };
        line.Measure(new Size(width, double.PositiveInfinity));
        line.Arrange(new Rect(0, 0, width, line.DesiredSize.Height));
        return line;
    }
}
