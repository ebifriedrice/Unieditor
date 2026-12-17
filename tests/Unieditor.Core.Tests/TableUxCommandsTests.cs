using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class TableUxCommandsTests
{
    private static Node Paragraph(string text, string? id = null)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text), id: id);
    }

    private static Node Cell(int row, int col, string text, string? id = null, Attributes? extra = null)
    {
        var attributes = (extra ?? Attributes.Empty)
            .Set(AttributeKeys.RowPosition, AttributeValue.From(row))
            .Set(AttributeKeys.ColPosition, AttributeValue.From(col));
        return new Node(
            BlockTypes.TableCell,
            attributes,
            children: [Paragraph(text)],
            id: id ?? $"cell-{row}-{col}");
    }

    private static Node TableWithWidths(int rows, int cols, double[]? widths, params Node[] cells)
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
        if (widths is not null)
        {
            attributes = attributes.Set(
                AttributeKeys.ColumnWidths,
                AttributeValue.List(widths.Select(width => (AttributeValue?)AttributeValue.From(width)).ToArray()));
        }

        return new Node(BlockTypes.Table, attributes, children: cells, id: "table-id");
    }

    private static EditorState State(Node table, NodePath? selectionPath = null, int offset = 0)
    {
        var document = new Document(new Node(BlockTypes.Page, children: [table]));
        return new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(selectionPath ?? new NodePath(0, 0, 0), offset)));
    }

    private static string[] CellTexts(Node table)
    {
        return table.Children.Select(cell => cell.Children[0].Delta!.PlainText).ToArray();
    }

    private static double[] LayoutWidths(Node table)
    {
        return TableLayout.Resolve(table).ColumnWidths.ToArray();
    }

    [Fact]
    public void AddRowAndAddColumnBeforeFirstInsertLeadingCellsAndDefaultWidths()
    {
        var table = TableWithWidths(
            2,
            2,
            [240d, 280d],
            cells:
            [
                Cell(0, 0, "A", "cell-0-0"),
                Cell(0, 1, "B", "cell-0-1"),
                Cell(1, 0, "C", "cell-1-0"),
                Cell(1, 1, "D", "cell-1-1"),
            ]);
        var state = State(table, new NodePath(0, 0, 0), 1);

        Assert.True(TableCommands.AddRow(state, new NodePath(0), afterRow: -1));
        var afterRow = state.Document.Root.Children[0];
        Assert.Equal(3, afterRow.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(["", "", "A", "B", "C", "D"], afterRow.Children.Select(cell => cell.Children[0].Delta!.PlainText).ToArray());
        Assert.Equal([0, 0, 1, 1, 2, 2], afterRow.Children.Select(cell => cell.Attributes.GetInt(AttributeKeys.RowPosition)).ToArray());
        Assert.Equal([240d, 280d], LayoutWidths(afterRow));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 2, 0), 1)),
            state.Selection);

        Assert.True(TableCommands.AddColumn(state, new NodePath(0), afterColumn: -1));
        var afterColumn = state.Document.Root.Children[0];
        Assert.Equal(3, afterColumn.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(["", "", "", "", "A", "B", "", "C", "D"], afterColumn.Children.Select(cell => cell.Children[0].Delta!.PlainText).ToArray());
        Assert.Equal([220d, 240d, 280d], LayoutWidths(afterColumn));
        Assert.True(afterColumn.Attributes.Get(AttributeKeys.ColumnWidths) is { IsList: true });
        Assert.Equal(2, state.History.UndoCount);
        Assert.True(state.Undo());
        Assert.Equal([240d, 280d], LayoutWidths(state.Document.Root.Children[0]));
        Assert.Equal(3, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.RowsLen));
    }

    [Fact]
    public void MoveRowMovesCellsIdsAttributesSelectionAndUndoRedo()
    {
        var table = TableWithWidths(
            3,
            2,
            [210d, 270d],
            cells:
            [
                Cell(0, 0, "A", "a", Attributes.Empty.Set("keep", AttributeValue.From(true))),
                Cell(0, 1, "B", "b"),
                Cell(1, 0, "C", "c"),
                Cell(1, 1, "D", "d"),
                Cell(2, 0, "E", "e"),
                Cell(2, 1, "F", "f"),
            ]);
        table = table
            .WithAttributes(table.Attributes
                .Set(AttributeKeys.HeaderRow, AttributeValue.From(true))
                .Set("tableExtra", AttributeValue.From("keep")));
        var state = State(table, new NodePath(0, 0, 0), 1);

        Assert.True(TableCommands.MoveRow(state, new NodePath(0), 0, 2));
        var moved = state.Document.Root.Children[0];
        Assert.Equal(["C", "D", "E", "F", "A", "B"], CellTexts(moved));
        Assert.Equal(["c", "d", "e", "f", "a", "b"], moved.Children.Select(cell => cell.Id).ToArray());
        Assert.Equal([0, 0, 1, 1, 2, 2], moved.Children.Select(cell => cell.Attributes.GetInt(AttributeKeys.RowPosition)).ToArray());
        Assert.Equal([0, 1, 0, 1, 0, 1], moved.Children.Select(cell => cell.Attributes.GetInt(AttributeKeys.ColPosition)).ToArray());
        Assert.True(moved.Children[4].Attributes.GetBool("keep"));
        Assert.Equal([210d, 270d], LayoutWidths(moved));
        Assert.True(moved.Attributes.GetBool(AttributeKeys.HeaderRow));
        Assert.Equal("keep", moved.Attributes.GetString("tableExtra"));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 4, 0), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Equal(["A", "B", "C", "D", "E", "F"], CellTexts(state.Document.Root.Children[0]));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 1)),
            state.Selection);
        Assert.True(state.Redo());
        Assert.Equal(["C", "D", "E", "F", "A", "B"], CellTexts(state.Document.Root.Children[0]));
    }

    [Fact]
    public void MoveRowRejectsNoOpsInvalidRangesNonEditableAndPreservesOutsideSelection()
    {
        var table = TableWithWidths(2, 2, null);
        var state = State(table, new NodePath(0, 0, 0), 0);
        var document = state.Document;

        Assert.False(TableCommands.MoveRow(state, new NodePath(0), 0, 0));
        Assert.False(TableCommands.MoveRow(state, new NodePath(0), -1, 0));
        Assert.False(TableCommands.MoveRow(state, new NodePath(0), 0, 2));
        Assert.False(TableCommands.MoveRow(state, new NodePath(0), 2, 0));
        Assert.False(TableCommands.MoveRow(state, new NodePath(5), 0, 1));
        Assert.False(TableCommands.MoveRow(state, new NodePath(0, 0), 0, 1));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        var outside = new EditorState(
            new Document(new Node(BlockTypes.Page, children: [Paragraph("intro"), table])),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)));
        Assert.True(TableCommands.MoveRow(outside, new NodePath(1), 0, 1));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            outside.Selection);

        var locked = new EditorState(
            new Document(new Node(BlockTypes.Page, children: [table.WithAttributes(
                table.Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(false)))])));
        Assert.False(TableCommands.MoveRow(locked, new NodePath(0), 0, 1));
        Assert.Equal(0, locked.History.UndoCount);
    }

    [Fact]
    public void MoveColumnMovesCellsAndStoredPixelWidthsAndUndoRedo()
    {
        var table = TableWithWidths(
            2,
            3,
            [200d, 300d, 150d],
            cells:
            [
                Cell(0, 0, "A", "a"),
                Cell(0, 1, "B", "b"),
                Cell(0, 2, "C", "c"),
                Cell(1, 0, "D", "d"),
                Cell(1, 1, "E", "e"),
                Cell(1, 2, "F", "f"),
            ]);
        var state = State(table, new NodePath(0, 0, 0), 1);

        Assert.True(TableCommands.MoveColumn(state, new NodePath(0), 0, 2));
        var moved = state.Document.Root.Children[0];
        Assert.Equal(["B", "C", "A", "E", "F", "D"], CellTexts(moved));
        Assert.Equal(["b", "c", "a", "e", "f", "d"], moved.Children.Select(cell => cell.Id).ToArray());
        Assert.Equal([0, 1, 2, 0, 1, 2], moved.Children.Select(cell => cell.Attributes.GetInt(AttributeKeys.ColPosition)).ToArray());
        Assert.Equal([300d, 150d, 200d], LayoutWidths(moved));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 2, 0), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        state.Undo();
        Assert.Equal([200d, 300d, 150d], LayoutWidths(state.Document.Root.Children[0]));
        Assert.Equal(["A", "B", "C", "D", "E", "F"], CellTexts(state.Document.Root.Children[0]));
        state.Redo();
        Assert.Equal([300d, 150d, 200d], LayoutWidths(state.Document.Root.Children[0]));
    }

    [Fact]
    public void MoveColumnConvertsLegacyRatiosToStoredPixelsAndRejectsInvalidCases()
    {
        var ratios = TableWithWidths(
            1,
            2,
            [0.75d, 0.25d],
            cells: [Cell(0, 0, "A", "a"), Cell(0, 1, "B", "b")]);
        var state = State(ratios, new NodePath(0, 0, 0), 0);
        Assert.Equal([330d, 120d], LayoutWidths(ratios));

        Assert.True(TableCommands.MoveColumn(state, new NodePath(0), 0, 1));
        var moved = state.Document.Root.Children[0];
        Assert.Equal(["B", "A"], CellTexts(moved));
        Assert.Equal([120d, 330d], LayoutWidths(moved));
        var attributes = moved.Attributes.Get(AttributeKeys.ColumnWidths);
        Assert.True(attributes is { IsList: true });
        Assert.Equal(2, attributes!.Count);
        Assert.Equal(120d, attributes[0]!.GetValue<double>(), precision: 9);
        Assert.Equal(330d, attributes[1]!.GetValue<double>(), precision: 9);

        Assert.False(TableCommands.MoveColumn(state, new NodePath(0), 0, 0));
        Assert.False(TableCommands.MoveColumn(state, new NodePath(0), -1, 0));
        Assert.False(TableCommands.MoveColumn(state, new NodePath(0), 0, 2));
        Assert.False(TableCommands.MoveColumn(state, new NodePath(0), 2, 0));
        Assert.False(TableCommands.MoveColumn(state, new NodePath(0, 0), 0, 1));
        Assert.Equal(1, state.History.UndoCount);

        var implicitWidths = TableWithWidths(1, 2, null, cells: [Cell(0, 0, "A", "a"), Cell(0, 1, "B", "b")]);
        var implicitState = State(implicitWidths, new NodePath(0, 0, 0), 0);
        Assert.True(TableCommands.MoveColumn(implicitState, new NodePath(0), 0, 1));
        Assert.False(implicitState.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        Assert.Equal([220d, 220d], LayoutWidths(implicitState.Document.Root.Children[0]));

        var locked = new EditorState(new Document(new Node(BlockTypes.Page, children: [ratios.WithAttributes(
            ratios.Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(false)))])));
        Assert.False(TableCommands.MoveColumn(locked, new NodePath(0), 0, 1));
    }

    [Fact]
    public void DuplicateRowClonesCellsWithFreshIdsPreservesContentAndSelection()
    {
        var richCell = new Node(
            BlockTypes.TableCell,
            Attributes.Empty
                .Set(AttributeKeys.RowPosition, AttributeValue.From(0))
                .Set(AttributeKeys.ColPosition, AttributeValue.From(0))
                .Set("custom", AttributeValue.From("keep")),
            children:
            [
                Paragraph("First", "p1"),
                new Node(BlockTypes.BulletedList, delta: TextDelta.FromPlainText("item"), id: "list-1"),
            ],
            id: "rich-cell");
        var table = TableWithWidths(
            2,
            2,
            [200d, 250d],
            cells:
            [
                richCell,
                Cell(0, 1, "B", "b"),
                Cell(1, 0, "C", "c"),
                Cell(1, 1, "D", "d"),
            ]);
        var state = State(table, new NodePath(0, 0, 0), 3);

        Assert.True(TableCommands.DuplicateRow(state, new NodePath(0), 0));
        var updated = state.Document.Root.Children[0];
        Assert.Equal(3, updated.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(6, updated.Children.Count);
        Assert.Equal(["First", "B", "First", "B", "C", "D"], CellTexts(updated));
        Assert.Equal("rich-cell", updated.Children[0].Id);
        Assert.NotEqual("rich-cell", updated.Children[2].Id);
        Assert.NotEqual("b", updated.Children[3].Id);
        Assert.Equal("keep", updated.Children[2].Attributes.GetString("custom"));
        Assert.Equal(1, updated.Children[2].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal(0, updated.Children[2].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(
            "item",
            Assert.Single(updated.Children[2].Children, child => child.Type == BlockTypes.BulletedList).Delta!.PlainText);
        Assert.NotEqual(
            "p1",
            Assert.Single(updated.Children[2].Children, child => child.Type == BlockTypes.Paragraph).Id);
        Assert.Equal("c", updated.Children[4].Id);
        Assert.Equal(2, updated.Children[4].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal([200d, 250d], LayoutWidths(updated));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 3)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(4, state.Document.Root.Children[0].Children.Count);
    }

    [Fact]
    public void DuplicateColumnCopiesCellsAndStoredWidthsWithFreshIds()
    {
        var table = TableWithWidths(
            2,
            2,
            [200d, 300d],
            cells:
            [
                Cell(0, 0, "A", "a"),
                Cell(0, 1, "B", "b"),
                Cell(1, 0, "C", "c"),
                Cell(1, 1, "D", "d"),
            ]);
        var state = State(table, new NodePath(0, 1, 0), 1);

        Assert.True(TableCommands.DuplicateColumn(state, new NodePath(0), 0));
        var updated = state.Document.Root.Children[0];
        Assert.Equal(3, updated.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(["A", "A", "B", "C", "C", "D"], CellTexts(updated));
        Assert.Equal([200d, 200d, 300d], LayoutWidths(updated));
        Assert.Equal("a", updated.Children[0].Id);
        Assert.NotEqual("a", updated.Children[1].Id);
        Assert.NotEqual("c", updated.Children[4].Id);
        Assert.Equal(1, updated.Children[1].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(2, updated.Children[2].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 2, 0), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        state.Undo();
        Assert.Equal(2, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal([200d, 300d], LayoutWidths(state.Document.Root.Children[0]));

        var implicitTable = TableWithWidths(1, 2, null, cells: [Cell(0, 0, "A", "a"), Cell(0, 1, "B", "b")]);
        var implicitState = State(implicitTable, new NodePath(0, 0, 0), 0);
        Assert.True(TableCommands.DuplicateColumn(implicitState, new NodePath(0), 0));
        Assert.False(implicitState.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        Assert.Equal([220d, 220d, 220d], LayoutWidths(implicitState.Document.Root.Children[0]));

        Assert.False(TableCommands.DuplicateColumn(state, new NodePath(0), -1));
        Assert.False(TableCommands.DuplicateColumn(state, new NodePath(0), 2));
        Assert.False(TableCommands.DuplicateColumn(state, new NodePath(0, 0), 0));
    }

    [Fact]
    public void ClearRowContentsPreservesCellIdentityAndCollapsesClearedSelection()
    {
        var table = TableWithWidths(
            2,
            2,
            [210d, 260d],
            cells:
            [
                Cell(0, 0, "A", "a", Attributes.Empty.Set("custom", AttributeValue.From("keep"))),
                Cell(0, 1, "B", "b"),
                Cell(1, 0, "C", "c"),
                Cell(1, 1, "D", "d"),
            ]);
        var state = State(table, new NodePath(0, 0, 0), 1);

        Assert.True(TableCommands.ClearRowContents(state, new NodePath(0), 0));
        var updated = state.Document.Root.Children[0];
        Assert.Equal(["", "", "C", "D"], CellTexts(updated));
        Assert.Equal("a", updated.Children[0].Id);
        Assert.Equal("b", updated.Children[1].Id);
        Assert.Equal("keep", updated.Children[0].Attributes.GetString("custom"));
        Assert.Equal([210d, 260d], LayoutWidths(updated));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.False(TableCommands.ClearRowContents(state, new NodePath(0), 0));
        Assert.Equal(1, state.History.UndoCount);

        state.Undo();
        Assert.Equal(["A", "B", "C", "D"], CellTexts(state.Document.Root.Children[0]));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 1)),
            state.Selection);

        var locked = new EditorState(new Document(new Node(BlockTypes.Page, children: [
            table.WithAttributes(table.Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(false))),
        ])));
        Assert.False(TableCommands.ClearRowContents(locked, new NodePath(0), 0));
        Assert.Equal(0, locked.History.UndoCount);
    }

    [Fact]
    public void ClearColumnContentsClearsEveryRowAndPreservesWidthsAndOtherSelection()
    {
        var table = TableWithWidths(
            2,
            3,
            [200d, 300d, 150d],
            cells:
            [
                Cell(0, 0, "A", "a"),
                Cell(0, 1, "B", "b"),
                Cell(0, 2, "C", "c"),
                Cell(1, 0, "D", "d"),
                Cell(1, 1, "E", "e"),
                Cell(1, 2, "", "f"),
            ]);
        var state = State(table, new NodePath(0, 1, 0), 1);

        Assert.True(TableCommands.ClearColumnContents(state, new NodePath(0), 1));
        var updated = state.Document.Root.Children[0];
        Assert.Equal(["A", "", "C", "D", "", ""], CellTexts(updated));
        Assert.Equal("b", updated.Children[1].Id);
        Assert.Equal("e", updated.Children[4].Id);
        Assert.Equal("f", updated.Children[5].Id);
        Assert.Equal([200d, 300d, 150d], LayoutWidths(updated));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.False(TableCommands.ClearColumnContents(state, new NodePath(0), 1));

        state.Undo();
        Assert.Equal(["A", "B", "C", "D", "E", ""], CellTexts(state.Document.Root.Children[0]));

        var legacy = new Node(
            BlockTypes.Table,
            Attributes.Empty
                .Set(AttributeKeys.ColsLen, AttributeValue.From(1))
                .Set(AttributeKeys.RowsLen, AttributeValue.From(2)),
            children:
            [
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("legacy"), id: "legacy-cell"),
                Cell(1, 0, "", "empty-cell"),
            ]);
        var legacyState = State(legacy, new NodePath(0, 0, 0), 2);
        Assert.True(TableCommands.ClearColumnContents(legacyState, new NodePath(0), 0));
        var legacyUpdated = legacyState.Document.Root.Children[0];
        Assert.Equal("legacy-cell", legacyUpdated.Children[0].Id);
        Assert.Null(legacyUpdated.Children[0].Delta);
        Assert.Equal(string.Empty, Assert.Single(legacyUpdated.Children[0].Children).Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
            legacyState.Selection);
    }

    [Fact]
    public void ClearRejectsEmptyRowsColumnsInvalidRangesAndNonEditable()
    {
        var empty = TableWithWidths(2, 2, null, cells:
        [
            Cell(0, 0, "", "a"),
            Cell(0, 1, "", "b"),
            Cell(1, 0, "", "c"),
            Cell(1, 1, "", "d"),
        ]);
        var state = State(empty, new NodePath(0, 0, 0), 0);
        var document = state.Document;

        Assert.False(TableCommands.ClearRowContents(state, new NodePath(0), 0));
        Assert.False(TableCommands.ClearColumnContents(state, new NodePath(0), 0));
        Assert.False(TableCommands.ClearRowContents(state, new NodePath(0), -1));
        Assert.False(TableCommands.ClearRowContents(state, new NodePath(0), 2));
        Assert.False(TableCommands.ClearColumnContents(state, new NodePath(0), 2));
        Assert.False(TableCommands.ClearRowContents(state, new NodePath(0, 0), 0));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void FitColumnsToWidthStoresEqualFittedPixelsClampsMinimumAndUndoes()
    {
        var table = TableWithWidths(2, 2, [300d, 300d]);
        var state = State(table, new NodePath(0, 0, 0), 1);

        Assert.True(TableCommands.FitColumnsToWidth(state, new NodePath(0), 358d, gap: 1d));
        var fitted = state.Document.Root.Children[0];
        Assert.Equal([178.5d, 178.5d], LayoutWidths(fitted));
        var fittedList = fitted.Attributes.Get(AttributeKeys.ColumnWidths);
        Assert.True(fittedList is { IsList: true });
        Assert.Equal(178.5d, fittedList![0]!.GetValue<double>(), precision: 9);
        Assert.Equal(178.5d, fittedList[1]!.GetValue<double>(), precision: 9);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.False(TableCommands.FitColumnsToWidth(state, new NodePath(0), 358d, gap: 1d));
        Assert.Equal(1, state.History.UndoCount);

        state.Undo();
        Assert.Equal([300d, 300d], LayoutWidths(state.Document.Root.Children[0]));
        state.Redo();
        Assert.Equal([178.5d, 178.5d], LayoutWidths(state.Document.Root.Children[0]));

        var threeColumns = TableWithWidths(1, 3, null);
        var threeState = State(threeColumns, new NodePath(0, 0, 0), 0);
        Assert.True(TableCommands.FitColumnsToWidth(threeState, new NodePath(0), 300d, gap: 1d));
        Assert.Equal([120d, 120d, 120d], LayoutWidths(threeState.Document.Root.Children[0]));

        Assert.False(TableCommands.FitColumnsToWidth(threeState, new NodePath(0), double.NaN));
        Assert.False(TableCommands.FitColumnsToWidth(threeState, new NodePath(0), 0d));
        Assert.False(TableCommands.FitColumnsToWidth(threeState, new NodePath(0), -10d));
        Assert.False(TableCommands.FitColumnsToWidth(threeState, new NodePath(0), 300d, gap: -1d));
        Assert.False(TableCommands.FitColumnsToWidth(threeState, new NodePath(5), 300d));
        Assert.False(TableCommands.FitColumnsToWidth(threeState, new NodePath(0, 0), 300d));
        Assert.Equal(1, threeState.History.UndoCount);
    }

    [Fact]
    public void ResizeColumnsStoresIntrinsicPixelsAndClampsToMinimum()
    {
        var table = TableWithWidths(1, 2, null);
        var state = State(table, new NodePath(0, 0, 0), 0);

        Assert.True(TableCommands.ResizeColumns(state, new NodePath(0), [300d, 420d]));
        Assert.Equal([300d, 420d], LayoutWidths(state.Document.Root.Children[0]));
        Assert.True(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidths));

        Assert.True(TableCommands.ResizeColumns(state, new NodePath(0), [80d, 400d]));
        Assert.Equal([120d, 400d], LayoutWidths(state.Document.Root.Children[0]));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [50d, 400d]));
        Assert.Equal(2, state.History.UndoCount);
        Assert.True(TableCommands.ResetColumnWidths(state, new NodePath(0)));
        Assert.Equal([220d, 220d], LayoutWidths(state.Document.Root.Children[0]));
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidths));
    }

    [Fact]
    public void NewTableCommandsRejectNonEditableTablesAndExplicitTrueCellIslands()
    {
        var table = TableWithWidths(2, 2, [200d, 300d]);
        var nonEditableCell = table.Children[0].WithAttributes(
            table.Children[0].Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(true)));
        table = table.WithChildren([nonEditableCell, table.Children[1], table.Children[2], table.Children[3]]);
        var lockedTable = table.WithAttributes(
            table.Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(false)));
        var state = State(lockedTable, new NodePath(0, 0, 0), 0);
        var before = state.Document;

        Assert.False(TableCommands.MoveRow(state, new NodePath(0), 0, 1));
        Assert.False(TableCommands.MoveColumn(state, new NodePath(0), 0, 1));
        Assert.False(TableCommands.DuplicateRow(state, new NodePath(0), 0));
        Assert.False(TableCommands.DuplicateColumn(state, new NodePath(0), 0));
        Assert.False(TableCommands.ClearRowContents(state, new NodePath(0), 0));
        Assert.False(TableCommands.ClearColumnContents(state, new NodePath(0), 0));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [250d, 250d]));
        Assert.False(TableCommands.ResetColumnWidths(state, new NodePath(0)));
        Assert.False(TableCommands.FitColumnsToWidth(state, new NodePath(0), 400d));
        Assert.False(TableCommands.AddRow(state, new NodePath(0)));
        Assert.False(TableCommands.AddColumn(state, new NodePath(0)));
        Assert.Same(before, state.Document);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void PixelColumnWidthsPersistOnTableNodeAndLegacyRatiosConvertOnRead()
    {
        var table = TableWithWidths(1, 2, [180d, 260d]);
        var document = new Document(new Node(BlockTypes.Page, children: [table]));
        var tableNode = document.Root.Children[0];

        Assert.Equal([180d, 260d], LayoutWidths(tableNode));
        Assert.True(tableNode.Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        var storedWidths = tableNode.Attributes.Get(AttributeKeys.ColumnWidths);
        Assert.True(storedWidths is { IsList: true });
        Assert.Equal(2, storedWidths!.Count);
        Assert.Equal(180d, storedWidths[0]!.GetValue<double>());
        Assert.Equal(260d, storedWidths[1]!.GetValue<double>());

        var legacy = TableWithWidths(1, 3, [0.25d, 0.5d, 0.25d]);
        Assert.Equal([165d, 330d, 165d], LayoutWidths(legacy));
        var legacySmall = TableWithWidths(1, 2, [0.25d, 0.75d]);
        Assert.Equal([120d, 330d], LayoutWidths(legacySmall));
    }
}
