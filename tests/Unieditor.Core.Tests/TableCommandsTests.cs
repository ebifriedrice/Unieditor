using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class TableCommandsTests
{
    private static Node Paragraph(string text, string? id = null)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text), id: id);
    }

    private static Attributes Attrs(params (string Key, object Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, XmlValue?>>();
        foreach (var (key, value) in pairs)
        {
            XmlValue? node = value switch
            {
                bool flag => XmlValue.From(flag),
                int number => XmlValue.From(number),
                double number => XmlValue.From(number),
                string text => XmlValue.From(text),
                XmlValue xmlValue => xmlValue,
                _ => throw new ArgumentException($"Unsupported value for '{key}'."),
            };
            entries.Add(new KeyValuePair<string, XmlValue?>(key, node));
        }

        return Attributes.From(entries);
    }

    private static Node Cell(int row, int col, string text, string? id = null, Attributes? extra = null)
    {
        var attributes = (extra ?? Attributes.Empty)
            .Set(AttributeKeys.RowPosition, XmlValue.From(row))
            .Set(AttributeKeys.ColPosition, XmlValue.From(col));
        return new Node(
            BlockTypes.TableCell,
            attributes,
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text))],
            id: id);
    }

    private static Node Table(int rows, int cols, string? tableId = "table-id", Attributes? extra = null, params Node[] cells)
    {
        var attributes = Attributes.Empty
            .Set(AttributeKeys.ColsLen, XmlValue.From(cols))
            .Set(AttributeKeys.RowsLen, XmlValue.From(rows));
        if (extra is not null)
        {
            attributes = attributes.Merge(extra);
        }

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

        return new Node(BlockTypes.Table, attributes, children: cells, id: tableId);
    }

    private static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    private static EditorState State(Document document, NodePath path, int offset)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    private static double[] Widths(Node table)
    {
        return TableLayout.Resolve(table).ColumnWidths.ToArray();
    }

    private static void AssertWidths(double[] expected, Node table)
    {
        var actual = Widths(table);
        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], actual[i], precision: 9);
        }
    }

    [Fact]
    public void InsertTableReplacesEmptyParagraphAndSelectsFirstCell()
    {
        var empty = Paragraph(string.Empty, "empty-id");
        var state = State(Page(empty), new NodePath(0), 0);

        var path = TableCommands.InsertTable(state);

        Assert.Equal(new NodePath(0), path);
        var table = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Table, table.Type);
        Assert.Equal(2, table.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(2, table.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(220d, table.Attributes.Get(
            AttributeKeys.ColDefaultWidth)!.GetValue<double>());
        Assert.Equal(40d, table.Attributes.Get(AttributeKeys.RowDefaultHeight)!.GetValue<double>());
        Assert.Equal(120d, table.Attributes.Get(AttributeKeys.ColMinimumWidth)!.GetValue<double>());
        Assert.Equal(4, table.Children.Count);
        for (var i = 0; i < 4; i++)
        {
            var cell = table.Children[i];
            Assert.Equal(BlockTypes.TableCell, cell.Type);
            Assert.Equal(i / 2, cell.Attributes.GetInt(AttributeKeys.RowPosition));
            Assert.Equal(i % 2, cell.Attributes.GetInt(AttributeKeys.ColPosition));
            var paragraph = Assert.Single(cell.Children);
            Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
            Assert.Equal(TextDelta.Empty, paragraph.Delta);
            Assert.Empty(paragraph.Children);
        }

        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.False(state.Document.Root.Children[0].Type == BlockTypes.Paragraph);

        Assert.True(state.Undo());
        Assert.Same(empty, state.Document.Root.Children[0]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);

        Assert.True(state.Redo());
        Assert.Equal(BlockTypes.Table, state.Document.Root.Children[0].Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
            state.Selection);
    }

    [Fact]
    public void InsertTableAfterNonEmptyParagraphAndAnchorUsesRequestedDimensions()
    {
        var intro = Paragraph("Hello", "intro-id");
        var state = State(Page(intro), new NodePath(0), 2);

        var path = TableCommands.InsertTable(state, rows: 3, columns: 2);

        Assert.Equal(new NodePath(1), path);
        Assert.Same(intro, state.Document.Root.Children[0]);
        var table = state.Document.Root.Children[1];
        Assert.Equal(BlockTypes.Table, table.Type);
        Assert.Equal(6, table.Children.Count);
        Assert.Equal(3, table.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(2, table.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
            state.Selection);

        Assert.True(state.Undo());
        Assert.Single(state.Document.Root.Children);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);

        var emptyAnchor = Paragraph(string.Empty, "empty-anchor");
        var anchorState = State(Page(emptyAnchor, Paragraph("tail", "tail-id")), new NodePath(1), 0);
        var anchorPath = TableCommands.InsertTable(anchorState, 1, 3, new NodePath(0));

        Assert.Equal(new NodePath(1), anchorPath);
        Assert.Equal(3, anchorState.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, anchorState.Document.Root.Children[0].Type);
        Assert.Same(emptyAnchor, anchorState.Document.Root.Children[0]);
        var anchored = anchorState.Document.Root.Children[1];
        Assert.Equal(BlockTypes.Table, anchored.Type);
        Assert.Equal(3, anchored.Children.Count);
        Assert.Equal(3, anchored.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
            anchorState.Selection);
        Assert.Equal(1, anchorState.History.UndoCount);
    }

    [Fact]
    public void InsertTableRejectsInvalidAnchorAndDimensions()
    {
        var document = Page(Paragraph("a"));
        var state = State(document, new NodePath(0), 0);

        Assert.Null(TableCommands.InsertTable(state, anchorPath: NodePath.Root));
        Assert.Null(TableCommands.InsertTable(state, anchorPath: new NodePath(4)));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        Assert.Throws<ArgumentOutOfRangeException>(() => TableCommands.InsertTable(state, rows: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TableCommands.InsertTable(state, rows: TableCommands.MaxRows + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TableCommands.InsertTable(state, columns: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TableCommands.InsertTable(state, columns: TableCommands.MaxColumns + 1));

        var noSelection = new EditorState(document, selection: null);
        Assert.Null(TableCommands.InsertTable(noSelection));
        Assert.Equal(0, noSelection.History.UndoCount);
    }

    [Fact]
    public void AddRowInMiddleUpdatesPositionsAndRemapsSelection()
    {
        var table = Table(
            2,
            2,
            cells:
            [
                Cell(0, 0, "A", "c00"),
                Cell(0, 1, "B", "c01"),
                Cell(1, 0, "C", "c10", Attrs(("custom", "keep"))),
                Cell(1, 1, "D", "c11"),
            ]);
        var document = Page(Paragraph("intro", "intro-id"), table, Paragraph("tail", "tail-id"));
        var state = State(document, new NodePath(1, 2, 0), 1);
        var originalSelection = state.Selection!;
        var originalCells = table.Children.Select(child => child.Id).ToArray();

        Assert.True(TableCommands.AddRow(state, new NodePath(1), afterRow: 0));

        var updated = state.Document.Root.Children[1];
        Assert.Equal(BlockTypes.Table, updated.Type);
        Assert.Equal("table-id", updated.Id);
        Assert.Equal(2, updated.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(3, updated.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(6, updated.Children.Count);
        Assert.Equal(originalCells, updated.Children.Where(cell => originalCells.Contains(cell.Id)).Select(cell => cell.Id).ToArray());
        for (var i = 0; i < 6; i++)
        {
            var cell = updated.Children[i];
            Assert.Equal(i / 2, cell.Attributes.GetInt(AttributeKeys.RowPosition));
            Assert.Equal(i % 2, cell.Attributes.GetInt(AttributeKeys.ColPosition));
            Assert.Equal(BlockTypes.TableCell, cell.Type);
            Assert.Single(cell.Children);
            Assert.Equal(BlockTypes.Paragraph, cell.Children[0].Type);
        }

        Assert.Equal("A", updated.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal("B", updated.Children[1].Children[0].Delta!.PlainText);
        Assert.Equal(string.Empty, updated.Children[2].Children[0].Delta!.PlainText);
        Assert.Equal(string.Empty, updated.Children[3].Children[0].Delta!.PlainText);
        Assert.Equal("C", updated.Children[4].Children[0].Delta!.PlainText);
        Assert.Equal("D", updated.Children[5].Children[0].Delta!.PlainText);
        Assert.Equal("keep", updated.Children[4].Attributes.GetString("custom"));
        Assert.Equal("c10", updated.Children[4].Id);
        Assert.Equal("c11", updated.Children[5].Id);

        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 4, 0), 1)),
            state.Selection);
        Assert.NotEqual(originalSelection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children[1].Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(originalSelection, state.Selection);
        Assert.True(state.Redo());
        Assert.Equal(3, state.Document.Root.Children[1].Attributes.GetInt(AttributeKeys.RowsLen));
    }

    [Fact]
    public void AddRowAppendsWhenIndexOmittedAndPreservesSelectionAndUnrelatedAttributes()
    {
        var table = Table(2, 2, extra: Attrs(("custom", 7)));
        var document = Page(table);
        var state = State(document, new NodePath(0, 1, 0), 1);

        Assert.True(TableCommands.AddRow(state, new NodePath(0)));

        var updated = state.Document.Root.Children[0];
        Assert.Equal(3, updated.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(7, updated.Attributes.GetInt("custom"));
        Assert.Equal(6, updated.Children.Count);
        Assert.Equal("0,0", updated.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal("1,1", updated.Children[3].Children[0].Delta!.PlainText);
        Assert.Equal(string.Empty, updated.Children[4].Children[0].Delta!.PlainText);
        Assert.Equal(string.Empty, updated.Children[5].Children[0].Delta!.PlainText);
        Assert.Equal(2, updated.Children[4].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 1)),
            state.Selection);
    }

    [Fact]
    public void AddRowRejectsInvalidIndexesEmptyTablesAndMaxRows()
    {
        var document = Page(Table(2, 2));
        var state = State(document, new NodePath(0, 0, 0), 0);

        Assert.False(TableCommands.AddRow(state, new NodePath(0), afterRow: -2));
        Assert.False(TableCommands.AddRow(state, new NodePath(0), afterRow: 2));
        Assert.False(TableCommands.AddRow(state, new NodePath(5)));
        Assert.False(TableCommands.AddRow(state, new NodePath(0, 0)));
        Assert.Equal(0, state.History.UndoCount);
        Assert.Same(document, state.Document);

        var maxCells = new Node[TableCommands.MaxRows];
        for (var i = 0; i < maxCells.Length; i++)
        {
            maxCells[i] = Cell(i, 0, "x");
        }

        var maxTable = new Node(
            BlockTypes.Table,
            Attrs((AttributeKeys.ColsLen, 1), (AttributeKeys.RowsLen, TableCommands.MaxRows)),
            children: maxCells);
        var maxState = State(Page(maxTable), new NodePath(0, 0, 0), 0);
        Assert.False(TableCommands.AddRow(maxState, new NodePath(0)));
        Assert.Equal(0, maxState.History.UndoCount);
    }

    [Fact]
    public void AddColumnAppendsAndRescalesWidthsRemappingSelection()
    {
        var table = Table(
            2,
            2,
            extra: Attrs((AttributeKeys.ColumnWidths, XmlValue.List(XmlValue.From(0.25d), XmlValue.From(0.75d)))),
            cells:
            [
                Cell(0, 0, "A", "c00"),
                Cell(0, 1, "B", "c01"),
                Cell(1, 0, "C", "c10"),
                Cell(1, 1, "D", "c11", Attrs(("cellExtra", true))),
            ]);
        var document = Page(table, Paragraph("tail", "tail-id"));
        var state = State(document, new NodePath(0, 3, 0), 1);

        Assert.True(TableCommands.AddColumn(state, new NodePath(0)));

        var updated = state.Document.Root.Children[0];
        Assert.Equal(3, updated.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(2, updated.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(6, updated.Children.Count);
        AssertWidths([120d, 330d, 220d], updated);
        Assert.True(updated.Attributes.Get(AttributeKeys.ColumnWidths) is { IsList: true });
        Assert.Equal("c00", updated.Children[0].Id);
        Assert.Equal("D", updated.Children[4].Children[0].Delta!.PlainText);
        Assert.Equal("c11", updated.Children[4].Id);
        Assert.True(updated.Children[4].Attributes.GetBool("cellExtra"));
        Assert.Equal("c11", updated.Children[4].Id);
        Assert.Equal(string.Empty, updated.Children[2].Children[0].Delta!.PlainText);
        Assert.Equal(string.Empty, updated.Children[5].Children[0].Delta!.PlainText);
        Assert.Equal(2, updated.Children[2].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(2, updated.Children[5].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(0, updated.Children[3].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(1, updated.Children[3].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 4, 0), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.ColsLen));
        AssertWidths([120d, 330d], state.Document.Root.Children[0]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 3, 0), 1)),
            state.Selection);
        Assert.True(state.Redo());
        Assert.Equal(3, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.ColsLen));
    }

    [Fact]
    public void AddColumnInMiddleUpdatesPositionsAndWidths()
    {
        var table = Table(
            2,
            2,
            extra: Attrs((AttributeKeys.ColumnWidths, XmlValue.List(XmlValue.From(0.25d), XmlValue.From(0.75d)))),
            cells:
            [
                Cell(0, 0, "A", "c00"),
                Cell(0, 1, "B", "c01"),
                Cell(1, 0, "C", "c10"),
                Cell(1, 1, "D", "c11"),
            ]);
        var state = State(Page(table), new NodePath(0, 1, 0), 1);

        Assert.True(TableCommands.AddColumn(state, new NodePath(0), afterColumn: 0));

        var updated = state.Document.Root.Children[0];
        AssertWidths([120d, 220d, 330d], updated);
        Assert.Equal(["A", "", "B", "C", "", "D"], updated.Children.Select(cell =>
            cell.Children[0].Delta!.PlainText).ToArray());
        Assert.Equal([0, 0, 0, 1, 1, 1], updated.Children.Select(cell =>
            cell.Attributes.GetInt(AttributeKeys.RowPosition)).ToArray());
        Assert.Equal([0, 1, 2, 0, 1, 2], updated.Children.Select(cell =>
            cell.Attributes.GetInt(AttributeKeys.ColPosition)).ToArray());
        Assert.Equal("c01", updated.Children[2].Id);
        Assert.Equal("c11", updated.Children[5].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 2, 0), 1)),
            state.Selection);
    }

    [Fact]
    public void AddColumnWithoutStoredWidthsLeavesWidthsImplicitAndRejectsInvalidArguments()
    {
        var table = Table(1, 2, cells: [Cell(0, 0, "A"), Cell(0, 1, "B")]);
        var state = State(Page(table), new NodePath(0, 0, 0), 0);

        Assert.True(TableCommands.AddColumn(state, new NodePath(0)));
        var updated = state.Document.Root.Children[0];
        Assert.False(updated.Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        AssertWidths([220d, 220d, 220d], updated);
        Assert.Equal(0, updated.Children[0].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(1, updated.Children[1].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(2, updated.Children[2].Attributes.GetInt(AttributeKeys.ColPosition));

        var invalidState = State(Page(Table(1, 2)), new NodePath(0, 0, 0), 0);
        Assert.False(TableCommands.AddColumn(invalidState, new NodePath(0), afterColumn: -2));
        Assert.False(TableCommands.AddColumn(invalidState, new NodePath(0), afterColumn: 2));
        Assert.False(TableCommands.AddColumn(invalidState, new NodePath(3)));
        Assert.False(TableCommands.AddColumn(invalidState, new NodePath(0, 0)));
        Assert.Equal(0, invalidState.History.UndoCount);
    }

    [Fact]
    public void DeleteRowRemapsSelectionFromDeletedCellAndPreservesSurvivors()
    {
        var table = Table(
            2,
            2,
            cells:
            [
                Cell(0, 0, "A", "c00", Attrs(("tag", "a"))),
                Cell(0, 1, "B", "c01"),
                Cell(1, 0, "C", "c10"),
                Cell(1, 1, "D", "c11"),
            ]);
        var document = Page(Paragraph("intro", "intro-id"), table, Paragraph("tail", "tail-id"));
        var state = State(document, new NodePath(1, 2, 0), 1);

        Assert.True(TableCommands.DeleteRow(state, new NodePath(1), 0));

        var updated = state.Document.Root.Children[1];
        Assert.Equal(1, updated.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(2, updated.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(2, updated.Children.Count);
        Assert.Equal("c10", updated.Children[0].Id);
        Assert.Equal("C", updated.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal("c11", updated.Children[1].Id);
        Assert.Equal(0, updated.Children[0].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal(1, updated.Children[1].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(0, updated.Children[1].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children[1].Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 2, 0), 1)),
            state.Selection);
        Assert.True(state.Redo());
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 1)),
            state.Selection);
    }

    [Fact]
    public void DeleteRowRemapsSelectionFromDeletedCellToNearestCell()
    {
        var table = Table(
            2,
            2,
            cells:
            [
                Cell(0, 0, "A", "c00"),
                Cell(0, 1, "B", "c01"),
                Cell(1, 0, "C", "c10"),
                Cell(1, 1, "D", "c11"),
            ]);
        var state = State(Page(table), new NodePath(0, 1, 0), 1);

        Assert.True(TableCommands.DeleteRow(state, new NodePath(0), 0));

        var updated = state.Document.Root.Children[0];
        Assert.Equal(["c10", "c11"], updated.Children.Select(cell => cell.Id).ToArray());
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 0)),
            state.Selection);
        Assert.Equal(0, state.Selection!.Start.Offset);
        Assert.True(state.Document.TryGetNode(state.Selection.Start.Path, out var selected));
        Assert.Equal("D", selected!.Delta!.PlainText);
    }

    [Fact]
    public void DeleteRowLastRowTargetsPreviousRowAndPreservesOutsideSelection()
    {
        var table = Table(
            2,
            2,
            cells:
            [
                Cell(0, 0, "A", "c00", Attrs(("tag", "a"))),
                Cell(0, 1, "B", "c01"),
                Cell(1, 0, "C", "c10"),
                Cell(1, 1, "D", "c11"),
            ]);
        var document = Page(table, Paragraph("tail", "tail-id"));
        var state = State(document, new NodePath(0, 3, 0), 1);

        Assert.True(TableCommands.DeleteRow(state, new NodePath(0), 1));

        var updated = state.Document.Root.Children[0];
        Assert.Equal("c00", updated.Children[0].Id);
        Assert.Equal("a", updated.Children[0].Attributes.GetString("tag"));
        Assert.Equal("c01", updated.Children[1].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 0)),
            state.Selection);

        var outsideState = State(Page(Table(2, 2), Paragraph("tail", "tail-id")), new NodePath(1), 2);
        Assert.True(TableCommands.DeleteRow(outsideState, new NodePath(0), 0));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 2)),
            outsideState.Selection);
    }

    [Fact]
    public void DeleteRowOnSingleRowTableDeletesTableAndFallsBackToNeighbouringText()
    {
        var table = Table(1, 2, cells: [Cell(0, 0, "A", "c0"), Cell(0, 1, "B", "c1")]);
        var tail = Paragraph("tail", "tail-id");
        var document = Page(table, tail);
        var state = State(document, new NodePath(0, 1, 0), 1);

        Assert.True(TableCommands.DeleteRow(state, new NodePath(0), 0));

        Assert.Single(state.Document.Root.Children);
        Assert.Same(tail, state.Document.Root.Children[0]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(BlockTypes.Table, state.Document.Root.Children[0].Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 1)),
            state.Selection);
    }

    [Fact]
    public void DeleteRowRejectsInvalidIndexesAndNonTablePaths()
    {
        var document = Page(Table(2, 2), Paragraph("tail"));
        var state = State(document, new NodePath(1), 0);

        Assert.False(TableCommands.DeleteRow(state, new NodePath(0), -1));
        Assert.False(TableCommands.DeleteRow(state, new NodePath(0), 2));
        Assert.False(TableCommands.DeleteRow(state, new NodePath(1), 0));
        Assert.False(TableCommands.DeleteRow(state, new NodePath(9), 0));
        Assert.Equal(0, state.History.UndoCount);
        Assert.Same(document, state.Document);
    }

    [Fact]
    public void DeleteColumnRemovesColumnRenormalizesWidthsAndRemapsDeletedSelection()
    {
        var table = Table(
            2,
            2,
            extra: Attrs((AttributeKeys.ColumnWidths, XmlValue.List(XmlValue.From(0.25d), XmlValue.From(0.75d)))),
            cells:
            [
                Cell(0, 0, "A", "c00"),
                Cell(0, 1, "B", "c01"),
                Cell(1, 0, "C", "c10"),
                Cell(1, 1, "D", "c11"),
            ]);
        var document = Page(table, Paragraph("tail", "tail-id"));
        var state = State(document, new NodePath(0, 3, 0), 1);

        Assert.True(TableCommands.DeleteColumn(state, new NodePath(0), 1));

        var updated = state.Document.Root.Children[0];
        Assert.Equal(1, updated.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(2, updated.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(2, updated.Children.Count);
        Assert.Equal("c00", updated.Children[0].Id);
        Assert.Equal("c10", updated.Children[1].Id);
        Assert.Equal(0, updated.Children[0].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(1, updated.Children[1].Attributes.GetInt(AttributeKeys.RowPosition));
        AssertWidths([120d], updated);
        Assert.True(updated.Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.ColsLen));
        AssertWidths([120d, 330d], state.Document.Root.Children[0]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 3, 0), 1)),
            state.Selection);
    }

    [Fact]
    public void DeleteColumnRemapsSurvivingSelectionAndHandlesSingleColumn()
    {
        var table = Table(
            2,
            2,
            extra: Attrs((AttributeKeys.ColumnWidths, XmlValue.List(XmlValue.From(0.25d), XmlValue.From(0.75d)))),
            cells:
            [
                Cell(0, 0, "A", "c00"),
                Cell(0, 1, "B", "c01"),
                Cell(1, 0, "C", "c10"),
                Cell(1, 1, "D", "c11"),
            ]);
        var state = State(Page(table), new NodePath(0, 3, 0), 1);

        Assert.True(TableCommands.DeleteColumn(state, new NodePath(0), 0));

        var updated = state.Document.Root.Children[0];
        Assert.Equal(["B", "D"], updated.Children.Select(cell => cell.Children[0].Delta!.PlainText).ToArray());
        Assert.Equal("c01", updated.Children[0].Id);
        Assert.Equal("c11", updated.Children[1].Id);
        AssertWidths([330d], updated);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 1)),
            state.Selection);

        var singleColumn = Table(2, 1, cells: [Cell(0, 0, "A", "a"), Cell(1, 0, "C", "c")]);
        var tail = Paragraph("tail");
        var singleState = State(Page(singleColumn, tail), new NodePath(0, 1, 0), 0);
        Assert.True(TableCommands.DeleteColumn(singleState, new NodePath(0), 0));
        Assert.Single(singleState.Document.Root.Children);
        Assert.Same(tail, singleState.Document.Root.Children[0]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            singleState.Selection);

        var invalidState = State(Page(Table(2, 2), Paragraph("tail")), new NodePath(1), 0);
        Assert.False(TableCommands.DeleteColumn(invalidState, new NodePath(0), -1));
        Assert.False(TableCommands.DeleteColumn(invalidState, new NodePath(0), 2));
        Assert.False(TableCommands.DeleteColumn(invalidState, new NodePath(1), 0));
        Assert.False(TableCommands.DeleteColumn(invalidState, new NodePath(0, 0), 0));
        Assert.Equal(0, invalidState.History.UndoCount);
    }

    [Fact]
    public void DeleteColumnWithoutStoredWidthsLeavesRatiosImplicit()
    {
        var table = Table(1, 2, cells: [Cell(0, 0, "A"), Cell(0, 1, "B")]);
        var state = State(Page(table), new NodePath(0, 1, 0), 0);

        Assert.True(TableCommands.DeleteColumn(state, new NodePath(0), 0));

        var updated = state.Document.Root.Children[0];
        Assert.False(updated.Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        Assert.Equal("B", Assert.Single(updated.Children).Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
            state.Selection);
    }

    [Fact]
    public void DeleteTableResolvesNearestTableFromCellPath()
    {
        var tail = Paragraph("tail", "tail-id");
        var state = State(Page(Table(2, 2), tail), new NodePath(0, 1, 0), 1);

        Assert.True(TableCommands.DeleteTable(state, new NodePath(0, 2, 0)));

        Assert.Single(state.Document.Root.Children);
        Assert.Same(tail, state.Document.Root.Children[0]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.False(TableCommands.DeleteTable(state, new NodePath(0)));
    }

    [Fact]
    public void HeaderFlagsToggleUndoablyAndPreserveCellsSelectionAndUnknownAttributes()
    {
        var table = Table(2, 2, extra: Attrs(("custom", "keep")));
        var document = Page(table);
        var state = State(document, new NodePath(0, 3, 0), 1);
        var originalSelection = state.Selection;
        var originalCells = table.Children.Select(cell => cell.Id).ToArray();

        Assert.True(TableCommands.SetHeaderRow(state, new NodePath(0), true));
        var updated = state.Document.Root.Children[0];
        Assert.True(updated.Attributes.GetBool(AttributeKeys.HeaderRow));
        Assert.Equal("keep", updated.Attributes.GetString("custom"));
        Assert.Equal(originalCells, updated.Children.Select(cell => cell.Id).ToArray());
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 3, 0), 1)), state.Selection);
        Assert.Equal(originalSelection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.False(TableCommands.SetHeaderRow(state, new NodePath(0), true));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(TableCommands.ToggleHeaderRow(state, new NodePath(0)));
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.HeaderRow));
        Assert.Equal(2, state.History.UndoCount);

        Assert.False(TableCommands.SetHeaderRow(state, new NodePath(0), false));
        Assert.True(TableCommands.ToggleHeaderColumn(state, new NodePath(0)));
        Assert.True(state.Document.Root.Children[0].Attributes.GetBool(AttributeKeys.HeaderColumn));
        Assert.True(TableCommands.SetHeaderColumn(state, new NodePath(0), false));
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.HeaderColumn));

        Assert.True(state.Undo());
        Assert.True(state.Document.Root.Children[0].Attributes.GetBool(AttributeKeys.HeaderColumn));
        Assert.True(state.Undo());
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.HeaderColumn));
        Assert.True(state.Undo());
        Assert.True(state.Document.Root.Children[0].Attributes.GetBool(AttributeKeys.HeaderRow));
        Assert.True(state.Undo());
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.HeaderRow));

        Assert.False(TableCommands.ToggleHeaderRow(state, new NodePath(5)));
        Assert.False(TableCommands.SetHeaderColumn(state, new NodePath(0, 0, 0), true));
    }

    [Fact]
    public void ResizeColumnsStoresNormalizedRatiosAndResetRemovesThem()
    {
        var table = Table(
            1,
            3,
            extra: Attrs(("custom", true)),
            cells: [Cell(0, 0, "A", "a"), Cell(0, 1, "B", "b"), Cell(0, 2, "C", "c")]);
        var state = State(Page(table), new NodePath(0, 1, 0), 0);
        var originalSelection = state.Selection;

        Assert.True(TableCommands.ResizeColumns(state, new NodePath(0), [200d, 200d, 400d]));

        var resized = state.Document.Root.Children[0];
        AssertWidths([200d, 200d, 400d], resized);
        var stored = resized.Attributes.Get(AttributeKeys.ColumnWidths)!;
        Assert.True(stored.IsList);
        Assert.Equal(3, stored.Count);
        Assert.Equal(200d, stored[0]!.GetValue<double>(), precision: 9);
        Assert.Equal(200d, stored[1]!.GetValue<double>(), precision: 9);
        Assert.Equal(400d, stored[2]!.GetValue<double>(), precision: 9);
        Assert.Equal(["a", "b", "c"], resized.Children.Select(cell => cell.Id).ToArray());
        Assert.True(resized.Attributes.GetBool("custom"));
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 0)), state.Selection);
        Assert.Equal(originalSelection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [200d, 200d, 400d]));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [200d, 400d]));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [200d, 0d, 400d]));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [200d, -1d, 400d]));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [200d, double.NaN, 400d]));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [200d, double.PositiveInfinity, 400d]));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(5), [200d, 200d, 200d]));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0, 0), [200d, 200d, 200d]));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(TableCommands.ResetColumnWidths(state, new NodePath(0)));
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        AssertWidths([220d, 220d, 220d], state.Document.Root.Children[0]);
        Assert.Equal(2, state.History.UndoCount);
        Assert.False(TableCommands.ResetColumnWidths(state, new NodePath(0)));
        Assert.False(TableCommands.ResetColumnWidths(state, new NodePath(5)));
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());
        AssertWidths([200d, 200d, 400d], state.Document.Root.Children[0]);
        Assert.True(state.Undo());
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        Assert.True(state.Redo());
        AssertWidths([200d, 200d, 400d], state.Document.Root.Children[0]);
    }

    [Fact]
    public void ResizeColumnsAcceptsEqualValuesAsStoredAndResetsToEqualShares()
    {
        var state = State(Page(Table(1, 2)), new NodePath(0, 0, 0), 0);

        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [220d, 220d]));
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(TableCommands.ResizeColumns(state, new NodePath(0), [300d, 100d]));
        AssertWidths([300d, 120d], state.Document.Root.Children[0]);
        Assert.True(TableCommands.ResizeColumns(state, new NodePath(0), [120d, 120d]));
        AssertWidths([120d, 120d], state.Document.Root.Children[0]);
        Assert.True(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        Assert.Equal(2, state.History.UndoCount);
        Assert.True(TableCommands.ResetColumnWidths(state, new NodePath(0)));
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        AssertWidths([220d, 220d], state.Document.Root.Children[0]);
    }

    [Fact]
    public void NavigateCellMovesCaretForwardAndBackwardAndAddsRowAtEnd()
    {
        var table = Table(
            2,
            2,
            cells:
            [
                Cell(0, 0, "A", "c0"),
                Cell(0, 1, "B", "c1"),
                Cell(1, 0, "C", "c2"),
                Cell(1, 1, "D", "c3"),
            ]);
        var state = State(Page(table), new NodePath(0, 0, 0), 0);

        Assert.True(TableCommands.NavigateCell(state, forward: true));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 1)),
            state.Selection);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(TableCommands.NavigateCell(state, forward: true));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 2, 0), 1)),
            state.Selection);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(TableCommands.NavigateCell(state, forward: false));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 1)),
            state.Selection);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(TableCommands.NavigateCell(state, forward: false));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 1)),
            state.Selection);
        Assert.True(TableCommands.NavigateCell(state, forward: false));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 1)),
            state.Selection);
        Assert.Equal(0, state.History.UndoCount);

        state.SetCaret(new DocumentPosition(new NodePath(0, 3, 0), 1));
        Assert.True(TableCommands.NavigateCell(state, forward: true));

        var updated = state.Document.Root.Children[0];
        Assert.Equal(3, updated.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(6, updated.Children.Count);
        Assert.Equal("c0", updated.Children[0].Id);
        Assert.Equal("c3", updated.Children[3].Id);
        Assert.Equal(string.Empty, updated.Children[4].Children[0].Delta!.PlainText);
        Assert.Equal(string.Empty, updated.Children[5].Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 4, 0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Equal(2, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 3, 0), 1)),
            state.Selection);
        Assert.True(state.Redo());
        Assert.Equal(3, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 4, 0), 0)),
            state.Selection);
    }

    [Fact]
    public void NavigateCellWrapsRowsBackwardAndIgnoresSelectionsOutsideCells()
    {
        var table = Table(
            2,
            2,
            cells:
            [
                Cell(0, 0, "A"),
                Cell(0, 1, "B"),
                Cell(1, 0, "C"),
                Cell(1, 1, "D"),
            ]);
        var state = State(Page(Paragraph("outside"), table), new NodePath(0), 2);

        Assert.False(TableCommands.NavigateCell(state, forward: true));
        Assert.False(TableCommands.NavigateCell(state, forward: false));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
        Assert.Equal(0, state.History.UndoCount);

        state.SetSelection(DocumentSelection.Create(new NodePath(1, 0, 0), 0, 1));
        Assert.False(TableCommands.NavigateCell(state, forward: true));

        state.SetCaret(new DocumentPosition(new NodePath(1, 2, 0), 0));
        Assert.True(TableCommands.NavigateCell(state, forward: false));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 1, 0), 1)),
            state.Selection);

        state.SetCaret(new DocumentPosition(new NodePath(1, 0, 0), 0));
        Assert.True(TableCommands.NavigateCell(state, forward: false));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
            state.Selection);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void NavigateCellInsertsParagraphInCellWithoutTextBlock()
    {
        var malformedCell = new Node(
            BlockTypes.TableCell,
            Attrs((AttributeKeys.RowPosition, 0), (AttributeKeys.ColPosition, 1)),
            children: [new Node(BlockTypes.Divider)]);
        var table = new Node(
            BlockTypes.Table,
            Attrs((AttributeKeys.ColsLen, 2), (AttributeKeys.RowsLen, 1)),
            children: [Cell(0, 0, "A"), malformedCell]);
        var state = State(Page(table), new NodePath(0, 0, 0), 0);

        Assert.True(TableCommands.NavigateCell(state, forward: true));

        var updatedCell = state.Document.Root.Children[0].Children[1];
        Assert.Equal(2, updatedCell.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, updatedCell.Children[0].Type);
        Assert.Equal(BlockTypes.Divider, updatedCell.Children[1].Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1, 0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void TextEditingInsideCellsKeepsTableStructureSafe()
    {
        var table = Table(
            2,
            2,
            cells:
            [
                Cell(0, 0, "Hi", "c0"),
                Cell(0, 1, "Next", "c1"),
                Cell(1, 0, "Lower", "c2"),
                Cell(1, 1, "Last", "c3"),
            ]);
        var state = State(Page(table), new NodePath(0, 0, 0), 1);

        Assert.True(TextEditingCommands.InsertText(state, "!"));
        Assert.Equal("H!i", state.Document.Root.Children[0].Children[0].Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 2)),
            state.Selection);
        Assert.True(state.Undo());
        Assert.Equal("Hi", state.Document.Root.Children[0].Children[0].Children[0].Delta!.PlainText);

        state.SetCaret(new DocumentPosition(new NodePath(0, 0, 0), 0));
        Assert.False(TextEditingCommands.DeleteBackward(state));
        Assert.Equal(4, state.Document.Root.Children[0].Children.Count);
        Assert.Equal(BlockTypes.TableCell, state.Document.Root.Children[0].Children[0].Type);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Children[0].Children[0].Type);

        var lastCellParagraph = new NodePath(0, 3, 0);
        state.SetCaret(new DocumentPosition(lastCellParagraph, 4));
        Assert.False(TextEditingCommands.DeleteForward(state));
        Assert.Equal(4, state.Document.Root.Children[0].Children.Count);

        state.SetCaret(new DocumentPosition(new NodePath(0, 0, 0), 2));
        Assert.False(TextEditingCommands.DeleteForward(state));
        Assert.Equal(4, state.Document.Root.Children[0].Children.Count);

        state.SetCaret(new DocumentPosition(new NodePath(0, 0, 0), 1));
        Assert.True(TextEditingCommands.InsertNewline(state));
        var cell = state.Document.Root.Children[0].Children[0];
        Assert.Equal(2, cell.Children.Count);
        Assert.Equal("H", cell.Children[0].Delta!.PlainText);
        Assert.Equal("i", cell.Children[1].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 1), 0)),
            state.Selection);
        Assert.Equal(4, state.Document.Root.Children[0].Children.Count);
        Assert.Equal(2, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(2, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.ColsLen));

        state.SetCaret(new DocumentPosition(new NodePath(0, 0, 1), 0));
        Assert.True(TextEditingCommands.DeleteBackward(state));
        Assert.Single(state.Document.Root.Children[0].Children[0].Children);
        Assert.Equal("Hi", state.Document.Root.Children[0].Children[0].Children[0].Delta!.PlainText);
        Assert.Equal(4, state.Document.Root.Children[0].Children.Count);
    }

    [Fact]
    public void CrossCellSelectionDeletionIsRejectedWithoutCorruptingTable()
    {
        var table = Table(
            2,
            2,
            cells:
            [
                Cell(0, 0, "Alpha", "c0"),
                Cell(0, 1, "Beta", "c1"),
                Cell(1, 0, "Gamma", "c2"),
                Cell(1, 1, "Delta", "c3"),
            ]);
        var document = Page(table);
        var state = new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0, 0, 0), 1),
                new DocumentPosition(new NodePath(0, 3, 0), 2)));

        Assert.False(TextEditingCommands.DeleteBackward(state));
        Assert.False(TextEditingCommands.DeleteForward(state));
        Assert.False(TextEditingCommands.DeleteSelection(state));
        Assert.False(TextEditingCommands.InsertText(state, "x"));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(4, state.Document.Root.Children[0].Children.Count);
        Assert.Equal(["Alpha", "Beta", "Gamma", "Delta"], state.Document.Root.Children[0].Children.Select(cell =>
            cell.Children[0].Delta!.PlainText).ToArray());
        var layout = TableLayout.Resolve(state.Document.Root.Children[0]);
        Assert.True(layout.IsCanonical);
        Assert.Equal(2, layout.RowCount);
        Assert.Equal(2, layout.ColumnCount);

        state.SetSelection(DocumentSelection.Create(new NodePath(0, 0, 0), 0, 1));
        Assert.True(TextEditingCommands.DeleteSelection(state));
        Assert.Equal("lpha", state.Document.Root.Children[0].Children[0].Children[0].Delta!.PlainText);
        Assert.Equal(4, state.Document.Root.Children[0].Children.Count);
        Assert.True(state.Undo());
        Assert.Equal("Alpha", state.Document.Root.Children[0].Children[0].Children[0].Delta!.PlainText);
    }

    [Fact]
    public void LegacyTableIsNormalizedByStructuralCommandsWhilePreservingCells()
    {
        var legacy = new Node(
            BlockTypes.Table,
            Attributes.From(
            [
                new KeyValuePair<string, XmlValue?>("col_count", XmlValue.From(2)),
                new KeyValuePair<string, XmlValue?>("row_count", XmlValue.From(1)),
                new KeyValuePair<string, XmlValue?>("column_widths", XmlValue.List(XmlValue.From(200), XmlValue.From(300))),
                new KeyValuePair<string, XmlValue?>("extraTableAttr", XmlValue.From("keep")),
            ]),
            children:
            [
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell A"), id: "cell-a"),
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell B"), id: "cell-b"),
            ],
            id: "legacy-table");
        var tail = Paragraph("tail", "tail-id");
        var state = State(Page(legacy, tail), new NodePath(1), 0);

        Assert.True(TableCommands.AddRow(state, new NodePath(0)));

        var updated = state.Document.Root.Children[0];
        Assert.Equal("legacy-table", updated.Id);
        Assert.Equal(2, updated.Attributes.GetInt(AttributeKeys.ColsLen));
        Assert.Equal(2, updated.Attributes.GetInt(AttributeKeys.RowsLen));
        Assert.Equal(2, updated.Attributes.GetInt("col_count"));
        Assert.Equal(2, updated.Attributes.GetInt("row_count"));
        Assert.Equal("keep", updated.Attributes.GetString("extraTableAttr"));
        Assert.True(updated.Attributes.ContainsKey("column_widths"));
        Assert.Equal(4, updated.Children.Count);
        Assert.Equal("cell-a", updated.Children[0].Id);
        Assert.Equal("Cell A", updated.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.TableCell, updated.Children[0].Type);
        Assert.Equal(0, updated.Children[0].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal(0, updated.Children[0].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal("cell-b", updated.Children[1].Id);
        Assert.Equal("Cell B", updated.Children[1].Delta!.PlainText);
        Assert.Equal(1, updated.Children[1].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal(string.Empty, updated.Children[2].Children[0].Delta!.PlainText);
        Assert.Equal(string.Empty, updated.Children[3].Children[0].Delta!.PlainText);
        Assert.Equal(1, updated.Children[2].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal(1, updated.Children[3].Attributes.GetInt(AttributeKeys.RowPosition));

        var layout = TableLayout.Resolve(updated);
        Assert.True(layout.IsCanonical);
        Assert.Equal(2, layout.RowCount);
        Assert.Equal(2, layout.ColumnCount);
        Assert.Equal(4, layout.Cells.Count);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
    }

    [Fact]
    public void CanonicalTableXmlRoundTripsAttributesCellContentAndOrder()
    {
        var table = Table(
            2,
            2,
            extra: Attrs(
                (AttributeKeys.HeaderRow, true),
                (AttributeKeys.HeaderColumn, true),
                (AttributeKeys.ColumnWidths, XmlValue.List(XmlValue.From(0.3d), XmlValue.From(0.7d))),
                (AttributeKeys.ColDefaultWidth, 120.5d),
                ("extra", "kept")),
            cells:
            [
                Cell(0, 0, "Feature", "id-0"),
                Cell(0, 1, "Status", "id-1"),
                Cell(1, 0, "Tables", "id-2"),
                Cell(1, 1, "Ready", "id-3"),
            ]);
        var document = Page(Paragraph("intro"), table, Paragraph(string.Empty));
        var xml = DocumentXml.Serialize(document, indented: true);

        var reloaded = DocumentXml.Deserialize(xml);
        var reloadedTable = reloaded.Root.Children[1];
        Assert.Equal(BlockTypes.Table, reloadedTable.Type);
        Assert.Equal(4, reloadedTable.Children.Count);
        Assert.Equal("Feature", reloadedTable.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal(0, reloadedTable.Children[0].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal(0, reloadedTable.Children[0].Attributes.GetInt(AttributeKeys.ColPosition));
        Assert.Equal("Ready", reloadedTable.Children[3].Children[0].Delta!.PlainText);
        Assert.Equal(1, reloadedTable.Children[3].Attributes.GetInt(AttributeKeys.RowPosition));
        Assert.Equal(1, reloadedTable.Children[3].Attributes.GetInt(AttributeKeys.ColPosition));
        var layout = TableLayout.Resolve(reloadedTable);
        Assert.True(layout.IsCanonical);
        Assert.True(layout.HeaderRow);
        Assert.True(layout.HeaderColumn);
        AssertWidths([120d, 168.7d], reloadedTable);
        Assert.Equal(120.5d, reloadedTable.Attributes.Get(AttributeKeys.ColDefaultWidth)!.GetValue<double>());
        Assert.Equal("kept", reloadedTable.Attributes.GetString("extra"));
        Assert.Equal(xml, DocumentXml.Serialize(reloaded, indented: true));
    }
}
