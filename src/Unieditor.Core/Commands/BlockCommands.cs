using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;

namespace Unieditor.Core.Commands;

/// <summary>
/// Block-level commands for converting text blocks, toggling checklist state and moving
/// sibling blocks in or out one level. Conversions and toggles leave the document structure
/// and selection untouched, while indentation and outdentation move whole subtrees and remap
/// selection endpoints to the blocks' new paths so offsets survive the move. Every successful
/// command records one structural undo step.
/// </summary>
public static class BlockCommands
{
    private const int MinHeadingLevel = 1;
    private const int MaxHeadingLevel = 6;

    /// <summary>
    /// Converts every text block intersected by the selection (or the caret block) to
    /// <paramref name="type"/>. The target must be a registered text block. Node ids, deltas,
    /// children and unknown attributes are preserved; heading conversions set the level (1 by
    /// default, validated to 1..6), leaving heading removes the level, checklist targets keep
    /// or initialize <c>checked</c>, and other conversions remove <c>checked</c>. If the target
    /// definition disallows children while any selected block has children the whole command
    /// is rejected as a no-op. Selection is unchanged.
    /// </summary>
    public static bool SetBlockType(EditorState state, string type, int? headingLevel = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(type);
        if (!state.BlockRegistry.TryGet(type, out var targetDefinition) || !targetDefinition.IsTextBlock)
        {
            return false;
        }

        var isHeading = string.Equals(type, BlockTypes.Heading, StringComparison.Ordinal);
        int? level = null;
        if (isHeading)
        {
            var resolved = headingLevel ?? MinHeadingLevel;
            if (resolved < MinHeadingLevel || resolved > MaxHeadingLevel)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(headingLevel),
                    headingLevel,
                    $"Heading level must be between {MinHeadingLevel} and {MaxHeadingLevel}.");
            }

            level = resolved;
        }

        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        var slices = DocumentText.GetSelectionSlices(state.Document, selection);
        if (slices.Count == 0)
        {
            return false;
        }

        if (!targetDefinition.AllowsChildren)
        {
            foreach (var slice in slices)
            {
                if (slice.Node.Children.Count > 0)
                {
                    return false;
                }
            }
        }

        var transaction = state.CreateTransaction();
        var changed = false;
        foreach (var slice in slices)
        {
            var node = transaction.Document.GetNode(slice.Path);
            var attributes = ConvertBlockAttributes(node.Attributes, targetDefinition, isHeading, level);
            if (string.Equals(node.Type, type, StringComparison.Ordinal) &&
                attributes.Equals(node.Attributes))
            {
                continue;
            }

            var converted = node.WithType(type).WithAttributes(attributes);
            transaction.SetNode(slice.Path, converted);
            changed = true;
        }

        if (!changed)
        {
            return false;
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Returns whether <paramref name="path"/> addresses a text block whose registered
    /// definition is a checklist.
    /// </summary>
    public static bool CanToggleTodo(EditorState state, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (path.IsRoot ||
            !state.Document.TryGetNode(path, out var node) ||
            node is null ||
            node.Delta is null)
        {
            return false;
        }

        return state.BlockRegistry.TryGet(node.Type, out var definition) && definition.IsChecklist;
    }

    /// <summary>
    /// Flips the <c>checked</c> attribute of a checklist text block. A missing attribute is
    /// treated as unchecked before flipping, and the delta, children, unknown attributes and
    /// selection are preserved. Records a structural undo step.
    /// </summary>
    public static bool ToggleTodo(EditorState state, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!CanToggleTodo(state, path))
        {
            return false;
        }

        var node = state.Document.GetNode(path);
        var current = node.Attributes.GetBool(AttributeKeys.Checked, false);
        var updated = node.WithAttributes(
            node.Attributes.Set(AttributeKeys.Checked, JsonValue.Create(!current)));
        var transaction = state.CreateTransaction();
        transaction.SetNode(path, updated);
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Returns whether the current selection can be indented: its leading contiguous run of
    /// selected text blocks sharing the first block's parent must all be indentable, the first
    /// block must have a previous sibling, and that sibling must be a registered text block.
    /// </summary>
    public static bool CanIndent(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return TryGetIndentableRun(state, out var run) && CanIndentRun(state, run);
    }

    /// <summary>
    /// Indents the selected sibling run under its previous sibling. The selected blocks keep
    /// their order, ids, deltas and children, and are appended after any children the previous
    /// sibling already has. Selection endpoints are remapped to the moved blocks (or their
    /// descendants) and to any old-parent siblings shifted by the removal, preserving offsets.
    /// </summary>
    public static bool Indent(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetIndentableRun(state, out var run) || !CanIndentRun(state, run))
        {
            return false;
        }

        var selection = state.Selection!;
        var parent = state.Document.GetNode(run.ParentPath);
        var previousIndex = run.FirstIndex - 1;
        var previous = parent.Children[previousIndex];
        var previousPath = run.ParentPath.Append(previousIndex);
        var previousChildCount = previous.Children.Count;
        var count = run.Slices.Count;

        var transaction = state.CreateTransaction();
        var removed = transaction.RemoveChildren(run.ParentPath, run.FirstIndex, count);
        transaction.InsertChildren(previousPath, previousChildCount, removed);

        var newStartPath = MapIndentPath(
            selection.Start.Path,
            run.ParentPath,
            run.FirstIndex,
            count,
            previousPath,
            previousChildCount);
        var newEndPath = MapIndentPath(
            selection.End.Path,
            run.ParentPath,
            run.FirstIndex,
            count,
            previousPath,
            previousChildCount);
        transaction.SetSelection(new DocumentSelection(
            new DocumentPosition(newStartPath, selection.Start.Offset),
            new DocumentPosition(newEndPath, selection.End.Offset)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static Attributes ConvertBlockAttributes(
        Attributes attributes,
        BlockDefinition targetDefinition,
        bool isHeading,
        int? level)
    {
        var result = isHeading
            ? attributes.Set(AttributeKeys.Level, JsonValue.Create(level!.Value))
            : attributes.Remove(AttributeKeys.Level);
        if (targetDefinition.IsChecklist)
        {
            if (!result.ContainsKey(AttributeKeys.Checked))
            {
                result = result.Set(AttributeKeys.Checked, JsonValue.Create(false));
            }
        }
        else
        {
            result = result.Remove(AttributeKeys.Checked);
        }

        return result;
    }

    private static bool TryGetIndentableRun(EditorState state, out BlockRun run)
    {
        run = null!;
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        var slices = DocumentText.GetSelectionSlices(state.Document, selection);
        if (slices.Count == 0)
        {
            return false;
        }

        var firstPath = slices[0].Path;
        var parent = firstPath.Parent;
        if (firstPath.IsRoot || parent is null)
        {
            return false;
        }

        var parentPath = parent.Value;
        var firstIndex = firstPath.Segments[^1];
        var runSlices = new List<TextBlockSlice>();
        foreach (var slice in slices)
        {
            var sliceParent = slice.Path.Parent;
            if (sliceParent is null || sliceParent.Value != parentPath)
            {
                continue;
            }

            if (slice.Path.Segments[^1] != firstIndex + runSlices.Count)
            {
                return false;
            }

            if (!state.BlockRegistry.Get(slice.Node.Type).IsIndentable)
            {
                return false;
            }

            runSlices.Add(slice);
        }

        if (runSlices.Count == 0)
        {
            return false;
        }

        run = new BlockRun(parentPath, firstIndex, runSlices);
        return true;
    }

    private static bool CanIndentRun(EditorState state, BlockRun run)
    {
        if (run.FirstIndex <= 0)
        {
            return false;
        }

        if (!state.Document.TryGetNode(run.ParentPath, out var parent) || parent is null)
        {
            return false;
        }

        if (run.FirstIndex >= parent.Children.Count ||
            run.FirstIndex + run.Slices.Count > parent.Children.Count)
        {
            return false;
        }

        var previous = parent.Children[run.FirstIndex - 1];
        return state.BlockRegistry.Get(previous.Type).IsTextBlock;
    }

    private static NodePath MapIndentPath(
        NodePath path,
        NodePath parentPath,
        int firstIndex,
        int count,
        NodePath previousPath,
        int previousChildCount)
    {
        for (var offset = 0; offset < count; offset++)
        {
            var oldBlockPath = parentPath.Append(firstIndex + offset);
            if (path == oldBlockPath || oldBlockPath.IsAncestorOf(path))
            {
                var newBlockPath = previousPath.Append(previousChildCount + offset);
                return AppendRemainder(newBlockPath, path, oldBlockPath.Count);
            }
        }

        if (parentPath.IsAncestorOf(path))
        {
            var segments = path.Segments;
            var childIndex = segments[parentPath.Count];
            if (childIndex >= firstIndex + count)
            {
                return ReplaceSegment(path, parentPath.Count, childIndex - count);
            }
        }

        return path;
    }

    private static NodePath AppendRemainder(NodePath basePath, NodePath source, int consumedSegments)
    {
        var result = basePath;
        var segments = source.Segments;
        for (var i = consumedSegments; i < segments.Count; i++)
        {
            result = result.Append(segments[i]);
        }

        return result;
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

    private sealed record BlockRun(NodePath ParentPath, int FirstIndex, IReadOnlyList<TextBlockSlice> Slices);
}
