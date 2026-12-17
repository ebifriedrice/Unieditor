using System.Text.Json.Nodes;
using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// Resolves effective HTML-like <c>contenteditable</c> state for document nodes and
/// selections. The explicit boolean attribute on the nearest node in the ancestor chain wins;
/// when no node carries an explicit value the content defaults to editable. Explicit true on a
/// child therefore re-enables an editable island under a non-editable ancestor. The optional
/// <paramref name="editorEditable"/> flag models the host-level master switch, which disables
/// everything regardless of document attributes.
/// </summary>
public static class ContentEditablePolicy
{
    /// <summary>
    /// Returns the explicit <c>contenteditable</c> attribute value of a node, or null when the
    /// attribute is absent or not a boolean (including string spellings accepted from JSON).
    /// </summary>
    public static bool? GetExplicitContentEditable(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!node.Attributes.TryGetValue(AttributeKeys.ContentEditable, out var value) || value is null)
        {
            return null;
        }

        if (value is JsonValue jsonValue)
        {
            if (jsonValue.TryGetValue<bool>(out var boolean))
            {
                return boolean;
            }

            if (jsonValue.TryGetValue<string>(out var text) && bool.TryParse(text, out var parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    /// <summary>Returns true when the node explicitly carries <c>contenteditable="false"</c>.</summary>
    public static bool IsExplicitlyNonEditable(Node node)
    {
        return GetExplicitContentEditable(node) == false;
    }

    /// <summary>
    /// Returns whether a standalone node is editable using only its own attribute (default
    /// true). Use the document/path overload to resolve ancestor inheritance.
    /// </summary>
    public static bool IsContentEditable(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return GetExplicitContentEditable(node) ?? true;
    }

    /// <summary>
    /// Resolves effective editability for <paramref name="path"/> using the nearest explicit
    /// <c>contenteditable</c> attribute on itself or an ancestor, defaulting to true. Missing
    /// paths and the host master switch return false.
    /// </summary>
    public static bool IsContentEditable(Document document, NodePath path, bool editorEditable = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!editorEditable)
        {
            return false;
        }

        var rootExplicit = GetExplicitContentEditable(document.Root);
        if (path.IsRoot)
        {
            return rootExplicit ?? true;
        }

        bool? inherited = rootExplicit;
        var current = document.Root;
        foreach (var segment in path.Segments)
        {
            if (segment < 0 || segment >= current.Children.Count)
            {
                return false;
            }

            current = current.Children[segment];
            inherited = GetExplicitContentEditable(current) ?? inherited;
        }

        return inherited ?? true;
    }

    /// <summary>Returns whether the page root is effectively editable.</summary>
    public static bool IsPageContentEditable(Document document, bool editorEditable = true)
    {
        return IsContentEditable(document, NodePath.Root, editorEditable);
    }

    /// <summary>
    /// Returns whether the immediate parent of <paramref name="path"/> is effectively
    /// editable. Structural operations that add or remove siblings need this in addition to
    /// the block's own editability.
    /// </summary>
    public static bool IsParentContentEditable(Document document, NodePath path, bool editorEditable = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!editorEditable || path.IsRoot)
        {
            return false;
        }

        var parent = path.Parent;
        return parent.HasValue && IsContentEditable(document, parent.Value, editorEditable: true);
    }

    /// <summary>
    /// Returns true only when every node in the subtree rooted at <paramref name="path"/> is
    /// effectively editable. Container structural commands use this guard so a non-editable
    /// descendant is never rewritten or removed.
    /// </summary>
    public static bool IsSubtreeContentEditable(
        Document document,
        NodePath path,
        bool editorEditable = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!editorEditable)
        {
            return false;
        }

        if (!document.TryGetNode(path, out var node) || node is null)
        {
            return false;
        }

        bool? inherited = null;
        var current = document.Root;
        bool? rootExplicit = GetExplicitContentEditable(current);
        if (path.IsRoot)
        {
            return SubtreeAllEditable(node, inherited);
        }

        inherited = rootExplicit;
        var segments = path.Segments;
        for (var i = 0; i < segments.Count - 1; i++)
        {
            current = current.Children[segments[i]];
            inherited = GetExplicitContentEditable(current) ?? inherited;
        }

        current = current.Children[segments[^1]];
        return SubtreeAllEditable(current, inherited);
    }

    /// <summary>
    /// Returns whether the selection intersects only effectively editable content. A collapsed
    /// selection follows its caret block even when ancestors are non-editable but the block has
    /// an explicit true override. A range spanning blocks requires every node between the
    /// endpoints to be effectively editable. A null selection resolves against the page root
    /// so whole-document operations can reuse the same policy.
    /// </summary>
    public static bool IsSelectionContentEditable(
        Document document,
        DocumentSelection? selection,
        bool editorEditable = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!editorEditable)
        {
            return false;
        }

        if (selection is null)
        {
            return IsPageContentEditable(document, editorEditable: true);
        }

        if (!IsContentEditable(document, selection.Start.Path) ||
            !IsContentEditable(document, selection.End.Path))
        {
            return false;
        }

        if (selection.Start.Path == selection.End.Path)
        {
            return true;
        }

        foreach (var entry in document.Enumerate())
        {
            if (entry.Path < selection.Start.Path)
            {
                continue;
            }

            if (entry.Path > selection.End.Path)
            {
                break;
            }

            if (!IsContentEditable(document, entry.Path))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Builds on <see cref="IsSelectionContentEditable"/> for multi-block structural edits:
    /// every node in the range must also have an effectively editable parent. Single-block
    /// ranges return true because replacing text within one editable block does not touch its
    /// container's child list.
    /// </summary>
    public static bool IsSelectionStructureContentEditable(
        Document document,
        DocumentSelection? selection,
        bool editorEditable = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!editorEditable)
        {
            return false;
        }

        if (!IsSelectionContentEditable(document, selection, editorEditable: true))
        {
            return false;
        }

        if (selection is null)
        {
            return IsPageContentEditable(document, editorEditable: true);
        }

        if (selection.Start.Path == selection.End.Path)
        {
            return true;
        }

        foreach (var entry in document.Enumerate())
        {
            if (entry.Path < selection.Start.Path)
            {
                continue;
            }

            if (entry.Path > selection.End.Path)
            {
                break;
            }

            if (!IsParentContentEditable(document, entry.Path))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Guards undo and redo transitions. Every node that is currently non-editable must keep
    /// its identity, type, text, children order and unrelated attributes in the target
    /// snapshot. The <c>contenteditable</c> attribute itself may differ so toggling
    /// editability remains undoable and redoable.
    /// </summary>
    public static bool IsUndoRedoAllowed(
        Document current,
        Document target,
        bool editorEditable = true)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(target);
        if (!editorEditable)
        {
            return false;
        }

        if (ReferenceEquals(current, target))
        {
            return true;
        }

        foreach (var entry in current.Enumerate())
        {
            if (IsContentEditable(current, entry.Path))
            {
                continue;
            }

            if (!target.TryGetNode(entry.Path, out var targetNode) || targetNode is null)
            {
                return false;
            }

            if (!NonEditableContentEquals(entry.Node, targetNode))
            {
                return false;
            }
        }

        return true;
    }

    private static bool SubtreeAllEditable(Node node, bool? inherited)
    {
        var state = GetExplicitContentEditable(node) ?? inherited;
        if (state == false)
        {
            return false;
        }

        foreach (var child in node.Children)
        {
            if (!SubtreeAllEditable(child, state))
            {
                return false;
            }
        }

        return true;
    }

    private static bool NonEditableContentEquals(Node left, Node right)
    {
        if (!string.Equals(left.Id, right.Id, StringComparison.Ordinal) ||
            !string.Equals(left.Type, right.Type, StringComparison.Ordinal))
        {
            return false;
        }

        if ((left.Delta is null) != (right.Delta is null))
        {
            return false;
        }

        if (left.Delta is not null && !left.Delta.Equals(right.Delta))
        {
            return false;
        }

        if (!AttributesEqualIgnoringContentEditable(left.Attributes, right.Attributes))
        {
            return false;
        }

        if (left.Children.Count != right.Children.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Children.Count; i++)
        {
            if (!string.Equals(left.Children[i].Id, right.Children[i].Id, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return ExtraFieldsEqual(left.ExtraFields, right.ExtraFields);
    }

    private static bool AttributesEqualIgnoringContentEditable(Attributes left, Attributes right)
    {
        return left.Remove(AttributeKeys.ContentEditable)
            .Equals(right.Remove(AttributeKeys.ContentEditable));
    }

    private static bool ExtraFieldsEqual(
        IReadOnlyDictionary<string, JsonNode?> left,
        IReadOnlyDictionary<string, JsonNode?> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        foreach (var pair in left)
        {
            if (!right.TryGetValue(pair.Key, out var otherValue) ||
                !JsonNode.DeepEquals(pair.Value, otherValue))
            {
                return false;
            }
        }

        return true;
    }
}
