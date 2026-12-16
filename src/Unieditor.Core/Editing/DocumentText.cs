using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// One text block intersecting a selection, expressed as local UTF-16 offsets inside the
/// block. <see cref="IsFirst"/> and <see cref="IsLast"/> mark the first and last slices in
/// document order; a collapsed selection produces one slice whose start and end both equal the
/// caret offset.
/// </summary>
public sealed record TextBlockSlice(
    NodePath Path,
    Node Node,
    int Start,
    int End,
    bool IsFirst,
    bool IsLast,
    bool IsCollapsed)
{
    public int Length => End - Start;

    public bool IsEmpty => Start == End;

    public int BlockLength => Node.Delta?.Length ?? 0;

    public bool IsWholeBlock => Start == 0 && End == BlockLength;

    public bool IsPartialStart => IsFirst && Start > 0;

    public bool IsPartialEnd => IsLast && End < BlockLength;
}

/// <summary>
/// Read-only text helpers shared by commands, view models and input adapters. All text block
/// traversal follows visual pre-order and ignores the page root even if it carried a delta.
/// Offsets are UTF-16 code-unit offsets matching <see cref="Text.TextDelta"/>.
/// </summary>
public static class DocumentText
{
    public static bool IsTextBlock(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Delta is not null;
    }

    public static bool TryGetTextBlock(Document document, NodePath path, out DocumentNode block)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!path.IsRoot && document.TryGetNode(path, out var node) && node is not null && node.Delta is not null)
        {
            block = new DocumentNode(node, path, path.Count - 1);
            return true;
        }

        block = null!;
        return false;
    }

    /// <summary>
    /// Returns all text-bearing blocks in visual pre-order with their paths and depths.
    /// </summary>
    public static IReadOnlyList<DocumentNode> EnumerateTextBlocks(Document document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var result = new List<DocumentNode>();
        foreach (var entry in document.Enumerate())
        {
            if (!entry.Path.IsRoot && entry.Node.Delta is not null)
            {
                result.Add(entry);
            }
        }

        return Array.AsReadOnly(result.ToArray());
    }

    public static IReadOnlyList<DocumentNode> GetTextBlocks(Document document)
    {
        return EnumerateTextBlocks(document);
    }

    public static bool TryGetPreviousTextBlock(Document document, NodePath path, out DocumentNode block)
    {
        ArgumentNullException.ThrowIfNull(document);
        DocumentNode? candidate = null;
        foreach (var entry in EnumerateTextBlocks(document))
        {
            if (entry.Path < path)
            {
                candidate = entry;
            }
            else
            {
                break;
            }
        }

        if (candidate is not null)
        {
            block = candidate;
            return true;
        }

        block = null!;
        return false;
    }

    public static bool TryGetNextTextBlock(Document document, NodePath path, out DocumentNode block)
    {
        ArgumentNullException.ThrowIfNull(document);
        foreach (var entry in EnumerateTextBlocks(document))
        {
            if (entry.Path > path)
            {
                block = entry;
                return true;
            }
        }

        block = null!;
        return false;
    }

    public static DocumentPosition? GetDocumentStartPosition(Document document)
    {
        ArgumentNullException.ThrowIfNull(document);
        foreach (var entry in EnumerateTextBlocks(document))
        {
            return new DocumentPosition(entry.Path, 0);
        }

        return null;
    }

    public static DocumentPosition? GetDocumentEndPosition(Document document)
    {
        ArgumentNullException.ThrowIfNull(document);
        DocumentPosition? result = null;
        foreach (var entry in EnumerateTextBlocks(document))
        {
            result = new DocumentPosition(entry.Path, entry.Node.Delta!.Length);
        }

        return result;
    }

    public static string GetBlockText(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Delta is null ? string.Empty : InlineMathFormat.ToPlainText(node.Delta);
    }

    public static int GetBlockLength(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Delta?.Length ?? 0;
    }

    public static DocumentPosition GetBlockStart(NodePath path)
    {
        return new DocumentPosition(path, 0);
    }

    public static DocumentPosition GetBlockEnd(Document document, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new DocumentPosition(path, GetBlockLength(document, path));
    }

    public static int GetBlockLength(Document document, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!path.IsRoot && document.TryGetNode(path, out var node) && node is not null && node.Delta is not null)
        {
            return node.Delta.Length;
        }

        return 0;
    }

    public static bool TryGetBlockLength(Document document, NodePath path, out int length)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!path.IsRoot && document.TryGetNode(path, out var node) && node is not null && node.Delta is not null)
        {
            length = node.Delta.Length;
            return true;
        }

        length = 0;
        return false;
    }

    /// <summary>
    /// Clamps a position into a valid offset inside a text block. A position addressing a
    /// missing or non-text node falls back to the start of the first text block, matching
    /// <see cref="EditorState.TryClampPosition"/>. Returns false only when the document has no
    /// text blocks at all.
    /// </summary>
    public static bool TryClampPosition(Document document, DocumentPosition position, out DocumentPosition clamped)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (TryGetBlockLength(document, position.Path, out var length))
        {
            clamped = new DocumentPosition(position.Path, Math.Clamp(position.Offset, 0, length));
            return true;
        }

        var first = GetDocumentStartPosition(document);
        if (first.HasValue)
        {
            clamped = first.Value;
            return true;
        }

        clamped = default;
        return false;
    }

    public static DocumentPosition ClampPosition(Document document, DocumentPosition position)
    {
        if (TryClampPosition(document, position, out var clamped))
        {
            return clamped;
        }

        throw new InvalidOperationException("The document has no text blocks to position in.");
    }

    /// <summary>
    /// Returns the text blocks intersecting a normalized selection in document order. First and
    /// last blocks receive partial ranges when the selection starts or ends inside them;
    /// intermediate blocks are included in full (including empty blocks). Non-text nodes between
    /// endpoints are simply skipped as text slices. A collapsed selection produces the caret's
    /// block slice with zero length, or no slices when the caret addresses a non-text node.
    /// </summary>
    public static IReadOnlyList<TextBlockSlice> GetSelectionSlices(Document document, DocumentSelection selection)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(selection);

        var textBlocks = EnumerateTextBlocks(document);
        if (selection.IsCollapsed)
        {
            var caret = selection.Start;
            foreach (var entry in textBlocks)
            {
                if (entry.Path != caret.Path)
                {
                    continue;
                }

                var length = entry.Node.Delta!.Length;
                var offset = Math.Clamp(caret.Offset, 0, length);
                return Array.AsReadOnly(
                    [new TextBlockSlice(entry.Path, entry.Node, offset, offset, true, true, true)]);
            }

            return Array.Empty<TextBlockSlice>();
        }

        var slices = new List<TextBlockSlice>();
        foreach (var entry in textBlocks)
        {
            if (entry.Path < selection.Start.Path)
            {
                continue;
            }

            if (entry.Path > selection.End.Path)
            {
                break;
            }

            var length = entry.Node.Delta!.Length;
            var start = entry.Path == selection.Start.Path
                ? Math.Clamp(selection.Start.Offset, 0, length)
                : 0;
            var end = entry.Path == selection.End.Path
                ? Math.Clamp(selection.End.Offset, 0, length)
                : length;
            if (end < start)
            {
                end = start;
            }

            slices.Add(new TextBlockSlice(entry.Path, entry.Node, start, end, false, false, false));
        }

        if (slices.Count == 0)
        {
            return Array.Empty<TextBlockSlice>();
        }

        var result = new TextBlockSlice[slices.Count];
        for (var i = 0; i < slices.Count; i++)
        {
            result[i] = slices[i] with
            {
                IsFirst = i == 0,
                IsLast = i == slices.Count - 1,
            };
        }

        return Array.AsReadOnly(result);
    }

    public static IReadOnlyList<TextBlockSlice> GetSelectionSlices(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Selection is null
            ? Array.Empty<TextBlockSlice>()
            : GetSelectionSlices(state.Document, state.Selection);
    }
}
