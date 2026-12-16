using Avalonia.Headless.XUnit;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class RichTextLineVerticalMoveTests
{
    [AvaloniaFact]
    public void WrappedTextMovesVerticallyAndPreservesGoalX()
    {
        var content = new RichTextContent(new[] { new InlineRun("one two three four five six seven eight nine ten") });
        var line = RichTextLineTestSupport.CreateMeasured(content, width: 100);
        Assert.True(line.LineCount > 1, $"line count {line.LineCount}");
        int length = line.LogicalLength;

        int startOffset = 2;
        double goalX = line.GetCaretX(startOffset);
        int offset = startOffset;
        int guard = 0;
        while (true)
        {
            double preservedGoal = goalX;
            bool moved = line.TryMoveVertically(offset, +1, ref goalX, out int next);
            Assert.Equal(preservedGoal, goalX);
            if (!moved)
            {
                Assert.Equal(offset, next);
                break;
            }

            Assert.NotEqual(offset, next);
            Assert.True(line.GetCaretRect(next).Y > line.GetCaretRect(offset).Y);
            offset = next;
            Assert.True(++guard < 100);
        }

        Assert.True(offset > startOffset);
        Assert.True(line.GetCaretRect(offset).Y > line.GetCaretRect(startOffset).Y);

        while (true)
        {
            double preservedGoal = goalX;
            bool moved = line.TryMoveVertically(offset, -1, ref goalX, out int next);
            Assert.Equal(preservedGoal, goalX);
            if (!moved)
            {
                Assert.Equal(offset, next);
                break;
            }

            Assert.True(line.GetCaretRect(next).Y < line.GetCaretRect(offset).Y);
            offset = next;
            Assert.True(++guard < 200);
        }

        Assert.Equal(startOffset, offset);
        Assert.Equal(line.GetCaretRect(0).Y, line.GetCaretRect(offset).Y);

        int movedDown = line.GetOffsetForVerticalMove(0, +1, out double resultX);
        Assert.True(movedDown > 0);
        Assert.Equal(line.GetCaretX(movedDown), resultX);

        double customGoal = line.GetCaretX(1);
        int movedWithGoal = line.GetOffsetForVerticalMove(0, +1, customGoal, out double customX);
        Assert.True(movedWithGoal > 0);
        Assert.Equal(line.GetCaretX(movedWithGoal), customX);

        Assert.Equal(line.GetCaretRect(length).X, line.GetCaretRect(length + 100).X);
    }

    [AvaloniaFact]
    public void VerticalMoveKeepsGoalAcrossShortLines()
    {
        var content = new RichTextContent(new[] { new InlineRun("wwwwwwwwww\nx\nwwwwwwwwww") });
        var line = RichTextLineTestSupport.CreateMeasured(content, width: 500);
        Assert.Equal(3, line.LineCount);

        double goalX = line.GetCaretX(8);
        Assert.True(line.TryMoveVertically(8, +1, ref goalX, out int middle));
        Assert.True(line.GetCaretRect(middle).Y > 0);
        Assert.Equal(goalX, line.GetCaretX(8));

        double savedGoal = goalX;
        Assert.True(line.TryMoveVertically(middle, +1, ref goalX, out int bottom));
        Assert.Equal(savedGoal, goalX);
        Assert.Equal(line.GetCaretRect(8).X, line.GetCaretX(bottom), precision: 1);
    }
}
