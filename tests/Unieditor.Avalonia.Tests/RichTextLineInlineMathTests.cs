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
}
