using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Commands;

/// <summary>
/// Notion-like table commands over <see cref="EditorState"/>. Tables use the
/// AppFlowy-compatible schema resolved by <see cref="TableLayout"/>: a <c>table</c> node
/// with <c>colsLen</c>, <c>rowsLen</c>, default sizing attributes and a flat row-major list
/// of <c>table/cell</c> children carrying <c>rowPosition</c> and <c>colPosition</c>, each
/// holding an editable paragraph. Header flags (<c>headerRow</c>, <c>headerColumn</c>) and
/// normalized width ratios (<c>columnWidths</c>) are stored on the table node and preserved
/// across structural edits along with unknown attributes, node ids and cell content.
/// Structural commands rebuild the table subtree in one transaction so each operation is a
/// single undo step, and selection endpoints inside the table are remapped to the surviving
/// cells while selection outside the table is left untouched.
/// </summary>
public static class TableCommands
{
    /// <summary>Rows created by <see cref="InsertTable"/> when no count is supplied.</summary>
    public const int DefaultRows = 2;

    /// <summary>Columns created by <see cref="InsertTable"/> when no count is supplied.</summary>
    public const int DefaultColumns = 2;

    public const int MaxRows = 100;
    public const int MaxColumns = 20;

    public const double DefaultColumnWidth = 160d;
    public const double DefaultRowHeight = 40d;
    public const double DefaultMinColumnWidth = 40d;

    private const string LegacyColCountKey = "col_count";
    private const string LegacyRowCountKey = "row_count";

    /// <summary>
    /// Inserts a table with <paramref name="rows"/> rows and <paramref name="columns"/>
    /// columns. Every cell is an empty canonical <c>table/cell</c> holding one empty
    /// paragraph. When <paramref name="anchorPath"/> is supplied the table is inserted
    /// immediately after that block; otherwise it replaces an empty plain paragraph at the
    /// collapsed selection in place or is inserted after the caret block. Selection collapses
    /// at offset zero of the first cell's paragraph. Returns the table path, or null when the
    /// anchor or caret block is unusable.
    /// </summary>
    public static NodePath? InsertTable(
        EditorState state,
        int rows = DefaultRows,
        int columns = DefaultColumns,
        NodePath? anchorPath = null,
        bool before = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateDimensions(rows, columns);
        var table = CreateTableNode(rows, columns);
        var transaction = state.CreateTransaction();
        NodePath tablePath;
        if (anchorPath.HasValue)
        {
            var anchor = anchorPath.Value;
            if (anchor.IsRoot ||
                !state.Document.TryGetNode(anchor, out var anchorNode) ||
                anchorNode is null ||
                !ContentEditablePolicy.IsContentEditable(state.Document, anchor) ||
                !ContentEditablePolicy.IsParentContentEditable(state.Document, anchor))
            {
                return null;
            }

            var parentPath = anchor.Parent!.Value;
            var anchorIndex = anchor.Segments[^1];
            var insertIndex = before ? anchorIndex : anchorIndex + 1;
            transaction.InsertChildren(parentPath, insertIndex, table);
            tablePath = parentPath.Append(insertIndex);
        }
        else
        {
            var selection = state.Selection;
            if (selection is null ||
                !ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
            {
                return null;
            }

            var caretPath = selection.Start.Path;
            if (caretPath.IsRoot ||
                !state.Document.TryGetNode(caretPath, out var current) ||
                current is null ||
                !ContentEditablePolicy.IsParentContentEditable(state.Document, caretPath))
            {
                return null;
            }

            if (IsEmptyPlainParagraph(current))
            {
                transaction.SetNode(caretPath, table);
                tablePath = caretPath;
            }
            else
            {
                var parentPath = caretPath.Parent!.Value;
                var index = caretPath.Segments[^1];
                transaction.InsertChildren(parentPath, index + 1, table);
                tablePath = parentPath.Append(index + 1);
            }
        }

        var firstCellTextPath = tablePath.Append(0).Append(0);
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(firstCellTextPath, 0)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction) ? tablePath : null;
    }

    /// <summary>
    /// Inserts an empty row after <paramref name="afterRow"/> (or appends after the last row
    /// when omitted). Existing cells keep their ids, content and unrelated attributes while
    /// later rows receive incremented <c>rowPosition</c> attributes and the table dimensions
    /// are updated. Selection inside the table follows its cell when positions shift;
    /// selection outside the table is unchanged.
    /// </summary>
    public static bool AddRow(EditorState state, NodePath tablePath, int? afterRow = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetTable(state, tablePath, out var table, out var layout) ||
            layout.IsEmpty ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, tablePath))
        {
            return false;
        }

        if (layout.RowCount >= MaxRows)
        {
            return false;
        }

        var insertRow = afterRow ?? layout.RowCount - 1;
        if (insertRow < 0 || insertRow >= layout.RowCount)
        {
            return false;
        }

        var newRows = layout.RowCount + 1;
        var columns = layout.ColumnCount;
        var oldGrid = BuildGrid(layout);
        var grid = new Node?[newRows][];
        for (var row = 0; row < newRows; row++)
        {
            grid[row] = new Node?[columns];
            if (row <= insertRow)
            {
                for (var column = 0; column < columns; column++)
                {
                    grid[row][column] = oldGrid[row][column];
                }
            }
            else if (row > insertRow + 1)
            {
                for (var column = 0; column < columns; column++)
                {
                    grid[row][column] = oldGrid[row - 1][column];
                }
            }
        }

        var attributes = WithDimensions(table.Attributes, newRows, columns);
        var newTable = RebuildTable(table, layout, grid, newRows, columns, attributes, out var childIndexMap);
        var selection = state.Selection;
        DocumentSelection? newSelection = null;
        if (selection is not null)
        {
            newTable = RemapSelection(
                newTable,
                tablePath,
                selection,
                childIndexMap,
                new Dictionary<int, (int Row, int Column)>(),
                newRows,
                columns,
                out newSelection);
        }

        var transaction = state.CreateTransaction();
        transaction.SetNode(tablePath, newTable);
        if (newSelection is not null)
        {
            transaction.SetSelection(newSelection);
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Inserts an empty column after <paramref name="afterColumn"/> (or appends after the
    /// last column when omitted). Existing cells keep their ids and content while later
    /// columns receive incremented <c>colPosition</c> attributes. Stored <c>columnWidths</c>
    /// ratios are rescaled so the new column receives the average share while existing
    /// proportions are preserved. Selection is remapped inside the table and untouched
    /// outside it.
    /// </summary>
    public static bool AddColumn(EditorState state, NodePath tablePath, int? afterColumn = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetTable(state, tablePath, out var table, out var layout) ||
            layout.IsEmpty ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, tablePath))
        {
            return false;
        }

        if (layout.ColumnCount >= MaxColumns)
        {
            return false;
        }

        var insertColumn = afterColumn ?? layout.ColumnCount - 1;
        if (insertColumn < 0 || insertColumn >= layout.ColumnCount)
        {
            return false;
        }

        var insertIndex = insertColumn + 1;
        var rows = layout.RowCount;
        var oldColumns = layout.ColumnCount;
        var newColumns = oldColumns + 1;
        var oldGrid = BuildGrid(layout);
        var grid = new Node?[rows][];
        for (var row = 0; row < rows; row++)
        {
            grid[row] = new Node?[newColumns];
            for (var column = 0; column < newColumns; column++)
            {
                if (column <= insertColumn)
                {
                    grid[row][column] = oldGrid[row][column];
                }
                else if (column > insertColumn + 1)
                {
                    grid[row][column] = oldGrid[row][column - 1];
                }
            }
        }

        var attributes = WithDimensions(table.Attributes, rows, newColumns);
        attributes = AdjustWidthsForColumnInsert(attributes, oldColumns, insertIndex);
        var newTable = RebuildTable(table, layout, grid, rows, newColumns, attributes, out var childIndexMap);
        var selection = state.Selection;
        DocumentSelection? newSelection = null;
        if (selection is not null)
        {
            newTable = RemapSelection(
                newTable,
                tablePath,
                selection,
                childIndexMap,
                new Dictionary<int, (int Row, int Column)>(),
                rows,
                newColumns,
                out newSelection);
        }

        var transaction = state.CreateTransaction();
        transaction.SetNode(tablePath, newTable);
        if (newSelection is not null)
        {
            transaction.SetSelection(newSelection);
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Deletes the row at <paramref name="rowIndex"/>. Deleting the only remaining row
    /// removes the table block through <see cref="BlockCommands.DeleteBlock"/>, which repairs
    /// surrounding containers and moves selection to the nearest text outside. Otherwise
    /// later rows shift up and selection inside the deleted row collapses at the start of the
    /// nearest surviving cell in the same column (preferring the following row, then the
    /// previous one). Selection in other cells follows its cell and selection outside the
    /// table is unchanged.
    /// </summary>
    public static bool DeleteRow(EditorState state, NodePath tablePath, int rowIndex)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetTable(state, tablePath, out var table, out var layout) ||
            layout.IsEmpty ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, tablePath))
        {
            return false;
        }

        if (rowIndex < 0 || rowIndex >= layout.RowCount)
        {
            return false;
        }

        if (layout.RowCount == 1)
        {
            return BlockCommands.DeleteBlock(state, tablePath);
        }

        var newRows = layout.RowCount - 1;
        var columns = layout.ColumnCount;
        var oldGrid = BuildGrid(layout);
        var grid = new Node?[newRows][];
        for (var row = 0; row < newRows; row++)
        {
            grid[row] = new Node?[columns];
            var sourceRow = row < rowIndex ? row : row + 1;
            for (var column = 0; column < columns; column++)
            {
                grid[row][column] = oldGrid[sourceRow][column];
            }
        }

        var attributes = WithDimensions(table.Attributes, newRows, columns);
        var newTable = RebuildTable(table, layout, grid, newRows, columns, attributes, out var childIndexMap);
        var removedTargets = new Dictionary<int, (int Row, int Column)>();
        var targetRow = rowIndex < newRows ? rowIndex : rowIndex - 1;
        foreach (var cell in layout.Cells)
        {
            if (cell.Row == rowIndex)
            {
                removedTargets[cell.ChildIndex] = (targetRow, cell.Column);
            }
        }

        var selection = state.Selection;
        DocumentSelection? newSelection = null;
        if (selection is not null)
        {
            newTable = RemapSelection(
                newTable,
                tablePath,
                selection,
                childIndexMap,
                removedTargets,
                newRows,
                columns,
                out newSelection);
        }

        var transaction = state.CreateTransaction();
        transaction.SetNode(tablePath, newTable);
        if (newSelection is not null)
        {
            transaction.SetSelection(newSelection);
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Deletes the column at <paramref name="columnIndex"/>. Deleting the only remaining
    /// column removes the table block through <see cref="BlockCommands.DeleteBlock"/>.
    /// Otherwise later columns shift left, stored <c>columnWidths</c> ratios are renormalized
    /// without that column, and selection inside the deleted column collapses at the start of
    /// the nearest surviving cell in the same row (preferring the right neighbour, then the
    /// left). Selection in other cells is remapped and selection outside the table is
    /// unchanged.
    /// </summary>
    public static bool DeleteColumn(EditorState state, NodePath tablePath, int columnIndex)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetTable(state, tablePath, out var table, out var layout) ||
            layout.IsEmpty ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, tablePath))
        {
            return false;
        }

        if (columnIndex < 0 || columnIndex >= layout.ColumnCount)
        {
            return false;
        }

        if (layout.ColumnCount == 1)
        {
            return BlockCommands.DeleteBlock(state, tablePath);
        }

        var rows = layout.RowCount;
        var oldColumns = layout.ColumnCount;
        var newColumns = oldColumns - 1;
        var oldGrid = BuildGrid(layout);
        var grid = new Node?[rows][];
        for (var row = 0; row < rows; row++)
        {
            grid[row] = new Node?[newColumns];
            for (var column = 0; column < newColumns; column++)
            {
                var sourceColumn = column < columnIndex ? column : column + 1;
                grid[row][column] = oldGrid[row][sourceColumn];
            }
        }

        var attributes = WithDimensions(table.Attributes, rows, newColumns);
        attributes = AdjustWidthsForColumnDelete(attributes, oldColumns, columnIndex);
        var newTable = RebuildTable(table, layout, grid, rows, newColumns, attributes, out var childIndexMap);
        var removedTargets = new Dictionary<int, (int Row, int Column)>();
        var targetColumn = columnIndex < newColumns ? columnIndex : columnIndex - 1;
        foreach (var cell in layout.Cells)
        {
            if (cell.Column == columnIndex)
            {
                removedTargets[cell.ChildIndex] = (cell.Row, targetColumn);
            }
        }

        var selection = state.Selection;
        DocumentSelection? newSelection = null;
        if (selection is not null)
        {
            newTable = RemapSelection(
                newTable,
                tablePath,
                selection,
                childIndexMap,
                removedTargets,
                rows,
                newColumns,
                out newSelection);
        }

        var transaction = state.CreateTransaction();
        transaction.SetNode(tablePath, newTable);
        if (newSelection is not null)
        {
            transaction.SetSelection(newSelection);
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Deletes the nearest table at or above <paramref name="path"/> as one structural undo
    /// step, with the same container repair and selection fallback as
    /// <see cref="BlockCommands.DeleteBlock"/>.
    /// </summary>
    public static bool DeleteTable(EditorState state, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TableLayout.TryFindTablePath(state.Document, path, out var tablePath) ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, tablePath))
        {
            return false;
        }

        return BlockCommands.DeleteBlock(state, tablePath);
    }

    /// <summary>
    /// Enables or disables the header row flag (<c>headerRow</c>) on the table at
    /// <paramref name="tablePath"/>. The attribute is stored as true only when enabled and
    /// removed when disabled. Cell content, attributes and selection are preserved. Returns
    /// false when the flag is already in the requested state or the path does not address a
    /// table.
    /// </summary>
    public static bool SetHeaderRow(EditorState state, NodePath tablePath, bool enabled)
    {
        return SetHeaderFlag(state, tablePath, AttributeKeys.HeaderRow, enabled);
    }

    /// <summary>
    /// Enables or disables the header column flag (<c>headerColumn</c>) on the table at
    /// <paramref name="tablePath"/> with the same storage and preservation rules as
    /// <see cref="SetHeaderRow"/>.
    /// </summary>
    public static bool SetHeaderColumn(EditorState state, NodePath tablePath, bool enabled)
    {
        return SetHeaderFlag(state, tablePath, AttributeKeys.HeaderColumn, enabled);
    }

    /// <summary>Flips <c>headerRow</c> on the table at <paramref name="tablePath"/>.</summary>
    public static bool ToggleHeaderRow(EditorState state, NodePath tablePath)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetTable(state, tablePath, out var table, out _))
        {
            return false;
        }

        return SetHeaderRow(state, tablePath, !table.Attributes.GetBool(AttributeKeys.HeaderRow));
    }

    /// <summary>Flips <c>headerColumn</c> on the table at <paramref name="tablePath"/>.</summary>
    public static bool ToggleHeaderColumn(EditorState state, NodePath tablePath)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetTable(state, tablePath, out var table, out _))
        {
            return false;
        }

        return SetHeaderColumn(state, tablePath, !table.Attributes.GetBool(AttributeKeys.HeaderColumn));
    }

    /// <summary>
    /// Stores normalized column width ratios on the table at <paramref name="tablePath"/>.
    /// <paramref name="widths"/> must contain one positive finite value per resolved column;
    /// they are normalized to sum to one and stored as the table's <c>columnWidths</c> array.
    /// The command is a no-op without history when the requested layout matches the effective
    /// layout. Cell ids, content, attributes and selection are preserved.
    /// </summary>
    public static bool ResizeColumns(
        EditorState state,
        NodePath tablePath,
        IReadOnlyList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(widths);
        if (!TryGetTable(state, tablePath, out var table, out var layout) ||
            layout.IsEmpty ||
            layout.ColumnCount != widths.Count ||
            !ColumnLayout.TryNormalizeWidths(widths, out var normalized) ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, tablePath))
        {
            return false;
        }

        if (ColumnLayout.WidthsAreEquivalent(layout.ColumnWidths, normalized))
        {
            return false;
        }

        var array = new JsonArray();
        for (var i = 0; i < normalized.Length; i++)
        {
            array.Add(JsonValue.Create(normalized[i]));
        }

        var attributes = table.Attributes.Set(AttributeKeys.ColumnWidths, array);
        var transaction = state.CreateTransaction();
        transaction.SetNode(tablePath, table.WithAttributes(attributes));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Removes the stored <c>columnWidths</c> attribute from the table at
    /// <paramref name="tablePath"/> so its columns fall back to equal shares. Returns false
    /// without recording history when the path is not a table or no stored ratios exist.
    /// Node ids, content and selection are preserved.
    /// </summary>
    public static bool ResetColumnWidths(EditorState state, NodePath tablePath)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetTable(state, tablePath, out var table, out _) ||
            !table.Attributes.ContainsKey(AttributeKeys.ColumnWidths) ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, tablePath))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        transaction.SetNode(
            tablePath,
            table.WithAttributes(table.Attributes.Remove(AttributeKeys.ColumnWidths)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Moves a collapsed caret sitting in a text block inside a table cell to the next or
    /// previous cell. Forward navigation wraps to the first cell of the next row; pressing
    /// Tab in the last cell appends an empty row and selects offset zero of its first cell in
    /// the same undoable structural step. Backward navigation wraps to the last cell of the
    /// previous row and is a no-op (still handled) in the table's first cell. Existing target
    /// cells receive the caret at the end of their first text block; a cell without a text
    /// block receives an empty paragraph. Moving between existing cells records no undo
    /// history. Returns false when the selection is not a collapsed caret in a table-cell
    /// text block so callers can fall through to normal Tab handling.
    /// </summary>
    public static bool NavigateCell(EditorState state, bool forward)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null || !selection.IsCollapsed)
        {
            return false;
        }

        var caretPath = selection.Start.Path;
        if (caretPath.IsRoot ||
            !DocumentText.TryGetTextBlock(state.Document, caretPath, out _) ||
            !TableLayout.TryGetTablePosition(state.Document, caretPath, out var position))
        {
            return false;
        }

        var table = state.Document.GetNode(position.TablePath);
        var layout = TableLayout.Resolve(table);
        if (layout.IsEmpty)
        {
            return true;
        }

        if (forward)
        {
            if (position.Column + 1 < layout.ColumnCount)
            {
                MoveToCell(state, position.TablePath, layout, position.Row, position.Column + 1);
                return true;
            }

            if (position.Row + 1 < layout.RowCount)
            {
                MoveToCell(state, position.TablePath, layout, position.Row + 1, 0);
                return true;
            }

            if (layout.RowCount >= MaxRows ||
                !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, position.TablePath))
            {
                return true;
            }

            AppendRowAndSelectFirstCell(state, position.TablePath, table, layout);
            return true;
        }

        if (position.Column > 0)
        {
            MoveToCell(state, position.TablePath, layout, position.Row, position.Column - 1);
            return true;
        }

        if (position.Row > 0)
        {
            MoveToCell(state, position.TablePath, layout, position.Row - 1, layout.ColumnCount - 1);
            return true;
        }

        return true;
    }

    private static bool SetHeaderFlag(EditorState state, NodePath tablePath, string key, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetTable(state, tablePath, out var table, out _) ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, tablePath))
        {
            return false;
        }

        var current = table.Attributes.GetBool(key);
        if (current == enabled)
        {
            return false;
        }

        var attributes = enabled
            ? table.Attributes.Set(key, JsonValue.Create(true))
            : table.Attributes.Remove(key);
        var transaction = state.CreateTransaction();
        transaction.SetNode(tablePath, table.WithAttributes(attributes));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static void MoveToCell(
        EditorState state,
        NodePath tablePath,
        TableLayout layout,
        int row,
        int column)
    {
        if (!layout.TryGetCell(row, column, out var cell) || cell is null)
        {
            return;
        }

        var cellPath = tablePath.Append(cell.ChildIndex);
        foreach (var textPath in EnumerateTextDescendantPaths(cell.Node, cellPath))
        {
            var length = state.Document.TryGetNode(textPath, out var textNode) && textNode?.Delta is not null
                ? textNode.Delta.Length
                : 0;
            state.SetCaret(new DocumentPosition(textPath, length));
            return;
        }

        if (!ContentEditablePolicy.IsSubtreeContentEditable(state.Document, cellPath))
        {
            return;
        }

        var transaction = state.CreateTransaction();
        var paragraph = new Node(BlockTypes.Paragraph, delta: TextDelta.Empty);
        var cellNode = transaction.Document.GetNode(cellPath);
        var children = new Node[cellNode.Children.Count + 1];
        children[0] = paragraph;
        for (var i = 0; i < cellNode.Children.Count; i++)
        {
            children[i + 1] = cellNode.Children[i];
        }

        transaction.SetNode(cellPath, cellNode.WithChildren(children));
        transaction.SetSelection(
            DocumentSelection.Collapsed(new DocumentPosition(cellPath.Append(0), 0)));
        transaction.HistoryKind = HistoryKind.Structural;
        state.Apply(transaction);
    }

    private static void AppendRowAndSelectFirstCell(
        EditorState state,
        NodePath tablePath,
        Node table,
        TableLayout layout)
    {
        var newRows = layout.RowCount + 1;
        var columns = layout.ColumnCount;
        var oldGrid = BuildGrid(layout);
        var grid = new Node?[newRows][];
        for (var row = 0; row < newRows; row++)
        {
            grid[row] = new Node?[columns];
            if (row < layout.RowCount)
            {
                for (var column = 0; column < columns; column++)
                {
                    grid[row][column] = oldGrid[row][column];
                }
            }
        }

        var attributes = WithDimensions(table.Attributes, newRows, columns);
        var newTable = RebuildTable(table, layout, grid, newRows, columns, attributes, out _);
        var firstCellIndex = (newRows - 1) * columns;
        var targetPath = tablePath.Append(firstCellIndex).Append(0);
        var transaction = state.CreateTransaction();
        transaction.SetNode(tablePath, newTable);
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(targetPath, 0)));
        transaction.HistoryKind = HistoryKind.Structural;
        state.Apply(transaction);
    }

    /// <summary>
    /// Builds a detached canonical table node with <paramref name="rows"/> rows and
    /// <paramref name="columns"/> columns, each cell holding one empty paragraph. Used by
    /// insertion commands and slash-command execution which build table replacements inside
    /// their own transaction. Dimensions outside the supported range throw
    /// <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public static Node CreateTableNode(int rows = DefaultRows, int columns = DefaultColumns)
    {
        ValidateDimensions(rows, columns);
        var cells = new Node[rows * columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                cells[row * columns + column] = CreateEmptyCell(row, column);
            }
        }

        return new Node(BlockTypes.Table, CreateTableAttributes(rows, columns), children: cells);
    }

    private static Attributes CreateTableAttributes(int rows, int columns)
    {
        return Attributes.Empty
            .Set(AttributeKeys.ColsLen, JsonValue.Create(columns))
            .Set(AttributeKeys.RowsLen, JsonValue.Create(rows))
            .Set(AttributeKeys.ColDefaultWidth, JsonValue.Create(DefaultColumnWidth))
            .Set(AttributeKeys.RowDefaultHeight, JsonValue.Create(DefaultRowHeight))
            .Set(AttributeKeys.ColMinimumWidth, JsonValue.Create(DefaultMinColumnWidth));
    }

    private static Node CreateEmptyCell(int row, int column)
    {
        return new Node(
            BlockTypes.TableCell,
            Attributes.Empty
                .Set(AttributeKeys.RowPosition, JsonValue.Create(row))
                .Set(AttributeKeys.ColPosition, JsonValue.Create(column)),
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.Empty)]);
    }

    private static void ValidateDimensions(int rows, int columns)
    {
        if (rows < 1 || rows > MaxRows)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rows),
                rows,
                $"Table rows must be between 1 and {MaxRows}.");
        }

        if (columns < 1 || columns > MaxColumns)
        {
            throw new ArgumentOutOfRangeException(
                nameof(columns),
                columns,
                $"Table columns must be between 1 and {MaxColumns}.");
        }
    }

    private static bool TryGetTable(
        EditorState state,
        NodePath tablePath,
        out Node table,
        out TableLayout layout)
    {
        table = null!;
        layout = TableLayout.EmptyLayout;
        if (tablePath.IsRoot ||
            !state.Document.TryGetNode(tablePath, out var node) ||
            node is null ||
            !string.Equals(node.Type, BlockTypes.Table, StringComparison.Ordinal))
        {
            return false;
        }

        table = node;
        layout = TableLayout.Resolve(node);
        return true;
    }

    private static bool IsEmptyPlainParagraph(Node node)
    {
        return string.Equals(node.Type, BlockTypes.Paragraph, StringComparison.Ordinal) &&
            node.Delta is not null &&
            node.Delta.Length == 0 &&
            node.Children.Count == 0 &&
            node.Attributes.IsEmpty;
    }

    private static Node?[][] BuildGrid(TableLayout layout)
    {
        var grid = new Node?[layout.RowCount][];
        for (var row = 0; row < layout.RowCount; row++)
        {
            grid[row] = new Node?[layout.ColumnCount];
        }

        foreach (var cell in layout.Cells)
        {
            if (cell.Row >= 0 &&
                cell.Row < layout.RowCount &&
                cell.Column >= 0 &&
                cell.Column < layout.ColumnCount)
            {
                grid[cell.Row][cell.Column] = cell.Node;
            }
        }

        return grid;
    }

    private static Attributes WithDimensions(Attributes attributes, int rows, int columns)
    {
        var result = attributes
            .Set(AttributeKeys.ColsLen, JsonValue.Create(columns))
            .Set(AttributeKeys.RowsLen, JsonValue.Create(rows));
        if (result.ContainsKey(LegacyColCountKey))
        {
            result = result.Set(LegacyColCountKey, JsonValue.Create(columns));
        }

        if (result.ContainsKey(LegacyRowCountKey))
        {
            result = result.Set(LegacyRowCountKey, JsonValue.Create(rows));
        }

        return result;
    }

    private static Node RebuildTable(
        Node table,
        TableLayout layout,
        Node?[][] grid,
        int rows,
        int columns,
        Attributes attributes,
        out Dictionary<int, int> childIndexMap)
    {
        var children = new Node[rows * columns];
        var newIndexById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var source = grid[row][column];
                var cell = source is null
                    ? CreateEmptyCell(row, column)
                    : WithCellPosition(source, row, column);
                var index = row * columns + column;
                children[index] = cell;
                newIndexById[cell.Id] = index;
            }
        }

        childIndexMap = new Dictionary<int, int>();
        foreach (var cell in layout.Cells)
        {
            if (newIndexById.TryGetValue(cell.Node.Id, out var newIndex))
            {
                childIndexMap[cell.ChildIndex] = newIndex;
            }
        }

        return table
            .WithChildren(children)
            .WithAttributes(attributes);
    }

    private static Node WithCellPosition(Node cell, int row, int column)
    {
        var attributes = cell.Attributes;
        if (attributes.GetInt(AttributeKeys.RowPosition, int.MinValue) == row &&
            attributes.GetInt(AttributeKeys.ColPosition, int.MinValue) == column)
        {
            return cell;
        }

        return cell.WithAttributes(
            attributes
                .Set(AttributeKeys.RowPosition, JsonValue.Create(row))
                .Set(AttributeKeys.ColPosition, JsonValue.Create(column)));
    }

    private static Attributes AdjustWidthsForColumnInsert(Attributes attributes, int oldColumns, int insertIndex)
    {
        if (!TryReadStoredWidths(attributes, oldColumns, out var ratios))
        {
            return attributes;
        }

        var newColumns = oldColumns + 1;
        var scale = (double)oldColumns / newColumns;
        var updated = new double[newColumns];
        var targetIndex = 0;
        for (var i = 0; i < newColumns; i++)
        {
            if (i == insertIndex)
            {
                updated[i] = 1d / newColumns;
            }
            else
            {
                updated[i] = ratios[targetIndex++] * scale;
            }
        }

        return attributes.Set(AttributeKeys.ColumnWidths, CreateWidthArray(updated));
    }

    private static Attributes AdjustWidthsForColumnDelete(Attributes attributes, int oldColumns, int deleteIndex)
    {
        if (!TryReadStoredWidths(attributes, oldColumns, out var ratios))
        {
            return attributes;
        }

        var remaining = new double[oldColumns - 1];
        var target = 0;
        for (var i = 0; i < oldColumns; i++)
        {
            if (i != deleteIndex)
            {
                remaining[target++] = ratios[i];
            }
        }

        if (!ColumnLayout.TryNormalizeWidths(remaining, out var normalized))
        {
            return attributes.Remove(AttributeKeys.ColumnWidths);
        }

        return attributes.Set(AttributeKeys.ColumnWidths, CreateWidthArray(normalized));
    }

    private static bool TryReadStoredWidths(Attributes attributes, int columnCount, out double[] ratios)
    {
        ratios = Array.Empty<double>();
        if (!attributes.TryGetValue(AttributeKeys.ColumnWidths, out var node) ||
            node is not JsonArray array ||
            array.Count != columnCount)
        {
            return false;
        }

        var raw = new double[columnCount];
        for (var i = 0; i < columnCount; i++)
        {
            if (!TableLayout.TryReadNumber(array[i], out var value) || !double.IsFinite(value) || value <= 0d)
            {
                return false;
            }

            raw[i] = value;
        }

        if (!ColumnLayout.TryNormalizeWidths(raw, out var normalized))
        {
            return false;
        }

        ratios = normalized;
        return true;
    }

    private static JsonArray CreateWidthArray(IReadOnlyList<double> widths)
    {
        var array = new JsonArray();
        foreach (var width in widths)
        {
            array.Add(JsonValue.Create(width));
        }

        return array;
    }

    private static Node RemapSelection(
        Node newTable,
        NodePath tablePath,
        DocumentSelection selection,
        Dictionary<int, int> oldToNewChildIndex,
        Dictionary<int, (int Row, int Column)> removedTargets,
        int newRows,
        int newColumns,
        out DocumentSelection newSelection)
    {
        var start = MapEndpoint(
            ref newTable,
            tablePath,
            selection.Start,
            oldToNewChildIndex,
            removedTargets,
            newRows,
            newColumns);
        var end = MapEndpoint(
            ref newTable,
            tablePath,
            selection.End,
            oldToNewChildIndex,
            removedTargets,
            newRows,
            newColumns);
        newSelection = new DocumentSelection(start, end);
        return newTable;
    }

    private static DocumentPosition MapEndpoint(
        ref Node newTable,
        NodePath tablePath,
        DocumentPosition position,
        Dictionary<int, int> oldToNewChildIndex,
        Dictionary<int, (int Row, int Column)> removedTargets,
        int newRows,
        int newColumns)
    {
        if (!tablePath.IsAncestorOf(position.Path))
        {
            return position;
        }

        var oldChildIndex = position.Path.Segments[tablePath.Count];
        if (oldToNewChildIndex.TryGetValue(oldChildIndex, out var newChildIndex))
        {
            var mappedPath = ReplaceSegment(position.Path, tablePath.Count, newChildIndex);
            return new DocumentPosition(mappedPath, position.Offset);
        }

        if (removedTargets.TryGetValue(oldChildIndex, out var target))
        {
            var row = Math.Clamp(target.Row, 0, Math.Max(0, newRows - 1));
            var column = Math.Clamp(target.Column, 0, Math.Max(0, newColumns - 1));
            var cellIndex = row * newColumns + column;
            return EnsureCellTextStart(ref newTable, tablePath, cellIndex);
        }

        return position;
    }

    private static DocumentPosition EnsureCellTextStart(ref Node newTable, NodePath tablePath, int cellChildIndex)
    {
        if (cellChildIndex < 0 || cellChildIndex >= newTable.Children.Count)
        {
            return new DocumentPosition(tablePath, 0);
        }

        var cell = newTable.Children[cellChildIndex];
        foreach (var textPath in EnumerateTextDescendantPaths(cell, tablePath.Append(cellChildIndex)))
        {
            return new DocumentPosition(textPath, 0);
        }

        var paragraph = new Node(BlockTypes.Paragraph, delta: TextDelta.Empty);
        var cellChildren = new Node[cell.Children.Count + 1];
        cellChildren[0] = paragraph;
        for (var i = 0; i < cell.Children.Count; i++)
        {
            cellChildren[i + 1] = cell.Children[i];
        }

        var tableChildren = new Node[newTable.Children.Count];
        for (var i = 0; i < newTable.Children.Count; i++)
        {
            tableChildren[i] = i == cellChildIndex ? cell.WithChildren(cellChildren) : newTable.Children[i];
        }

        newTable = newTable.WithChildren(tableChildren);
        return new DocumentPosition(tablePath.Append(cellChildIndex).Append(0), 0);
    }

    private static IEnumerable<NodePath> EnumerateTextDescendantPaths(Node cell, NodePath cellPath)
    {
        var stack = new Stack<(Node Node, NodePath Path)>();
        for (var i = cell.Children.Count - 1; i >= 0; i--)
        {
            stack.Push((cell.Children[i], cellPath.Append(i)));
        }

        while (stack.Count > 0)
        {
            var (node, path) = stack.Pop();
            if (node.Delta is not null)
            {
                yield return path;
                yield break;
            }

            for (var i = node.Children.Count - 1; i >= 0; i--)
            {
                stack.Push((node.Children[i], path.Append(i)));
            }
        }
    }

    private static NodePath ReplaceSegment(NodePath path, int segmentIndex, int value)
    {
        var segments = path.Segments;
        var updated = new int[segments.Count];
        for (var i = 0; i < segments.Count; i++)
        {
            updated[i] = i == segmentIndex ? value : segments[i];
        }

        return new NodePath(updated);
    }
}
