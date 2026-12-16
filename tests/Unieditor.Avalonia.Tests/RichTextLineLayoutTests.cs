using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class RichTextLineLayoutTests
{
    [AvaloniaFact]
    public void DefaultsAreNeutralAndNotFocusable()
    {
        var line = new RichTextLine();

        Assert.False(line.Focusable);
        Assert.Null(line.Content);
        Assert.Equal(16d, line.FontSize);
        Assert.Equal(TextWrapping.Wrap, line.TextWrapping);
        Assert.Equal(FontWeight.Bold, line.BoldFontWeight);
        Assert.Equal(FontStyle.Italic, line.ItalicFontStyle);
        Assert.True(double.IsNaN(line.LineHeight));
        Assert.True(double.IsNaN(line.CodeFontSize));
        Assert.Equal(-1, line.SelectionStart);
        Assert.Equal(-1, line.SelectionEnd);
        Assert.Equal(-1, line.CaretOffset);
        Assert.Equal(-1, line.CompositionStart);
        Assert.Equal(0, line.CompositionLength);
        Assert.Equal(1.5d, line.CaretWidth);
        Assert.False(line.HasCaret);
        Assert.Equal(0, line.LogicalLength);
        Assert.False(line.HasLayout);
    }

    [AvaloniaFact]
    public void MixedRunsMeasureAndArrange()
    {
        var content = RichTextLineTestSupport.MixedContent();
        var line = RichTextLineTestSupport.CreateMeasured(content);

        Assert.Equal(content.Length, line.LogicalLength);
        Assert.True(line.HasLayout);
        Assert.Equal(1, line.LineCount);
        Assert.True(line.DesiredSize.Height > 0);
        Assert.True(line.DesiredSize.Width > 0);
        Assert.True(line.DesiredSize.Width <= 600);
        Assert.True(line.GetCaretRect(0).Height > 0);
    }

    [AvaloniaFact]
    public void LargerCodeFontIncreasesLineHeight()
    {
        var content = new RichTextContent(new[] { new InlineRun("code", Code: true) });
        var normal = new RichTextLine { Content = content, FontSize = 16, CodeFontSize = 16 };
        normal.Measure(new Size(200, double.PositiveInfinity));
        var larger = new RichTextLine { Content = content, FontSize = 16, CodeFontSize = 28 };
        larger.Measure(new Size(200, double.PositiveInfinity));

        Assert.True(larger.DesiredSize.Height > normal.DesiredSize.Height);
        Assert.True(larger.GetCaretRect(0).Height > normal.GetCaretRect(0).Height);
    }

    [AvaloniaFact]
    public void LineHeightAndLetterSpacingAffectLayout()
    {
        var content = new RichTextContent(new[] { new InlineRun("abc") });
        var fixedHeight = new RichTextLine { Content = content, FontSize = 16, LineHeight = 30 };
        fixedHeight.Measure(new Size(200, double.PositiveInfinity));

        Assert.Equal(30d, fixedHeight.DesiredSize.Height, precision: 1);
        Assert.Equal(30d, fixedHeight.GetCaretRect(0).Height, precision: 1);

        var normal = new RichTextLine { Content = content, FontSize = 16 };
        normal.Measure(new Size(200, double.PositiveInfinity));
        var spaced = new RichTextLine { Content = content, FontSize = 16, LetterSpacing = 4 };
        spaced.Measure(new Size(200, double.PositiveInfinity));

        Assert.True(spaced.DesiredSize.Width > normal.DesiredSize.Width);
    }

    [AvaloniaFact]
    public void EmptyContentHasCaretGeometryAtOrigin()
    {
        var line = new RichTextLine
        {
            Content = RichTextContent.Empty,
            TextAlignment = TextAlignment.Center,
        };
        line.Measure(new Size(200, double.PositiveInfinity));
        line.Arrange(new Rect(0, 0, 200, line.DesiredSize.Height));

        Assert.Equal(0, line.LogicalLength);
        Assert.True(line.HasLayout);
        var caret = line.GetCaretRect(0);
        Assert.Equal(0, caret.X);
        Assert.Equal(0, caret.Y);
        Assert.True(caret.Height > 0);
        Assert.Equal(0, line.GetOffsetFromPoint(new Point(150, 50)));
        Assert.Empty(line.GetSelectionRects(0, 1));
        Assert.Equal(caret, line.GetRangeBounds(0, 0));
    }

    [AvaloniaFact]
    public void WrappingUsesFiniteConstraintWhileInfiniteWidthUsesNaturalWidth()
    {
        var content = new RichTextContent(new[] { new InlineRun("alpha beta gamma delta") });
        var natural = new RichTextLine { Content = content, FontSize = 16 };
        natural.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var constrained = new RichTextLine { Content = content, FontSize = 16 };
        constrained.Measure(new Size(70, double.PositiveInfinity));

        Assert.Equal(1, natural.LineCount);
        Assert.True(constrained.LineCount > 1);
        Assert.True(constrained.DesiredSize.Width <= 70);
        Assert.True(constrained.DesiredSize.Height > natural.DesiredSize.Height);
    }

    [AvaloniaFact]
    public void InlineMathPlaceholderKeepsLogicalLengthAndLayout()
    {
        var content = new RichTextContent(new[] { new InlineRun("\uFFFC", InlineMath: "x^2") });
        var line = RichTextLineTestSupport.CreateMeasured(content);

        Assert.Equal(1, line.LogicalLength);
        Assert.True(line.HasLayout);
        Assert.Equal(1, line.LineCount);
        Assert.True(line.DesiredSize.Height > 0);
        Assert.True(line.GetCaretRect(0).Height > 0);
        Assert.True(line.GetCaretRect(1).X >= line.GetCaretRect(0).X);
        Assert.True(line.GetOffsetFromPoint(new Point(0, 5)) >= 0);
    }

    [AvaloniaFact]
    public void ZeroWidthConstraintProducesFiniteDesiredSize()
    {
        var content = new RichTextContent(new[] { new InlineRun("ab cd") });
        var line = new RichTextLine { Content = content, FontSize = 16 };
        line.Measure(new Size(0, double.PositiveInfinity));
        line.Arrange(new Rect(0, 0, 0, line.DesiredSize.Height));

        Assert.Equal(0d, line.DesiredSize.Width);
        Assert.True(line.DesiredSize.Height > 0);
        Assert.True(line.GetCaretRect(0).Height > 0);
    }
}
