using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class TableLayoutTests
{
    private static Attributes Attrs(params (string Key, int Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, AttributeValue?>>();
        foreach (var (key, value) in pairs)
        {
            entries.Add(new KeyValuePair<string, AttributeValue?>(key, AttributeValue.From(value)));
        }

        return Attributes.From(entries);
    }

    private static Attributes Attrs(params (string Key, bool Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, AttributeValue?>>();
        foreach (var (key, value) in pairs)
        {
            entries.Add(new KeyValuePair<string, AttributeValue?>(key, AttributeValue.From(value)));
        }

        return Attributes.From(entries);
    }

    private static Node Cell(int row, int col, string text = "", string? id = null, Attributes? extra = null)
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

    private static Node Table(Attributes? attributes, params Node[] cells)
    {
        return new Node(BlockTypes.Table, attributes, children: cells);
    }

    private static Attributes CanonicalAttrs(int rows, int cols, params (string Key, AttributeValue? Value)[] extra)
    {
        var entries = new List<KeyValuePair<string, AttributeValue?>>();
        foreach (var (key, value) in extra)
        {
            entries.Add(new KeyValuePair<string, AttributeValue?>(key, value));
        }

        entries.Add(new KeyValuePair<string, AttributeValue?>(AttributeKeys.ColsLen, AttributeValue.From(cols)));
        entries.Add(new KeyValuePair<string, AttributeValue?>(AttributeKeys.RowsLen, AttributeValue.From(rows)));
        return Attributes.From(entries);
    }

    [Fact]
    public void ResolveReadsCanonicalGridByPositionsRegardlessOfChildOrder()
    {
        var table = Table(
            CanonicalAttrs(
                2,
                3,
                (AttributeKeys.HeaderRow, AttributeValue.From(true)),
                (AttributeKeys.HeaderColumn, AttributeValue.From(true)),
                (AttributeKeys.ColumnWidths, AttributeValue.List(AttributeValue.From(0.25d), AttributeValue.From(0.5d), AttributeValue.From(0.25d)))),
            Cell(1, 2, "r1c2", "id-5"),
            Cell(0, 1, "r0c1", "id-1"),
            Cell(1, 0, "r1c0", "id-3"),
            Cell(0, 2, "r0c2", "id-2"),
            Cell(0, 0, "r0c0", "id-0"),
            Cell(1, 1, "r1c1", "id-4"));

        var layout = TableLayout.Resolve(table);

        Assert.True(layout.IsCanonical);
        Assert.Equal(2, layout.RowCount);
        Assert.Equal(3, layout.ColumnCount);
        Assert.True(layout.HeaderRow);
        Assert.True(layout.HeaderColumn);
        Assert.Equal(6, layout.Cells.Count);
        Assert.Equal(["r0c0", "r0c1", "r0c2", "r1c0", "r1c1", "r1c2"], layout.Cells.Select(cell =>
            cell.Node.Children[0].Delta!.PlainText).ToArray());
        Assert.Equal(0, layout.Cells[0].Row);
        Assert.Equal(0, layout.Cells[0].Column);
        Assert.Equal(4, layout.Cells[0].ChildIndex);
        Assert.Equal("id-1", layout.Cells[1].Node.Id);
        Assert.Equal(1, layout.Cells[1].ChildIndex);
        Assert.Equal(1, layout.Cells[5].Row);
        Assert.Equal(2, layout.Cells[5].Column);
        Assert.Equal(0, layout.Cells[5].ChildIndex);
        Assert.Equal([165d, 330d, 165d], layout.ColumnWidths.ToArray());

        Assert.True(layout.TryGetCell(1, 2, out var found));
        Assert.Equal("id-5", found!.Node.Id);
        Assert.True(layout.TryGetCellByChildIndex(4, out var byIndex));
        Assert.Equal(0, byIndex!.Row);
        Assert.Equal(0, byIndex.Column);
        Assert.True(layout.TryGetCellByChildIndex(3, out var byIndex2));
        Assert.Equal(2, byIndex2!.Column);
        Assert.False(layout.TryGetCell(2, 0, out _));
        Assert.False(layout.TryGetCellByChildIndex(9, out _));
    }

    [Fact]
    public void ResolveReadsLegacyTableFixtureWithoutMutation()
    {
        var table = new Node(
            BlockTypes.Table,
            Attributes.From(
            [
                new KeyValuePair<string, AttributeValue?>("col_count", AttributeValue.From(2)),
                new KeyValuePair<string, AttributeValue?>("row_count", AttributeValue.From(1)),
                new KeyValuePair<string, AttributeValue?>("column_widths", AttributeValue.List(AttributeValue.From(200), AttributeValue.From(300))),
            ]),
            children:
            [
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell A"), id: "cell-a"),
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell B"), id: "cell-b"),
            ],
            id: "table-id");
        var original = table;

        var layout = TableLayout.Resolve(table);

        Assert.Same(original, table);
        Assert.False(layout.IsCanonical);
        Assert.Equal(1, layout.RowCount);
        Assert.Equal(2, layout.ColumnCount);
        Assert.Equal(2, layout.Cells.Count);
        Assert.Equal(0, layout.Cells[0].Row);
        Assert.Equal(0, layout.Cells[0].Column);
        Assert.Equal("cell-a", layout.Cells[0].Node.Id);
        Assert.Equal(1, layout.Cells[1].Column);
        Assert.Equal("cell-b", layout.Cells[1].Node.Id);
        Assert.Equal([200d, 300d], layout.ColumnWidths.ToArray());
        Assert.False(layout.HeaderRow);
        Assert.False(layout.HeaderColumn);
    }

    [Fact]
    public void ResolveInfersSingleRowForUnpositionedTableWithoutCounts()
    {
        var table = Table(
            Attributes.Empty,
            new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("one")),
            new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("two")),
            new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("three")),
            new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("four")));

        var layout = TableLayout.Resolve(table);

        Assert.False(layout.IsCanonical);
        Assert.Equal(1, layout.RowCount);
        Assert.Equal(4, layout.ColumnCount);
        Assert.Equal([0, 1, 2, 3], layout.Cells.Select(cell => cell.Column).ToArray());
        Assert.All(layout.Cells, cell => Assert.Equal(0, cell.Row));
        Assert.Equal([220d, 220d, 220d, 220d], layout.ColumnWidths.ToArray());
    }

    [Fact]
    public void ResolveUsesStoredDimensionsWhenPositionsAreMissingOrDuplicate()
    {
        var missingPositions = Table(
            CanonicalAttrs(2, 2),
            new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("a")),
            new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("b")),
            new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("c")),
            new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("d")));
        var layout = TableLayout.Resolve(missingPositions);
        Assert.False(layout.IsCanonical);
        Assert.Equal(2, layout.RowCount);
        Assert.Equal(2, layout.ColumnCount);
        Assert.Equal(["a", "b", "c", "d"], layout.Cells.Select(cell =>
            cell.Node.Delta!.PlainText).ToArray());
        Assert.Equal(3, layout.Cells[3].ChildIndex);

        var duplicatePositions = Table(
            CanonicalAttrs(2, 2),
            Cell(0, 0, "a"),
            Cell(0, 0, "b"),
            Cell(0, 1, "c"),
            Cell(1, 0, "d"));
        var duplicateLayout = TableLayout.Resolve(duplicatePositions);
        Assert.False(duplicateLayout.IsCanonical);
        Assert.Equal(2, duplicateLayout.RowCount);
        Assert.Equal(2, duplicateLayout.ColumnCount);
        Assert.Equal(["a", "b", "c", "d"], duplicateLayout.Cells.Select(cell =>
            cell.Node.Children[0].Delta!.PlainText).ToArray());

        var mismatchedDimensions = Table(
            CanonicalAttrs(2, 2),
            Cell(0, 0, "a"),
            Cell(1, 0, "b"),
            Cell(0, 1, "c"));
        var mismatched = TableLayout.Resolve(mismatchedDimensions);
        Assert.False(mismatched.IsCanonical);
        Assert.Equal(2, mismatched.RowCount);
        Assert.Equal(2, mismatched.ColumnCount);
        Assert.Equal(["a", "c", "b"], mismatched.Cells.Select(cell =>
            cell.Node.Children[0].Delta!.PlainText).ToArray());
    }

    [Fact]
    public void ResolveAcceptsValidPositionsWithoutDimensionsAndToleratesGaps()
    {
        var positioned = Table(
            Attributes.Empty,
            Cell(1, 1, "r1c1"),
            Cell(0, 0, "r0c0"),
            Cell(0, 1, "r0c1"),
            Cell(1, 0, "r1c0"));
        var layout = TableLayout.Resolve(positioned);
        Assert.False(layout.IsCanonical);
        Assert.Equal(2, layout.RowCount);
        Assert.Equal(2, layout.ColumnCount);
        Assert.Equal(["r0c0", "r0c1", "r1c0", "r1c1"], layout.Cells.Select(cell =>
            cell.Node.Children[0].Delta!.PlainText).ToArray());

        var gapped = Table(
            Attributes.Empty,
            Cell(0, 2, "right"),
            Cell(0, 0, "left"));
        var gappedLayout = TableLayout.Resolve(gapped);
        Assert.Equal(1, gappedLayout.RowCount);
        Assert.Equal(3, gappedLayout.ColumnCount);
        Assert.Equal(2, gappedLayout.Cells.Count);
        Assert.False(gappedLayout.HasCellAt(0, 1));
        Assert.True(gappedLayout.HasCellAt(0, 2));
        Assert.Equal(["left", "right"], gappedLayout.Cells.Select(cell =>
            cell.Node.Children[0].Delta!.PlainText).ToArray());
    }

    [Fact]
    public void ResolveFallsBackFromMalformedPositionsAndDimensions()
    {
        var malformed = Table(
            Attributes.From([new KeyValuePair<string, AttributeValue?>(AttributeKeys.ColsLen, AttributeValue.From("two"))]),
            new Node(BlockTypes.TableCell, Attributes.From([new KeyValuePair<string, AttributeValue?>(AttributeKeys.RowPosition, AttributeValue.From("0"))])),
            new Node(BlockTypes.TableCell, Attributes.From([new KeyValuePair<string, AttributeValue?>(AttributeKeys.RowPosition, AttributeValue.From(-1))])),
            new Node("other", delta: TextDelta.FromPlainText("third")));
        var layout = TableLayout.Resolve(malformed);

        Assert.False(layout.IsCanonical);
        Assert.Equal(1, layout.RowCount);
        Assert.Equal(3, layout.ColumnCount);
        Assert.Equal(3, layout.Cells.Count);
        Assert.Equal(2, layout.Cells[2].ChildIndex);

        var hugeCounts = Table(
            Attributes.From(
            [
                new KeyValuePair<string, AttributeValue?>(AttributeKeys.ColsLen, AttributeValue.From(int.MaxValue)),
                new KeyValuePair<string, AttributeValue?>(AttributeKeys.RowsLen, AttributeValue.From(int.MaxValue)),
            ]),
            Cell(0, 0, "a"),
            Cell(0, 1, "b"));
        var hugeLayout = TableLayout.Resolve(hugeCounts);
        Assert.Equal(1, hugeLayout.RowCount);
        Assert.Equal(2, hugeLayout.ColumnCount);
    }

    [Fact]
    public void ResolveReturnsEmptyForNullNonTableAndEmptyNodes()
    {
        foreach (var node in new Node?[]
                 {
                     null,
                     new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
                     new Node(BlockTypes.Table),
                 })
        {
            var layout = TableLayout.Resolve(node);
            Assert.True(layout.IsEmpty);
            Assert.Equal(0, layout.RowCount);
            Assert.Equal(0, layout.ColumnCount);
            Assert.Empty(layout.Cells);
            Assert.Empty(layout.ColumnWidths);
            Assert.False(layout.HeaderRow);
            Assert.False(layout.HeaderColumn);
        }
    }

    [Fact]
    public void ColumnWidthsUseCanonicalRatiosFirstThenLegacyThenEqualShares()
    {
        var withBoth = Table(
            CanonicalAttrs(
                1,
                2,
                (AttributeKeys.ColumnWidths, AttributeValue.List(AttributeValue.From(330d), AttributeValue.From(110d))),
                ("column_widths", AttributeValue.List(AttributeValue.From(100), AttributeValue.From(300)))),
            Cell(0, 0),
            Cell(0, 1));
        Assert.Equal([330d, 120d], TableLayout.Resolve(withBoth).ColumnWidths.ToArray());

        var legacyRatios = Table(
            CanonicalAttrs(
                1,
                2,
                (AttributeKeys.ColumnWidths, AttributeValue.List(AttributeValue.From(0.75d), AttributeValue.From(0.25d)))),
            Cell(0, 0),
            Cell(0, 1));
        Assert.Equal([330d, 120d], TableLayout.Resolve(legacyRatios).ColumnWidths.ToArray());

        var invalidCanonical = Table(
            CanonicalAttrs(
                1,
                2,
                (AttributeKeys.ColumnWidths, AttributeValue.List(AttributeValue.From(-1d), AttributeValue.From(200d))),
                ("column_widths", AttributeValue.List(AttributeValue.From(150), AttributeValue.From(450)))),
            Cell(0, 0),
            Cell(0, 1));
        Assert.Equal([150d, 450d], TableLayout.Resolve(invalidCanonical).ColumnWidths.ToArray());

        var invalidBoth = Table(
            CanonicalAttrs(
                1,
                2,
                (AttributeKeys.ColumnWidths, AttributeValue.List(AttributeValue.From(200d))),
                ("column_widths", "oops")),
            Cell(0, 0),
            Cell(0, 1));
        Assert.Equal([220d, 220d], TableLayout.Resolve(invalidBoth).ColumnWidths.ToArray());

        var single = Table(CanonicalAttrs(1, 1), Cell(0, 0));
        Assert.Equal([220d], TableLayout.Resolve(single).ColumnWidths.ToArray());
    }

    [Fact]
    public void HeaderFlagsReadBooleanAttributesOnly()
    {
        var headerRow = Table(
            CanonicalAttrs(1, 2, (AttributeKeys.HeaderRow, AttributeValue.From(true))),
            Cell(0, 0),
            Cell(0, 1));
        Assert.True(TableLayout.IsHeaderRow(headerRow));
        Assert.False(TableLayout.IsHeaderColumn(headerRow));

        var headerColumn = Table(
            CanonicalAttrs(
                1,
                2,
                (AttributeKeys.HeaderRow, AttributeValue.From(false)),
                (AttributeKeys.HeaderColumn, AttributeValue.From(true))),
            Cell(0, 0),
            Cell(0, 1));
        Assert.False(TableLayout.IsHeaderRow(headerColumn));
        Assert.True(TableLayout.IsHeaderColumn(headerColumn));
    }

    [Fact]
    public void TablePositionResolvesCellAndNestedDescendants()
    {
        var nestedParagraph = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("inside"));
        var bullet = new Node(BlockTypes.BulletedList, delta: TextDelta.FromPlainText("bullet"), children: [nestedParagraph]);
        var cell = new Node(
            BlockTypes.TableCell,
            Attrs((AttributeKeys.RowPosition, 1), (AttributeKeys.ColPosition, 0)),
            children: [bullet],
            id: "cell");
        var table = new Node(
            BlockTypes.Table,
            CanonicalAttrs(2, 2),
            children:
            [
                Cell(0, 0, "a"),
                Cell(0, 1, "b"),
                cell,
                Cell(1, 1, "d"),
            ],
            id: "table");
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("intro")),
                table,
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("tail")),
            ]));

        var tablePath = new NodePath(1);
        Assert.True(TableLayout.TryFindTablePath(document, tablePath, out var foundTable));
        Assert.Equal(tablePath, foundTable);
        Assert.True(TableLayout.TryFindTablePath(document, new NodePath(1, 2, 0, 0), out foundTable));
        Assert.Equal(tablePath, foundTable);
        Assert.False(TableLayout.TryFindTablePath(document, new NodePath(0), out _));
        Assert.False(TableLayout.TryFindTablePath(document, NodePath.Root, out _));

        Assert.True(TableLayout.TryGetTablePosition(document, new NodePath(1, 2, 0, 0), out var nestedPosition));
        Assert.Equal(tablePath, nestedPosition.TablePath);
        Assert.Equal(1, nestedPosition.Row);
        Assert.Equal(0, nestedPosition.Column);
        Assert.Equal(2, nestedPosition.CellChildIndex);
        Assert.Equal(new NodePath(1, 2), nestedPosition.CellPath);
        Assert.Equal(2, nestedPosition.RowCount);
        Assert.Equal(2, nestedPosition.ColumnCount);
        Assert.True(TableLayout.IsPathInTableCell(document, new NodePath(1, 2, 0, 0)));

        Assert.True(TableLayout.TryGetTablePosition(document, new NodePath(1, 3), out var cellPosition));
        Assert.Equal(1, cellPosition.Row);
        Assert.Equal(1, cellPosition.Column);

        Assert.False(TableLayout.TryGetTablePosition(document, tablePath, out _));
        Assert.False(TableLayout.TryGetTablePosition(document, new NodePath(0), out _));
        Assert.False(TableLayout.TryGetTablePosition(document, new NodePath(1, 9), out _));
        Assert.False(TableLayout.TryGetTablePosition(document, NodePath.Root, out _));
        Assert.False(TableLayout.TryGetTablePosition(document, new NodePath(1, 2, 0, 0, 0, 0), out _));
    }

    [Fact]
    public void TablePositionWorksForLegacyUnpositionedCells()
    {
        var table = new Node(
            BlockTypes.Table,
            Attributes.From([new KeyValuePair<string, AttributeValue?>("col_count", AttributeValue.From(2))]),
            children:
            [
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("A")),
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("B")),
            ]);
        var document = new Document(new Node(BlockTypes.Page, children: [table]));

        Assert.True(TableLayout.TryGetTablePosition(document, new NodePath(0, 1), out var position));
        Assert.Equal(0, position.Row);
        Assert.Equal(1, position.Column);
        Assert.Equal(1, position.CellChildIndex);
    }
}
