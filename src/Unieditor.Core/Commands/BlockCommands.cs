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
}
