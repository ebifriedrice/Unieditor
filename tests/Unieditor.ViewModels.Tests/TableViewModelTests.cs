using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class TableViewModelTests
{
    private static Node Cell(int row, int col, string text, string? id = null, Attributes? extra = null)
    {
        var attributes = (extra ?? Attributes.Empty)
            .Set(AttributeKeys.RowPosition, AttributeValue.From(row))
            .Set(AttributeKeys.ColPosition, AttributeValue.From(col));
        return new Node(
            BlockTypes.TableCell,
            attributes,
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text))],
            id: id);
    }

    private static Node Table(int rows, int cols, params Node[] cells)
    {
        if (cells.Length == 0)
        {
            cells = new Node[rows * cols];
            for (var row = 0; row < rows; row++)
            {
                for (var col = 0; col < cols; col++)
                {
                    cells[row * cols + col] = Cell(row, col, $"{row},{col}");
                }
            }
        }

        var attributes = Attributes.Empty
            .Set(AttributeKeys.ColsLen, AttributeValue.From(cols))
            .Set(AttributeKeys.RowsLen, AttributeValue.From(rows));
        return new Node(BlockTypes.Table, attributes, children: cells, id: "table-id");
    }

    private static Node Table2x2(Attributes? extra = null)
    {
        return new Node(
            BlockTypes.Table,
            (extra ?? Attributes.Empty)
                .Set(AttributeKeys.ColsLen, AttributeValue.From(2))
                .Set(AttributeKeys.RowsLen, AttributeValue.From(2)),
            children:
            [
                Cell(0, 0, "A", "c00"),
                Cell(0, 1, "B", "c01"),
                Cell(1, 0, "C", "c10"),
                Cell(1, 1, "D", "c11"),
            ],
            id: "table-id");
    }

    [Fact]
    public void ViewModelReconcilesCellsGridWidthsAndHeaderFlags()
    {
        var tableNode = Table2x2(TestHelpers.Attrs(
            (AttributeKeys.ColumnWidths, AttributeValue.List(AttributeValue.From(330d), AttributeValue.From(110d))),
            (AttributeKeys.HeaderRow, true)));
        var editor = TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph("intro"), tableNode),
            new NodePath(0),
            0);
        try
        {
            Assert.Equal(2, editor.Blocks.Count);
            var table = Assert.IsType<TableBlockViewModel>(editor.Blocks[1]);
            Assert.Equal(2, table.Rows);
            Assert.Equal(2, table.Columns);
            Assert.True(table.HasCells);
            Assert.Equal(4, table.Cells.Count);
            Assert.Equal(4, table.Children.Count);
            Assert.True(table.HeaderRow);
            Assert.False(table.HeaderColumn);
            Assert.Equal([330d, 120d], table.ColumnWidths.ToArray());

            var first = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            var second = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            var third = Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 0));
            var fourth = Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 1));
            Assert.Same(first, table.Cells[0]);
            Assert.Same(second, table.Cells[1]);
            Assert.Same(third, table.Cells[2]);
            Assert.Same(fourth, table.Cells[3]);
            Assert.Null(table.CellAt(2, 0));
            Assert.Equal((0, 0), (first.Row, first.Column));
            Assert.Equal((0, 1), (second.Row, second.Column));
            Assert.Equal((1, 0), (third.Row, third.Column));
            Assert.Equal((1, 1), (fourth.Row, fourth.Column));
            Assert.True(first.IsHeaderRow);
            Assert.True(first.IsHeader);
            Assert.False(first.IsHeaderColumn);
            Assert.True(second.IsHeaderRow);
            Assert.False(third.IsHeader);
            Assert.False(fourth.IsHeader);
            var paragraph = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(first.Blocks));
            Assert.Equal("A", paragraph.Content.Text);
            Assert.Null(first.LegacyText);
            Assert.False(first.HasLegacyText);

            var tableChanged = new List<string>();
            table.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is not null)
                {
                    tableChanged.Add(args.PropertyName);
                }
            };
            var cellChanged = new List<string>();
            third.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is not null)
                {
                    cellChanged.Add(args.PropertyName);
                }
            };
            var firstChanged = new List<string>();
            first.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is not null)
                {
                    firstChanged.Add(args.PropertyName);
                }
            };

            Assert.True(editor.SetTableHeaderColumn(table.Path, true));
            Assert.True(table.HeaderColumn);
            Assert.Contains(nameof(TableBlockViewModel.HeaderColumn), tableChanged);
            Assert.True(first.IsHeaderColumn);
            Assert.True(third.IsHeaderColumn);
            Assert.True(third.IsHeader);
            Assert.Contains(nameof(TableCellBlockViewModel.IsHeaderColumn), cellChanged);
            Assert.Contains(nameof(TableCellBlockViewModel.IsHeader), cellChanged);
            Assert.Contains(nameof(TableCellBlockViewModel.IsHeaderColumn), firstChanged);

            Assert.True(editor.SetTableHeaderRow(table.Path, false));
            Assert.False(table.HeaderRow);
            Assert.False(first.IsHeaderRow);
            Assert.Contains(nameof(TableBlockViewModel.HeaderRow), tableChanged);
            Assert.Contains(nameof(TableCellBlockViewModel.IsHeaderRow), firstChanged);

            Assert.True(editor.ResizeTableColumns(table.Path, [300d, 200d]));
            Assert.Equal([300d, 200d], table.ColumnWidths.ToArray());
            Assert.Contains(nameof(TableBlockViewModel.ColumnWidths), tableChanged);

            Assert.True(editor.ResetTableColumnWidths(table.Path));
            Assert.Equal([220d, 220d], table.ColumnWidths.ToArray());
            Assert.True(editor.ResizeTableColumns(table.Path, [400d, 150d]));
            Assert.Equal([400d, 150d], table.ColumnWidths.ToArray());
            Assert.True(editor.ResetTableColumnWidths(table.Path));
            Assert.Equal([220d, 220d], table.ColumnWidths.ToArray());

            Assert.Same(first, table.CellAt(0, 0));
            Assert.Same(paragraph, Assert.Single(first.Blocks));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void AddDeleteRowsAndColumnsUpdateCellViewModelsInPlace()
    {
        var editor = TestHelpers.EditorAt(TestHelpers.Page(Table2x2()), new NodePath(0, 0, 0), 0);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            var c00 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            var c01 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            var c10 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 0));
            var c11 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 1));

            Assert.True(editor.AddTableRow(table.Path));
            Assert.Equal(3, table.Rows);
            Assert.Equal(2, table.Columns);
            Assert.Equal(6, table.Cells.Count);
            Assert.Same(c00, table.CellAt(0, 0));
            Assert.Same(c11, table.CellAt(1, 1));
            var newBottomLeft = Assert.IsType<TableCellBlockViewModel>(table.CellAt(2, 0));
            Assert.Equal(2, newBottomLeft.Row);
            Assert.Equal(0, newBottomLeft.Column);
            Assert.Null(newBottomLeft.LegacyText);
            var newParagraph = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(newBottomLeft.Blocks));
            Assert.Equal(string.Empty, newParagraph.Content.Text);

            Assert.True(editor.AddTableRow(table.Path, afterRow: 0));
            Assert.Equal(4, table.Rows);
            Assert.Equal(8, table.Cells.Count);
            Assert.Same(c00, table.CellAt(0, 0));
            Assert.Equal(2, c10.Row);
            Assert.Equal(2, c11.Row);
            Assert.Same(c10, table.CellAt(2, 0));
            var inserted = Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 0));
            Assert.Equal(1, inserted.Row);
            Assert.Equal(2, table.Cells.IndexOf(inserted));

            Assert.True(editor.DeleteTableRow(table.Path, 1));
            Assert.Equal(3, table.Rows);
            Assert.Equal(6, table.Cells.Count);
            Assert.Equal(1, c10.Row);
            Assert.Same(c10, table.CellAt(1, 0));

            Assert.True(editor.AddTableColumn(table.Path, afterColumn: 0));
            Assert.Equal(3, table.Columns);
            Assert.Equal(9, table.Cells.Count);
            Assert.Same(c00, table.CellAt(0, 0));
            Assert.Equal(2, c01.Column);
            Assert.Same(c01, table.CellAt(0, 2));
            Assert.Equal(0, c10.Column);
            var newColumnCell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            Assert.Equal(1, newColumnCell.Column);
            Assert.Equal(0, newColumnCell.Row);
            Assert.Equal("", Assert.IsType<ParagraphBlockViewModel>(
                Assert.Single(newColumnCell.Blocks)).Content.Text);
            Assert.Equal([220d, 220d, 220d], table.ColumnWidths.ToArray());

            Assert.True(editor.DeleteTableColumn(table.Path, 0));
            Assert.Equal(2, table.Columns);
            Assert.Equal(6, table.Cells.Count);
            Assert.Equal(1, c01.Column);
            Assert.Same(c01, table.CellAt(0, 1));
            Assert.Same(newColumnCell, table.CellAt(0, 0));
            Assert.Equal(1, c11.Column);
            Assert.Same(c11, table.CellAt(1, 1));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void HeaderAndWidthChangesAreUndoableAndNotifyViewModels()
    {
        var editor = TestHelpers.EditorAt(TestHelpers.Page(Table2x2()), new NodePath(0, 0, 0), 0);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            var cell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));

            Assert.True(editor.ToggleTableHeaderRow(table.Path));
            Assert.True(table.HeaderRow);
            Assert.True(cell.IsHeaderRow);

            Assert.True(editor.ToggleTableHeaderColumn(table.Path));
            Assert.True(table.HeaderColumn);
            Assert.True(cell.IsHeaderColumn);

            Assert.True(editor.ResizeTableColumns(table.Path, [280d, 160d]));
            Assert.Equal([280d, 160d], table.ColumnWidths.ToArray());

            Assert.True(editor.UndoCommand.CanExecute(null));
            editor.UndoCommand.Execute(null);
            Assert.Equal([220d, 220d], table.ColumnWidths.ToArray());
            Assert.True(table.HeaderColumn);
            Assert.True(table.HeaderRow);
            Assert.True(cell.IsHeaderColumn);
            Assert.True(cell.IsHeaderRow);

            editor.UndoCommand.Execute(null);
            Assert.False(table.HeaderColumn);
            Assert.False(cell.IsHeaderColumn);
            Assert.True(table.HeaderRow);

            editor.UndoCommand.Execute(null);
            Assert.False(table.HeaderRow);
            Assert.False(cell.IsHeaderRow);

            editor.RedoCommand.Execute(null);
            Assert.True(table.HeaderRow);
            Assert.True(cell.IsHeaderRow);
            Assert.Same(cell, table.CellAt(0, 0));
            Assert.Equal("A", Assert.IsType<ParagraphBlockViewModel>(Assert.Single(cell.Blocks)).Content.Text);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void LegacyAndGappedTablesResolveCellsGracefully()
    {
        var legacy = new Node(
            BlockTypes.Table,
            TestHelpers.Attrs(
                ("col_count", 2),
                ("row_count", 1),
                ("column_widths", AttributeValue.List(AttributeValue.From(200), AttributeValue.From(300)))),
            children:
            [
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell A"), id: "cell-a"),
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell B"), id: "cell-b"),
            ],
            id: "legacy-table");
        var editor = TestHelpers.EditorAt(TestHelpers.Page(legacy, TestHelpers.Paragraph("tail")), new NodePath(1), 0);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(editor.Blocks[0]);
            Assert.Equal(1, table.Rows);
            Assert.Equal(2, table.Columns);
            Assert.Equal([200d, 300d], table.ColumnWidths.ToArray());
            var first = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            var second = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            Assert.Equal("Cell A", first.LegacyText);
            Assert.True(first.HasLegacyText);
            Assert.Empty(first.Blocks);
            Assert.Equal("Cell B", second.LegacyText);
            Assert.Equal(0, first.Row);
            Assert.Equal(1, second.Column);

            Assert.True(editor.AddTableRow(table.Path));
            Assert.Equal(2, table.Rows);
            Assert.Equal(4, table.Cells.Count);
            Assert.Equal(BlockTypes.TableCell, editor.State.Document.Root.Children[0].Children[2].Type);
            Assert.Equal("Cell A", editor.State.Document.Root.Children[0].Children[0].Delta!.PlainText);
        }
        finally
        {
            editor.Dispose();
        }

        var gapped = new Node(
            BlockTypes.Table,
            TestHelpers.Attrs((AttributeKeys.ColsLen, 3), (AttributeKeys.RowsLen, 1)),
            children: [Cell(0, 2, "right"), Cell(0, 0, "left")],
            id: "gapped");
        var gappedEditor = TestHelpers.EditorAt(TestHelpers.Page(gapped), new NodePath(0, 0, 0), 0);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(gappedEditor.Blocks));
            Assert.Equal(1, table.Rows);
            Assert.Equal(3, table.Columns);
            Assert.Equal(2, table.Cells.Count);
            Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            Assert.Null(table.CellAt(0, 1));
            Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 2));
        }
        finally
        {
            gappedEditor.Dispose();
        }
    }

    [Fact]
    public void ReadOnlyEditorRejectsAllTableWrappersWithoutHistory()
    {
        var document = TestHelpers.Page(TestHelpers.Paragraph("intro"), Table2x2(), TestHelpers.Paragraph("tail"));
        var editor = TestHelpers.EditorAt(document, new NodePath(0), 0);
        try
        {
            editor.IsEditable = false;
            var tablePath = new NodePath(1);
            var before = editor.State.Document;

            Assert.False(editor.InsertTable());
            Assert.False(editor.InsertTable(afterPath: new NodePath(0)));
            Assert.False(editor.AddTableRow(tablePath));
            Assert.False(editor.AddTableColumn(tablePath));
            Assert.False(editor.DeleteTableRow(tablePath, 0));
            Assert.False(editor.DeleteTableColumn(tablePath, 0));
            Assert.False(editor.DeleteTable(tablePath));
            Assert.False(editor.SetTableHeaderRow(tablePath, true));
            Assert.False(editor.SetTableHeaderColumn(tablePath, true));
            Assert.False(editor.ToggleTableHeaderRow(tablePath));
            Assert.False(editor.ToggleTableHeaderColumn(tablePath));
            Assert.False(editor.ResizeTableColumns(tablePath, [1d, 3d]));
            Assert.False(editor.ResetTableColumnWidths(tablePath));
            Assert.False(editor.NavigateTableCell(forward: true));
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.Tab, KeyModifiers.None)));

            Assert.Same(before, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(3, editor.Blocks.Count);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void WrappersResolveTablePathsFromCellsAndSupportUndoAndDeleteTable()
    {
        var editor = TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph("intro"), Table2x2(), TestHelpers.Paragraph("tail")),
            new NodePath(0),
            0);
        try
        {
            var tablePath = new NodePath(1);
            Assert.True(editor.TryGetTablePosition(new NodePath(1, 2, 0), out var position));
            Assert.Equal(tablePath, position.TablePath);
            Assert.Equal(1, position.Row);
            Assert.Equal(0, position.Column);
            Assert.False(editor.TryGetSelectedTablePosition(out _));

            Assert.True(editor.AddTableColumn(new NodePath(1, 2, 0)));
            Assert.Equal(3, editor.Blocks[1].Node.Attributes.GetInt(AttributeKeys.ColsLen));
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(editor.UndoCommand.CanExecute(null));
            editor.UndoCommand.Execute(null);
            Assert.Equal(2, editor.Blocks[1].Node.Attributes.GetInt(AttributeKeys.ColsLen));

            editor.BeginSelection(new DocumentPosition(new NodePath(1, 1, 0), 0));
            Assert.True(editor.TryGetSelectedTablePosition(out var selected));
            Assert.Equal(0, selected.Row);
            Assert.Equal(1, selected.Column);

            Assert.False(editor.AddTableRow(new NodePath(0)));
            Assert.False(editor.DeleteTableColumn(new NodePath(0), 0));
            Assert.False(editor.DeleteTable(new NodePath(0)));
            Assert.False(editor.DeleteTable(new NodePath(99)));

            Assert.True(editor.DeleteTable(new NodePath(1, 2, 0)));
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal(BlockTypes.Paragraph, editor.Blocks[0].Type);
            Assert.Equal(BlockTypes.Paragraph, editor.Blocks[1].Type);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
                editor.State.Selection);
            Assert.True(editor.UndoCommand.CanExecute(null));
            editor.UndoCommand.Execute(null);
            Assert.Equal(3, editor.Blocks.Count);
            Assert.IsType<TableBlockViewModel>(editor.Blocks[1]);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void InsertBlockKindTableReplacesEmptyParagraphAndInsertsAfterAnchor()
    {
        var editor = new EditorViewModel(new EditorState(
            Document.Blank(),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
        try
        {
            Assert.Single(editor.Blocks);
            Assert.True(editor.InsertBlockKind(BlockInsertKind.Table));
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(2, table.Rows);
            Assert.Equal(2, table.Columns);
            Assert.Equal(4, table.Cells.Count);
            Assert.All(table.Cells, cell =>
            {
                var paragraph = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(cell.Children));
                Assert.Equal(string.Empty, paragraph.Content.Text);
            });
            var firstCell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            var secondCell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            Assert.False(Assert.IsType<ParagraphBlockViewModel>(Assert.Single(secondCell.Children)).HasCaret);
            var firstText = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(firstCell.Blocks));
            Assert.True(firstText.HasCaret);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
                editor.State.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Assert.Single(editor.Blocks);
            Assert.Equal(BlockTypes.Paragraph, editor.Blocks[0].Type);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                editor.State.Selection);
            editor.RedoCommand.Execute(null);
            Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
        }
        finally
        {
            editor.Dispose();
        }

        var anchorEditor = TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph("seed")),
            new NodePath(0),
            2);
        try
        {
            Assert.True(anchorEditor.InsertBlockKind(BlockInsertKind.Table, afterPath: new NodePath(0)));
            Assert.Equal(2, anchorEditor.Blocks.Count);
            Assert.Equal("seed", Assert.IsType<ParagraphBlockViewModel>(anchorEditor.Blocks[0]).Content.Text);
            var table = Assert.IsType<TableBlockViewModel>(anchorEditor.Blocks[1]);
            Assert.Equal(2, table.Rows);
            Assert.Equal(2, table.Columns);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
                anchorEditor.State.Selection);
            Assert.True(anchorEditor.UndoCommand.CanExecute(null));
            anchorEditor.UndoCommand.Execute(null);
            Assert.Single(anchorEditor.Blocks);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
                anchorEditor.State.Selection);
        }
        finally
        {
            anchorEditor.Dispose();
        }

        var typeEditor = TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph("seed")),
            new NodePath(0),
            0);
        try
        {
            Assert.True(typeEditor.InsertBlockAfter(new NodePath(0), BlockTypes.Table));
            Assert.IsType<TableBlockViewModel>(typeEditor.Blocks[1]);
            Assert.True(typeEditor.InsertBlockBefore(new NodePath(0), BlockTypes.Table));
            Assert.IsType<TableBlockViewModel>(typeEditor.Blocks[0]);
            typeEditor.UndoCommand.Execute(null);
            typeEditor.UndoCommand.Execute(null);
            Assert.Single(typeEditor.Blocks);
            Assert.True(typeEditor.InsertBlockAtSelection(BlockTypes.Table));
            Assert.IsType<TableBlockViewModel>(typeEditor.Blocks[1]);
        }
        finally
        {
            typeEditor.Dispose();
        }
    }

    [Fact]
    public void SlashTableCommandReplacesQueryWithTableInSingleUndoStep()
    {
        var editor = SlashTestHelpers.EditorAt();
        try
        {
            editor.InsertText("/");
            editor.InsertText("table");
            Assert.True(editor.Slash.IsOpen);
            var undoBefore = editor.State.History.UndoCount;

            Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Table)));

            Assert.False(editor.Slash.IsOpen);
            Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(2, table.Rows);
            Assert.Equal(2, table.Columns);
            Assert.Equal(4, table.Cells.Count);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
                editor.State.Selection);
            var firstCell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            Assert.True(Assert.IsType<ParagraphBlockViewModel>(Assert.Single(firstCell.Blocks)).HasCaret);

            editor.UndoCommand.Execute(null);
            var restored = Assert.Single(editor.Blocks);
            Assert.Equal("/table", Assert.IsType<ParagraphBlockViewModel>(restored).Content.Text);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 6)),
                editor.State.Selection);
            editor.RedoCommand.Execute(null);
            Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void SlashTableCommandInsertsAfterNonEmptyBlockAndPreservesText()
    {
        var editor = SlashTestHelpers.EditorAt("left /table right", 11);
        try
        {
            Assert.True(editor.TryOpenAt(new NodePath(0), 5));
            Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Table)));

            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal(
                "left  right",
                Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]).Content.Text);
            Assert.IsType<TableBlockViewModel>(editor.Blocks[1]);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
                editor.State.Selection);

            editor.UndoCommand.Execute(null);
            var restored = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal("left /table right", restored.Content.Text);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void HandleKeyTabNavigatesCellsAndAppendsRowAtEnd()
    {
        var editor = TestHelpers.EditorAt(TestHelpers.Page(Table2x2()), new NodePath(0, 0, 0), 0);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));

            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Tab, KeyModifiers.None)));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 1)),
                editor.State.Selection);
            Assert.Equal(0, editor.State.History.UndoCount);

            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Tab, KeyModifiers.None)));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 2, 0), 1)),
                editor.State.Selection);
            Assert.Equal(0, editor.State.History.UndoCount);

            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Tab, KeyModifiers.Shift)));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 1)),
                editor.State.Selection);

            editor.SetCaret(new DocumentPosition(new NodePath(0, 3, 0), 1));
            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Tab, KeyModifiers.None)));
            Assert.Equal(3, table.Rows);
            Assert.Equal(6, table.Cells.Count);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 4, 0), 0)),
                editor.State.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);
            var newCell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(2, 0));
            Assert.True(Assert.IsType<ParagraphBlockViewModel>(Assert.Single(newCell.Blocks)).HasCaret);

            editor.SetCaret(new DocumentPosition(new NodePath(0, 0, 0), 0));
            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Tab, KeyModifiers.Shift)));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
                editor.State.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.True(editor.UndoCommand.CanExecute(null));
            editor.UndoCommand.Execute(null);
            Assert.Equal(2, table.Rows);
            Assert.Equal(4, table.Cells.Count);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 3, 0), 1)),
                editor.State.Selection);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void HandleKeyTabOutsideTableKeepsIndentAndOutdentBehavior()
    {
        var editor = TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph("parent"), TestHelpers.Paragraph("child")),
            new NodePath(1),
            0);
        try
        {
            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Tab, KeyModifiers.None)));
            Assert.Single(editor.State.Document.Root.Children);
            Assert.Single(editor.State.Document.Root.Children[0].Children);
            Assert.Equal(
                new NodePath(0, 0),
                editor.State.Selection!.Start.Path);

            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Tab, KeyModifiers.Shift)));
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            Assert.Equal(
                new NodePath(1),
                editor.State.Selection!.Start.Path);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void TypingInsideCellsUpdatesViewModelContentAndUndo()
    {
        var editor = TestHelpers.EditorAt(TestHelpers.Page(Table2x2()), new NodePath(0, 0, 0), 1);
        try
        {
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            var cell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            var paragraph = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(cell.Blocks));

            editor.InsertText("!");
            Assert.Equal("A!", paragraph.Content.Text);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 2)),
                editor.State.Selection);
            Assert.Same(paragraph, Assert.Single(cell.Blocks));
            Assert.Same(table, Assert.Single(editor.Blocks));

            editor.UndoCommand.Execute(null);
            Assert.Equal("A", paragraph.Content.Text);
            Assert.Same(paragraph, Assert.Single(cell.Blocks));

            editor.RedoCommand.Execute(null);
            Assert.Equal("A!", paragraph.Content.Text);
            Assert.Same(paragraph, Assert.Single(cell.Blocks));
            Assert.Same(table, Assert.Single(editor.Blocks));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void TableBlockCanBeMovedDuplicatedAndDeletedAsAPageBlock()
    {
        var editor = TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph("intro"), Table2x2(), TestHelpers.Paragraph("tail")),
            new NodePath(0),
            0);
        try
        {
            var originalCells = editor.State.Document.Root.Children[1].Children.Select(cell => cell.Id).ToArray();
            var originalTable = Assert.IsType<TableBlockViewModel>(editor.Blocks[1]);

            Assert.True(editor.DuplicateBlock(new NodePath(1)));
            Assert.Equal(4, editor.Blocks.Count);
            var clone = Assert.IsType<TableBlockViewModel>(editor.Blocks[2]);
            Assert.NotSame(originalTable, clone);
            Assert.Equal(4, clone.Cells.Count);
            var cloneCellIds = editor.State.Document.Root.Children[2].Children.Select(cell => cell.Id).ToArray();
            Assert.Empty(originalCells.Intersect(cloneCellIds));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2, 0, 0), 0)),
                editor.State.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.True(editor.MoveBlockUp(new NodePath(2)));
            Assert.IsType<TableBlockViewModel>(editor.Blocks[1]);
            Assert.NotSame(originalTable, editor.Blocks[1]);
            Assert.Same(originalTable, editor.Blocks[2]);
            Assert.Equal(2, editor.State.History.UndoCount);

            Assert.True(editor.MoveBlock(new NodePath(2), new NodePath(0), before: true));
            Assert.Same(originalTable, editor.Blocks[0]);
            Assert.Equal(2, editor.State.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.ColsLen));
            Assert.Equal(3, editor.State.History.UndoCount);

            Assert.True(editor.DeleteBlock(new NodePath(0)));
            Assert.Equal(3, editor.Blocks.Count);
            Assert.Equal(BlockTypes.Paragraph, editor.Blocks[0].Type);
            Assert.IsType<TableBlockViewModel>(editor.Blocks[1]);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                editor.State.Selection);
            Assert.Equal(4, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Assert.Equal(4, editor.Blocks.Count);
            var restoredTable = Assert.IsType<TableBlockViewModel>(editor.Blocks[0]);
            Assert.Equal("table-id", restoredTable.Node.Id);
            Assert.Equal(4, restoredTable.Cells.Count);
        }
        finally
        {
            editor.Dispose();
        }
    }
}
