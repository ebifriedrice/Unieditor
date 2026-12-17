using Unieditor.Core.Commands;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    /// <summary>
    /// Moves the subtree at <paramref name="sourcePath"/> before or after the block at
    /// <paramref name="targetPath"/>. Returns false when the editor is read-only or the Core
    /// command rejects the move.
    /// </summary>
    public bool MoveBlock(NodePath sourcePath, NodePath targetPath, bool before)
    {
        if (!IsEditable ||
            !IsSubtreeContentEditable(sourcePath) ||
            !IsParentContentEditable(sourcePath) ||
            !IsContentEditable(targetPath) ||
            !IsParentContentEditable(targetPath))
        {
            return false;
        }

        return BlockCommands.MoveBlock(State, sourcePath, targetPath, before);
    }

    /// <summary>
    /// Moves the subtree at <paramref name="sourcePath"/> into the block at
    /// <paramref name="targetParentPath"/> as its last child. Returns false when the editor is
    /// read-only or the Core command rejects the move.
    /// </summary>
    public bool MoveBlockInto(NodePath sourcePath, NodePath targetParentPath)
    {
        return MoveBlockToParent(sourcePath, targetParentPath, index: null);
    }

    /// <summary>
    /// Moves the subtree at <paramref name="sourcePath"/> into the block at
    /// <paramref name="targetParentPath"/> at the optional post-removal child index. Returns
    /// false when the editor is read-only, the source subtree/source parent/target parent is
    /// not editable, or the Core command rejects the move.
    /// </summary>
    public bool MoveBlockToParent(NodePath sourcePath, NodePath targetParentPath, int? index = null)
    {
        if (!IsEditable ||
            !IsSubtreeContentEditable(sourcePath) ||
            !IsParentContentEditable(sourcePath) ||
            !IsContentEditable(targetParentPath) ||
            !IsParentContentEditable(targetParentPath))
        {
            return false;
        }

        return BlockCommands.MoveBlockToParent(State, sourcePath, targetParentPath, index);
    }

    /// <summary>
    /// Moves the block at <paramref name="path"/> before its previous sibling. Returns false
    /// at the first sibling, for invalid paths, or when the editor is read-only.
    /// </summary>
    public bool MoveBlockUp(NodePath path)
    {
        if (!IsEditable ||
            !IsSubtreeContentEditable(path) ||
            !IsParentContentEditable(path) ||
            !TryGetSiblingPath(path, -1, out var targetPath) ||
            !IsContentEditable(targetPath))
        {
            return false;
        }

        return BlockCommands.MoveBlock(State, path, targetPath, before: true);
    }

    /// <summary>
    /// Moves the block at <paramref name="path"/> after its next sibling. Returns false at the
    /// last sibling, for invalid paths, or when the editor is read-only.
    /// </summary>
    public bool MoveBlockDown(NodePath path)
    {
        if (!IsEditable ||
            !IsSubtreeContentEditable(path) ||
            !IsParentContentEditable(path) ||
            !TryGetSiblingPath(path, 1, out var targetPath) ||
            !IsContentEditable(targetPath))
        {
            return false;
        }

        return BlockCommands.MoveBlock(State, path, targetPath, before: false);
    }

    /// <summary>
    /// Duplicates the subtree at <paramref name="path"/> immediately after the source block
    /// with fresh node ids. Returns false when the editor is read-only or the path is invalid.
    /// </summary>
    public bool DuplicateBlock(NodePath path)
    {
        if (!IsEditable || !IsContentEditable(path) || !IsParentContentEditable(path))
        {
            return false;
        }

        return BlockCommands.DuplicateBlock(State, path);
    }

    /// <summary>
    /// Deletes the subtree at <paramref name="path"/>, preserving page and column text
    /// invariants. Returns false when the editor is read-only or the path is invalid.
    /// </summary>
    public bool DeleteBlock(NodePath path)
    {
        if (!IsEditable ||
            !IsSubtreeContentEditable(path) ||
            !IsParentContentEditable(path))
        {
            return false;
        }

        return BlockCommands.DeleteBlock(State, path);
    }

    /// <summary>
    /// Converts the text block at <paramref name="path"/> to <paramref name="type"/> using the
    /// same attribute rules and guards as <see cref="SetBlockType"/>. Returns false when the
    /// editor is read-only or the conversion is rejected.
    /// </summary>
    public bool ConvertBlock(NodePath path, string type, int? headingLevel = null)
    {
        if (!IsEditable || !IsContentEditable(path))
        {
            return false;
        }

        return BlockCommands.SetBlockTypeAt(State, path, type, headingLevel);
    }

    /// <summary>
    /// Stores normalized width shares for the columns of the column list at
    /// <paramref name="columnListPath"/>. Returns false when the editor is read-only or the
    /// Core command rejects the path, shape or widths, or when the requested layout is
    /// already in effect.
    /// </summary>
    public bool ResizeColumns(NodePath columnListPath, IReadOnlyList<double> widths)
    {
        if (!IsEditable || !IsSubtreeContentEditable(columnListPath))
        {
            return false;
        }

        return BlockCommands.ResizeColumns(State, columnListPath, widths);
    }

    /// <summary>
    /// Removes stored widths from the columns of the column list at
    /// <paramref name="columnListPath"/>, returning them to equal shares. Returns false when
    /// the editor is read-only, the path is invalid, or no column carries a width attribute.
    /// </summary>
    public bool ResetColumnWidths(NodePath columnListPath)
    {
        if (!IsEditable || !IsSubtreeContentEditable(columnListPath))
        {
            return false;
        }

        return BlockCommands.ResetColumnWidths(State, columnListPath);
    }

    private bool TryGetSiblingPath(NodePath path, int offset, out NodePath siblingPath)
    {
        siblingPath = default;
        if (path.IsRoot)
        {
            return false;
        }

        var parentPath = path.Parent!.Value;
        if (!State.Document.TryGetNode(parentPath, out var parent) || parent is null)
        {
            return false;
        }

        var siblingIndex = path.Segments[^1] + offset;
        if (siblingIndex < 0 || siblingIndex >= parent.Children.Count)
        {
            return false;
        }

        siblingPath = parentPath.Append(siblingIndex);
        return true;
    }
}
