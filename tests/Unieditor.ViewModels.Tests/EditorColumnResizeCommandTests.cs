using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class EditorColumnResizeCommandTests
{
    private static Node Paragraph(string text = "cell")
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text));
    }

    private static EditorViewModel CreateEditor()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            new Node(BlockTypes.ColumnList, children:
            [
                new Node(BlockTypes.Column, children: [Paragraph("left")]),
                new Node(BlockTypes.Column, children: [Paragraph("right")]),
            ]),
        ]));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0, 0, 0), 1),
            new DocumentPosition(new NodePath(0, 1, 0), 0));
        return new EditorViewModel(new EditorState(document, selection));
    }

    [Fact]
    public void EditorColumnResizeCommandsCommitAndUndoThroughState()
    {
        var editor = CreateEditor();
        var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
        var selection = editor.Selection;

        Assert.True(editor.ResizeColumns(new NodePath(0), [1d, 3d]));
        Assert.Equal(new[] { 0.25d, 0.75d }, list.ColumnWidths);
        Assert.Equal(selection, editor.Selection);
        Assert.Equal(1, editor.State.History.UndoCount);
        Assert.True(editor.CanUndo);

        Assert.True(editor.ResetColumnWidths(new NodePath(0)));
        Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);
        Assert.Equal(selection, editor.Selection);
        Assert.Equal(2, editor.State.History.UndoCount);

        editor.UndoCommand.Execute(null);
        Assert.Equal(new[] { 0.25d, 0.75d }, list.ColumnWidths);
        editor.UndoCommand.Execute(null);
        Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);
        Assert.Equal(selection, editor.Selection);

        editor.RedoCommand.Execute(null);
        Assert.Equal(new[] { 0.25d, 0.75d }, list.ColumnWidths);
        editor.RedoCommand.Execute(null);
        Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);
    }

    [Fact]
    public void EditorColumnResizeCommandsRejectInvalidRequestsWithoutHistory()
    {
        var editor = CreateEditor();
        var document = editor.State.Document;
        var selection = editor.Selection;

        Assert.False(editor.ResizeColumns(new NodePath(0), [1d]));
        Assert.False(editor.ResizeColumns(new NodePath(0), [0d, 1d]));
        Assert.False(editor.ResizeColumns(new NodePath(0), [double.NaN, 1d]));
        Assert.False(editor.ResizeColumns(new NodePath(99), [1d, 3d]));
        Assert.False(editor.ResizeColumns(new NodePath(0), [1d, 1d]));
        Assert.False(editor.ResetColumnWidths(new NodePath(0)));
        Assert.False(editor.ResetColumnWidths(new NodePath(99)));

        Assert.Same(document, editor.State.Document);
        Assert.Equal(selection, editor.Selection);
        Assert.Equal(0, editor.State.History.UndoCount);
        Assert.Throws<ArgumentNullException>(() => editor.ResizeColumns(new NodePath(0), null!));
    }

    [Fact]
    public void EditorColumnResizeCommandsRespectReadOnlyAndPersistInAst()
    {
        var editor = CreateEditor();
        Assert.True(editor.ResizeColumns(new NodePath(0), [0.25d, 0.75d]));
        var columns = editor.State.Document.Root.Children[0].Children;
        Assert.Equal(0.25d, columns[0].Attributes.GetDouble(AttributeKeys.ColumnWidth));
        Assert.Equal(0.75d, columns[1].Attributes.GetDouble(AttributeKeys.ColumnWidth));

        editor.IsEditable = false;
        var document = editor.State.Document;
        var undoCount = editor.State.History.UndoCount;

        Assert.False(editor.ResizeColumns(new NodePath(0), [0.5d, 0.5d]));
        Assert.False(editor.ResetColumnWidths(new NodePath(0)));
        Assert.Same(document, editor.State.Document);
        Assert.Equal(undoCount, editor.State.History.UndoCount);

        editor.IsEditable = true;
        var reloaded = new EditorViewModel(Document.Blank());
        reloaded.ReplaceDocument(editor.State.Document);
        var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(reloaded.Blocks));
        Assert.Equal(new[] { 0.25d, 0.75d }, list.ColumnWidths);
        Assert.True(reloaded.ResetColumnWidths(new NodePath(0)));
        Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);
        Assert.All(
            reloaded.State.Document.Root.Children[0].Children,
            column => Assert.False(column.Attributes.ContainsKey(AttributeKeys.ColumnWidth)));
    }
}
