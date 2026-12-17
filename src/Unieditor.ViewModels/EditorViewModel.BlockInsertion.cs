using System.Text.Json.Nodes;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    /// <summary>
    /// Inserts a new block of <paramref name="type"/> immediately before
    /// <paramref name="anchorPath"/> in the same parent. Heading insertions apply a validated
    /// heading level (default 1) and other types follow the Core sibling insertion semantics
    /// for text and non-text blocks. Column-list insertions are rejected here because there is
    /// no before-anchor column command. Returns false when the editor is read-only, the type
    /// is blank or a column list, or the anchor is unusable.
    /// </summary>
    public bool InsertBlockBefore(NodePath anchorPath, string type, int? headingLevel = null)
    {
        if (!IsEditable ||
            !IsContentEditable(anchorPath) ||
            !IsParentContentEditable(anchorPath) ||
            string.IsNullOrWhiteSpace(type) ||
            string.Equals(type, BlockTypes.ColumnList, StringComparison.Ordinal))
        {
            return false;
        }

        if (string.Equals(type, BlockTypes.Table, StringComparison.Ordinal))
        {
            return TableCommands.InsertTable(State, anchorPath: anchorPath, before: true).HasValue;
        }

        if (!TryBuildInsertAttributes(type, headingLevel, out var attributes))
        {
            return false;
        }

        return BlockCommands.InsertBlockBefore(State, anchorPath, type, attributes).HasValue;
    }

    /// <summary>
    /// Inserts a new block of <paramref name="type"/> immediately after
    /// <paramref name="anchorPath"/>. Heading insertions apply a validated heading level
    /// (default 1), column-list insertions create a two-column layout, and other types follow
    /// the Core insertion semantics for text and non-text blocks. Returns false when the editor
    /// is read-only, the type is blank, or the anchor is unusable.
    /// </summary>
    public bool InsertBlockAfter(NodePath anchorPath, string type, int? headingLevel = null)
    {
        if (!IsEditable ||
            !IsContentEditable(anchorPath) ||
            !IsParentContentEditable(anchorPath) ||
            string.IsNullOrWhiteSpace(type))
        {
            return false;
        }

        if (string.Equals(type, BlockTypes.ColumnList, StringComparison.Ordinal))
        {
            return BlockCommands.InsertColumns(State, 2, anchorPath).HasValue;
        }

        if (string.Equals(type, BlockTypes.Table, StringComparison.Ordinal))
        {
            return TableCommands.InsertTable(State, anchorPath: anchorPath).HasValue;
        }

        if (!TryBuildInsertAttributes(type, headingLevel, out var attributes))
        {
            return false;
        }

        return BlockCommands.InsertBlockAfter(State, anchorPath, type, attributes).HasValue;
    }

    /// <summary>
    /// Inserts a new block of <paramref name="type"/> at the current caret block following the
    /// Core insertion rules: an empty plain paragraph is replaced in place when the target is
    /// not a paragraph; otherwise the block is inserted after the caret block. Heading
    /// insertions apply a validated heading level (default 1) and column-list insertions create
    /// a two-column layout. Returns false when the editor is read-only, the type is blank, or
    /// no caret block is available.
    /// </summary>
    public bool InsertBlockAtSelection(string type, int? headingLevel = null)
    {
        if (!IsEditable ||
            !IsSelectionContentEditable ||
            State.Selection is not { } selection ||
            !IsParentContentEditable(selection.Start.Path) ||
            string.IsNullOrWhiteSpace(type))
        {
            return false;
        }

        if (string.Equals(type, BlockTypes.ColumnList, StringComparison.Ordinal))
        {
            return BlockCommands.InsertColumns(State, 2).HasValue;
        }

        if (string.Equals(type, BlockTypes.Table, StringComparison.Ordinal))
        {
            return TableCommands.InsertTable(State).HasValue;
        }

        if (!TryBuildInsertAttributes(type, headingLevel, out var attributes))
        {
            return false;
        }

        return BlockCommands.InsertBlockAtSelection(State, type, attributes).HasValue;
    }

    /// <summary>
    /// Inserts the logical block <paramref name="kind"/> after <paramref name="afterPath"/> when
    /// supplied, or at the current selection otherwise. Columns create two or three equal
    /// columns, headings receive their matching level attribute, and every other kind maps to
    /// its Core block type with the existing insertion semantics. Returns false when the editor
    /// is read-only or the insertion is rejected.
    /// </summary>
    public bool InsertBlockKind(BlockInsertKind kind, NodePath? afterPath = null)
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

        if (kind is BlockInsertKind.Columns2 or BlockInsertKind.Columns3)
        {
            var columnCount = kind == BlockInsertKind.Columns2 ? 2 : 3;
            return afterPath.HasValue
                ? BlockCommands.InsertColumns(State, columnCount, afterPath.Value).HasValue
                : BlockCommands.InsertColumns(State, columnCount).HasValue;
        }

        if (kind == BlockInsertKind.Table)
        {
            return afterPath.HasValue
                ? TableCommands.InsertTable(State, anchorPath: afterPath.Value).HasValue
                : TableCommands.InsertTable(State).HasValue;
        }

        if (!TryMapInsertKind(kind, out var type, out var headingLevel))
        {
            return false;
        }

        return afterPath.HasValue
            ? InsertBlockAfter(afterPath.Value, type, headingLevel)
            : InsertBlockAtSelection(type, headingLevel);
    }

    private static bool TryBuildInsertAttributes(
        string type,
        int? headingLevel,
        out Attributes? attributes)
    {
        attributes = null;
        if (!string.Equals(type, BlockTypes.Heading, StringComparison.Ordinal))
        {
            return true;
        }

        var level = headingLevel ?? 1;
        if (level < 1 || level > 6)
        {
            throw new ArgumentOutOfRangeException(
                nameof(headingLevel),
                headingLevel,
                "Heading level must be between 1 and 6.");
        }

        attributes = Attributes.Empty.Set(AttributeKeys.Level, JsonValue.Create(level));
        return true;
    }

    private static bool TryMapInsertKind(
        BlockInsertKind kind,
        out string type,
        out int? headingLevel)
    {
        type = string.Empty;
        headingLevel = null;
        switch (kind)
        {
            case BlockInsertKind.Paragraph:
                type = BlockTypes.Paragraph;
                return true;
            case BlockInsertKind.Heading1:
                type = BlockTypes.Heading;
                headingLevel = 1;
                return true;
            case BlockInsertKind.Heading2:
                type = BlockTypes.Heading;
                headingLevel = 2;
                return true;
            case BlockInsertKind.Heading3:
                type = BlockTypes.Heading;
                headingLevel = 3;
                return true;
            case BlockInsertKind.BulletedList:
                type = BlockTypes.BulletedList;
                return true;
            case BlockInsertKind.NumberedList:
                type = BlockTypes.NumberedList;
                return true;
            case BlockInsertKind.TodoList:
                type = BlockTypes.TodoList;
                return true;
            case BlockInsertKind.Quote:
                type = BlockTypes.Quote;
                return true;
            case BlockInsertKind.Callout:
                type = BlockTypes.Callout;
                return true;
            case BlockInsertKind.Divider:
                type = BlockTypes.Divider;
                return true;
            case BlockInsertKind.CodeBlock:
                type = BlockTypes.Code;
                return true;
            case BlockInsertKind.MathBlock:
                type = BlockTypes.Math;
                return true;
            case BlockInsertKind.Table:
                type = BlockTypes.Table;
                return true;
            case BlockInsertKind.Image:
                type = BlockTypes.Image;
                return true;
            case BlockInsertKind.File:
                type = BlockTypes.File;
                return true;
            default:
                return false;
        }
    }
}
