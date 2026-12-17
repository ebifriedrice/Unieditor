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

    /// <summary>
    /// Returns the full selection of the editing scope rooted at <paramref name="scopePath"/>,
    /// or null when the path does not name a select-all scope or that scope holds no text
    /// blocks. Code and callout scopes cover only their own text block; table cell, table,
    /// column and column-list scopes cover every text block in their subtree; the page root
    /// covers the whole document.
    /// </summary>
    public static DocumentSelection? GetScopeSelection(Document document, NodePath scopePath)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.TryGetNode(scopePath, out var node) || node is null)
        {
            return null;
        }

        if (scopePath.IsRoot)
        {
            return GetDocumentSelection(document);
        }

        if (IsLeafScopeType(node.Type))
        {
            return node.Delta is null
                ? null
                : new DocumentSelection(
                    new DocumentPosition(scopePath, 0),
                    new DocumentPosition(scopePath, node.Delta.Length));
        }

        if (!IsContainerScopeType(node.Type))
        {
            return null;
        }

        DocumentPosition? first = null;
        DocumentPosition? last = null;
        foreach (var entry in document.Enumerate())
        {
            if (entry.Path.IsRoot ||
                entry.Node.Delta is null ||
                (entry.Path != scopePath && !scopePath.IsAncestorOf(entry.Path)))
            {
                continue;
            }

            first ??= new DocumentPosition(entry.Path, 0);
            last = new DocumentPosition(entry.Path, entry.Node.Delta.Length);
        }

        return first.HasValue && last.HasValue
            ? new DocumentSelection(first.Value, last.Value)
            : null;
    }

    /// <summary>
    /// Returns the selection that Select All should apply from the current
    /// <paramref name="selection"/>. Starting at the caret path, the innermost enclosing
    /// editing scope (code, callout, table cell, table, column, column list or the page)
    /// whose full selection contains the current selection wins; a scope whose full
    /// selection already matches the current selection is skipped so repeated Select All
    /// requests expand outward. A null selection selects the whole document, and the
    /// whole-document range is the fallback when no narrower scope applies or the document
    /// has no text blocks.
    /// </summary>
    public static DocumentSelection? GetSelectAllSelection(Document document, DocumentSelection? selection)
    {
        ArgumentNullException.ThrowIfNull(document);
        var documentSelection = GetDocumentSelection(document);
        if (selection is null || documentSelection is null)
        {
            return documentSelection;
        }

        NodePath? scopePath = selection.Start.Path;
        while (scopePath.HasValue)
        {
            var path = scopePath.Value;
            DocumentSelection? scopeSelection;
            if (path.IsRoot)
            {
                scopeSelection = documentSelection;
            }
            else if (document.TryGetNode(path, out var node) &&
                node is not null &&
                IsScopeType(node.Type))
            {
                scopeSelection = GetScopeSelection(document, path);
            }
            else
            {
                scopePath = path.Parent;
                continue;
            }

            if (scopeSelection is not null &&
                scopeSelection != selection &&
                scopeSelection.Contains(selection))
            {
                return scopeSelection;
            }

            scopePath = path.Parent;
        }

        return documentSelection;
    }

    private static DocumentSelection? GetDocumentSelection(Document document)
    {
        var first = GetDocumentStartPosition(document);
        var last = GetDocumentEndPosition(document);
        return first.HasValue && last.HasValue
            ? new DocumentSelection(first.Value, last.Value)
            : null;
    }

    private static bool IsScopeType(string type)
    {
        return IsLeafScopeType(type) || IsContainerScopeType(type);
    }

    private static bool IsLeafScopeType(string type)
    {
        return string.Equals(type, BlockTypes.Code, StringComparison.Ordinal) ||
            string.Equals(type, BlockTypes.Callout, StringComparison.Ordinal);
    }

    private static bool IsContainerScopeType(string type)
    {
        return string.Equals(type, BlockTypes.TableCell, StringComparison.Ordinal) ||
            string.Equals(type, BlockTypes.Table, StringComparison.Ordinal) ||
            string.Equals(type, BlockTypes.Column, StringComparison.Ordinal) ||
            string.Equals(type, BlockTypes.ColumnList, StringComparison.Ordinal);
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
