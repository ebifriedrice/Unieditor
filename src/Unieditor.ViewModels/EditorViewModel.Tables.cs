using Unieditor.Core.Commands;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    /// <summary>
    /// Inserts a table with optional dimensions after <paramref name="afterPath"/> or at the
    /// current caret block. Returns false when the editor is read-only or the Core command
    /// rejects the insertion.
    /// </summary>
    public bool InsertTable(
        int rows = TableCommands.DefaultRows,
        int columns = TableCommands.DefaultColumns,
        NodePath? afterPath = null)
    {
        if (!IsEditable ||
            (afterPath.HasValue
                ? !IsContentEditable(afterPath.Value) || !IsParentContentEditable(afterPath.Value)
                : !IsSelectionContentEditable ||
                    State.Selection is not { } selection ||
                    !IsParentContentEditable(selection.Start.Path)))
        {
            return false;
        }

        return TableCommands.InsertTable(State, rows, columns, afterPath).HasValue;
    }

    /// <summary>
    /// Appends an empty row after <paramref name="afterRow"/> (or after the last row when
    /// omitted) in the table at <paramref name="tablePath"/>. The path may also address a
    /// cell or any block inside the table. Returns false when read-only or rejected.
    /// </summary>
    public bool AddTableRow(NodePath tablePath, int? afterRow = null)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.AddRow(State, resolved, afterRow);
    }

    /// <summary>
    /// Appends an empty column after <paramref name="afterColumn"/> (or after the last
    /// column when omitted) in the table at <paramref name="tablePath"/>. Returns false when
    /// read-only or rejected.
    /// </summary>
    public bool AddTableColumn(NodePath tablePath, int? afterColumn = null)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.AddColumn(State, resolved, afterColumn);
    }

    /// <summary>Deletes <paramref name="row"/> from the table at <paramref name="tablePath"/>.</summary>
    public bool DeleteTableRow(NodePath tablePath, int row)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.DeleteRow(State, resolved, row);
    }

    /// <summary>Deletes <paramref name="column"/> from the table at <paramref name="tablePath"/>.</summary>
    public bool DeleteTableColumn(NodePath tablePath, int column)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.DeleteColumn(State, resolved, column);
    }

    /// <summary>Moves <paramref name="fromRow"/> to <paramref name="toRow"/> in one undo step.</summary>
    public bool MoveTableRow(NodePath tablePath, int fromRow, int toRow)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.MoveRow(State, resolved, fromRow, toRow);
    }

    /// <summary>Moves <paramref name="fromColumn"/> to <paramref name="toColumn"/> in one undo step.</summary>
    public bool MoveTableColumn(NodePath tablePath, int fromColumn, int toColumn)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.MoveColumn(State, resolved, fromColumn, toColumn);
    }

    /// <summary>Duplicates <paramref name="row"/> below itself in one undo step.</summary>
    public bool DuplicateTableRow(NodePath tablePath, int row)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.DuplicateRow(State, resolved, row);
    }

    /// <summary>Duplicates <paramref name="column"/> to its right in one undo step.</summary>
    public bool DuplicateTableColumn(NodePath tablePath, int column)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.DuplicateColumn(State, resolved, column);
    }

    /// <summary>Clears every cell's content in <paramref name="row"/> in one undo step.</summary>
    public bool ClearTableRowContents(NodePath tablePath, int row)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.ClearRowContents(State, resolved, row);
    }

    /// <summary>Clears every cell's content in <paramref name="column"/> in one undo step.</summary>
    public bool ClearTableColumnContents(NodePath tablePath, int column)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.ClearColumnContents(State, resolved, column);
    }

    /// <summary>
    /// Fits the table columns at <paramref name="tablePath"/> into
    /// <paramref name="availableWidth"/> DIP by equalizing stored intrinsic pixel widths.
    /// Returns false when read-only, missing, already fitted or rejected.
    /// </summary>
    public bool FitTableColumnsToWidth(NodePath tablePath, double availableWidth, double gap = 1d)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.FitColumnsToWidth(State, resolved, availableWidth, gap);
    }

    /// <summary>
    /// Deletes the nearest table at or above <paramref name="path"/> as one undo step.
    /// </summary>
    public bool DeleteTable(NodePath path)
    {
        if (!IsEditable ||
            !TableLayout.TryFindTablePath(State.Document, path, out var tablePath) ||
            !IsSubtreeContentEditable(tablePath) ||
            !IsParentContentEditable(tablePath))
        {
            return false;
        }

        return TableCommands.DeleteTable(State, path);
    }

    /// <summary>Enables or disables the header row flag of the table at <paramref name="tablePath"/>.</summary>
    public bool SetTableHeaderRow(NodePath tablePath, bool enabled)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.SetHeaderRow(State, resolved, enabled);
    }

    /// <summary>Enables or disables the header column flag of the table at <paramref name="tablePath"/>.</summary>
    public bool SetTableHeaderColumn(NodePath tablePath, bool enabled)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.SetHeaderColumn(State, resolved, enabled);
    }

    /// <summary>Toggles the header row flag of the table at <paramref name="tablePath"/>.</summary>
    public bool ToggleTableHeaderRow(NodePath tablePath)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.ToggleHeaderRow(State, resolved);
    }

    /// <summary>Toggles the header column flag of the table at <paramref name="tablePath"/>.</summary>
    public bool ToggleTableHeaderColumn(NodePath tablePath)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.ToggleHeaderColumn(State, resolved);
    }

    /// <summary>
    /// Stores intrinsic pixel column widths for the table at <paramref name="tablePath"/>.
    /// Returns false when read-only, the table is missing, the width count is wrong or the
    /// clamped requested layout matches the current effective widths.
    /// </summary>
    public bool ResizeTableColumns(NodePath tablePath, IReadOnlyList<double> widths)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.ResizeColumns(State, resolved, widths);
    }

    /// <summary>
    /// Removes stored column widths from the table at <paramref name="tablePath"/> so its
    /// columns fall back to the equal default intrinsic width. Returns false when read-only,
    /// missing or already implicit.
    /// </summary>
    public bool ResetTableColumnWidths(NodePath tablePath)
    {
        if (!IsEditable ||
            !TryResolveTablePath(tablePath, out var resolved) ||
            !IsSubtreeContentEditable(resolved))
        {
            return false;
        }

        return TableCommands.ResetColumnWidths(State, resolved);
    }

    /// <summary>
    /// Marks the table cell at <paramref name="row"/> and <paramref name="column"/> editable
    /// or non-editable using the nearest-explicit <c>contenteditable</c> policy. The path may
    /// address the table itself, a cell or any block inside it. The host
    /// <see cref="IsEditable"/> master switch is required; non-editable ancestors do not
    /// block unlocking the cell so locked tables can regain an editable island.
    /// </summary>
    public bool SetTableCellContentEditable(
        NodePath tablePath,
        int row,
        int column,
        bool contentEditable)
    {
        if (!IsEditable || !TryResolveTablePath(tablePath, out var resolved))
        {
            return false;
        }

        return TableCommands.SetCellContentEditable(State, resolved, row, column, contentEditable);
    }

    /// <summary>
    /// Marks the cell addressed by <paramref name="cellPath"/> editable or non-editable. The
    /// path may address the cell node or any descendant inside it.
    /// </summary>
    public bool SetTableCellContentEditable(NodePath cellPath, bool contentEditable)
    {
        if (!IsEditable)
        {
            return false;
        }

        return TableCommands.SetCellContentEditable(State, cellPath, contentEditable);
    }

    /// <summary>
    /// Flips the effective editability of the table cell at <paramref name="row"/> and
    /// <paramref name="column"/> while respecting the host editable switch.
    /// </summary>
    public bool ToggleTableCellContentEditable(NodePath tablePath, int row, int column)
    {
        if (!IsEditable || !TryResolveTablePath(tablePath, out var resolved))
        {
            return false;
        }

        return TableCommands.ToggleCellContentEditable(State, resolved, row, column);
    }

    /// <summary>
    /// Flips the effective editability of the cell addressed by <paramref name="cellPath"/>.
    /// </summary>
    public bool ToggleTableCellContentEditable(NodePath cellPath)
    {
        if (!IsEditable)
        {
            return false;
        }

        return TableCommands.ToggleCellContentEditable(State, cellPath);
    }

    /// <summary>
    /// Moves a collapsed caret inside a table cell to the adjacent cell, appending a row when
    /// moving forward from the last cell. Returns false when the caret is not inside a
    /// table-cell text block so callers can fall through to indent/outdent.
    /// </summary>
    public bool NavigateTableCell(bool forward)
    {
        if (!IsEditable)
        {
            return false;
        }

        return TableCommands.NavigateCell(State, forward);
    }

    /// <summary>
    /// Resolves the table cell containing <paramref name="path"/> and reports its grid
    /// position and table address.
    /// </summary>
    public bool TryGetTablePosition(NodePath path, out TablePosition position)
    {
        return TableLayout.TryGetTablePosition(State.Document, path, out position);
    }

    /// <summary>
    /// Resolves the table cell containing the current selection focus, if any.
    /// </summary>
    public bool TryGetSelectedTablePosition(out TablePosition position)
    {
        position = null!;
        var selection = State.Selection;
        return selection is not null &&
            TableLayout.TryGetTablePosition(State.Document, selection.Start.Path, out position);
    }

    private bool TryResolveTablePath(NodePath path, out NodePath tablePath)
    {
        tablePath = default;
        return !path.IsRoot &&
            TableLayout.TryFindTablePath(State.Document, path, out tablePath);
    }
}
