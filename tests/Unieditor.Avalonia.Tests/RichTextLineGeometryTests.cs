using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class RichTextLineGeometryTests
{
    [AvaloniaFact]
    public void HitTestingMatchesCaretRectsAcrossRuns()
    {
        var content = RichTextLineTestSupport.MixedContent();
        var line = RichTextLineTestSupport.CreateMeasured(content);
        int length = content.Length;
        double previousX = double.NegativeInfinity;
        for (int offset = 0; offset <= length; offset++)
        {
            var caret = line.GetCaretRect(offset);
            Assert.True(caret.Height > 0, $"offset {offset}");
            Assert.True(caret.X >= previousX, $"offset {offset}: {caret.X} < {previousX}");
            previousX = caret.X;
            var point = new Point(caret.X, caret.Y + caret.Height / 2);
            Assert.Equal(offset, line.GetOffsetFromPoint(point));
        }

        Assert.Equal(0, line.GetOffsetFromPoint(new Point(-50, 5)));
        Assert.Equal(length, line.GetOffsetFromPoint(new Point(10000, 5)));
        Assert.Equal(line.GetCaretX(0), line.GetCaretX(-100));
        Assert.Equal(line.GetCaretX(length), line.GetCaretX(length + 100));
    }

    [AvaloniaFact]
    public void SelectionRectsBoundsAndCompositionState()
    {
        var content = RichTextLineTestSupport.MixedContent();
        var line = RichTextLineTestSupport.CreateMeasured(content);
        int length = content.Length;
        var rects = line.GetSelectionRects(2, 9);
        Assert.NotEmpty(rects);
        Assert.All(rects, r => Assert.True(r.Width > 0 && r.Height > 0));
        var bounds = line.GetRangeBounds(2, 9);
        Assert.True(bounds.Width > 0);
        Assert.True(bounds.Height > 0);

        Assert.Empty(line.GetSelectionRects(5, 0));
        Assert.Equal(line.GetCaretRect(5), line.GetRangeBounds(5, 0));
        Assert.Empty(line.GetSelectionRects(length + 50, 10));
        Assert.Empty(line.GetSelectionRects(0, -3));
        Assert.NotEmpty(line.GetSelectionRects(length - 2, 100));
        Assert.NotEmpty(line.GetSelectionRects(-5, 10));
        Assert.True(line.GetRangeBounds(-5, 10).Width > 0);

        line.SelectionStart = 2;
        line.SelectionEnd = 11;
        line.CompositionStart = 4;
        line.CompositionLength = 3;
        line.SelectionBrush = Brushes.LightBlue;
        line.CompositionBrush = Brushes.LightGreen;
        line.HasCaret = true;
        line.CaretOffset = 5;
        line.CaretBrush = Brushes.Black;
        Assert.Equal(2, line.SelectionStart);
        Assert.Equal(11, line.SelectionEnd);
        Assert.Equal(4, line.CompositionStart);
        Assert.Equal(3, line.CompositionLength);
        Assert.True(line.GetRangeBounds(2, 9).Width > 0);
    }

    [AvaloniaFact]
    public void ReplacingContentRebuildsGeometryAndClampsOffsets()
    {
        var line = RichTextLineTestSupport.CreateMeasured(
            new RichTextContent(new[] { new InlineRun("first block text") }),
            width: 500);
        double firstWidth = line.DesiredSize.Width;
        Assert.True(firstWidth > 0);
        Assert.True(line.HasLayout);

        line.Content = new RichTextContent(new[] { new InlineRun("hi") });
        Assert.Equal(2, line.LogicalLength);
        Assert.False(line.HasLayout);
        line.Measure(new Size(500, double.PositiveInfinity));
        line.Arrange(new Rect(0, 0, 500, line.DesiredSize.Height));
        Assert.True(line.HasLayout);
        Assert.True(line.DesiredSize.Width < firstWidth);
        Assert.Equal(line.GetCaretRect(0), line.GetCaretRect(-50));
        Assert.Equal(line.GetCaretRect(2), line.GetCaretRect(999));
        Assert.Empty(line.GetSelectionRects(999, 5));
        Assert.NotEmpty(line.GetSelectionRects(-5, 10));
        Assert.True(line.GetRangeBounds(-5, 10).Width > 0);
        Assert.Equal(2, line.GetOffsetFromPoint(new Point(10000, 10000)));
    }

    [AvaloniaFact]
    public void InvalidColorsAndUnknownMarksBuildSafely()
    {
        var content = new RichTextContent(new[]
        {
            new InlineRun("bad colors", FontColor: "not-a-color", BackgroundColor: "#GGGGGG"),
            new InlineRun("bold", Bold: true),
            new InlineRun("italic", Italic: true),
        });
        var line = RichTextLineTestSupport.CreateMeasured(content);

        Assert.True(line.DesiredSize.Width > 0);
        Assert.True(line.DesiredSize.Height > 0);
        var bounds = line.GetRangeBounds(0, content.Length);
        Assert.True(bounds.Width > 0);
    }

    [AvaloniaFact]
    public void SelectionSpansWrappedLines()
    {
        var content = new RichTextContent(new[] { new InlineRun("one two three four five six seven") });
        var line = RichTextLineTestSupport.CreateMeasured(content, width: 90);
        Assert.True(line.LineCount > 1);

        var rects = line.GetSelectionRects(0, line.LogicalLength);
        Assert.True(rects.Count > 1);
        Assert.True(rects[^1].Y > rects[0].Y);
        var bounds = line.GetRangeBounds(0, line.LogicalLength);
        Assert.True(bounds.Height > rects[0].Height);
        Assert.True(bounds.Bottom >= rects[^1].Bottom);
    }
}
