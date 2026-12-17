using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class GutterAltClickTests
{
    private static void AltClickControlInView(Window window, UnieditorView view, Control control)
    {
        var rect = BlockOverlayTestSupport.ControlRectInView(view, control);
        var point = BlockOverlayTestSupport.WindowPoint(view, window, rect.Center);
        window.MouseDown(point, MouseButton.Left, RawInputModifiers.Alt);
        window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
        window.UpdateLayout();
    }

    [AvaloniaFact]
    public void AltClickPlusInsertsEmptyParagraphAboveHoveredBlockWithCaretAndSingleUndo()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            height: 800);
        try
        {
            editor.SetCaret(new DocumentPosition(new NodePath(1), 2));
            window.UpdateLayout();
            var hovered = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.HoverBlock(window, view, hovered);
            Assert.True(view.IsGutterVisible);
            Assert.Same(hovered, view.GutterBlock);

            AltClickControlInView(window, view, view.GutterPlusButton);

            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.ActiveRow);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(4, editor.State.Document.Root.Children.Count);
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[0].Type);
            Assert.Equal("alpha", editor.State.Document.Root.Children[0].Delta!.PlainText);
            var insertedNode = editor.State.Document.Root.Children[1];
            Assert.Equal(BlockTypes.Paragraph, insertedNode.Type);
            Assert.Equal(string.Empty, insertedNode.Delta!.PlainText);
            Assert.Empty(insertedNode.Children);
            Assert.Equal("bravo", editor.State.Document.Root.Children[2].Delta!.PlainText);
            Assert.Equal("charlie", editor.State.Document.Root.Children[3].Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
                editor.Selection);

            var inserted = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            Assert.True(inserted.HasCaret);
            Assert.Equal(0, inserted.CaretOffset);
            Assert.Equal(0, inserted.SelectionStart);
            Assert.Equal(0, inserted.SelectionEnd);
            Assert.Equal(new NodePath(1), inserted.Path);
            Assert.Equal(1, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            window.UpdateLayout();
            Assert.Equal(3, editor.State.Document.Root.Children.Count);
            Assert.Equal("bravo", editor.State.Document.Root.Children[1].Delta!.PlainText);
            Assert.Equal("charlie", editor.State.Document.Root.Children[2].Delta!.PlainText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void AltClickPlusInsertsAboveNestedColumnBlockInSameColumnParent()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "before"),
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
        var (window, view, editor) = BlockOverlayTestSupport.ShowDocument(
            document,
            new NodePath(1, 0, 0),
            2,
            height: 800);
        try
        {
            var cell = Assert.IsType<ParagraphBlockViewModel>(
                Assert.IsType<ColumnBlockViewModel>(
                    Assert.IsType<ColumnListBlockViewModel>(editor.Blocks[1]).Children[0]).Children[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, cell);
            Assert.Same(cell, view.GutterBlock);

            AltClickControlInView(window, view, view.GutterPlusButton);

            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.True(view.Surface.IsFocused);
            var root = editor.State.Document.Root;
            Assert.Equal(2, root.Children.Count);
            var list = root.Children[1];
            Assert.Equal(BlockTypes.ColumnList, list.Type);
            Assert.Equal(2, list.Children.Count);
            var leftColumn = list.Children[0];
            Assert.Equal(2, leftColumn.Children.Count);
            Assert.Equal(BlockTypes.Paragraph, leftColumn.Children[0].Type);
            Assert.Equal(string.Empty, leftColumn.Children[0].Delta!.PlainText);
            Assert.Equal("left", leftColumn.Children[1].Delta!.PlainText);
            var rightColumn = list.Children[1];
            var rightCell = Assert.Single(rightColumn.Children);
            Assert.Equal("right", rightCell.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
                editor.Selection);
            Assert.True(Assert.IsType<ParagraphBlockViewModel>(
                Assert.IsType<ColumnBlockViewModel>(editor.Blocks[1].Children[0]).Children[0]).HasCaret);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NormalPlusClickStillOpensInsertMenuBelowWithoutMutationAndReadOnlyIgnoresAlt()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo"],
            height: 800);
        try
        {
            var hovered = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            BlockOverlayTestSupport.HoverBlock(window, view, hovered);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            Assert.Equal(new NodePath(0), editor.Selection!.Start.Path);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsBlockInsertMenuOpen);

            var row = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(hovered));
            var plusRect = BlockOverlayTestSupport.ControlRectInView(view, row.PlusButton);
            editor.IsEditable = false;
            window.UpdateLayout();
            Assert.False(view.IsGutterVisible);
            Assert.Null(view.ActiveRow);
            Assert.False(row.Lane.IsHitTestVisible);
            var point = BlockOverlayTestSupport.WindowPoint(view, window, plusRect.Center);
            window.MouseDown(point, MouseButton.Left, RawInputModifiers.Alt);
            window.MouseUp(point, MouseButton.Left, RawInputModifiers.Alt);
            window.UpdateLayout();
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            Assert.False(view.IsBlockInsertMenuOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
