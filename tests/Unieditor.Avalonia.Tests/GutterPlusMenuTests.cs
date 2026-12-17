using Avalonia;
using Avalonia.Automation;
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
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class GutterPlusMenuTests
{
    [AvaloniaFact]
    public void PlusClickOpensInsertMenuAnchoredToBlockAndInsertsAfterHoveredBlock()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"], height: 800);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var originalSelection = editor.Selection;
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            var plusRectBefore = BlockOverlayTestSupport.ControlRectInView(view, view.GutterPlusButton);
            Assert.True(view.GutterPlusButton.IsVisible);

            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);

            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.True(view.BlockInsertMenuOverlay.IsVisible);
            Assert.NotNull(view.BlockInsertMenuView.Menu);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.Equal(originalSelection, editor.Selection);
            Assert.True(view.Surface.IsFocused);

            var menuSurface = Assert.Single(
                view.BlockInsertMenuView.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("insert-menu"));
            var menuRect = BlockOverlayTestSupport.ControlRectInView(view, menuSurface);
            Assert.Equal(plusRectBefore.Left, menuRect.Left, precision: 1);
            Assert.InRange(menuRect.Top, plusRectBefore.Bottom + 5.5d, plusRectBefore.Bottom + 6.5d);
            Assert.True(menuRect.Right <= view.Bounds.Width - 8d + 0.5d);

            var heading2Row = view.BlockInsertMenuView.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.Classes.Contains("menu-row") &&
                    AutomationProperties.GetName(button) == "Heading 2");
            BlockOverlayTestSupport.ClickControlInView(window, view, heading2Row);

            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(4, editor.State.Document.Root.Children.Count);
            Assert.Equal("alpha", editor.State.Document.Root.Children[0].Delta!.PlainText);
            var inserted = editor.State.Document.Root.Children[2];
            Assert.Equal(BlockTypes.Heading, inserted.Type);
            Assert.Equal(2, inserted.Attributes.GetInt(AttributeKeys.Level));
            Assert.Equal(string.Empty, inserted.Delta!.PlainText);
            Assert.Equal("bravo", editor.State.Document.Root.Children[1].Delta!.PlainText);
            Assert.Equal("charlie", editor.State.Document.Root.Children[3].Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
                editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PlusMenuInsertsNonTextBlockAndDismissRestoresFocusWithoutMutation()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo"]);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);
            Assert.True(view.IsBlockInsertMenuOpen);

            var dividerRow = view.BlockInsertMenuView.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.Classes.Contains("menu-row") &&
                    AutomationProperties.GetName(button) == "Divider");
            Assert.True(dividerRow.IsEnabled);
            BlockOverlayTestSupport.ClickControlInView(window, view, dividerRow);

            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.True(view.Surface.IsFocused);
            var divider = editor.State.Document.Root.Children[2];
            Assert.Equal(BlockTypes.Divider, divider.Type);
            Assert.Equal(new NodePath(3), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);

            editor.UndoCommand.Execute(null);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);

            BlockOverlayTestSupport.HoverBlock(window, view, block);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);
            Assert.True(view.IsBlockInsertMenuOpen);
            var menuRect = BlockOverlayTestSupport.ControlRectInView(
                view,
                view.BlockInsertMenuView.GetVisualDescendants().OfType<Border>()
                    .Single(border => border.Classes.Contains("insert-menu")));
            var outside = new Point(view.Bounds.Width - 4d, view.Bounds.Height - 4d);
            Assert.False(menuRect.Contains(outside));
            BlockOverlayTestSupport.ClickAt(window, view, outside);

            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            Assert.Equal("bravo", editor.State.Document.Root.Children[1].Delta!.PlainText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PlusMenuStaysVisibleWhenPointerMovesOverMenuAndClampsAtEdges()
    {
        var lines = new[] { "alpha", "bravo", "charlie", "delta", "echo" };
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(lines, width: 920, height: 420);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[3]);
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);
            Assert.True(view.IsBlockInsertMenuOpen);
            var menuRect = BlockOverlayTestSupport.ControlRectInView(
                view,
                view.BlockInsertMenuView.GetVisualDescendants().OfType<Border>()
                    .Single(border => border.Classes.Contains("insert-menu")));
            Assert.True(menuRect.Left >= 8d - 0.5d);
            Assert.True(menuRect.Top >= 8d - 0.5d);
            Assert.True(menuRect.Right <= view.Bounds.Width - 8d + 0.5d);
            Assert.True(menuRect.Bottom <= view.Bounds.Height - 8d + 0.5d);

            BlockOverlayTestSupport.MoveMouse(window, view, menuRect.Center);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.True(view.IsBlockInsertMenuOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EscapeClosesPlusMenuAndRestoresFocusWithoutTouchingDocumentOrSelection()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            height: 800);
        try
        {
            var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 2));
            editor.SetSelection(selection);
            window.UpdateLayout();
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.True(view.BlockInsertMenuOverlay.IsVisible);
            Assert.NotNull(view.BlockInsertMenuView.Menu);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal(3, editor.State.Document.Root.Children.Count);
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));
            Assert.Equal("bravo", InputTestSupport.TextOf(editor, 1));
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            InputTestSupport.TypeText(window, "x");
            window.UpdateLayout();

            Assert.Equal("brxavo", InputTestSupport.TextOf(editor, 1));
            Assert.Equal(3, editor.State.Document.Root.Children.Count);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EscapeAfterScrollingClosesPlusMenuAndReleasesGutterPin()
    {
        var lines = Enumerable.Range(0, 40).Select(index => $"row {index}").ToArray();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(lines, height: 420);
        try
        {
            var selection = editor.Selection;
            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            scrollViewer.Offset = new Vector(0, 300);
            window.UpdateLayout();
            Assert.True(scrollViewer.Offset.Y > 100d, $"offset {scrollViewer.Offset.Y}");

            var visible = editor.Blocks
                .OfType<ParagraphBlockViewModel>()
                .Select(candidate => (
                    Block: candidate,
                    Rect: BlockOverlayTestSupport.BlockRectInView(view, candidate)))
                .Where(pair => pair.Rect.Top >= 40d && pair.Rect.Bottom <= view.Bounds.Height - 40d)
                .Take(2)
                .ToList();
            Assert.Equal(2, visible.Count);
            var block = visible[0].Block;
            var other = visible[1].Block;

            BlockOverlayTestSupport.HoverBlock(window, view, block);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);

            BlockOverlayTestSupport.HoverBlock(window, view, other);
            Assert.Same(other, view.GutterBlock);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PlusButtonAfterTravelThroughGutterGapOpensInsertMenuForSameBlock()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            height: 800);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.HoverBlock(window, view, block);

            BlockOverlayTestSupport.MoveThroughGutterGap(window, view, block, view.GutterPlusButton);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);

            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.True(view.BlockInsertMenuOverlay.IsVisible);
            Assert.NotNull(view.BlockInsertMenuView.Menu);
            Assert.True(view.IsGutterVisible);
            Assert.Same(block, view.GutterBlock);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
