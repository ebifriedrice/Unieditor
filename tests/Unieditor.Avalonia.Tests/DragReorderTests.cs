using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class DragReorderTests
{
    private static Point HandleCenterInView(UnieditorView view)
    {
        var rect = BlockOverlayTestSupport.ControlRectInView(view, view.GutterDragHandle);
        return rect.Center;
    }

    private static void HoverBlockTopText(Window window, UnieditorView view, BlockViewModel block)
    {
        var rect = BlockOverlayTestSupport.BlockRectInView(view, block);
        BlockOverlayTestSupport.MoveMouse(window, view, new Point(rect.Left + 60d, rect.Top + 20d));
        Assert.True(view.IsGutterVisible);
        Assert.Same(block, view.GutterBlock);
    }

    private static void MouseDown(Window window, UnieditorView view, Point pointInView)
    {
        window.MouseDown(
            BlockOverlayTestSupport.WindowPoint(view, window, pointInView),
            MouseButton.Left,
            RawInputModifiers.None);
        window.UpdateLayout();
    }

    private static void MouseDrag(Window window, UnieditorView view, Point pointInView)
    {
        window.MouseMove(
            BlockOverlayTestSupport.WindowPoint(view, window, pointInView),
            RawInputModifiers.LeftMouseButton);
        window.UpdateLayout();
    }

    private static void MouseUp(Window window, UnieditorView view, Point pointInView)
    {
        window.MouseUp(
            BlockOverlayTestSupport.WindowPoint(view, window, pointInView),
            MouseButton.Left,
            RawInputModifiers.None);
        window.UpdateLayout();
    }

    [AvaloniaFact]
    public void DragHandleShowsIndicatorDimAndMovesBeforeTarget()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            Assert.DoesNotContain(
                view.GetVisualDescendants().OfType<Canvas>(),
                canvas => canvas.Name is "PART_DropOverlay" or "PART_PlacementOverlay" ||
                    canvas.Classes.Contains("drop-overlay") ||
                    canvas.Classes.Contains("placement-overlay"));
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var targetRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(target));
            var sourceRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(source));
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);
            var sourceView = Assert.IsAssignableFrom<Control>(view.Surface.FindBlockView(source));

            MouseDown(window, view, handleCenter);
            Assert.False(view.IsDropIndicatorVisible);

            MouseDrag(window, view, dropPoint);

            Assert.Contains("drag-source", sourceView.Classes);
            Assert.Contains("row-drag-source", sourceRow.Classes);
            Assert.InRange(sourceView.Opacity, 0.5d, 0.7d);
            Assert.Same(targetRow, view.DropTargetRow);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.Contains("drop-indicator", targetRow.DropIndicator.Classes);
            Assert.Contains("block-row-drop-indicator", targetRow.DropIndicator.Classes);
            Assert.Contains("row-drop-target", targetRow.Classes);
            Assert.Contains("row-drop-before", targetRow.Classes);
            Assert.Contains(targetRow.DropIndicator, targetRow.GetVisualDescendants());
            var indicatorRect = BlockOverlayTestSupport.ControlRectInView(view, view.DropTargetRow!.DropIndicator);
            Assert.Equal(targetRect.Left, indicatorRect.Left, precision: 1);
            Assert.Equal(targetRect.Width, indicatorRect.Width, precision: 1);
            Assert.Equal(targetRect.Top, indicatorRect.Top, precision: 1);
            Assert.Equal(2d, indicatorRect.Height, precision: 1);
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            try
            {
                Assert.True(frame.PixelSize.Width > 0);
                Assert.True(frame.PixelSize.Height > 0);
            }
            finally
            {
                frame.Dispose();
            }

            MouseUp(window, view, dropPoint);

            Assert.DoesNotContain("drag-source", sourceView.Classes);
            Assert.DoesNotContain("row-drag-source", sourceRow.Classes);
            Assert.Equal(1d, sourceView.Opacity, precision: 2);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.Null(view.DropTargetRow);
            Assert.DoesNotContain("row-drop-target", targetRow.Classes);
            Assert.DoesNotContain("row-drop-before", targetRow.Classes);
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(
                ["bravo", "alpha", "charlie"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(
                ["alpha", "bravo", "charlie"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragBelowMidpointDropsAfterTargetAndEscCancelsWithoutMutation()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Bottom - 6d);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, dropPoint);
            Assert.True(view.IsDropIndicatorVisible);
            var afterIndicatorRect = BlockOverlayTestSupport.ControlRectInView(
                view,
                view.DropTargetRow!.DropIndicator);
            Assert.Equal(targetRect.Bottom - 2d, afterIndicatorRect.Top, precision: 1);
            Assert.True(afterIndicatorRect.Bottom <= targetRect.Bottom + 0.5d);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsDropIndicatorVisible);
            Assert.Null(view.DropTargetRow);
            Assert.False(view.IsBlockActionsMenuOpen);
            var sourceView = view.Surface.FindBlockView(source);
            Assert.NotNull(sourceView);
            Assert.DoesNotContain("drag-source", sourceView!.Classes);
            Assert.Equal(
                ["alpha", "bravo", "charlie"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));

            MouseUp(window, view, dropPoint);
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.Equal(
                ["alpha", "bravo", "charlie"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));
            Assert.True(view.Surface.IsFocused);

            BlockOverlayTestSupport.HoverBlock(window, view, editor.Blocks[0]);
            handleCenter = HandleCenterInView(view);
            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, dropPoint);
            MouseUp(window, view, dropPoint);

            Assert.Equal(
                ["bravo", "charlie", "alpha"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));
            Assert.False(view.IsDropIndicatorVisible);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickWithoutDragOpensActionsAndInvalidDropsLeaveDocumentUntouched()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            editor.SetCaret(new DocumentPosition(new NodePath(0), 2));
            var selection = editor.Selection;
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = HandleCenterInView(view);

            MouseDown(window, view, handleCenter);
            MouseUp(window, view, handleCenter);

            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.Same(source, view.ActionsMenuView.TargetBlock);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal(3, editor.State.Document.Root.Children.Count);
            Assert.True(view.ActionsMenuView.SearchBox.IsFocused);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);

            BlockOverlayTestSupport.HoverBlock(window, view, source);
            handleCenter = HandleCenterInView(view);
            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, new Point(handleCenter.X + 2d, handleCenter.Y + 2d));
            Assert.False(view.IsDropIndicatorVisible);
            MouseUp(window, view, new Point(handleCenter.X + 2d, handleCenter.Y + 2d));
            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal(3, editor.State.Document.Root.Children.Count);
            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            BlockOverlayTestSupport.HoverBlock(window, view, source);
            handleCenter = HandleCenterInView(view);
            var blankPoint = new Point(view.Bounds.Width - 3d, BlockOverlayTestSupport.BlockRectInView(view, source).Center.Y);
            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, blankPoint);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.Null(view.DropTargetRow);
            MouseUp(window, view, blankPoint);

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.Equal(
                ["alpha", "bravo", "charlie"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SelfAndDescendantTargetsShowNoIndicatorAndDoNotMove()
    {
        var parent = BlockTestSupport.TextBlock(
            BlockTypes.Paragraph,
            "parent",
            children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child")]);
        var document = BlockTestSupport.Page(
            parent,
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta"));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(document, new NodePath(0), 0);
        try
        {
            var parentBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var childBlock = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(parentBlock.Children));
            HoverBlockTopText(window, view, parentBlock);
            var handleCenter = HandleCenterInView(view);
            var parentRect = BlockOverlayTestSupport.BlockRectInView(view, parentBlock);
            var childRect = BlockOverlayTestSupport.BlockRectInView(view, childBlock);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, new Point(parentRect.Left + 80d, parentRect.Top + 20d));
            Assert.False(view.IsDropIndicatorVisible);
            Assert.Null(view.DropTargetRow);

            MouseDrag(window, view, new Point(childRect.Left + 80d, childRect.Top + childRect.Height / 2d));
            Assert.False(view.IsDropIndicatorVisible);
            Assert.Null(view.DropTargetRow);
            MouseUp(window, view, new Point(childRect.Left + 80d, childRect.Top + childRect.Height / 2d));

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            Assert.Equal("parent", editor.State.Document.Root.Children[0].Delta!.PlainText);
            Assert.Equal("child", Assert.Single(editor.State.Document.Root.Children[0].Children).Delta!.PlainText);
            Assert.Equal("beta", editor.State.Document.Root.Children[1].Delta!.PlainText);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NestedSubtreeMovesWithChildrenAndCrossParentDropWorks()
    {
        var parent = BlockTestSupport.TextBlock(
            BlockTypes.Paragraph,
            "parent",
            children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child")]);
        var document = BlockTestSupport.Page(
            parent,
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "gamma"));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(document, new NodePath(0), 0);
        try
        {
            var parentBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var gammaBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            HoverBlockTopText(window, view, parentBlock);
            var handleCenter = HandleCenterInView(view);
            var gammaRect = BlockOverlayTestSupport.BlockRectInView(view, gammaBlock);
            var afterGamma = new Point(gammaRect.Left + 4d, gammaRect.Bottom - 6d);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, afterGamma);
            Assert.True(view.IsDropIndicatorVisible);
            MouseUp(window, view, afterGamma);

            Assert.Equal(
                ["beta", "gamma", "parent"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));
            var movedParent = editor.State.Document.Root.Children[2];
            Assert.Equal("child", Assert.Single(movedParent.Children).Delta!.PlainText);
            Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(
                ["parent", "beta", "gamma"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));

            var restoredParent = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var childBlock = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(restoredParent.Children));
            var betaBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var betaRect = BlockOverlayTestSupport.BlockRectInView(view, betaBlock);
            var childRect = BlockOverlayTestSupport.BlockRectInView(view, childBlock);
            Assert.True(childRect.Height > 0d);
            var dropBeforeBeta = new Point(betaRect.Left + 4d, betaRect.Top + 8d);
            HoverBlockTopText(window, view, restoredParent);

            // Now drag the nested child to root before beta.
            var parentAgain = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var childAgain = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(parentAgain.Children));
            var betaAgain = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            HoverBlockTopText(window, view, parentAgain);
            var betaRectAgain = BlockOverlayTestSupport.BlockRectInView(view, betaAgain);
            var childRectAgain = BlockOverlayTestSupport.BlockRectInView(view, childAgain);
            Assert.True(childRectAgain.Height > 0d);
            var dragToBetaTop = new Point(betaRectAgain.Left + 4d, betaRectAgain.Top + 8d);
            // Move pointer over the nested child so the gutter targets it.
            BlockOverlayTestSupport.MoveMouse(
                window,
                view,
                new Point(childRectAgain.Left + 60d, childRectAgain.Top + childRectAgain.Height / 2d));
            Assert.True(view.IsGutterVisible);
            Assert.Same(childAgain, view.GutterBlock);
            handleCenter = HandleCenterInView(view);
            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, dragToBetaTop);
            Assert.True(view.IsDropIndicatorVisible);
            MouseUp(window, view, dragToBetaTop);

            Assert.Equal(
                ["parent", "child", "beta", "gamma"],
                editor.State.Document.Root.Children.Select(node => node.Delta!.PlainText));
            Assert.Empty(editor.State.Document.Root.Children[0].Children);
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void AutoScrollsWhileDraggingNearViewportEdges()
    {
        var lines = new string[60];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var (window, view, editor) = BlockOverlayTestSupport.ShowView(lines, width: 920, height: 320);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            Assert.Equal(0d, scrollViewer.Offset.Y);

            MouseDown(window, view, handleCenter);
            var bottomPoint = new Point(view.Bounds.Width / 2d, view.Bounds.Height - 6d);
            MouseDrag(window, view, bottomPoint);

            Assert.True(scrollViewer.Offset.Y > 0d, $"offset {scrollViewer.Offset.Y}");
            var afterDown = scrollViewer.Offset.Y;
            MouseDrag(window, view, new Point(view.Bounds.Width / 2d + 4d, view.Bounds.Height - 10d));
            Assert.True(scrollViewer.Offset.Y > afterDown, $"{scrollViewer.Offset.Y} vs {afterDown}");

            var afterSecond = scrollViewer.Offset.Y;
            var topPoint = new Point(view.Bounds.Width / 2d, 6d);
            MouseDrag(window, view, topPoint);
            Assert.True(scrollViewer.Offset.Y < afterSecond, $"{scrollViewer.Offset.Y} vs {afterSecond}");

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DropIndicatorUsesThemeOverrideTokens()
    {
        var indicatorColor = Color.Parse("#FF00AAFF");
        var overrides = new ResourceDictionary
        {
            ["UnieditorDropIndicatorBrush"] = new SolidColorBrush(indicatorColor),
            ["UnieditorDropIndicatorThickness"] = 3d,
            ["UnieditorDragSourceOpacity"] = 0.6d,
        };
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            overrides: overrides);
        try
        {
            var source = editor.Blocks[0];
            var target = editor.Blocks[2];
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, dropPoint);

            var indicatorBrush = Assert.IsAssignableFrom<ISolidColorBrush>(view.DropTargetRow!.DropIndicator.Background);
            Assert.Equal(indicatorColor, indicatorBrush.Color);
            Assert.Equal(3d, BlockOverlayTestSupport.ControlRectInView(view, view.DropTargetRow!.DropIndicator).Height, precision: 1);
            var sourceView = Assert.IsAssignableFrom<Control>(view.Surface.FindBlockView(source));
            Assert.Equal(0.6d, sourceView.Opacity, precision: 2);
            MouseUp(window, view, dropPoint);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DesktopDragShowsFloatingGhostOffPointerAndHidesOnEscape()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var sourceView = Assert.IsAssignableFrom<Control>(view.Surface.FindBlockView(source));
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, dropPoint);

            Assert.True(view.IsBlockDragActive);
            Assert.Contains("drag-source", sourceView.Classes);
            Assert.InRange(sourceView.Opacity, 0.5d, 0.7d);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.True(view.IsDragGhostVisible);
            Assert.True(view.DragGhostOverlay.IsVisible);
            Assert.True(view.DragGhost.IsVisible);
            Assert.False(view.DragGhostOverlay.IsHitTestVisible);
            Assert.False(view.DragGhost.IsHitTestVisible);
            Assert.Equal("alpha", view.DragGhostText.Text);
            Assert.False(view.DragGhostText.IsVisible);
            Assert.True(view.DragGhostLine.IsVisible);
            Assert.NotNull(view.DragGhostLine.Content);
            Assert.Equal("alpha", view.DragGhostLine.Content!.Text);
            var typeIcon = Assert.Single(
                view.DragGhost.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("drag-ghost-icon"));
            Assert.Equal("text", typeIcon.IconKey);
            var gripIcon = Assert.Single(
                view.DragGhost.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("drag-ghost-grip"));
            Assert.Equal("drag-handle", gripIcon.IconKey);

            var ghostRect = BlockOverlayTestSupport.ControlRectInView(view, view.DragGhost);
            Assert.False(ghostRect.Contains(dropPoint), $"ghost {ghostRect} covers pointer {dropPoint}");
            Assert.True(ghostRect.Width > 0d && ghostRect.Height > 0d);
            Assert.True(ghostRect.Left >= 0d && ghostRect.Top >= 0d);
            Assert.True(ghostRect.Right <= view.Bounds.Width + 0.5d);
            Assert.True(ghostRect.Bottom <= view.Bounds.Height + 0.5d);
            Assert.True(view.Surface.IsFocused);

            var edgePoint = new Point(view.Bounds.Width - 2d, view.Bounds.Height - 2d);
            MouseDrag(window, view, edgePoint);
            var edgeGhost = BlockOverlayTestSupport.ControlRectInView(view, view.DragGhost);
            Assert.True(edgeGhost.Left >= 0d && edgeGhost.Top >= 0d);
            Assert.True(edgeGhost.Right <= view.Bounds.Width + 0.5d);
            Assert.True(edgeGhost.Bottom <= view.Bounds.Height + 0.5d);
            Assert.False(edgeGhost.Contains(edgePoint), $"edge ghost {edgeGhost} covers pointer {edgePoint}");

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.IsDropIndicatorVisible);
            Assert.False(view.IsBlockDragActive);
            Assert.DoesNotContain("drag-source", sourceView.Classes);
            Assert.Equal(1d, sourceView.Opacity, precision: 2);
            Assert.Equal(["alpha", "bravo", "charlie"], editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DesktopDropHighlightsMovedBlockAndKeepsRichGhostRuns()
    {
        var delta = new Unieditor.Core.Text.TextDelta(
            new Unieditor.Core.Text.TextInsert("plain "),
            new Unieditor.Core.Text.TextInsert("bold", BlockTestSupport.Attrs((Unieditor.Core.Documents.InlineKeys.Bold, true))),
            new Unieditor.Core.Text.TextInsert(" and "),
            new Unieditor.Core.Text.TextInsert("italic", BlockTestSupport.Attrs((Unieditor.Core.Documents.InlineKeys.Italic, true))));
        var document = BlockTestSupport.Page(
            BlockTestSupport.RichTextBlock(BlockTypes.Paragraph, delta),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "target"));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(document, new NodePath(1), 0);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handle = HandleCenterInView(view);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Bottom - 4d);

            MouseDown(window, view, handle);
            MouseDrag(window, view, dropPoint);

            Assert.True(view.DragGhostLine.IsVisible);
            var runs = view.DragGhostLine.Content!.Runs;
            Assert.Contains(runs, run => run is { Text: "bold", Bold: true });
            Assert.Contains(runs, run => run is { Text: "italic", Italic: true });
            Assert.False(view.DragGhostText.IsVisible);
            Assert.Equal("plain bold and italic", view.DragGhostText.Text);

            MouseUp(window, view, dropPoint);
            window.UpdateLayout();

            Assert.True(view.IsDropHighlightVisible);
            var moved = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var movedRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(moved));
            Assert.Same(movedRow, view.DropHighlightRow);
            Assert.Contains("drop-highlight", movedRow.DropHighlight.Classes);
            Assert.Contains("row-drop-highlight", movedRow.Classes);
            Assert.Contains(movedRow.DropHighlight, movedRow.GetVisualDescendants());
            var movedView = view.Surface.FindBlockView(moved);
            Assert.NotNull(movedView);
            var highlightRect = BlockOverlayTestSupport.ControlRectInView(view, movedRow.DropHighlight);
            var movedRect = BlockOverlayTestSupport.ControlRectInView(view, movedView!);
            Assert.Equal(movedRect.Left, highlightRect.Left, precision: 1);
            Assert.Equal(movedRect.Top, highlightRect.Top, precision: 1);
            Assert.Equal(movedRect.Width, highlightRect.Width, precision: 1);
            Assert.Equal(movedRect.Height, highlightRect.Height, precision: 1);
            Assert.False(view.DropHighlightRow!.DropHighlight.IsHitTestVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragRightIntoNestsBlockAsLastChildWithIndentedPlaceholderGuideAndHighlight()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var targetRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(target));
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var dropPoint = new Point(targetRect.Left + 60d, targetRect.Top + 8d);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, dropPoint);

            Assert.Same(targetRow, view.DropTargetRow);
            Assert.Same(target, view.DropTargetBlock);
            Assert.Equal(BlockDropIntent.Into, view.DropIntent);
            Assert.Equal(BlockDropIntent.Into, targetRow.DropIntent);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.False(view.IsDropPlaceholderVisible);
            Assert.False(view.IsDropGuideVisible);
            Assert.False(targetRow.DropPlaceholder.IsVisible);
            Assert.False(targetRow.DropGuide.IsVisible);
            Assert.False(view.DropIndicatorBefore);
            Assert.Contains("row-drop-into", targetRow.Classes);
            Assert.Contains("row-drop-target", targetRow.Classes);
            Assert.DoesNotContain("row-drop-before", targetRow.Classes);
            Assert.DoesNotContain("row-drop-after", targetRow.Classes);

            var expectedLeft = targetRect.Left + 32d;
            var expectedWidth = targetRect.Width - 32d;
            Assert.Equal(expectedLeft, view.DropIndentX, precision: 1);
            Assert.Equal(expectedWidth, view.DropPlaceholderWidth, precision: 1);
            var indicatorRect = BlockOverlayTestSupport.ControlRectInView(view, targetRow.DropIndicator);
            Assert.Equal(expectedLeft, indicatorRect.Left, precision: 1);
            Assert.Equal(expectedWidth, indicatorRect.Width, precision: 1);
            Assert.Equal(targetRect.Bottom - 2d, indicatorRect.Top, precision: 1);
            Assert.Equal(2d, indicatorRect.Height, precision: 1);
            Assert.True(indicatorRect.Top >= targetRect.Top);
            Assert.True(indicatorRect.Bottom <= targetRect.Bottom + 0.5d);
            Assert.True(indicatorRect.Width < targetRect.Width - 10d);
            Assert.False(targetRow.DropPlaceholder.IsHitTestVisible);
            Assert.False(targetRow.DropGuide.IsHitTestVisible);

            MouseUp(window, view, dropPoint);

            Assert.False(view.IsDropIndicatorVisible);
            Assert.False(view.IsDropPlaceholderVisible);
            Assert.False(view.IsDropGuideVisible);
            Assert.Null(view.DropTargetRow);
            Assert.Equal(BlockDropIntent.None, view.DropIntent);
            Assert.Equal(
                ["alpha", "bravo"],
                editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
            var movedParent = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var moved = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(movedParent.Children));
            Assert.Equal("charlie", moved.Content.Text);
            Assert.Equal(new NodePath(0, 0), moved.Path);
            Assert.Equal(1, moved.Depth);
            Assert.Equal(new NodePath(0, 0), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(view.IsDropHighlightVisible);
            var movedRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(moved));
            Assert.Same(movedRow, view.DropHighlightRow);

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(
                ["alpha", "bravo", "charlie"],
                editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
            Assert.Empty(Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]).Children);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragLeftFromNestedChildOutdentsAfterAncestorWithOuterIndentIndicator()
    {
        var parent = BlockTestSupport.TextBlock(
            BlockTypes.Paragraph,
            "parent",
            children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child")]);
        var document = BlockTestSupport.Page(
            parent,
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "tail"));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(document, new NodePath(0, 0), 0);
        try
        {
            var parentBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var childBlock = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(parentBlock.Children));
            var parentRect = BlockOverlayTestSupport.BlockRectInView(view, parentBlock);
            var childRect = BlockOverlayTestSupport.BlockRectInView(view, childBlock);
            var parentRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(parentBlock));
            Assert.True(childRect.Left > parentRect.Left + 10d);
            HoverBlockTopText(window, view, childBlock);
            var handleCenter = HandleCenterInView(view);
            var dropPoint = new Point(parentRect.Left + 4d, childRect.Center.Y);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, dropPoint);

            Assert.Same(parentRow, view.DropTargetRow);
            Assert.Same(parentBlock, view.DropTargetBlock);
            Assert.Equal(BlockDropIntent.After, view.DropIntent);
            Assert.Equal(BlockDropIntent.After, parentRow.DropIntent);
            Assert.False(view.DropIndicatorBefore);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.False(view.IsDropPlaceholderVisible);
            Assert.False(view.IsDropGuideVisible);
            Assert.Contains("row-drop-after", parentRow.Classes);
            Assert.Contains("row-drop-target", parentRow.Classes);
            Assert.DoesNotContain("row-drop-into", parentRow.Classes);
            Assert.Equal(parentRect.Left, view.DropIndentX, precision: 1);
            Assert.Equal(parentRect.Width, view.DropPlaceholderWidth, precision: 1);
            var indicatorRect = BlockOverlayTestSupport.ControlRectInView(view, parentRow.DropIndicator);
            Assert.Equal(parentRect.Left, indicatorRect.Left, precision: 1);
            Assert.Equal(parentRect.Width, indicatorRect.Width, precision: 1);
            Assert.Equal(parentRect.Bottom - 2d, indicatorRect.Top, precision: 1);
            Assert.True(indicatorRect.Top >= parentRect.Top);
            Assert.True(indicatorRect.Bottom <= parentRect.Bottom + 0.5d);
            Assert.True(indicatorRect.Left < childRect.Left - 10d);

            MouseUp(window, view, dropPoint);

            Assert.False(view.IsDropIndicatorVisible);
            Assert.Null(view.DropTargetRow);
            Assert.Equal(
                ["parent", "child", "tail"],
                editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
            Assert.Empty(Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]).Children);
            var moved = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            Assert.Equal("child", moved.Content.Text);
            Assert.Equal(new NodePath(1), moved.Path);
            Assert.Equal(0, moved.Depth);
            Assert.Equal(new NodePath(1), editor.Selection!.Start.Path);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(view.IsDropHighlightVisible);
            Assert.Same(view.Surface.FindBlockRow(moved), view.DropHighlightRow);

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(
                ["parent", "tail"],
                editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
            Assert.Equal(
                "child",
                Assert.IsType<ParagraphBlockViewModel>(
                    Assert.Single(Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]).Children)).Content.Text);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DraggingRightIntoLeafClearsIndicatorWhileSameLevelDropStillMoves()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "bravo"),
            BlockTestSupport.NonTextBlock(BlockTypes.Divider));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(document, new NodePath(0), 0);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var divider = Assert.IsType<DividerBlockViewModel>(editor.Blocks[2]);
            var dividerRect = BlockOverlayTestSupport.BlockRectInView(view, divider);
            var dividerRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(divider));
            HoverBlockTopText(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var intoPoint = new Point(dividerRect.Left + 60d, dividerRect.Center.Y);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, intoPoint);

            Assert.False(view.IsDropIndicatorVisible);
            Assert.False(view.IsDropPlaceholderVisible);
            Assert.False(view.IsDropGuideVisible);
            Assert.Null(view.DropTargetRow);
            Assert.Equal(BlockDropIntent.None, view.DropIntent);
            Assert.DoesNotContain("row-drop-target", dividerRow.Classes);
            MouseUp(window, view, intoPoint);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(
                ["alpha", "bravo", string.Empty],
                editor.State.Document.Root.Children.Select(node => node.Delta?.PlainText ?? string.Empty));

            HoverBlockTopText(window, view, source);
            handleCenter = HandleCenterInView(view);
            var beforePoint = new Point(dividerRect.Left + 4d, dividerRect.Top + 4d);
            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, beforePoint);

            Assert.True(view.IsDropIndicatorVisible);
            Assert.False(view.IsDropPlaceholderVisible);
            Assert.Same(dividerRow, view.DropTargetRow);
            Assert.Equal(BlockDropIntent.Before, view.DropIntent);
            Assert.Contains("row-drop-before", dividerRow.Classes);
            MouseUp(window, view, beforePoint);

            Assert.Equal(
                ["bravo", "alpha", string.Empty],
                editor.State.Document.Root.Children.Select(node => node.Delta?.PlainText ?? string.Empty));
            Assert.Equal(BlockTypes.Divider, editor.State.Document.Root.Children[2].Type);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragIntoNestedListItemCreatesDeeperListLevel()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.BulletedList,
                "one",
                children: [BlockTestSupport.TextBlock(BlockTypes.BulletedList, "one a")]),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "two"));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(document, new NodePath(0), 0);
        try
        {
            var parent = Assert.IsType<BulletedListBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<BulletedListBlockViewModel>(Assert.Single(parent.Children));
            var source = Assert.IsType<BulletedListBlockViewModel>(editor.Blocks[1]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var targetRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(target));
            HoverBlockTopText(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var dropPoint = new Point(targetRect.Left + 60d, targetRect.Center.Y);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, dropPoint);

            Assert.Same(targetRow, view.DropTargetRow);
            Assert.Equal(BlockDropIntent.Into, view.DropIntent);
            Assert.False(view.IsDropGuideVisible);
            Assert.False(view.IsDropPlaceholderVisible);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.Equal(targetRect.Left + 32d, view.DropIndentX, precision: 1);
            Assert.Equal(targetRect.Width - 32d, view.DropPlaceholderWidth, precision: 1);

            MouseUp(window, view, dropPoint);

            var movedParent = Assert.IsType<BulletedListBlockViewModel>(editor.Blocks[0]);
            var movedTarget = Assert.IsType<BulletedListBlockViewModel>(Assert.Single(movedParent.Children));
            var movedSource = Assert.IsType<BulletedListBlockViewModel>(Assert.Single(movedTarget.Children));
            Assert.Equal("two", movedSource.Content.Text);
            Assert.Equal(new NodePath(0, 0, 0), movedSource.Path);
            Assert.Equal(2, movedSource.Depth);
            Assert.Equal(new NodePath(0, 0, 0), editor.Selection!.Start.Path);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragRootBlockIntoColumnBeforeTargetWorksAcrossParents()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "root"),
            new Node(
                BlockTypes.ColumnList,
                children:
                [
                    new Node(
                        BlockTypes.Column,
                        children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "left")]),
                    new Node(
                        BlockTypes.Column,
                        children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "right")]),
                ]));
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(document, new NodePath(0), 0);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var columnList = Assert.IsType<ColumnListBlockViewModel>(editor.Blocks[1]);
            var leftColumn = Assert.IsType<ColumnBlockViewModel>(columnList.Children[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(leftColumn.Children));
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            HoverBlockTopText(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 4d);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, dropPoint);

            Assert.Same(view.Surface.FindBlockRow(target), view.DropTargetRow);
            Assert.Equal(BlockDropIntent.Before, view.DropIntent);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.Equal(targetRect.Left, view.DropIndentX, precision: 1);
            Assert.Equal(targetRect.Width, view.DropPlaceholderWidth, precision: 1);

            MouseUp(window, view, dropPoint);

            Assert.Single(editor.Blocks);
            var movedList = Assert.IsType<ColumnListBlockViewModel>(editor.Blocks[0]);
            var movedColumn = Assert.IsType<ColumnBlockViewModel>(movedList.Children[0]);
            Assert.Equal(
                ["root", "left"],
                movedColumn.Children.Select(block => Assert.IsAssignableFrom<TextBlockViewModel>(block).Content.Text));
            Assert.Equal(new NodePath(0, 0, 0), movedColumn.Children[0].Path);
            Assert.Equal(2, movedColumn.Children[0].Depth);
            Assert.Equal(new NodePath(0, 0, 0), editor.Selection!.Start.Path);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void AutoScrollRefreshesDropTargetWhileDragging()
    {
        var lines = new string[60];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i}";
        }

        var (window, view, editor) = BlockOverlayTestSupport.ShowView(lines, width: 920, height: 320);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            Assert.Equal(0d, scrollViewer.Offset.Y);

            MouseDown(window, view, handleCenter);
            var bottomPoint = new Point(view.Bounds.Width / 2d, view.Bounds.Height - 6d);
            MouseDrag(window, view, bottomPoint);

            Assert.True(scrollViewer.Offset.Y > 0d);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.NotNull(view.DropTargetRow);
            var firstTargetPath = view.DropTargetRow!.Block!.Path;
            var afterFirstScroll = scrollViewer.Offset.Y;

            MouseDrag(window, view, new Point(view.Bounds.Width / 2d + 4d, view.Bounds.Height - 10d));
            window.UpdateLayout();

            Assert.True(scrollViewer.Offset.Y > afterFirstScroll);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.NotNull(view.DropTargetRow);
            var secondTargetPath = view.DropTargetRow!.Block!.Path;
            Assert.NotEqual(firstTargetPath, secondTargetPath);
            Assert.Same(view.DropTargetRow, view.Surface.FindBlockRow(view.DropTargetRow.Block!));

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsDropIndicatorVisible);
            Assert.Null(view.DropTargetRow);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragStartClearsSelectedRowHighlightBeforeDropIndicatorAppears()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var sourceRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(source));
            sourceRow.SetRowSelected(true);
            window.UpdateLayout();
            Assert.True(sourceRow.IsRowSelected);
            Assert.True(view.IsRowSelectionHighlightVisible);

            var handleCenter = HandleCenterInView(view);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 4d, targetRect.Top + 8d);
            MouseDown(window, view, handleCenter);

            Assert.False(sourceRow.IsRowSelected);
            Assert.False(sourceRow.IsRowSelectionHighlightVisible);
            Assert.DoesNotContain("row-selected", sourceRow.Classes);
            Assert.False(view.IsRowSelectionHighlightVisible);

            MouseDrag(window, view, dropPoint);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.False(sourceRow.IsRowSelected);
            Assert.False(view.IsRowSelectionHighlightVisible);
            Assert.False(view.IsDropPlaceholderVisible);
            Assert.False(view.IsDropGuideVisible);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsDropIndicatorVisible);
            Assert.False(sourceRow.IsRowSelected);
            Assert.False(view.IsRowSelectionHighlightVisible);
            Assert.False(view.IsDropPlaceholderVisible);
            Assert.False(view.IsDropGuideVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void StraightDownHandleDragDropsTopLevelBeforeAndAfterWithoutNesting()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            var targetRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(target));
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var topPoint = new Point(handleCenter.X, targetRect.Top + 8d);
            var bottomPoint = new Point(handleCenter.X, targetRect.Bottom - 4d);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, topPoint);

            Assert.Same(targetRow, view.DropTargetRow);
            Assert.Equal(BlockDropIntent.Before, view.DropIntent);
            Assert.True(view.IsDropIndicatorVisible);
            Assert.False(view.IsDropPlaceholderVisible);
            Assert.False(view.IsDropGuideVisible);
            Assert.Same(target, view.DropTargetBlock);
            Assert.Equal(0, view.DropTargetBlock!.Depth);
            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            MouseUp(window, view, topPoint);

            BlockOverlayTestSupport.HoverBlock(window, view, source);
            handleCenter = HandleCenterInView(view);
            bottomPoint = new Point(handleCenter.X, targetRect.Bottom - 4d);
            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, bottomPoint);

            Assert.Same(targetRow, view.DropTargetRow);
            Assert.Equal(BlockDropIntent.After, view.DropIntent);
            Assert.True(view.IsDropIndicatorVisible);
            MouseUp(window, view, bottomPoint);

            Assert.Equal(
                ["bravo", "charlie", "alpha"],
                editor.Blocks.Select(block => ((TextBlockViewModel)block).Content.Text));
            Assert.All(editor.Blocks, block => Assert.Equal(0, block.Depth));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void StraightDownNestedSiblingHandleDragStaysAtSiblingLevel()
    {
        var parent = BlockTestSupport.TextBlock(
            BlockTypes.Paragraph,
            "parent",
            children:
            [
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child one"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child two"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child three"),
            ]);
        var document = BlockTestSupport.Page(parent);
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(document, new NodePath(0, 0), 0);
        try
        {
            var parentBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var source = Assert.IsType<ParagraphBlockViewModel>(parentBlock.Children[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(parentBlock.Children[2]);
            var targetRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(target));
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            HoverBlockTopText(window, view, source);
            var handleCenter = HandleCenterInView(view);
            var topPoint = new Point(handleCenter.X, targetRect.Top + 8d);
            var bottomPoint = new Point(handleCenter.X, targetRect.Bottom - 4d);

            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, topPoint);

            Assert.Same(targetRow, view.DropTargetRow);
            Assert.Equal(BlockDropIntent.Before, view.DropIntent);
            Assert.Same(target, view.DropTargetBlock);
            Assert.Equal(1, view.DropTargetBlock!.Depth);
            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            MouseUp(window, view, topPoint);

            HoverBlockTopText(window, view, source);
            handleCenter = HandleCenterInView(view);
            bottomPoint = new Point(handleCenter.X, targetRect.Bottom - 4d);
            MouseDown(window, view, handleCenter);
            MouseDrag(window, view, bottomPoint);

            Assert.Same(targetRow, view.DropTargetRow);
            Assert.Same(target, view.DropTargetBlock);
            Assert.Equal(BlockDropIntent.After, view.DropIntent);
            Assert.Equal(1, view.DropTargetBlock!.Depth);
            MouseUp(window, view, bottomPoint);

            Assert.Single(editor.Blocks);
            Assert.Equal(
                ["child two", "child three", "child one"],
                parentBlock.Children.Select(block => ((TextBlockViewModel)block).Content.Text));
            Assert.All(parentBlock.Children, block => Assert.Equal(1, block.Depth));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
