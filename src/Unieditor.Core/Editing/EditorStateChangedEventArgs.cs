using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// Identifies what caused an <see cref="EditorState"/> change notification.
/// </summary>
public enum EditorChangeSource
{
    UserEdit,
    Undo,
    Redo,
    Programmatic,
}

/// <summary>
/// Describes a state transition on <see cref="EditorState"/> before and after values are
/// published.
/// </summary>
public sealed class EditorStateChangedEventArgs : EventArgs
{
    internal EditorStateChangedEventArgs(
        Document oldDocument,
        Document newDocument,
        DocumentSelection? oldSelection,
        DocumentSelection? newSelection,
        DocumentPosition? oldSelectionAnchor,
        DocumentPosition? newSelectionAnchor,
        Attributes oldPendingMarks,
        Attributes newPendingMarks,
        CompositionRange? oldComposition,
        CompositionRange? newComposition,
        EditorChangeSource source,
        Transaction? transaction)
    {
        OldDocument = oldDocument;
        NewDocument = newDocument;
        OldSelection = oldSelection;
        NewSelection = newSelection;
        OldSelectionAnchor = oldSelectionAnchor;
        NewSelectionAnchor = newSelectionAnchor;
        OldPendingMarks = oldPendingMarks;
        NewPendingMarks = newPendingMarks;
        OldComposition = oldComposition;
        NewComposition = newComposition;
        Source = source;
        Transaction = transaction;

        DocumentChanged = !ReferenceEquals(oldDocument, newDocument);
        SelectionChanged = DocumentChanged
            || oldSelection != newSelection
            || oldSelectionAnchor != newSelectionAnchor
            || !oldPendingMarks.Equals(newPendingMarks)
            || oldComposition != newComposition;
    }

    public Document OldDocument { get; }

    public Document NewDocument { get; }

    public DocumentSelection? OldSelection { get; }

    public DocumentSelection? NewSelection { get; }

    public DocumentPosition? OldSelectionAnchor { get; }

    public DocumentPosition? NewSelectionAnchor { get; }

    public Attributes OldPendingMarks { get; }

    public Attributes NewPendingMarks { get; }

    public CompositionRange? OldComposition { get; }

    public CompositionRange? NewComposition { get; }

    public bool DocumentChanged { get; }

    public bool SelectionChanged { get; }

    public Transaction? Transaction { get; }

    public EditorChangeSource Source { get; }
}
