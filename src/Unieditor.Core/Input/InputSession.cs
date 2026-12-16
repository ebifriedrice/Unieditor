using System.Text;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Input;

/// <summary>
/// A flat view of all text blocks in an <see cref="EditorState"/>, joining block text with
/// single newline separators and translating between flat UTF-16 offsets and document
/// positions. The session is the adapter used by IME and text input front ends to apply
/// preedit, commit and cancel operations while keeping editor composition state and undo
/// history coherent.
/// </summary>
public sealed class InputSession
{
    private readonly EditorState _state;
    private InputSegment[] _segments = Array.Empty<InputSegment>();
    private string _text = string.Empty;
    private bool _hasPreedit;
    private int _preeditFlatStart;
    private int _preeditFlatLength;

    public InputSession(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        Refresh();
    }

    public EditorState State => _state;

    public string Text => _text;

    public IReadOnlyList<InputSegment> Segments => _segments;

    public int SelectionStart => TryGetSelectionFlat(out var start, out _) ? start : 0;

    public int SelectionEnd => TryGetSelectionFlat(out _, out var end) ? end : 0;

    public bool IsComposing => _hasPreedit;

    public int PreeditStart => _hasPreedit ? _preeditFlatStart : -1;

    public int PreeditLength => _hasPreedit ? _preeditFlatLength : 0;

    /// <summary>
    /// Rebuilds the flattened text and segment map from the current document. Call this after
    /// document changes performed outside the session before using its offsets again.
    /// </summary>
    public void Refresh()
    {
        var blocks = DocumentText.EnumerateTextBlocks(_state.Document);
        var segments = new InputSegment[blocks.Count];
        var builder = new StringBuilder();
        var flatStart = 0;
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            var text = block.Node.Delta?.PlainText ?? string.Empty;
            if (i > 0)
            {
                builder.Append('\n');
                flatStart++;
            }

            segments[i] = new InputSegment(block.Path, flatStart, text.Length, text);
            builder.Append(text);
            flatStart += text.Length;
        }

        _segments = segments;
        _text = builder.ToString();
    }

    /// <summary>
    /// Converts a document position into a flat offset, clamping its offset to the target
    /// block's bounds. Returns -1 when <paramref name="position"/> does not address a text
    /// block, including the page root, non-text nodes and positions in documents without text
    /// blocks.
    /// </summary>
    public int ToFlatOffset(DocumentPosition position)
    {
        foreach (var segment in _segments)
        {
            if (segment.Path == position.Path)
            {
                return segment.FlatStart + Math.Clamp(position.Offset, 0, segment.Length);
            }
        }

        return -1;
    }

    /// <summary>
    /// Converts a flat offset to a document position, clamping the offset to
    /// <c>[0, Text.Length]</c>. A separator character maps to the end of the preceding block
    /// and the first offset of a following block maps to that block's offset zero; empty
    /// blocks therefore produce deterministic boundary mappings. When the document has no
    /// text blocks the root position at offset zero is returned.
    /// </summary>
    public DocumentPosition FromFlatOffset(int flatOffset)
    {
        if (_segments.Length == 0)
        {
            return new DocumentPosition(NodePath.Root, 0);
        }

        var clamped = Math.Clamp(flatOffset, 0, _text.Length);
        foreach (var segment in _segments)
        {
            if (clamped <= segment.FlatEnd)
            {
                return new DocumentPosition(segment.Path, clamped - segment.FlatStart);
            }
        }

        var last = _segments[^1];
        return new DocumentPosition(last.Path, last.Length);
    }

    /// <summary>
    /// Replaces the flat range <c>[flatStart, flatStart + flatLength)</c> with
    /// <paramref name="text"/> through <see cref="TextEditingCommands.ReplaceRange"/>.
    /// Ranges that cover a block separator delete across blocks and join the surviving
    /// prefix and suffix. When <paramref name="isComposing"/> is true the applied history
    /// kind is composition and the resulting inserted text is exposed as editor composition
    /// state when it stays in a single text block; otherwise composition state is cleared
    /// and any open composition history group is finished. The flat map is refreshed before
    /// returning whether the document changed.
    /// </summary>
    public bool Replace(int flatStart, int flatLength, string text, bool isComposing)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_segments.Length == 0)
        {
            return false;
        }

        var start = Math.Clamp(flatStart, 0, _text.Length);
        var length = Math.Clamp(flatLength, 0, _text.Length - start);
        var end = start + length;
        if (length == 0 && text.Length == 0)
        {
            if (isComposing)
            {
                if (_state.Composition is not null)
                {
                    _state.SetComposition(null);
                }

                ClearPreeditTracking();
            }
            else
            {
                ClearCompositionAndSeal();
                ClearPreeditTracking();
            }

            return false;
        }

        var startPosition = FromFlatOffset(start);
        var endPosition = FromFlatOffset(end);
        var normalizedText = NormalizeLineEndings(text);
        var kind = isComposing
            ? HistoryKind.Composition
            : length > 0 || normalizedText.IndexOf('\n') >= 0
                ? HistoryKind.Structural
                : HistoryKind.Typing;

        var changed = NeedsBoundaryMerge(startPosition, endPosition, length)
            ? ApplyBoundaryReplace(startPosition, endPosition, text, kind)
            : TextEditingCommands.ReplaceRange(
                _state,
                startPosition,
                endPosition,
                text,
                kind);
        Refresh();

        if (!isComposing)
        {
            ClearCompositionAndSeal();
            ClearPreeditTracking();
            return changed;
        }

        CompositionRange? range = null;
        if (changed &&
            normalizedText.Length > 0 &&
            normalizedText.IndexOf('\n') < 0 &&
            _state.Selection is { } selection)
        {
            var caret = selection.Start;
            var insertedLength = normalizedText.Length;
            if (caret.Offset >= insertedLength &&
                DocumentText.TryGetTextBlock(_state.Document, caret.Path, out _))
            {
                range = new CompositionRange(
                    caret.Path,
                    caret.Offset - insertedLength,
                    insertedLength);
            }
        }

        if (_state.Composition != range)
        {
            _state.SetComposition(range);
        }

        if (changed && normalizedText.Length > 0)
        {
            if (range is not null)
            {
                var mappedStart = ToFlatOffset(new DocumentPosition(range.Path, range.Start));
                _preeditFlatStart = mappedStart >= 0 ? mappedStart : start;
                _preeditFlatLength = range.Length;
            }
            else
            {
                _preeditFlatStart = start;
                _preeditFlatLength = normalizedText.Length;
            }

            _hasPreedit = true;
        }
        else
        {
            ClearPreeditTracking();
        }

        return changed;
    }

    private bool ApplyBoundaryReplace(
        DocumentPosition start,
        DocumentPosition end,
        string text,
        HistoryKind kind)
    {
        var endNodeId = _state.Document.GetNode(end.Path).Id;
        var working = new EditorState(_state.Document, _state.Selection, _state.BlockRegistry);
        if (!_state.PendingMarks.IsEmpty)
        {
            var seed = working.CreateTransaction();
            seed.HistoryKind = HistoryKind.Typing;
            seed.SetPendingMarks(_state.PendingMarks);
            working.Apply(seed);
        }

        var startNode = working.Document.GetNode(start.Path);
        var startLength = startNode.Delta!.Length;
        var startOffset = Math.Clamp(start.Offset, 0, startLength);
        var replaceStart = new DocumentPosition(start.Path, startOffset);
        DocumentPosition? caret;
        if (TextEditingCommands.ReplaceRange(
                working,
                replaceStart,
                end,
                text,
                HistoryKind.Structural))
        {
            caret = working.Selection?.Start;
        }
        else if (startOffset == startLength && text.Length == 0)
        {
            caret = replaceStart;
        }
        else if (startOffset == startLength)
        {
            if (!TextEditingCommands.ReplaceRange(
                    working,
                    replaceStart,
                    replaceStart,
                    text,
                    HistoryKind.Structural))
            {
                return false;
            }

            caret = working.Selection?.Start;
        }
        else
        {
            return false;
        }

        if (!caret.HasValue)
        {
            return false;
        }

        if (!TryFindPathById(working.Document.Root, endNodeId, out var endPath))
        {
            return false;
        }

        var caretPosition = caret.Value;
        var caretPath = caretPosition.Path;
        var caretNode = working.Document.GetNode(caretPath);
        var endNode = working.Document.GetNode(endPath);
        var endParentPath = endPath.Parent;
        var finalSelection = DocumentSelection.Collapsed(caretPosition);
        if (endParentPath.HasValue &&
            caretPath != endPath &&
            caretNode.Delta is not null &&
            endNode.Delta is not null)
        {
            var mergedDelta = ConcatDeltas(caretNode.Delta, endNode.Delta);
            var merge = working.CreateTransaction();
            merge.SetNode(caretPath, caretNode.WithDelta(mergedDelta));
            merge.ReplaceChildren(endParentPath.Value, endPath.Segments[^1], 1, endNode.Children);
            merge.SetSelection(finalSelection);
            merge.HistoryKind = HistoryKind.None;
            working.Apply(merge);
        }

        var transaction = _state.CreateTransaction();
        transaction.SetNode(NodePath.Root, working.Document.Root);
        transaction.SetSelection(finalSelection);
        transaction.HistoryKind = kind;
        return _state.Apply(transaction);
    }

    private void ClearCompositionAndSeal()
    {
        if (_state.Composition is not null)
        {
            _state.SetComposition(null);
        }

        _state.FinishComposition();
    }

    private void ClearPreeditTracking()
    {
        _hasPreedit = false;
        _preeditFlatStart = 0;
        _preeditFlatLength = 0;
    }

    private static bool NeedsBoundaryMerge(
        DocumentPosition start,
        DocumentPosition end,
        int flatLength)
    {
        return flatLength > 0 &&
            start.Path != end.Path &&
            start.Offset > 0 &&
            end.Offset == 0;
    }

    private static string NormalizeLineEndings(string text)
    {
        return text.Replace("\r\n", "\n").Replace('\r', '\n');
    }

    private static TextDelta ConcatDeltas(TextDelta left, TextDelta right)
    {
        if (left.IsEmpty)
        {
            return right;
        }

        if (right.IsEmpty)
        {
            return left;
        }

        var operations = new List<TextOperation>(left.Operations.Count + right.Operations.Count);
        operations.AddRange(left.Operations);
        operations.AddRange(right.Operations);
        return TextDelta.FromOperations(operations);
    }

    private static bool TryFindPathById(Node root, string id, out NodePath path)
    {
        if (string.Equals(root.Id, id, StringComparison.Ordinal))
        {
            path = NodePath.Root;
            return true;
        }

        return TryFindPathByIdRecursive(root, NodePath.Root, id, out path);
    }

    private static bool TryFindPathByIdRecursive(
        Node node,
        NodePath path,
        string id,
        out NodePath result)
    {
        var children = node.Children;
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            var childPath = path.Append(i);
            if (string.Equals(child.Id, id, StringComparison.Ordinal))
            {
                result = childPath;
                return true;
            }

            if (TryFindPathByIdRecursive(child, childPath, id, out result))
            {
                return true;
            }
        }

        result = default;
        return false;
    }

    private bool TryGetSelectionFlat(out int start, out int end)
    {
        start = 0;
        end = 0;
        var selection = _state.Selection;
        if (selection is null || _segments.Length == 0)
        {
            return false;
        }

        var selectionStart = ToFlatOffset(selection.Start);
        var selectionEnd = ToFlatOffset(selection.End);
        if (selectionStart < 0 || selectionEnd < 0)
        {
            return false;
        }

        start = Math.Min(selectionStart, selectionEnd);
        end = Math.Max(selectionStart, selectionEnd);
        return true;
    }
}
