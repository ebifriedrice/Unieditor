using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class TableContentEditableViewModelTests
{
    private static Node Cell(int row, int column, string text, string? id = null)
    {
        return new Node(
            BlockTypes.TableCell,
            Attributes.Empty
                .Set(AttributeKeys.RowPosition, AttributeValue.From(row))
                .Set(AttributeKeys.ColPosition, AttributeValue.From(column)),
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text))],
            id: id ?? $"cell-{row}-{column}");
    }

    private static Node Table(bool nonEditable = false)
    {
        var table = new Node(
            BlockTypes.Table,
            Attributes.Empty
                .Set(AttributeKeys.ColsLen, AttributeValue.From(2))
                .Set(AttributeKeys.RowsLen, AttributeValue.From(2)),
            children:
            [
                Cell(0, 0, "A"),
                Cell(0, 1, "B"),
                Cell(1, 0, "C"),
                Cell(1, 1, "D"),
            ],
            id: "table-id");
        return nonEditable
            ? table.WithAttributes(table.Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(false)))
            : table;
    }

    private static EditorViewModel EditorAtCell(Document document, int row, int column, int offset)
    {
        return TestHelpers.EditorAt(
            document,
            new NodePath(0, row * 2 + column, 0),
            offset);
    }

    [Fact]
    public void TableCellWrappersRefreshCellAndDerivedEditabilityAndUndoRedo()
    {
        var editor = EditorAtCell(TestHelpers.Page(Table()), 0, 1, 1);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            var other = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            editor.ToggleBoldCommand.Execute(null);
            var pending = editor.State.PendingMarks;
            var selection = editor.Selection;
            var cellChanges = new List<string?>();
            var tableChanges = new List<string?>();
            target.PropertyChanged += (_, args) => cellChanges.Add(args.PropertyName);
            table.PropertyChanged += (_, args) => tableChanges.Add(args.PropertyName);

            Assert.True(target.IsContentEditable);
            Assert.True(target.IsDocumentContentEditable);
            Assert.True(table.IsSubtreeContentEditable);
            Assert.True(table.IsDocumentSubtreeContentEditable);
            Assert.True(editor.IsSelectionContentEditable);

            Assert.True(editor.SetTableCellContentEditable(table.Path, 0, 1, false));

            Assert.False(target.IsContentEditable);
            Assert.False(target.IsDocumentContentEditable);
            Assert.False(target.IsSubtreeContentEditable);
            Assert.False(table.IsSubtreeContentEditable);
            Assert.False(table.IsDocumentSubtreeContentEditable);
            Assert.False(editor.IsSelectionContentEditable);
            Assert.False(editor.CanEditSelection);
            Assert.True(other.IsContentEditable);
            Assert.True(other.IsDocumentContentEditable);
            Assert.Equal(selection, editor.State.Selection);
            Assert.Equal(pending, editor.State.PendingMarks);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Contains(nameof(TableCellBlockViewModel.IsContentEditable), cellChanges);
            Assert.Contains(nameof(TableCellBlockViewModel.IsDocumentContentEditable), cellChanges);
            Assert.Contains(nameof(TableBlockViewModel.IsSubtreeContentEditable), tableChanges);

            Assert.False(editor.SetTableCellContentEditable(table.Path, 0, 1, false));
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.True(target.ToggleContentEditable());
            Assert.True(target.IsContentEditable);
            Assert.True(target.IsDocumentContentEditable);
            Assert.True(table.IsSubtreeContentEditable);
            Assert.True(editor.IsSelectionContentEditable);
            Assert.True(editor.CanEditSelection);
            Assert.False(target.Node.Attributes.ContainsKey(AttributeKeys.ContentEditable));
            Assert.Equal(selection, editor.State.Selection);
            Assert.Equal(pending, editor.State.PendingMarks);
            Assert.Equal(2, editor.State.History.UndoCount);

            Assert.True(target.SetContentEditable(false));
            Assert.False(target.IsContentEditable);
            Assert.Equal(3, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Assert.True(target.IsContentEditable);
            Assert.True(target.IsDocumentContentEditable);
            Assert.True(table.IsSubtreeContentEditable);
            Assert.True(editor.IsSelectionContentEditable);
            Assert.True(editor.CanEditSelection);

            editor.RedoCommand.Execute(null);
            Assert.False(target.IsContentEditable);
            Assert.False(target.IsDocumentContentEditable);
            Assert.False(table.IsSubtreeContentEditable);
            Assert.False(editor.IsSelectionContentEditable);
            Assert.False(editor.CanEditSelection);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void CellPathOverloadsAndHostGuardLockedTableIslandUnlock()
    {
        var editor = EditorAtCell(TestHelpers.Page(Table(nonEditable: true)), 0, 0, 0);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            var other = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            var paragraphPath = new NodePath(0, 0, 0);

            Assert.True(editor.IsEditable);
            Assert.False(table.IsContentEditable);
            Assert.False(table.IsSubtreeContentEditable);
            Assert.False(target.IsContentEditable);
            Assert.False(target.IsDocumentContentEditable);
            Assert.False(other.IsContentEditable);
            Assert.False(editor.IsSelectionContentEditable);

            Assert.True(editor.ToggleTableCellContentEditable(table.Path, 0, 0));

            Assert.True(target.IsContentEditable);
            Assert.True(target.IsDocumentContentEditable);
            Assert.True(target.Node.Attributes.GetBool(AttributeKeys.ContentEditable));
            Assert.False(table.IsContentEditable);
            Assert.False(table.IsSubtreeContentEditable);
            Assert.False(other.IsContentEditable);
            Assert.False(other.IsDocumentContentEditable);
            Assert.True(editor.IsSelectionContentEditable);
            Assert.True(editor.CanEditSelection);
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.True(editor.SetTableCellContentEditable(paragraphPath, false));
            Assert.False(target.IsContentEditable);
            Assert.False(target.IsDocumentContentEditable);
            Assert.True(editor.SetTableCellContentEditable(new NodePath(0), 0, 0, true));
            Assert.True(target.IsContentEditable);
            Assert.True(target.IsDocumentContentEditable);
            Assert.Equal(3, editor.State.History.UndoCount);

            Assert.False(editor.SetTableCellContentEditable(table.Path, -1, 0, false));
            Assert.False(editor.ToggleTableCellContentEditable(new NodePath(0), 0, 9));
            Assert.False(editor.SetTableCellContentEditable(new NodePath(0, 9), false));
            Assert.Equal(3, editor.State.History.UndoCount);

            var documentBeforeReadOnly = editor.State.Document;
            editor.IsEditable = false;
            Assert.False(target.IsContentEditable);
            Assert.True(target.IsDocumentContentEditable);
            Assert.False(editor.ToggleTableCellContentEditable(table.Path, 0, 0));
            Assert.False(editor.SetTableCellContentEditable(new NodePath(0, 0), false));
            Assert.False(target.SetContentEditable(false));
            Assert.False(target.ToggleContentEditable());
            Assert.Same(documentBeforeReadOnly, editor.State.Document);
            Assert.Equal(3, editor.State.History.UndoCount);

            editor.IsEditable = true;
            Assert.True(target.IsContentEditable);
            Assert.False(editor.SetTableCellContentEditable(NodePath.Root, false));
            Assert.False(editor.ToggleTableCellContentEditable(NodePath.Root));
            Assert.Equal(3, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }
}
