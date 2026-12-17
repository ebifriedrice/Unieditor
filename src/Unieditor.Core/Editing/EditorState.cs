using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// Owns the current document, normalized selection, pending inline marks, composition UI
/// state and undo history. All mutations publish a single <see cref="Changed"/> notification
/// after the new state has been adopted.
/// </summary>
public sealed class EditorState
{
    private readonly UndoManager _history = new();

    public EditorState(
        Document document,
        DocumentSelection? selection = null,
        BlockRegistry? blockRegistry = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        Document = document;
        BlockRegistry = blockRegistry ?? BlockRegistry.CreateDefault();
        Selection = ClampSelection(document, selection);
        SelectionAnchor = Selection?.Start;
        PendingMarks = Attributes.Empty;
    }

    public Document Document { get; private set; }

    public BlockRegistry BlockRegistry { get; }

    /// <summary>
    /// Alias for <see cref="BlockRegistry"/> kept short for command and view-model call sites.
    /// </summary>
    public BlockRegistry Blocks => BlockRegistry;

    public DocumentSelection? Selection { get; private set; }

    public DocumentPosition? SelectionAnchor { get; private set; }

    public Attributes PendingMarks { get; private set; }

    public CompositionRange? Composition { get; private set; }

    public UndoManager History => _history;

    public bool CanUndo => _history.CanUndo;

    public bool CanRedo => _history.CanRedo;

    public event EventHandler<EditorStateChangedEventArgs>? Changed;

    public static EditorState Blank(bool withInitialText = true, BlockRegistry? blockRegistry = null)
    {
        var state = new EditorState(Document.Blank(withInitialText), blockRegistry: blockRegistry);
        var first = state.FirstTextPosition();
        if (first.HasValue)
        {
            state.Selection = DocumentSelection.Collapsed(first.Value);
            state.SelectionAnchor = first.Value;
        }

        return state;
    }

    /// <summary>
    /// Replaces the whole document and optional selection, clearing pending marks and
    /// composition state. History is cleared by default; when kept, any open history group is
    /// still sealed because the old document is no longer current. A change notification is
    /// always raised so views can rebuild against the new document.
    /// </summary>
    public void ResetDocument(
        Document document,
        DocumentSelection? selection = null,
        bool clearHistory = true)
    {
        ArgumentNullException.ThrowIfNull(document);

        var oldDocument = Document;
        var oldSelection = Selection;
        var oldAnchor = SelectionAnchor;
        var oldPending = PendingMarks;
        var oldComposition = Composition;

        if (clearHistory)
        {
            _history.Clear();
        }
        else
        {
            _history.SealOpenGroup();
        }

        Document = document;
        Selection = ClampSelection(document, selection);
        SelectionAnchor = Selection?.Start;
        PendingMarks = Attributes.Empty;
        Composition = null;

        RaiseChanged(
            oldDocument,
            oldSelection,
            oldAnchor,
            oldPending,
            oldComposition,
            Document,
            Selection,
            SelectionAnchor,
            PendingMarks,
            Composition,
            EditorChangeSource.Programmatic,
            null);
    }

    public Transaction CreateTransaction()
    {
        return new Transaction(Document, Selection);
    }

    /// <summary>
    /// Applies a transaction's working document and requested state changes atomically. The
    /// current state is only replaced after all derived values have been computed and history
    /// has accepted the transition, so a failed apply cannot leave a half-updated state.
    /// </summary>
    public bool Apply(Transaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var oldDocument = Document;
        var oldSelection = Selection;
        var oldAnchor = SelectionAnchor;
        var oldPending = PendingMarks;
        var oldComposition = Composition;

        var newDocument = transaction.Document;
        var desiredSelection = transaction.HasAfterSelection ? transaction.AfterSelection : oldSelection;
        var newSelection = ClampSelection(newDocument, desiredSelection);

        DocumentPosition? newAnchor;
        if (newSelection is null)
        {
            newAnchor = null;
        }
        else if (transaction.HasAfterSelection)
        {
            newAnchor = newSelection.Start;
        }
        else if (oldAnchor.HasValue)
        {
            newAnchor = ClampAnchor(newDocument, oldAnchor.Value, newSelection);
        }
        else
        {
            newAnchor = newSelection.Start;
        }

        var newPending = transaction.HasPendingMarks
            ? transaction.PendingMarks!
            : ShouldKeepPendingMarks(transaction.HistoryKind, oldSelection, newSelection)
                ? oldPending
                : Attributes.Empty;

        var documentChanged = !ReferenceEquals(oldDocument, newDocument);
        var selectionChanged = oldSelection != newSelection;
        var pendingChanged = !oldPending.Equals(newPending);
        var hasEdit = documentChanged || selectionChanged || pendingChanged;

        var newComposition = transaction.HistoryKind == HistoryKind.Composition
            ? ClampComposition(newDocument, oldComposition)
            : hasEdit ? null : oldComposition;

        if (!documentChanged &&
            oldSelection == newSelection &&
            oldAnchor == newAnchor &&
            oldPending.Equals(newPending) &&
            oldComposition == newComposition)
        {
            return false;
        }

        var before = new EditorSnapshot(oldDocument, oldSelection, oldAnchor, oldPending);
        var after = new EditorSnapshot(newDocument, newSelection, newAnchor, newPending);
        _history.Record(before, after, transaction.HistoryKind);

        Document = newDocument;
        Selection = newSelection;
        SelectionAnchor = newAnchor;
        PendingMarks = newPending;
        Composition = newComposition;

        RaiseChanged(
            oldDocument,
            oldSelection,
            oldAnchor,
            oldPending,
            oldComposition,
            newDocument,
            newSelection,
            newAnchor,
            newPending,
            newComposition,
            EditorChangeSource.UserEdit,
            transaction);
        return true;
    }

    public void SetSelection(DocumentSelection? selection)
    {
        var oldDocument = Document;
        var oldSelection = Selection;
        var oldAnchor = SelectionAnchor;
        var oldPending = PendingMarks;
        var oldComposition = Composition;

        var newSelection = ClampSelection(selection);
        var newAnchor = newSelection?.Start;

        _history.SealOpenGroup();

        Selection = newSelection;
        SelectionAnchor = newAnchor;
        PendingMarks = Attributes.Empty;
        Composition = null;

        RaiseChanged(
            oldDocument,
            oldSelection,
            oldAnchor,
            oldPending,
            oldComposition,
            Document,
            newSelection,
            newAnchor,
            PendingMarks,
            Composition,
            EditorChangeSource.Programmatic,
            null);
    }

    public void SetCaret(DocumentPosition position)
    {
        SetSelection(
            TryClampPosition(Document, position, out var clamped)
                ? DocumentSelection.Collapsed(clamped)
                : null);
    }

    public void ExtendSelection(DocumentPosition focus)
    {
        var oldDocument = Document;
        var oldSelection = Selection;
        var oldAnchor = SelectionAnchor;
        var oldPending = PendingMarks;
        var oldComposition = Composition;

        DocumentPosition? clampedFocus = null;
        if (TryClampPosition(Document, focus, out var focusValue))
        {
            clampedFocus = focusValue;
        }

        var anchorSource = SelectionAnchor ?? Selection?.Start;
        DocumentPosition? anchor = null;
        if (anchorSource.HasValue)
        {
            if (TryClampPosition(Document, anchorSource.Value, out var clampedAnchor))
            {
                anchor = clampedAnchor;
            }
        }
        else
        {
            anchor = clampedFocus;
        }

        DocumentSelection? newSelection;
        if (anchor.HasValue && clampedFocus.HasValue)
        {
            newSelection = anchor.Value == clampedFocus.Value
                ? DocumentSelection.Collapsed(anchor.Value)
                : new DocumentSelection(anchor.Value, clampedFocus.Value);
        }
        else
        {
            anchor = null;
            newSelection = null;
        }

        _history.SealOpenGroup();

        Selection = newSelection;
        SelectionAnchor = anchor;
        PendingMarks = Attributes.Empty;
        Composition = null;

        RaiseChanged(
            oldDocument,
            oldSelection,
            oldAnchor,
            oldPending,
            oldComposition,
            Document,
            newSelection,
            anchor,
            PendingMarks,
            Composition,
            EditorChangeSource.Programmatic,
            null);
    }

    public void SelectAll()
    {
        var first = FirstTextPosition();
        var last = LastTextPosition();
        SetSelection(first.HasValue && last.HasValue ? new DocumentSelection(first.Value, last.Value) : null);
    }

    public void SetComposition(CompositionRange? composition)
    {
        var oldDocument = Document;
        var oldSelection = Selection;
        var oldAnchor = SelectionAnchor;
        var oldPending = PendingMarks;
        var oldComposition = Composition;

        var newComposition = ClampComposition(Document, composition);
        Composition = newComposition;

        RaiseChanged(
            oldDocument,
            oldSelection,
            oldAnchor,
            oldPending,
            oldComposition,
            Document,
            Selection,
            SelectionAnchor,
            PendingMarks,
            newComposition,
            EditorChangeSource.Programmatic,
            null);
    }

    /// <summary>
    /// Seals an open composition undo group without changing selection or document state.
    /// </summary>
    public void FinishComposition()
    {
        _history.FinishComposition();
    }

    public bool Undo()
    {
        if (!_history.TryPeekUndo(out var target) ||
            !ContentEditablePolicy.IsUndoRedoAllowed(Document, target.Document) ||
            !_history.TryUndo(out var snapshot))
        {
            return false;
        }

        RestoreSnapshot(snapshot, EditorChangeSource.Undo);
        return true;
    }

    public bool Redo()
    {
        if (!_history.TryPeekRedo(out var target) ||
            !ContentEditablePolicy.IsUndoRedoAllowed(Document, target.Document) ||
            !_history.TryRedo(out var snapshot))
        {
            return false;
        }

        RestoreSnapshot(snapshot, EditorChangeSource.Redo);
        return true;
    }

    public bool TryGetNodeTextLength(NodePath path, out int length)
    {
        return TryGetNodeTextLength(Document, path, out length);
    }

    public DocumentPosition ClampPosition(DocumentPosition position)
    {
        if (TryClampPosition(Document, position, out var clamped))
        {
            return clamped;
        }

        throw new InvalidOperationException("The document has no text blocks to position in.");
    }

    public DocumentSelection? ClampSelection(DocumentSelection? selection)
    {
        return ClampSelection(Document, selection);
    }

    public DocumentPosition? FirstTextPosition()
    {
        return TryGetFirstTextPosition(Document, out var position) ? position : null;
    }

    public DocumentPosition? LastTextPosition()
    {
        DocumentPosition? result = null;
        foreach (var entry in Document.Enumerate())
        {
            if (entry.Path.IsRoot || entry.Node.Delta is null)
            {
                continue;
            }

            result = new DocumentPosition(entry.Path, entry.Node.Delta.Length);
        }

        return result;
    }

    private void RestoreSnapshot(EditorSnapshot snapshot, EditorChangeSource source)
    {
        var oldDocument = Document;
        var oldSelection = Selection;
        var oldAnchor = SelectionAnchor;
        var oldPending = PendingMarks;
        var oldComposition = Composition;

        Document = snapshot.Document;
        Selection = snapshot.Selection;
        SelectionAnchor = snapshot.SelectionAnchor;
        PendingMarks = snapshot.PendingMarks;
        Composition = null;

        RaiseChanged(
            oldDocument,
            oldSelection,
            oldAnchor,
            oldPending,
            oldComposition,
            Document,
            Selection,
            SelectionAnchor,
            PendingMarks,
            Composition,
            source,
            null);
    }

    private void RaiseChanged(
        Document oldDocument,
        DocumentSelection? oldSelection,
        DocumentPosition? oldAnchor,
        Attributes oldPending,
        CompositionRange? oldComposition,
        Document newDocument,
        DocumentSelection? newSelection,
        DocumentPosition? newAnchor,
        Attributes newPending,
        CompositionRange? newComposition,
        EditorChangeSource source,
        Transaction? transaction)
    {
        var args = new EditorStateChangedEventArgs(
            oldDocument,
            newDocument,
            oldSelection,
            newSelection,
            oldAnchor,
            newAnchor,
            oldPending,
            newPending,
            oldComposition,
            newComposition,
            source,
            transaction);
        Changed?.Invoke(this, args);
    }

    private static bool ShouldKeepPendingMarks(
        HistoryKind kind,
        DocumentSelection? before,
        DocumentSelection? after)
    {
        if (kind is not (HistoryKind.Typing or HistoryKind.Composition))
        {
            return false;
        }

        if (before is null || after is null)
        {
            return false;
        }

        return before.IsCollapsed
            && after.IsCollapsed
            && before.Start.Path == after.Start.Path;
    }

    private static bool TryClampPosition(Document document, DocumentPosition position, out DocumentPosition clamped)
    {
        if (TryGetNodeTextLength(document, position.Path, out var length))
        {
            clamped = new DocumentPosition(position.Path, Math.Clamp(position.Offset, 0, length));
            return true;
        }

        if (TryGetFirstTextPosition(document, out var first))
        {
            clamped = first;
            return true;
        }

        clamped = default;
        return false;
    }

    private static bool TryGetNodeTextLength(Document document, NodePath path, out int length)
    {
        length = 0;
        if (path.IsRoot)
        {
            return false;
        }

        if (!document.TryGetNode(path, out var node) || node is null || node.Delta is null)
        {
            return false;
        }

        length = node.Delta.Length;
        return true;
    }

    private static DocumentSelection? ClampSelection(Document document, DocumentSelection? selection)
    {
        if (selection is null)
        {
            return null;
        }

        if (!TryGetFirstTextPosition(document, out var first))
        {
            return null;
        }

        if (!TryGetNodeTextLength(document, selection.Start.Path, out var startLength) ||
            !TryGetNodeTextLength(document, selection.End.Path, out var endLength))
        {
            return DocumentSelection.Collapsed(first);
        }

        var start = new DocumentPosition(
            selection.Start.Path,
            Math.Clamp(selection.Start.Offset, 0, startLength));
        var end = new DocumentPosition(
            selection.End.Path,
            Math.Clamp(selection.End.Offset, 0, endLength));
        return new DocumentSelection(start, end);
    }

    private static DocumentPosition ClampAnchor(
        Document document,
        DocumentPosition anchor,
        DocumentSelection selection)
    {
        if (!TryGetNodeTextLength(document, anchor.Path, out var length))
        {
            return selection.Start;
        }

        var clamped = new DocumentPosition(anchor.Path, Math.Clamp(anchor.Offset, 0, length));
        return selection.Contains(clamped) ? clamped : selection.Start;
    }

    private static CompositionRange? ClampComposition(Document document, CompositionRange? composition)
    {
        if (composition is null)
        {
            return null;
        }

        if (!TryGetNodeTextLength(document, composition.Path, out var length))
        {
            return null;
        }

        var start = Math.Clamp(composition.Start, 0, length);
        var clampedLength = Math.Clamp(composition.Length, 0, length - start);
        return new CompositionRange(composition.Path, start, clampedLength);
    }

    private static bool TryGetFirstTextPosition(Document document, out DocumentPosition position)
    {
        foreach (var entry in document.Enumerate())
        {
            if (entry.Path.IsRoot || entry.Node.Delta is null)
            {
                continue;
            }

            position = new DocumentPosition(entry.Path, 0);
            return true;
        }

        position = default;
        return false;
    }
}
