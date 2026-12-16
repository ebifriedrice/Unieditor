using System.Text;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;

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
