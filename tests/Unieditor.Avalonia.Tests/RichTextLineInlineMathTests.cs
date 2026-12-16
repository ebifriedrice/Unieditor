using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class RichTextLineInlineMathTests
{
    private static InlineRun Atom(string latex) => new("\uFFFC", InlineMath: latex);

    private static RichTextContent Content(params InlineRun[] runs) => new(runs);

    [AvaloniaFact]
    public void InlineMathReservesMoreWidthThanPlainText()
    {
        var mathLine = RichTextLineTestSupport.CreateMeasured(
            Content(Atom("x^2")),
            width: 600,
            fontSize: 16);
        var plainLine = RichTextLineTestSupport.CreateMeasured(
            Content(new InlineRun("x")),
            width: 600,
            fontSize: 16);

        Assert.Equal(1, mathLine.LogicalLength);
        Assert.True(mathLine.HasLayout);
        Assert.Equal(1, mathLine.LineCount);
        Assert.True(mathLine.DesiredSize.Height > 0);
        Assert.True(mathLine.DesiredSize.Width > plainLine.DesiredSize.Width + 5, $"math={mathLine.DesiredSize.Width} plain={plainLine.DesiredSize.Width}");

        var before = mathLine.GetCaretRect(0);
        var after = mathLine.GetCaretRect(1);
        Assert.True(before.Height > 0);
        Assert.True(after.X > before.X);
    }

    [AvaloniaFact]
    public void TwoAtomsAndAtomsAtEdgesKeepLogicalGeometry()
    {
        var content = Content(
            new InlineRun("A "),
            Atom("x^2"),
            new InlineRun(" "),
            Atom("\\frac{1}{2}"),
            new InlineRun(" B"));
        var line = RichTextLineTestSupport.CreateMeasured(content, width: 600);
        Assert.Equal(7, line.LogicalLength);
        Assert.True(line.HasLayout);
        Assert.True(line.LineCount >= 1);

        double previousX = double.NegativeInfinity;
        for (int offset = 0; offset <= line.LogicalLength; offset++)
        {
            var caret = line.GetCaretRect(offset);
            Assert.True(caret.Height > 0, $"offset {offset}");
            Assert.True(caret.X >= previousX, $"offset {offset}: {caret.X} < {previousX}");
            previousX = caret.X;
        }

        Assert.True(line.GetRangeBounds(0, line.LogicalLength).Width > 0);

        var startAtom = RichTextLineTestSupport.CreateMeasured(
            Content(Atom("x^2"), new InlineRun(" tail")),
            width: 600);
        Assert.Equal(0, startAtom.GetOffsetFromPoint(new Point(-10, 5)));
        Assert.Equal(startAtom.LogicalLength, startAtom.GetOffsetFromPoint(new Point(10000, 5)));
        Assert.True(startAtom.GetCaretRect(1).X > startAtom.GetCaretRect(0).X);

        var endAtom = RichTextLineTestSupport.CreateMeasured(
            Content(new InlineRun("head "), Atom("x^2")),
            width: 600);
        Assert.Equal(0, endAtom.GetOffsetFromPoint(new Point(-10, 5)));
        Assert.Equal(endAtom.LogicalLength, endAtom.GetOffsetFromPoint(new Point(10000, 5)));
        Assert.True(endAtom.GetCaretRect(endAtom.LogicalLength).X > endAtom.GetCaretRect(5).X);
    }
}
