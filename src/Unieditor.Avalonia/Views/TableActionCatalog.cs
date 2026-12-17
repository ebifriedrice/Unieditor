using System.Text;
using Unieditor.Core.Commands;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>Which table target a row/column/table action menu or sheet addresses.</summary>
public enum TableActionTarget
{
    Row,
    Column,
    Table,
    Cell,
}

/// <summary>Semantic table action executed by desktop menus and mobile bottom sheets.</summary>
internal enum TableActionKind
{
    ToggleHeader,
    ToggleContentEditable,
    InsertBefore,
    InsertAfter,
    Duplicate,
    ClearContents,
    Delete,
}

/// <summary>One action row shown by the desktop menu and mobile sheet.</summary>
internal sealed record TableActionEntry(
    TableActionKind Kind,
    string Key,
    string Label,
    string IconKey,
    string? Shortcut = null,
    bool IsDestructive = false,
    IReadOnlyList<string>? Keywords = null)
{
    public IReadOnlyList<string> SearchKeywords => Keywords ?? Array.Empty<string>();

    public bool IsToggle => Kind is TableActionKind.ToggleHeader or TableActionKind.ToggleContentEditable;
}

/// <summary>
/// Shared action catalog, enablement rules, execution and footer text for the desktop table
/// action popover and the touch bottom sheet. Every mutation routes through the guarded
/// <see cref="EditorViewModel"/> table commands so each action stays one undo step and
/// contenteditable locks are respected.
/// </summary>
internal static class TableActionCatalog
{
    public static IReadOnlyList<TableActionEntry> CreateActions(TableActionTarget target)
    {
        return target switch
        {
            TableActionTarget.Row =>
            [
                new(
                    TableActionKind.ToggleHeader,
                    "header-row",
                    "Header row",
                    "table-header-row",
                    Keywords: ["header", "heading", "head", "row", "toggle"]),
                new(
                    TableActionKind.InsertBefore,
                    "insert-above",
                    "Insert above",
                    "insert-above",
                    Keywords: ["insert", "above", "before", "add", "row", "new"]),
                new(
                    TableActionKind.InsertAfter,
                    "insert-below",
                    "Insert below",
                    "insert-below",
                    Keywords: ["insert", "below", "after", "add", "row", "new"]),
                new(
                    TableActionKind.Duplicate,
                    "duplicate-row",
                    "Duplicate",
                    "duplicate",
                    "Ctrl+D",
                    Keywords: ["duplicate", "copy", "clone", "row"]),
                new(
                    TableActionKind.ClearContents,
                    "clear-row",
                    "Clear contents",
                    "circle-x",
                    Keywords: ["clear", "empty", "erase", "contents", "reset", "row"]),
                new(
                    TableActionKind.Delete,
                    "delete-row",
                    "Delete",
                    "trash",
                    IsDestructive: true,
                    Keywords: ["delete", "remove", "trash", "row"]),
            ],
            TableActionTarget.Column =>
            [
                new(
                    TableActionKind.ToggleHeader,
                    "header-column",
                    "Header column",
                    "table-header-column",
                    Keywords: ["header", "heading", "head", "column", "toggle"]),
                new(
                    TableActionKind.InsertBefore,
                    "insert-left",
                    "Insert left",
                    "arrow-left",
                    Keywords: ["insert", "left", "before", "add", "column", "new"]),
                new(
                    TableActionKind.InsertAfter,
                    "insert-right",
                    "Insert right",
                    "arrow-right",
                    Keywords: ["insert", "right", "after", "add", "column", "new"]),
                new(
                    TableActionKind.Duplicate,
                    "duplicate-column",
                    "Duplicate",
                    "duplicate",
                    "Ctrl+D",
                    Keywords: ["duplicate", "copy", "clone", "column"]),
                new(
                    TableActionKind.ClearContents,
                    "clear-column",
                    "Clear contents",
                    "circle-x",
                    Keywords: ["clear", "empty", "erase", "contents", "reset", "column"]),
                new(
                    TableActionKind.Delete,
                    "delete-column",
                    "Delete",
                    "trash",
                    IsDestructive: true,
                    Keywords: ["delete", "remove", "trash", "column"]),
            ],
            TableActionTarget.Cell =>
            [
                new(
                    TableActionKind.ToggleContentEditable,
                    "cell-content-editable",
                    "Content editable",
                    "pencil",
                    Keywords: ["contenteditable", "content editable", "editable", "edit", "lock", "unlock", "non-editable", "cell"]),
            ],
            _ =>
            [
                new(
                    TableActionKind.ToggleHeader,
                    "header-row",
                    "Header row",
                    "table-header-row",
                    Keywords: ["header", "heading", "head", "row", "toggle"]),
                new(
                    TableActionKind.ToggleHeader,
                    "header-column",
                    "Header column",
                    "table-header-column",
                    Keywords: ["header", "heading", "head", "column", "toggle"]),
                new(
                    TableActionKind.Duplicate,
                    "duplicate-table",
                    "Duplicate table",
                    "duplicate",
                    Keywords: ["duplicate", "copy", "clone", "table"]),
                new(
                    TableActionKind.Delete,
                    "delete-table",
                    "Delete table",
                    "trash",
                    IsDestructive: true,
                    Keywords: ["delete", "remove", "trash", "table"]),
            ],
        };
    }

    public static bool IsEditable(EditorViewModel? editor, TableBlockViewModel? table)
    {
        return editor is not null &&
            table is not null &&
            editor.IsEditable &&
            table.IsDocumentSubtreeContentEditable;
    }

    /// <summary>Row-major cell slot used as the index for <see cref="TableActionTarget.Cell"/>.</summary>
    public static int CellIndex(TableBlockViewModel table, TableCellBlockViewModel cell)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(cell);
        return cell.Row * table.Columns + cell.Column;
    }

    /// <summary>Resolves the cell targeted by a cell action index.</summary>
    public static bool TryGetCellTarget(
        TableBlockViewModel? table,
        TableActionTarget target,
        int index,
        out TableCellBlockViewModel? cell,
        out int row,
        out int column)
    {
        cell = null;
        row = -1;
        column = -1;
        if (table is null ||
            target != TableActionTarget.Cell ||
            table.Columns <= 0 ||
            table.Rows <= 0 ||
            index < 0)
        {
            return false;
        }

        row = index / table.Columns;
        column = index % table.Columns;
        if (row >= table.Rows)
        {
            row = -1;
            column = -1;
            return false;
        }

        cell = table.CellAt(row, column);
        if (cell is null)
        {
            row = -1;
            column = -1;
            return false;
        }

        return true;
    }

    /// <summary>Resolves the targeted cell view model, or null for other targets.</summary>
    public static TableCellBlockViewModel? GetCellTarget(
        TableBlockViewModel? table,
        TableActionTarget target,
        int index)
    {
        return TryGetCellTarget(table, target, index, out var cell, out _, out _) ? cell : null;
    }

    /// <summary>Returns whether a toggle action is currently on.</summary>
    public static bool GetToggleChecked(
        EditorViewModel? editor,
        TableBlockViewModel? table,
        TableActionTarget target,
        int index,
        TableActionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Kind == TableActionKind.ToggleContentEditable)
        {
            return TryGetCellTarget(table, target, index, out var cell, out _, out _) &&
                cell is not null &&
                cell.IsContentEditable;
        }

        var isColumn = IsColumnHeaderToggle(target, entry);
        if (table is null)
        {
            return false;
        }

        return isColumn ? table.HeaderColumn : table.HeaderRow;
    }

    /// <summary>Builds the dynamic icon key for a toggle row.</summary>
    public static string GetToggleIconKey(TableActionEntry entry, bool isChecked)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Kind == TableActionKind.ToggleContentEditable)
        {
            return isChecked ? "pencil" : "pencil-off";
        }

        return entry.IconKey;
    }

    /// <summary>Builds the accessible state description for a toggle row.</summary>
    public static string GetToggleHelpText(
        TableActionTarget target,
        TableActionEntry entry,
        bool isChecked)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Kind == TableActionKind.ToggleContentEditable)
        {
            return isChecked
                ? "Currently editable. Click to make this cell non-editable."
                : "Currently non-editable. Click to make this cell editable.";
        }

        var isColumn = IsColumnHeaderToggle(target, entry);
        return $"Toggle header {(isColumn ? "column" : "row")}";
    }

    private static bool IsColumnHeaderToggle(TableActionTarget target, TableActionEntry entry)
    {
        return target == TableActionTarget.Column ||
            (target == TableActionTarget.Table &&
                string.Equals(entry.Key, "header-column", StringComparison.Ordinal));
    }

    public static bool CanExecute(
        EditorViewModel? editor,
        TableBlockViewModel? table,
        TableActionTarget target,
        int index,
        TableActionEntry entry)
    {
        if (editor is null || table is null)
        {
            return false;
        }

        if (target == TableActionTarget.Cell)
        {
            return editor.IsEditable &&
                entry.Kind == TableActionKind.ToggleContentEditable &&
                TryGetCellTarget(table, target, index, out _, out _, out _);
        }

        if (!IsEditable(editor, table))
        {
            return false;
        }

        if (target == TableActionTarget.Row && (index < 0 || index >= table.Rows))
        {
            return false;
        }

        if (target == TableActionTarget.Column && (index < 0 || index >= table.Columns))
        {
            return false;
        }

        return entry.Kind switch
        {
            TableActionKind.ToggleHeader => true,
            TableActionKind.InsertBefore or TableActionKind.InsertAfter =>
                target == TableActionTarget.Row
                    ? table.Rows < TableCommands.MaxRows
                    : target == TableActionTarget.Column
                        ? table.Columns < TableCommands.MaxColumns
                        : false,
            TableActionKind.Duplicate =>
                target == TableActionTarget.Row
                    ? table.Rows < TableCommands.MaxRows
                    : target == TableActionTarget.Column
                        ? table.Columns < TableCommands.MaxColumns
                        : true,
            TableActionKind.ClearContents => target is TableActionTarget.Row or TableActionTarget.Column,
            TableActionKind.Delete => true,
            _ => false,
        };
    }

    public static bool Execute(
        EditorViewModel editor,
        TableBlockViewModel table,
        TableActionTarget target,
        int index,
        TableActionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(entry);
        if (!CanExecute(editor, table, target, index, entry))
        {
            return false;
        }

        if (entry.Kind == TableActionKind.ToggleContentEditable)
        {
            return TryGetCellTarget(table, target, index, out _, out var row, out var column) &&
                editor.ToggleTableCellContentEditable(table.Path, row, column);
        }

        return entry.Kind switch
        {
            TableActionKind.ToggleHeader => ToggleHeader(editor, table, target, entry),
            TableActionKind.InsertBefore => target switch
            {
                TableActionTarget.Row => editor.AddTableRow(table.Path, index - 1),
                TableActionTarget.Column => editor.AddTableColumn(table.Path, index - 1),
                _ => false,
            },
            TableActionKind.InsertAfter => target switch
            {
                TableActionTarget.Row => editor.AddTableRow(table.Path, index),
                TableActionTarget.Column => editor.AddTableColumn(table.Path, index),
                _ => false,
            },
            TableActionKind.Duplicate => target switch
            {
                TableActionTarget.Row => editor.DuplicateTableRow(table.Path, index),
                TableActionTarget.Column => editor.DuplicateTableColumn(table.Path, index),
                TableActionTarget.Table => editor.DuplicateBlock(table.Path),
                _ => false,
            },
            TableActionKind.ClearContents => target switch
            {
                TableActionTarget.Row => editor.ClearTableRowContents(table.Path, index),
                TableActionTarget.Column => editor.ClearTableColumnContents(table.Path, index),
                _ => false,
            },
            TableActionKind.Delete => target switch
            {
                TableActionTarget.Row => editor.DeleteTableRow(table.Path, index),
                TableActionTarget.Column => editor.DeleteTableColumn(table.Path, index),
                TableActionTarget.Table => editor.DeleteTable(table.Path),
                _ => false,
            },
            _ => false,
        };
    }

    /// <summary>
    /// True when <paramref name="entry"/> matches every whitespace-separated token of
    /// <paramref name="query"/> across its label, key, shortcut and search keywords.
    /// </summary>
    public static bool Matches(TableActionEntry entry, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        var tokens = query.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens)
        {
            if (!MatchesToken(entry, token))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesToken(TableActionEntry entry, string token)
    {
        if (Contains(entry.Label, token) ||
            Contains(entry.Key, token) ||
            Contains(entry.Shortcut ?? string.Empty, token))
        {
            return true;
        }

        foreach (var keyword in entry.SearchKeywords)
        {
            if (Contains(keyword, token))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Contains(string value, string token)
    {
        return value.Contains(token, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ToggleHeader(
        EditorViewModel editor,
        TableBlockViewModel table,
        TableActionTarget target,
        TableActionEntry entry)
    {
        var column = target == TableActionTarget.Column ||
            (target == TableActionTarget.Table &&
                string.Equals(entry.Key, "header-column", StringComparison.Ordinal));
        return column
            ? editor.SetTableHeaderColumn(table.Path, !table.HeaderColumn)
            : editor.SetTableHeaderRow(table.Path, !table.HeaderRow);
    }

    /// <summary>
    /// Formats the context footer for a selected row or column, for example
    /// <c>Row 2 · 3 cells · 5 words</c>.
    /// </summary>
    public static string FormatFooter(TableBlockViewModel? table, TableActionTarget target, int index)
    {
        if (table is null)
        {
            return string.Empty;
        }

        if (target == TableActionTarget.Cell)
        {
            if (!TryGetCellTarget(table, target, index, out var cell, out var row, out var column) ||
                cell is null)
            {
                return string.Empty;
            }

            var words = CountCellWords(cell);
            return $"Row {row + 1} · Column {column + 1} · {words} {Plural(words, "word", "words")}";
        }

        if (target == TableActionTarget.Row)
        {
            if (index < 0 || index >= table.Rows)
            {
                return string.Empty;
            }

            var cells = table.Columns;
            var words = CountRowWords(table, index);
            return $"Row {index + 1} · {cells} {Plural(cells, "cell", "cells")} · " +
                $"{words} {Plural(words, "word", "words")}";
        }

        if (target == TableActionTarget.Column)
        {
            if (index < 0 || index >= table.Columns)
            {
                return string.Empty;
            }

            var cells = table.Rows;
            var words = CountColumnWords(table, index);
            return $"Column {index + 1} · {cells} {Plural(cells, "cell", "cells")} · " +
                $"{words} {Plural(words, "word", "words")}";
        }

        var totalCells = table.Rows * table.Columns;
        var totalWords = 0;
        for (var row = 0; row < table.Rows; row++)
        {
            totalWords += CountRowWords(table, row);
        }

        return $"Table · {totalCells} {Plural(totalCells, "cell", "cells")} · " +
            $"{totalWords} {Plural(totalWords, "word", "words")}";
    }

    private static int CountRowWords(TableBlockViewModel table, int row)
    {
        var words = 0;
        for (var column = 0; column < table.Columns; column++)
        {
            words += CountCellWords(table.CellAt(row, column));
        }

        return words;
    }

    private static int CountColumnWords(TableBlockViewModel table, int column)
    {
        var words = 0;
        for (var row = 0; row < table.Rows; row++)
        {
            words += CountCellWords(table.CellAt(row, column));
        }

        return words;
    }

    private static int CountCellWords(TableCellBlockViewModel? cell)
    {
        if (cell is null)
        {
            return 0;
        }

        var builder = new StringBuilder();
        foreach (var block in cell.Blocks)
        {
            AppendBlockText(block, builder);
        }

        return BlockTextStatistics.CountWords(builder.ToString());
    }

    private static void AppendBlockText(BlockViewModel block, StringBuilder builder)
    {
        var text = BlockTextStatistics.GetBlockText(block);
        if (!string.IsNullOrEmpty(text))
        {
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(text);
        }

        foreach (var child in block.Children)
        {
            AppendBlockText(child, builder);
        }
    }

    private static string Plural(int count, string singular, string plural)
    {
        return count == 1 ? singular : plural;
    }
}
