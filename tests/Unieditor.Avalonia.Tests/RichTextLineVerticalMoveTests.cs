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

    [AvaloniaFact]
    public void MidWordWrappedLinesMoveWithoutSkippingLines()
    {
        var content = new RichTextContent(new[] { new InlineRun("abcdefghij") });
        var line = RichTextLineTestSupport.CreateMeasured(content, width: 40);
        Assert.Equal(3, line.LineCount);

        double goalX = 1000;
        int offset = 0;
        Assert.True(line.TryMoveVertically(offset, +1, ref goalX, out int secondLine));
        Assert.True(secondLine > 0);
        Assert.True(line.GetCaretRect(secondLine).Y > line.GetCaretRect(offset).Y);
        Assert.Equal(line.GetCaretRect(4).Y, line.GetCaretRect(secondLine).Y);
        Assert.Equal(1000, goalX);

        Assert.True(line.TryMoveVertically(secondLine, +1, ref goalX, out int thirdLine));
        Assert.True(line.GetCaretRect(thirdLine).Y > line.GetCaretRect(secondLine).Y);
        Assert.False(line.TryMoveVertically(thirdLine, +1, ref goalX, out int unchanged));
        Assert.Equal(thirdLine, unchanged);
        Assert.Equal(1000, goalX);

        Assert.True(line.TryMoveVertically(thirdLine, -1, ref goalX, out int backToSecond));
        Assert.Equal(line.GetCaretRect(secondLine).Y, line.GetCaretRect(backToSecond).Y);
        Assert.True(line.TryMoveVertically(backToSecond, -1, ref goalX, out int backToFirst));
        Assert.Equal(line.GetCaretRect(0).Y, line.GetCaretRect(backToFirst).Y);
        Assert.False(line.TryMoveVertically(backToFirst, -1, ref goalX, out int atTop));
        Assert.Equal(backToFirst, atTop);
    }

    [AvaloniaFact]
    public void NaNGoalInitializesFromCaretAndInvalidDirectionIsNoOp()
    {
        var content = new RichTextContent(new[] { new InlineRun("one two three four five") });
        var line = RichTextLineTestSupport.CreateMeasured(content, width: 80);
        Assert.True(line.LineCount > 1);

        double goalX = double.NaN;
        Assert.True(line.TryMoveVertically(3, +1, ref goalX, out int moved));
        Assert.Equal(line.GetCaretX(3), goalX, precision: 1);
        Assert.True(line.GetCaretRect(moved).Y > 0);

        Assert.False(line.TryMoveVertically(moved, 0, ref goalX, out int unchanged));
        Assert.Equal(moved, unchanged);
        Assert.Equal(moved, line.GetOffsetForVerticalMove(moved, 0, out _));
    }
}
