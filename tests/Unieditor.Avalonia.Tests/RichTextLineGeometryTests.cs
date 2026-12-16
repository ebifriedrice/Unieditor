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
}
