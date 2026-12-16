using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceInlineMathTests
{
    private static Node MathParagraph()
    {
        var delta = new TextDelta(
            new TextInsert("E = "),
            new TextInsert(
                InlineMathFormat.Placeholder,
                InlineMathFormat.CreateAttributes("mc^2")),
            new TextInsert(" is famous"));
        return BlockTestSupport.RichTextBlock(BlockTypes.Paragraph, delta);
    }

    private static EditorViewModel MathEditor(int caretOffset)
    {
        var document = BlockTestSupport.Page(MathParagraph());
        return BlockTestSupport.EditorAt(document, new NodePath(0), caretOffset);
    }

    private static RichTextLine FindFirstLine(EditorSurface surface)
    {
        surface.UpdateLayout();
        return Assert.IsType<RichTextLine>(
            surface.FindLine(InputTestSupport.BlockAt(surface.Editor!, 0)));
    }

    [AvaloniaFact]
    public void SurfaceParagraphWithInlineMathRendersAndGeometryWorks()
    {
        var editor = MathEditor(0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var line = FindFirstLine(surface);
            Assert.True(line.HasLayout);
            Assert.Equal("E = \uFFFC is famous".Length, line.LogicalLength);
            Assert.True(line.Bounds.Width > 0);
            Assert.True(line.Bounds.Height > 0);
            Assert.Contains(line.Content!.Runs, run => run.InlineMath == "mc^2");

            var atomBounds = line.GetRangeBounds(4, 1);
            Assert.True(atomBounds.Width > 0);
            Assert.True(atomBounds.Height > 0);
            var before = line.GetCaretRect(4);
            var after = line.GetCaretRect(5);
            Assert.True(after.X > before.X);
            Assert.True(before.Height > 0);

            var atomSurfacePoint = InputTestSupport.SurfacePoint(
                surface,
                line,
                new Point(atomBounds.X + atomBounds.Width * 0.25, atomBounds.Y + atomBounds.Height / 2));
            Assert.True(surface.TryHitTest(atomSurfacePoint, out var hitLeft));
            Assert.Equal(4, hitLeft.Offset);
            var atomRightPoint = InputTestSupport.SurfacePoint(
                surface,
                line,
                new Point(atomBounds.X + atomBounds.Width * 0.75, atomBounds.Y + atomBounds.Height / 2));
            Assert.True(surface.TryHitTest(atomRightPoint, out var hitRight));
            Assert.Equal(5, hitRight.Offset);

            editor.SetSelection(DocumentSelection.Create(new NodePath(0), 4, 5));
            Dispatcher.UIThread.RunJobs();
            surface.UpdateLayout();
            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal(4, block.SelectionStart);
            Assert.Equal(5, block.SelectionEnd);
            Assert.True(surface.TryGetSelectionBounds(out var selectionBounds));
            Assert.True(selectionBounds.Width > 0);
            Assert.True(selectionBounds.Height > 0);

            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Dispose();
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TypingAdjacentTextKeepsAtomAndBackspaceDeletesItAsOneUnit()
    {
        var editor = MathEditor(4);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            surface.UpdateLayout();

            InputTestSupport.TypeText(window, "X");
            surface.UpdateLayout();

            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal("E = X\uFFFC is famous", block.Content.Text);
            var atomRun = Assert.Single(block.Content.Runs, run => run.InlineMath is not null);
            Assert.Equal("\uFFFC", atomRun.Text);
            Assert.Equal("mc^2", atomRun.InlineMath);
            Assert.Equal(5, editor.Selection!.Start.Offset);
            Assert.True(FindFirstLine(surface).HasLayout);

            editor.SetCaret(new DocumentPosition(new NodePath(0), 6));
            surface.UpdateLayout();
            InputTestSupport.TypeText(window, "Y");
            surface.UpdateLayout();

            block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal("E = X\uFFFCY is famous", block.Content.Text);
            Assert.Single(block.Content.Runs, run => run.InlineMath is not null);
            Assert.Equal(7, editor.Selection!.Start.Offset);

            editor.SetCaret(new DocumentPosition(new NodePath(0), 6));
            surface.UpdateLayout();
            InputTestSupport.PressKey(window, Key.Back);
            surface.UpdateLayout();

            block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal("E = XY is famous", block.Content.Text);
            Assert.DoesNotContain(block.Content.Runs, run => run.InlineMath is not null);
            Assert.Equal(5, editor.Selection!.Start.Offset);
            var line = FindFirstLine(surface);
            Assert.True(line.HasLayout);
            Assert.Equal("E = XY is famous", line.Content!.Text);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TypingDollarDelimitedLatexCreatesRenderedAtom()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, string.Empty)),
            new NodePath(0),
            0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            surface.UpdateLayout();

            foreach (char character in "$x^2$")
            {
                InputTestSupport.TypeText(window, character.ToString());
            }

            surface.UpdateLayout();

            var block = InputTestSupport.BlockAt(editor, 0);
            Assert.Equal("\uFFFC", block.Content.Text);
            Assert.Equal(1, block.Content.Length);
            var atomRun = Assert.Single(block.Content.Runs);
            Assert.Equal("\uFFFC", atomRun.Text);
            Assert.Equal("x^2", atomRun.InlineMath);
            Assert.Equal(1, editor.Selection!.Start.Offset);
            Assert.Equal(1, block.CaretOffset);

            var line = FindFirstLine(surface);
            Assert.True(line.HasLayout);
            Assert.Equal(1, line.LogicalLength);
            Assert.Equal(1, line.LineCount);
            Assert.True(line.Bounds.Width > 0);
            Assert.True(line.Bounds.Height > 0);
            Assert.True(line.GetCaretRect(0).Height > 0);
            Assert.True(line.GetCaretRect(1).X > line.GetCaretRect(0).X);
            Assert.NotEmpty(line.GetSelectionRects(0, 1));

            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Dispose();
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
