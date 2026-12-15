using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Commands;

/// <summary>
/// Caret and selection movement commands. Navigation updates selection through
/// <see cref="EditorState.SetCaret"/> and <see cref="EditorState.ExtendSelection"/>, which
/// seal any open typing group but never add undo entries. Movement follows visual pre-order
/// across text blocks, skipping non-text blocks.
/// </summary>
public static class SelectionCommands
{
    public static bool SelectAll(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var first = DocumentText.GetDocumentStartPosition(state.Document);
        var last = DocumentText.GetDocumentEndPosition(state.Document);
        var selection = first.HasValue && last.HasValue
            ? new DocumentSelection(first.Value, last.Value)
            : null;
        if (state.Selection == selection)
        {
            return false;
        }

        state.SetSelection(selection);
        return true;
    }

    public static bool MoveLeft(EditorState state, bool extend = false)
    {
        return MoveHorizontal(state, extend, GetPositionLeft, collapseToStart: true);
    }

    public static bool MoveRight(EditorState state, bool extend = false)
    {
        return MoveHorizontal(state, extend, GetPositionRight, collapseToStart: false);
    }

    public static bool MoveWordLeft(EditorState state, bool extend = false)
    {
        return MoveHorizontal(state, extend, GetWordLeft, collapseToStart: true);
    }

    public static bool MoveWordRight(EditorState state, bool extend = false)
    {
        return MoveHorizontal(state, extend, GetWordRight, collapseToStart: false);
    }

    public static bool MoveLineStart(EditorState state, bool extend = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (extend)
        {
            return ExtendWith(state, selection, GetLineStart);
        }

        if (!selection.IsCollapsed)
        {
            var target = GetLineStart(state.Document, selection.Start) ?? selection.Start;
            state.SetCaret(target);
            return true;
        }

        return MoveCollapsedWith(state, selection.Start, GetLineStart);
    }

    public static bool MoveLineEnd(EditorState state, bool extend = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (extend)
        {
            return ExtendWith(state, selection, GetLineEnd);
        }

        if (!selection.IsCollapsed)
        {
            var target = GetLineEnd(state.Document, selection.End) ?? selection.End;
            state.SetCaret(target);
            return true;
        }

        return MoveCollapsedWith(state, selection.Start, GetLineEnd);
    }

    public static bool MoveDocumentStart(EditorState state, bool extend = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (extend)
        {
            return ExtendWith(state, selection, GetDocumentStart);
        }

        var target = GetDocumentStart(state.Document, selection.Start);
        if (target is null)
        {
            return false;
        }

        if (selection.IsCollapsed && target.Value == selection.Start)
        {
            return false;
        }

        state.SetCaret(target.Value);
        return true;
    }

    public static bool MoveDocumentEnd(EditorState state, bool extend = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (extend)
        {
            return ExtendWith(state, selection, GetDocumentEnd);
        }

        var target = GetDocumentEnd(state.Document, selection.Start);
        if (target is null)
        {
            return false;
        }

        if (selection.IsCollapsed && target.Value == selection.Start)
        {
            return false;
        }

        state.SetCaret(target.Value);
        return true;
    }

    public static DocumentPosition? GetPositionLeft(Document document, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DocumentText.TryGetTextBlock(document, position.Path, out var block))
        {
            return null;
        }

        var text = block.Node.Delta!.PlainText;
        var offset = Math.Clamp(position.Offset, 0, text.Length);
        if (offset > 0)
        {
            return new DocumentPosition(position.Path, TextBoundary.PreviousGrapheme(text, offset));
        }

        if (DocumentText.TryGetPreviousTextBlock(document, position.Path, out var previous))
        {
            return new DocumentPosition(previous.Path, previous.Node.Delta!.Length);
        }

        return null;
    }

    public static DocumentPosition? GetPositionLeft(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetPositionLeft(state.Document, position);
    }

    public static DocumentPosition? GetPositionRight(Document document, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DocumentText.TryGetTextBlock(document, position.Path, out var block))
        {
            return null;
        }

        var text = block.Node.Delta!.PlainText;
        var offset = Math.Clamp(position.Offset, 0, text.Length);
        if (offset < text.Length)
        {
            return new DocumentPosition(position.Path, TextBoundary.NextGrapheme(text, offset));
        }

        if (DocumentText.TryGetNextTextBlock(document, position.Path, out var next))
        {
            return new DocumentPosition(next.Path, 0);
        }

        return null;
    }

    public static DocumentPosition? GetPositionRight(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetPositionRight(state.Document, position);
    }

    public static DocumentPosition? GetWordLeft(Document document, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DocumentText.TryGetTextBlock(document, position.Path, out var block))
        {
            return null;
        }

        var text = block.Node.Delta!.PlainText;
        var offset = Math.Clamp(position.Offset, 0, text.Length);
        if (offset > 0)
        {
            var target = TextBoundary.PreviousWordStart(text, offset);
            if (target == offset)
            {
                target = TextBoundary.PreviousGrapheme(text, offset);
            }

            return target < offset ? new DocumentPosition(position.Path, target) : null;
        }

        if (DocumentText.TryGetPreviousTextBlock(document, position.Path, out var previous))
        {
            return new DocumentPosition(previous.Path, previous.Node.Delta!.Length);
        }

        return null;
    }

    public static DocumentPosition? GetWordLeft(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetWordLeft(state.Document, position);
    }

    public static DocumentPosition? GetWordRight(Document document, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DocumentText.TryGetTextBlock(document, position.Path, out var block))
        {
            return null;
        }

        var text = block.Node.Delta!.PlainText;
        var offset = Math.Clamp(position.Offset, 0, text.Length);
        if (offset < text.Length)
        {
            var target = TextBoundary.NextWordStart(text, offset);
            if (target <= offset)
            {
                target = TextBoundary.NextGrapheme(text, offset);
            }

            return target > offset ? new DocumentPosition(position.Path, target) : null;
        }

        if (DocumentText.TryGetNextTextBlock(document, position.Path, out var next))
        {
            return new DocumentPosition(next.Path, 0);
        }

        return null;
    }

    public static DocumentPosition? GetWordRight(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetWordRight(state.Document, position);
    }

    public static DocumentPosition? GetLineStart(Document document, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DocumentText.TryGetTextBlock(document, position.Path, out var block))
        {
            return null;
        }

        var text = block.Node.Delta!.PlainText;
        var offset = Math.Clamp(position.Offset, 0, text.Length);
        var target = TextBoundary.LineStart(text, offset);
        return target == offset ? null : new DocumentPosition(position.Path, target);
    }

    public static DocumentPosition? GetLineStart(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetLineStart(state.Document, position);
    }

    public static DocumentPosition? GetLineEnd(Document document, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DocumentText.TryGetTextBlock(document, position.Path, out var block))
        {
            return null;
        }

        var text = block.Node.Delta!.PlainText;
        var offset = Math.Clamp(position.Offset, 0, text.Length);
        var target = TextBoundary.LineEnd(text, offset);
        return target == offset ? null : new DocumentPosition(position.Path, target);
    }

    public static DocumentPosition? GetLineEnd(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetLineEnd(state.Document, position);
    }

    public static DocumentPosition? GetDocumentStart(Document document, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        return DocumentText.GetDocumentStartPosition(document);
    }

    public static DocumentPosition? GetDocumentStart(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        return DocumentText.GetDocumentStartPosition(state.Document);
    }

    public static DocumentPosition? GetDocumentEnd(Document document, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        return DocumentText.GetDocumentEndPosition(document);
    }

    public static DocumentPosition? GetDocumentEnd(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        return DocumentText.GetDocumentEndPosition(state.Document);
    }

    private static bool MoveHorizontal(
        EditorState state,
        bool extend,
        Func<Document, DocumentPosition, DocumentPosition?> step,
        bool collapseToStart)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (extend)
        {
            return ExtendWith(state, selection, step);
        }

        if (!selection.IsCollapsed)
        {
            var collapseTarget = collapseToStart ? selection.Start : selection.End;
            state.SetCaret(collapseTarget);
            return true;
        }

        return MoveCollapsedWith(state, selection.Start, step);
    }

    private static bool MoveCollapsedWith(
        EditorState state,
        DocumentPosition position,
        Func<Document, DocumentPosition, DocumentPosition?> step)
    {
        var target = step(state.Document, position);
        if (target is null || target.Value == position)
        {
            return false;
        }

        state.SetCaret(target.Value);
        return true;
    }

    private static bool ExtendWith(
        EditorState state,
        DocumentSelection selection,
        Func<Document, DocumentPosition, DocumentPosition?> step)
    {
        var anchor = state.SelectionAnchor ?? selection.Start;
        var focus = selection.IsCollapsed || anchor == selection.End
            ? selection.Start
            : selection.End;
        var target = step(state.Document, focus);
        if (target is null || target.Value == focus)
        {
            return false;
        }

        state.ExtendSelection(target.Value);
        return true;
    }
}
