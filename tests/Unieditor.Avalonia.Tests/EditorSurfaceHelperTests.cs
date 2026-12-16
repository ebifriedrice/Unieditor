using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceHelperTests
{
    [AvaloniaFact]
    public void HitTestCaretRectAndSelectionBoundsWorkAcrossNestedLists()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha beta"),
            BlockTestSupport.TextBlock(
                BlockTypes.BulletedList,
                "parent bullet",
                children: [BlockTestSupport.TextBlock(BlockTypes.NumberedList, "child number")]),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "second line"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 3);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Assert.NotNull(surface.ScrollViewer);
            Assert.NotNull(surface.RootBlockList);
            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var bullet = Assert.IsType<BulletedListBlockViewModel>(editor.Blocks[1]);
            var nested = Assert.IsType<NumberedListBlockViewModel>(Assert.Single(bullet.Children));
            var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            Assert.Same(paragraph, surface.FindBlock(new NodePath(0)));
            Assert.Same(nested, surface.FindBlock(new NodePath(1, 0)));

            var line = Assert.IsType<RichTextLine>(surface.FindLine(paragraph));
            Assert.True(surface.TryGetCaretRect(paragraph, 3, out var caretRect));
            Assert.True(caretRect.Height > 0);
            Assert.True(caretRect.Width > 0);
            var localCaret = line.GetCaretRect(3);
            var lineOrigin = line.TranslatePoint(default, surface);
            Assert.NotNull(lineOrigin);
            Assert.InRange(caretRect.X, lineOrigin.Value.X + localCaret.X - 0.01, lineOrigin.Value.X + localCaret.X + 0.01);
            Assert.InRange(caretRect.Y, lineOrigin.Value.Y + localCaret.Y - 0.01, lineOrigin.Value.Y + localCaret.Y + 0.01);

            var localPoint = new Point(5, line.Bounds.Height / 2);
            var expectedOffset = line.GetOffsetFromPoint(localPoint);
            var surfacePoint = line.TranslatePoint(localPoint, surface);
            Assert.NotNull(surfacePoint);
            Assert.True(surface.TryHitTest(surfacePoint.Value, out var hitParagraph));
            Assert.Equal(paragraph.Path, hitParagraph.Path);
            Assert.Equal(expectedOffset, hitParagraph.Offset);

            var caretPoint = new Point(localCaret.X + 0.25, localCaret.Y + localCaret.Height / 2);
            var caretSurfacePoint = line.TranslatePoint(caretPoint, surface);
            Assert.NotNull(caretSurfacePoint);
            Assert.True(surface.TryHitTest(caretSurfacePoint.Value, out var hitCaret));
            Assert.Equal(paragraph.Path, hitCaret.Path);
            Assert.Equal(line.GetOffsetFromPoint(caretPoint), hitCaret.Offset);

            var nestedLine = Assert.IsType<RichTextLine>(surface.FindLine(nested));
            var nestedLocalPoint = new Point(4, nestedLine.Bounds.Height / 2);
            var nestedExpectedOffset = nestedLine.GetOffsetFromPoint(nestedLocalPoint);
            var nestedSurfacePoint = nestedLine.TranslatePoint(nestedLocalPoint, surface);
            Assert.NotNull(nestedSurfacePoint);
            Assert.True(surface.TryHitTest(nestedSurfacePoint.Value, out var hitNested));
            Assert.Equal(nested.Path, hitNested.Path);
            Assert.Equal(nestedExpectedOffset, hitNested.Offset);

            Assert.False(surface.TryHitTest(new Point(surface.Bounds.Width - 1, surface.Bounds.Height - 1), out _));

            editor.SetSelection(new DocumentSelection(
                new DocumentPosition(paragraph.Path, 1),
                new DocumentPosition(second.Path, 4)));

            Assert.True(surface.TryGetSelectionBounds(out var selectionBounds));
            Assert.True(selectionBounds.Width > 0);
            Assert.True(selectionBounds.Height > 0);
            Assert.True(surface.TryGetCaretRect(paragraph, 1, out var firstCaret));
            Assert.True(surface.TryGetCaretRect(second, 4, out var lastCaret));
            Assert.True(selectionBounds.Top <= firstCaret.Top + 0.01);
            Assert.True(selectionBounds.Bottom >= lastCaret.Bottom - 0.01);

            editor.SetCaret(new DocumentPosition(new NodePath(0), 2));
            Assert.False(surface.TryGetSelectionBounds(out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BringCaretIntoViewScrollsConstrainedSurfaceAndBack()
    {
        var nodes = new List<Node>();
        for (var i = 0; i < 60; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"line {i}"));
        }

        var document = BlockTestSupport.Page(nodes.ToArray());
        var lastPath = new NodePath(59);
        var editor = BlockTestSupport.EditorAt(document, lastPath, 2);
        var window = TestThemeSupport.ShowEditor(editor, width: 500, height: 220);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.True(scrollViewer.Viewport.Height > 0);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            var lastBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[59]);

            surface.BringCaretIntoView();

            Assert.True(scrollViewer.Offset.Y > 0);
            var scrolledOffset = scrollViewer.Offset.Y;
            Assert.True(surface.TryGetCaretRect(lastBlock, 2, out var caretRect));
            Assert.InRange(caretRect.Top, 0, surface.Bounds.Height);
            Assert.InRange(caretRect.Bottom, 0, surface.Bounds.Height + 0.01);

            var firstBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            editor.SetCaret(new DocumentPosition(new NodePath(0), 0));
            surface.BringCaretIntoView();

            Assert.True(scrollViewer.Offset.Y < scrolledOffset);
            Assert.True(surface.TryGetCaretRect(firstBlock, 0, out var firstCaret));
            Assert.InRange(firstCaret.Top, 0, surface.Bounds.Height);
            Assert.InRange(firstCaret.Bottom, 0, surface.Bounds.Height + 0.01);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
