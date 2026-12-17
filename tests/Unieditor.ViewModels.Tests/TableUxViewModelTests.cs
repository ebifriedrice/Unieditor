using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class TableUxViewModelTests
{
    private static Node Cell(int row, int col, string text, string? id = null)
    {
        return new Node(
            BlockTypes.TableCell,
            Attributes.Empty
                .Set(AttributeKeys.RowPosition, AttributeValue.From(row))
                .Set(AttributeKeys.ColPosition, AttributeValue.From(col)),
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text))],
            id: id ?? $"c{row}{col}");
    }

    private static Node Table(int rows, int cols, double[]? widths = null)
    {
        var cells = new Node[rows * cols];
        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < cols; col++)
            {
                cells[row * cols + col] = Cell(row, col, $"{row},{col}");
            }
        }

        var attributes = Attributes.Empty
            .Set(AttributeKeys.ColsLen, AttributeValue.From(cols))
            .Set(AttributeKeys.RowsLen, AttributeValue.From(rows));
        if (widths is not null)
        {
            var list = widths.Select(width => (AttributeValue?)AttributeValue.From(width)).ToArray();
            attributes = attributes.Set(AttributeKeys.ColumnWidths, AttributeValue.List(list));
        }

        return new Node(BlockTypes.Table, attributes, children: cells, id: "table-id");
    }

    [Fact]
    public void SelectionStateProjectsOntoCellsAndClearsWhenInvalid()
    {
        var tableNode = Table(2, 2);
        var editor = TestHelpers.EditorAt(
            TestHelpers.Page(tableNode),
            new NodePath(0, 0, 0),
            0);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            var tableChanges = new List<string?>();
            table.PropertyChanged += (_, args) => tableChanges.Add(args.PropertyName);
            var c00 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            var c01 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            var c10 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 0));
            var c11 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 1));
            var cellChanges = new List<string?>();
            c00.PropertyChanged += (_, args) => cellChanges.Add(args.PropertyName);

            Assert.Null(table.SelectedRow);
            Assert.Null(table.SelectedColumn);
            Assert.True(table.SelectRow(0));
            Assert.Equal(0, table.SelectedRow);
            Assert.Null(table.SelectedColumn);
            Assert.True(c00.IsRowSelected);
            Assert.True(c01.IsRowSelected);
            Assert.False(c10.IsRowSelected);
            Assert.False(c00.IsColumnSelected);
            Assert.Contains(nameof(TableBlockViewModel.SelectedRow), tableChanges);
            Assert.Contains(nameof(TableCellBlockViewModel.IsRowSelected), cellChanges);
            Assert.False(table.SelectRow(0));
            Assert.False(table.SelectRow(2));
            Assert.False(table.SelectRow(-1));
            Assert.Equal(0, table.SelectedRow);

            Assert.True(table.SelectColumn(1));
            Assert.Equal(1, table.SelectedColumn);
            Assert.Null(table.SelectedRow);
            Assert.False(c01.IsRowSelected);
            Assert.True(c01.IsColumnSelected);
            Assert.True(c11.IsColumnSelected);
            Assert.False(c00.IsColumnSelected);
            Assert.False(table.SelectColumn(2));
            Assert.True(table.ClearSelection());
            Assert.Null(table.SelectedRow);
            Assert.Null(table.SelectedColumn);
            Assert.False(c01.IsColumnSelected);
            Assert.False(table.ClearSelection());

            Assert.True(table.SelectRow(1));
            Assert.True(table.SelectColumn(0));
            Assert.True(editor.DeleteTableColumn(table.Path, 0));
            Assert.Null(table.SelectedColumn);
            Assert.Equal(1, table.Columns);

            Assert.True(table.SelectRow(1));
            Assert.True(editor.DeleteTableRow(table.Path, 1));
            Assert.Null(table.SelectedRow);
            Assert.Equal(1, table.Rows);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void TableWrappersMoveDuplicateClearAndFitUndoably()
    {
        var tableNode = Table(3, 3, [200d, 300d, 150d]);
        var editor = TestHelpers.EditorAt(
            TestHelpers.Page(tableNode),
            new NodePath(0, 0, 0),
            0);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));

            Assert.True(editor.MoveTableRow(table.Path, 0, 2));
            Assert.Equal("1,0", Assert.IsType<ParagraphBlockViewModel>(
                Assert.Single(Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0)).Blocks)).Content.Text);
            Assert.Equal("0,0", Assert.IsType<ParagraphBlockViewModel>(
                Assert.Single(Assert.IsType<TableCellBlockViewModel>(table.CellAt(2, 0)).Blocks)).Content.Text);
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.True(editor.MoveTableColumn(table.Path, 0, 2));
            Assert.Equal(3, table.Columns);
            Assert.Equal([300d, 150d, 200d], table.ColumnWidths.ToArray());
            Assert.Equal(2, editor.State.History.UndoCount);

            Assert.True(editor.DuplicateTableRow(table.Path, 1));
            Assert.Equal(4, table.Rows);
            Assert.Equal(3, editor.State.History.UndoCount);

            Assert.True(editor.DuplicateTableColumn(table.Path, 1));
            Assert.Equal(4, table.Columns);
            Assert.Equal([300d, 150d, 150d, 200d], table.ColumnWidths.ToArray());
            Assert.Equal(4, editor.State.History.UndoCount);

            Assert.True(editor.ClearTableRowContents(table.Path, 0));
            Assert.Equal(string.Empty, Assert.IsType<ParagraphBlockViewModel>(
                Assert.Single(Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0)).Blocks)).Content.Text);
            Assert.Equal(5, editor.State.History.UndoCount);

            Assert.True(editor.ClearTableColumnContents(table.Path, 0));
            Assert.Equal(string.Empty, Assert.IsType<ParagraphBlockViewModel>(
                Assert.Single(Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 0)).Blocks)).Content.Text);
            Assert.Equal(6, editor.State.History.UndoCount);

            Assert.True(editor.FitTableColumnsToWidth(table.Path, 520d, gap: 1d));
            Assert.All(table.ColumnWidths, width => Assert.Equal(129.25d, width, precision: 9));
            Assert.Equal(7, editor.State.History.UndoCount);
            Assert.False(editor.FitTableColumnsToWidth(table.Path, 520d, gap: 1d));

            editor.UndoCommand.Execute(null);
            Assert.Equal([300d, 150d, 150d, 200d], table.ColumnWidths.ToArray());
            Assert.Equal(6, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void ReadOnlyAndLockedTablesRejectNewWrappersWithoutHistory()
    {
        var tableNode = Table(2, 2, [200d, 300d]);
        var editor = TestHelpers.EditorAt(
            TestHelpers.Page(tableNode),
            new NodePath(0, 0, 0),
            0);
        try
        {
            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            var lockedDocument = editor.State.Document;
            var lockedHistory = editor.State.History.UndoCount;
            Assert.False(editor.MoveTableRow(new NodePath(0), 0, 1));
            Assert.False(editor.MoveTableColumn(new NodePath(0), 0, 1));
            Assert.False(editor.DuplicateTableRow(new NodePath(0), 0));
            Assert.False(editor.DuplicateTableColumn(new NodePath(0), 0));
            Assert.False(editor.ClearTableRowContents(new NodePath(0), 0));
            Assert.False(editor.ClearTableColumnContents(new NodePath(0), 0));
            Assert.False(editor.FitTableColumnsToWidth(new NodePath(0), 400d));
            Assert.Same(lockedDocument, editor.State.Document);
            Assert.Equal(lockedHistory, editor.State.History.UndoCount);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), true));
            editor.IsEditable = false;
            var readOnlyHistory = editor.State.History.UndoCount;
            var readOnlyDocument = editor.State.Document;
            Assert.False(editor.MoveTableRow(new NodePath(0), 0, 1));
            Assert.False(editor.MoveTableColumn(new NodePath(0), 0, 1));
            Assert.False(editor.DuplicateTableRow(new NodePath(0), 0));
            Assert.False(editor.DuplicateTableColumn(new NodePath(0), 0));
            Assert.False(editor.ClearTableRowContents(new NodePath(0), 0));
            Assert.False(editor.ClearTableColumnContents(new NodePath(0), 0));
            Assert.False(editor.FitTableColumnsToWidth(new NodePath(0), 400d));
            Assert.Same(readOnlyDocument, editor.State.Document);
            Assert.Equal(readOnlyHistory, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void SelectionRowAndColumnReconciliationPreservesValidSelectionAfterWidthAndHeaderChanges()
    {
        var tableNode = Table(2, 2, [220d, 220d]);
        var editor = TestHelpers.EditorAt(TestHelpers.Page(tableNode), new NodePath(0, 0, 0), 0);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.True(table.SelectRow(1));
            Assert.True(editor.ResizeTableColumns(table.Path, [300d, 200d]));
            Assert.Equal(1, table.SelectedRow);
            Assert.True(Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 0)).IsRowSelected);
            Assert.True(editor.SetTableHeaderRow(table.Path, true));
            Assert.Equal(1, table.SelectedRow);
            Assert.True(editor.AddTableRow(table.Path));
            Assert.Equal(1, table.SelectedRow);
            Assert.Equal(3, table.Rows);
            Assert.True(Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 0)).IsRowSelected);
            Assert.False(Assert.IsType<TableCellBlockViewModel>(table.CellAt(2, 0)).IsRowSelected);
        }
        finally
        {
            editor.Dispose();
        }
    }
}
