using System.Text.Json.Nodes;

namespace Unieditor.Core.Documents;

/// <summary>
/// One resolved cell of a table: its grid position, the child index of the cell node in the
/// table's children list and the cell node itself. Legacy or malformed tables resolve cells
/// in row-major order without mutating the document.
/// </summary>
public sealed record TableCellLayout(int Row, int Column, int ChildIndex, Node Node);

/// <summary>
/// Address of a node relative to its nearest enclosing table. <see cref="CellPath"/> is the
/// path of the owning <c>table/cell</c> node, while <see cref="TablePath"/> and the row and
/// column indexes identify that cell inside the resolved grid.
/// </summary>
public sealed record TablePosition(
    NodePath TablePath,
    int Row,
    int Column,
    int CellChildIndex,
    NodePath CellPath,
    int RowCount,
    int ColumnCount);

/// <summary>
/// Resolves the effective grid of a <see cref="BlockTypes.Table"/> node using the
/// AppFlowy-compatible schema: table attributes <c>colsLen</c>, <c>rowsLen</c> and flat
/// row-major <c>table/cell</c> children carrying <c>rowPosition</c> and <c>colPosition</c>.
/// Width ratios are stored on the table as a normalized <c>columnWidths</c> array of
/// positive finite doubles summing to one; when absent, columns share the width equally.
/// Header flags live on the table as booleans <c>headerRow</c> and <c>headerColumn</c>,
/// present and true only while enabled. The legacy <c>col_count</c>/<c>row_count</c>,
/// <c>column_widths</c> and direct-delta cell shapes are understood for rendering and are
/// preserved on load; resolution never throws and never mutates the document. Malformed
/// tables fall back to positions when complete, otherwise to stored dimensions or a single
/// row of cells in document order.
/// </summary>
public sealed class TableLayout
{
    private const string LegacyColCountKey = "col_count";
    private const string LegacyRowCountKey = "row_count";
    private const string LegacyColumnWidthsKey = "column_widths";
    private const int MaxInferredRows = 1000;
    private const int MaxInferredColumns = 128;

    internal static readonly TableLayout EmptyLayout = new(
        0,
        0,
        isCanonical: false,
        Array.Empty<TableCellLayout>(),
        Array.Empty<double>(),
        headerRow: false,
        headerColumn: false);

    public TableLayout(
        int rowCount,
        int columnCount,
        bool isCanonical,
        IReadOnlyList<TableCellLayout> cells,
        IReadOnlyList<double> columnWidths,
        bool headerRow,
        bool headerColumn)
    {
        RowCount = rowCount;
        ColumnCount = columnCount;
        IsCanonical = isCanonical;
        Cells = cells;
        ColumnWidths = columnWidths;
        HeaderRow = headerRow;
        HeaderColumn = headerColumn;
    }

    public int RowCount { get; }

    public int ColumnCount { get; }

    /// <summary>
    /// True when the table has explicit dimensions, a matching row-major cell count and
    /// complete unique position attributes on every cell.
    /// </summary>
    public bool IsCanonical { get; }

    /// <summary>Resolved cells ordered row-major.</summary>
    public IReadOnlyList<TableCellLayout> Cells { get; }

    /// <summary>Effective normalized column width ratios summing to one.</summary>
    public IReadOnlyList<double> ColumnWidths { get; }

    public bool HeaderRow { get; }

    public bool HeaderColumn { get; }

    public bool IsEmpty => RowCount == 0 || ColumnCount == 0;

    public static TableLayout Resolve(Node? table)
    {
        if (table is null ||
            !string.Equals(table.Type, BlockTypes.Table, StringComparison.Ordinal) ||
            table.Children.Count == 0)
        {
            return EmptyLayout;
        }

        var children = table.Children;
        var count = children.Count;
        var attributes = table.Attributes;
        var headerRow = attributes.GetBool(AttributeKeys.HeaderRow);
        var headerColumn = attributes.GetBool(AttributeKeys.HeaderColumn);

        if (TryReadPositiveInt(attributes, AttributeKeys.ColsLen, MaxInferredColumns, out var colsLen) &&
            TryReadPositiveInt(attributes, AttributeKeys.RowsLen, MaxInferredRows, out var rowsLen) &&
            (long)rowsLen * colsLen == count &&
            TryBuildCanonicalCells(children, rowsLen, colsLen, out var canonicalCells))
        {
            return new TableLayout(
                rowsLen,
                colsLen,
                isCanonical: true,
                canonicalCells,
                ResolveColumnWidths(table, colsLen),
                headerRow,
                headerColumn);
        }

        if (TryReadPositionMap(children, out var positionMap, out var rows, out var columns))
        {
            return new TableLayout(
                rows,
                columns,
                isCanonical: false,
                BuildCellsFromPositionMap(children, positionMap),
                ResolveColumnWidths(table, columns),
                headerRow,
                headerColumn);
        }

        if (!TryInferDimensions(table, count, out rows, out columns))
        {
            rows = 1;
            columns = Math.Min(count, MaxInferredColumns);
        }

        var cells = new TableCellLayout[count];
        for (var i = 0; i < count; i++)
        {
            cells[i] = new TableCellLayout(i / columns, i % columns, i, children[i]);
        }

        return new TableLayout(
            rows,
            columns,
            isCanonical: false,
            Array.AsReadOnly(cells),
            ResolveColumnWidths(table, columns),
            headerRow,
            headerColumn);
    }

    public bool TryGetCell(int row, int column, out TableCellLayout? cell)
    {
        foreach (var candidate in Cells)
        {
            if (candidate.Row == row && candidate.Column == column)
            {
                cell = candidate;
                return true;
            }
        }

        cell = null;
        return false;
    }

    public bool TryGetCellByChildIndex(int childIndex, out TableCellLayout? cell)
    {
        foreach (var candidate in Cells)
        {
            if (candidate.ChildIndex == childIndex)
            {
                cell = candidate;
                return true;
            }
        }

        cell = null;
        return false;
    }

    public bool HasCellAt(int row, int column)
    {
        return TryGetCell(row, column, out _);
    }

    /// <summary>
    /// Resolves normalized column width ratios for a table with <paramref name="columnCount"/>
    /// columns. Stored canonical <c>columnWidths</c> (then legacy <c>column_widths</c>) win
    /// when they are a valid array of positive finite numbers matching the column count;
    /// otherwise columns share the width equally.
    /// </summary>
    public static IReadOnlyList<double> ResolveColumnWidths(Node? table, int columnCount)
    {
        if (columnCount <= 0)
        {
            return Array.Empty<double>();
        }

        if (table is not null)
        {
            if (TryReadRatios(table.Attributes.Get(AttributeKeys.ColumnWidths), columnCount, out var ratios) ||
                TryReadRatios(table.Attributes.Get(LegacyColumnWidthsKey), columnCount, out ratios))
            {
                return ratios;
            }
        }

        return ColumnLayout.EqualWidths(columnCount);
    }

    public static bool IsHeaderRow(Node? table)
    {
        return table is not null && table.Attributes.GetBool(AttributeKeys.HeaderRow);
    }

    public static bool IsHeaderColumn(Node? table)
    {
        return table is not null && table.Attributes.GetBool(AttributeKeys.HeaderColumn);
    }

    /// <summary>
    /// Finds the nearest table node at or above <paramref name="path"/>. Returns false for
    /// the document root, missing paths and paths outside any table.
    /// </summary>
    public static bool TryFindTablePath(Document document, NodePath path, out NodePath tablePath)
    {
        ArgumentNullException.ThrowIfNull(document);
        tablePath = default;
        if (path.IsRoot ||
            !document.TryGetNode(path, out var target) ||
            target is null)
        {
            return false;
        }

        var segments = path.Segments;
        for (var length = segments.Count; length >= 1; length--)
        {
            var candidate = CreatePath(segments, 0, length);
            if (!document.TryGetNode(candidate, out var node) || node is null)
            {
                continue;
            }

            if (string.Equals(node.Type, BlockTypes.Table, StringComparison.Ordinal))
            {
                tablePath = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Resolves the table cell containing <paramref name="path"/>. The path may address the
    /// cell itself or any descendant inside it; paths that are not strictly inside a table, or
    /// whose table child index is not a resolved cell, return false.
    /// </summary>
    public static bool TryGetTablePosition(Document document, NodePath path, out TablePosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        position = null!;
        if (path.IsRoot ||
            !document.TryGetNode(path, out var target) ||
            target is null)
        {
            return false;
        }

        NodePath? tablePath = null;
        Node? table = null;
        var segments = path.Segments;
        for (var length = segments.Count - 1; length >= 1; length--)
        {
            var candidate = CreatePath(segments, 0, length);
            if (!document.TryGetNode(candidate, out var node) || node is null)
            {
                continue;
            }

            if (string.Equals(node.Type, BlockTypes.Table, StringComparison.Ordinal))
            {
                tablePath = candidate;
                table = node;
                break;
            }
        }

        if (!tablePath.HasValue || table is null)
        {
            return false;
        }

        var tableDepth = tablePath.Value.Count;
        var cellChildIndex = segments[tableDepth];
        var layout = Resolve(table);
        if (!layout.TryGetCellByChildIndex(cellChildIndex, out var cell) || cell is null)
        {
            return false;
        }

        position = new TablePosition(
            tablePath.Value,
            cell.Row,
            cell.Column,
            cell.ChildIndex,
            tablePath.Value.Append(cell.ChildIndex),
            layout.RowCount,
            layout.ColumnCount);
        return true;
    }

    public static bool IsPathInTableCell(Document document, NodePath path)
    {
        return TryGetTablePosition(document, path, out _);
    }

    internal static bool TryReadNumber(JsonNode? node, out double value)
    {
        value = 0d;
        if (node is not JsonValue jsonValue)
        {
            return false;
        }

        if (jsonValue.TryGetValue<double>(out var doubleValue))
        {
            value = doubleValue;
            return true;
        }

        if (jsonValue.TryGetValue<float>(out var floatValue))
        {
            value = floatValue;
            return true;
        }

        if (jsonValue.TryGetValue<long>(out var longValue))
        {
            value = longValue;
            return true;
        }

        if (jsonValue.TryGetValue<int>(out var intValue))
        {
            value = intValue;
            return true;
        }

        if (jsonValue.TryGetValue<decimal>(out var decimalValue))
        {
            value = (double)decimalValue;
            return true;
        }

        return false;
    }

    private static bool TryBuildCanonicalCells(
        IReadOnlyList<Node> children,
        int rows,
        int columns,
        out IReadOnlyList<TableCellLayout> cells)
    {
        cells = Array.Empty<TableCellLayout>();
        var total = rows * columns;
        var map = new int[total];
        Array.Fill(map, -1);
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            if (!string.Equals(child.Type, BlockTypes.TableCell, StringComparison.Ordinal))
            {
                return false;
            }

            if (!TryReadPosition(child, out var row, out var column) ||
                row >= rows ||
                column >= columns)
            {
                return false;
            }

            var slot = row * columns + column;
            if (map[slot] >= 0)
            {
                return false;
            }

            map[slot] = i;
        }

        var result = new TableCellLayout[total];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var childIndex = map[row * columns + column];
                if (childIndex < 0)
                {
                    return false;
                }

                result[row * columns + column] = new TableCellLayout(
                    row,
                    column,
                    childIndex,
                    children[childIndex]);
            }
        }

        cells = Array.AsReadOnly(result);
        return true;
    }

    private static bool TryReadPositionMap(
        IReadOnlyList<Node> children,
        out Dictionary<(int Row, int Column), int> map,
        out int rows,
        out int columns)
    {
        map = new Dictionary<(int, int), int>();
        rows = 0;
        columns = 0;
        var maxRow = -1;
        var maxColumn = -1;
        for (var i = 0; i < children.Count; i++)
        {
            if (!TryReadPosition(children[i], out var row, out var column))
            {
                return false;
            }

            if (!map.TryAdd((row, column), i))
            {
                return false;
            }

            maxRow = Math.Max(maxRow, row);
            maxColumn = Math.Max(maxColumn, column);
        }

        rows = maxRow + 1;
        columns = maxColumn + 1;
        return rows > 0 &&
            columns > 0 &&
            rows <= MaxInferredRows &&
            columns <= MaxInferredColumns;
    }

    private static IReadOnlyList<TableCellLayout> BuildCellsFromPositionMap(
        IReadOnlyList<Node> children,
        Dictionary<(int Row, int Column), int> map)
    {
        var result = new List<TableCellLayout>(children.Count);
        var maxRow = -1;
        var maxColumn = -1;
        foreach (var key in map.Keys)
        {
            maxRow = Math.Max(maxRow, key.Row);
            maxColumn = Math.Max(maxColumn, key.Column);
        }

        for (var row = 0; row <= maxRow; row++)
        {
            for (var column = 0; column <= maxColumn; column++)
            {
                if (map.TryGetValue((row, column), out var childIndex))
                {
                    result.Add(new TableCellLayout(row, column, childIndex, children[childIndex]));
                }
            }
        }

        return Array.AsReadOnly(result.ToArray());
    }

    private static bool TryInferDimensions(Node table, int childCount, out int rows, out int columns)
    {
        rows = 0;
        columns = 0;
        var attributes = table.Attributes;
        if (TryReadPositiveInt(attributes, LegacyColCountKey, MaxInferredColumns, out var legacyCols) &&
            TryReadPositiveInt(attributes, LegacyRowCountKey, MaxInferredRows, out var legacyRows) &&
            (long)legacyRows * legacyCols == childCount)
        {
            rows = legacyRows;
            columns = legacyCols;
            return true;
        }

        var hasCols = TryReadPositiveInt(attributes, AttributeKeys.ColsLen, MaxInferredColumns, out var colsLen);
        var hasRows = TryReadPositiveInt(attributes, AttributeKeys.RowsLen, MaxInferredRows, out var rowsLen);
        if (hasCols && hasRows && (long)rowsLen * colsLen == childCount)
        {
            rows = rowsLen;
            columns = colsLen;
            return true;
        }

        if (hasCols && childCount % colsLen == 0)
        {
            rows = childCount / colsLen;
            columns = colsLen;
            return true;
        }

        if (hasRows && childCount % rowsLen == 0)
        {
            rows = rowsLen;
            columns = childCount / rowsLen;
            return true;
        }

        return false;
    }

    private static bool TryReadPosition(Node cell, out int row, out int column)
    {
        row = 0;
        column = 0;
        return TryReadNonNegativeInt(cell.Attributes, AttributeKeys.RowPosition, MaxInferredRows, out row) &&
            TryReadNonNegativeInt(cell.Attributes, AttributeKeys.ColPosition, MaxInferredColumns, out column);
    }

    private static bool TryReadPositiveInt(Attributes attributes, string key, int max, out int value)
    {
        value = 0;
        return TryReadInt(attributes, key, out value) && value >= 1 && value <= max;
    }

    private static bool TryReadNonNegativeInt(Attributes attributes, string key, int max, out int value)
    {
        value = 0;
        return TryReadInt(attributes, key, out value) && value >= 0 && value < max;
    }

    private static bool TryReadInt(Attributes attributes, string key, out int value)
    {
        value = 0;
        if (!attributes.TryGetValue(key, out var node) || node is not JsonValue jsonValue)
        {
            return false;
        }

        if (jsonValue.TryGetValue<int>(out var intValue))
        {
            value = intValue;
            return true;
        }

        if (jsonValue.TryGetValue<long>(out var longValue) && longValue is >= int.MinValue and <= int.MaxValue)
        {
            value = (int)longValue;
            return true;
        }

        if (jsonValue.TryGetValue<double>(out var doubleValue) &&
            double.IsFinite(doubleValue) &&
            Math.Floor(doubleValue) == doubleValue &&
            doubleValue is >= int.MinValue and <= int.MaxValue)
        {
            value = (int)doubleValue;
            return true;
        }

        return false;
    }

    private static bool TryReadRatios(JsonNode? node, int columnCount, out IReadOnlyList<double> ratios)
    {
        ratios = Array.Empty<double>();
        if (node is not JsonArray array || array.Count != columnCount)
        {
            return false;
        }

        var values = new double[columnCount];
        for (var i = 0; i < columnCount; i++)
        {
            if (!TryReadNumber(array[i], out var value) ||
                !double.IsFinite(value) ||
                value <= 0d)
            {
                return false;
            }

            values[i] = value;
        }

        if (!ColumnLayout.TryNormalizeWidths(values, out var normalized))
        {
            return false;
        }

        ratios = Array.AsReadOnly(normalized);
        return true;
    }

    private static NodePath CreatePath(IReadOnlyList<int> segments, int start, int length)
    {
        if (start == 0 && length == segments.Count)
        {
            return new NodePath(segments.ToArray());
        }

        var slice = new int[length];
        for (var i = 0; i < length; i++)
        {
            slice[i] = segments[start + i];
        }

        return new NodePath(slice);
    }
}
