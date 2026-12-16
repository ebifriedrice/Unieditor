using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Commands;

/// <summary>
/// Copy, cut and paste commands operating on <see cref="EditorState"/>. Rich clipboard data is
/// a serialized page document trimmed to the selected range using the state's block registry,
/// while plain text is always derived from the same selected text slices so external
/// applications receive a lossless fallback. Paste prefers valid rich data and falls back to
/// plain text when rich JSON is absent or malformed.
/// </summary>
public static class ClipboardCommands
{
    private static readonly IReadOnlyList<Node> EmptyNodes = Array.Empty<Node>();

    /// <summary>
    /// Builds a clipboard payload for the current selection, or returns null when the
    /// selection is absent or collapsed so there is nothing selectable to copy.
    /// </summary>
    public static ClipboardPayload? Copy(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return ExtractSelection(state);
    }

    /// <summary>
    /// Copies the current selection and then removes it with a single structural history step.
    /// Returns null without changing the document when there is nothing to cut.
    /// </summary>
    public static ClipboardPayload? Cut(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var payload = ExtractSelection(state);
        if (payload is null)
        {
            return null;
        }

        return TextEditingCommands.DeleteSelection(state) ? payload : null;
    }

    /// <summary>
    /// Extracts selected blocks into a clipboard payload. Text blocks in document order are
    /// trimmed to the selection range and joined with line feeds for the plain-text form;
    /// fully covered non-text blocks are preserved in the rich page document with their
    /// children, while partially intersected non-text blocks only contribute selected
    /// descendant text blocks. Boundary text blocks whose selected slice is empty due to a
    /// zero-width boundary are omitted unless the whole block is covered.
    /// </summary>
    public static ClipboardPayload? ExtractSelection(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null || selection.IsCollapsed)
        {
            return null;
        }

        var texts = new List<string>();
        var blocks = CollectChildren(state.Document.Root, NodePath.Root, selection, texts);
        if (blocks.Count == 0)
        {
            return null;
        }

        var plainText = string.Join('\n', texts);
        var page = new Node(BlockTypes.Page, children: blocks);
        var richJson = DocumentJson.Serialize(new Document(page), state.BlockRegistry);
        return new ClipboardPayload(plainText, richJson);
    }

    private static IReadOnlyList<Node> CollectChildren(
        Node container,
        NodePath containerPath,
        DocumentSelection selection,
        List<string> texts)
    {
        List<Node>? result = null;
        var children = container.Children;
        for (var i = 0; i < children.Count; i++)
        {
            var childPath = containerPath.Append(i);
            if (!SubtreeIntersects(childPath, selection))
            {
                continue;
            }

            var selected = CollectNode(children[i], childPath, selection, texts);
            if (selected.Count == 0)
            {
                continue;
            }

            result ??= new List<Node>();
            result.AddRange(selected);
        }

        return result is null ? EmptyNodes : result;
    }

    private static IReadOnlyList<Node> CollectNode(
        Node node,
        NodePath path,
        DocumentSelection selection,
        List<string> texts)
    {
        if (!SubtreeIntersects(path, selection))
        {
            return EmptyNodes;
        }

        if (node.Delta is not null)
        {
            if (!TryGetSelectedTextDelta(node, path, selection, out var trimmedDelta, out var plainText))
            {
                return CollectChildren(node, path, selection, texts);
            }

            texts.Add(plainText);
            var selectedChildren = CollectChildren(node, path, selection, texts);
            var updated = node.WithDelta(trimmedDelta).WithChildren(selectedChildren);
            return [updated];
        }

        if (IsNonTextFullyCovered(path, selection))
        {
            CollectAllTexts(node, texts);
            return [node];
        }

        return CollectChildren(node, path, selection, texts);
    }

    private static bool SubtreeIntersects(NodePath path, DocumentSelection selection)
    {
        if (path > selection.End.Path)
        {
            return false;
        }

        if (path >= selection.Start.Path)
        {
            return true;
        }

        return path.IsAncestorOf(selection.Start.Path) || path.IsAncestorOf(selection.End.Path);
    }

    private static bool TryGetSelectedTextDelta(
        Node node,
        NodePath path,
        DocumentSelection selection,
        out TextDelta trimmedDelta,
        out string plainText)
    {
        trimmedDelta = TextDelta.Empty;
        plainText = string.Empty;
        if (path < selection.Start.Path || path > selection.End.Path)
        {
            return false;
        }

        var delta = node.Delta!;
        var startOffset = path == selection.Start.Path
            ? Math.Clamp(selection.Start.Offset, 0, delta.Length)
            : 0;
        var endOffset = path == selection.End.Path
            ? Math.Clamp(selection.End.Offset, 0, delta.Length)
            : delta.Length;
        if (endOffset < startOffset)
        {
            endOffset = startOffset;
        }

        var length = endOffset - startOffset;
        var fullyCovered = startOffset == 0 && endOffset == delta.Length;
        if (length == 0 && !fullyCovered)
        {
            return false;
        }

        trimmedDelta = length == 0 ? TextDelta.Empty : delta.Slice(startOffset, length);
        plainText = trimmedDelta.PlainText;
        return true;
    }

    private static bool IsNonTextFullyCovered(NodePath path, DocumentSelection selection)
    {
        if (path <= selection.Start.Path || path >= selection.End.Path)
        {
            return false;
        }

        return !path.IsAncestorOf(selection.End.Path);
    }

    private static void CollectAllTexts(Node node, List<string> texts)
    {
        if (node.Delta is not null)
        {
            texts.Add(node.Delta.PlainText);
        }

        foreach (var child in node.Children)
        {
            CollectAllTexts(child, texts);
        }
    }
}
