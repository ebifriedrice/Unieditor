using Unieditor.Core.Documents;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.ViewModels.Menus;

/// <summary>
/// Shared availability and conversion rules for block menu actions. Desktop menus and the
/// mobile toolbar both consume these helpers so a block type is offered, current or disabled
/// identically wherever turn-into and structural actions are projected.
/// </summary>
public static class BlockMenuRules
{
    /// <summary>
    /// Maps a logical insert kind to the Core block type and optional heading level used for
    /// conversion. Returns false for logical kinds that are not text conversion targets.
    /// </summary>
    public static bool TryMapConversion(
        BlockInsertKind kind,
        out string type,
        out int? headingLevel)
    {
        type = BlockTypes.Paragraph;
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
            case BlockInsertKind.CodeBlock:
                type = BlockTypes.Code;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Returns whether the block at <paramref name="block"/> can be converted to
    /// <paramref name="item"/> under the existing Core conversion guards. A block that is
    /// already the target type reports false; use <see cref="IsConversionCurrent"/> to mark
    /// the current type instead.
    /// </summary>
    public static bool IsConversionAvailable(
        EditorViewModel editor,
        BlockViewModel block,
        BlockMenuItem item)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(item);
        if (!editor.IsEditable ||
            block.Path.IsRoot ||
            !block.IsContentEditable ||
            block is not TextBlockViewModel ||
            !editor.State.Document.TryGetNode(block.Path, out var node) ||
            node is null)
        {
            return false;
        }

        return IsConversionAvailable(editor, block, node, item);
    }

    /// <summary>
    /// Returns whether the text block at <paramref name="path"/> is already the target type
    /// described by <paramref name="item"/>, including heading level comparison.
    /// </summary>
    public static bool IsConversionCurrent(
        EditorViewModel editor,
        BlockViewModel? block,
        BlockMenuItem item)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(item);
        if (block is not TextBlockViewModel ||
            block.Path.IsRoot ||
            !editor.State.Document.TryGetNode(block.Path, out var node) ||
            node is null ||
            node.Delta is null ||
            !TryMapConversion(item.Kind, out var type, out var headingLevel) ||
            !string.Equals(node.Type, type, StringComparison.Ordinal))
        {
            return false;
        }

        if (!string.Equals(type, BlockTypes.Heading, StringComparison.Ordinal) ||
            !headingLevel.HasValue)
        {
            return true;
        }

        return node.Attributes.GetInt(AttributeKeys.Level, 1) == headingLevel.Value;
    }

    /// <summary>
    /// Returns whether the text block at <paramref name="path"/> is already the target type
    /// described by <paramref name="item"/>. Queries work regardless of editability so menus
    /// can mark the current type even while the editor is read-only.
    /// </summary>
    public static bool IsConversionCurrent(
        EditorViewModel editor,
        NodePath path,
        BlockMenuItem item)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(item);
        if (path.IsRoot ||
            !editor.State.Document.TryGetNode(path, out var node) ||
            node is null ||
            node.Delta is null ||
            !TryMapConversion(item.Kind, out var type, out var headingLevel) ||
            !string.Equals(node.Type, type, StringComparison.Ordinal))
        {
            return false;
        }

        if (!string.Equals(type, BlockTypes.Heading, StringComparison.Ordinal) ||
            !headingLevel.HasValue)
        {
            return true;
        }

        return node.Attributes.GetInt(AttributeKeys.Level, 1) == headingLevel.Value;
    }

    /// <summary>
    /// Returns whether the block at <paramref name="path"/> can be converted to the target
    /// described by <paramref name="item"/> using the same guards as the desktop action menu.
    /// </summary>
    public static bool IsConversionAvailable(
        EditorViewModel editor,
        NodePath path,
        BlockMenuItem item)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(item);
        if (!editor.IsEditable ||
            path.IsRoot ||
            !editor.IsContentEditable(path) ||
            !editor.TryFindBlock(path, out var block) ||
            block is not TextBlockViewModel ||
            !editor.State.Document.TryGetNode(path, out var node) ||
            node is null)
        {
            return false;
        }

        return IsConversionAvailable(editor, block, node, item);
    }

    /// <summary>
    /// Returns whether the block at <paramref name="path"/> has a sibling at the relative
    /// offset <paramref name="delta"/> (-1 for up, +1 for down) so it can be moved there.
    /// </summary>
    public static bool CanMove(EditorViewModel editor, NodePath path, int delta)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (!editor.IsEditable ||
            path.IsRoot ||
            !editor.IsSubtreeContentEditable(path) ||
            !editor.IsParentContentEditable(path))
        {
            return false;
        }

        var parentPath = path.Parent!.Value;
        if (!editor.State.Document.TryGetNode(parentPath, out var parent) || parent is null)
        {
            return false;
        }

        var index = path.Segments[^1] + delta;
        if (index < 0 || index >= parent.Children.Count)
        {
            return false;
        }

        return editor.IsContentEditable(parentPath.Append(index));
    }

    /// <summary>
    /// Returns whether the target block can have its effective contenteditable state toggled
    /// from a menu. Any non-root block can be toggled while the host editor is editable;
    /// explicit true overrides a non-editable ancestor.
    /// </summary>
    public static bool CanToggleContentEditable(EditorViewModel editor, BlockViewModel block)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(block);
        return editor.IsEditable && !block.Path.IsRoot;
    }

    private static bool IsConversionAvailable(
        EditorViewModel editor,
        BlockViewModel block,
        Node node,
        BlockMenuItem item)
    {
        if (block is not TextBlockViewModel ||
            node.Delta is null ||
            !TryMapConversion(item.Kind, out var type, out var headingLevel) ||
            !editor.State.BlockRegistry.TryGet(type, out var definition) ||
            !definition.IsTextBlock)
        {
            return false;
        }

        if (!definition.AllowsChildren && node.Children.Count > 0)
        {
            return false;
        }

        if (string.Equals(node.Type, type, StringComparison.Ordinal))
        {
            if (!string.Equals(type, BlockTypes.Heading, StringComparison.Ordinal) ||
                !headingLevel.HasValue)
            {
                return false;
            }

            return node.Attributes.GetInt(AttributeKeys.Level, 1) != headingLevel.Value;
        }

        return true;
    }
}
