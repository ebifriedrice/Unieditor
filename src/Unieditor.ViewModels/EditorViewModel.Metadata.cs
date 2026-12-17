using Unieditor.Core.Documents;
using Unieditor.Core.Editing;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    /// <summary>
    /// The current immutable document-level metadata map. Metadata lives on the document
    /// outside the contenteditable block tree, so only the host master switch
    /// <see cref="IsEditable"/> guards edits; page or block <c>contenteditable="false"</c>
    /// attributes do not lock document metadata.
    /// </summary>
    public DocumentMetadata DocumentMetadata => State.Document.Metadata;

    /// <summary>
    /// Returns the typed metadata value for <paramref name="key"/>, or null when the key is
    /// absent or explicitly mapped to null. Use <see cref="DocumentMetadata"/> when key
    /// presence matters.
    /// </summary>
    public AttributeValue? GetMetadata(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return State.Document.Metadata.Get(key);
    }

    /// <summary>Alias for <see cref="GetMetadata"/> using document wording.</summary>
    public AttributeValue? GetDocumentMetadata(string key)
    {
        return GetMetadata(key);
    }

    /// <summary>
    /// Sets document metadata <paramref name="key"/> to <paramref name="value"/> as one
    /// structural undo step, preserving selection and pending marks. A null value or an empty
    /// text value removes the key instead. Returns false when the editor is not editable
    /// (<see cref="IsEditable"/>), the value is unchanged or a removal has nothing to remove.
    /// Typed values are immutable and stored without copying; the metadata map itself is
    /// persistent so old snapshots remain untouched.
    /// </summary>
    public bool SetDocumentMetadata(string key, AttributeValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!IsEditable)
        {
            return false;
        }

        if (value is null || (value.IsText && value.AsText()?.Length == 0))
        {
            return RemoveDocumentMetadataCore(key);
        }

        var metadata = State.Document.Metadata;
        if (metadata.ContainsKey(key) && AttributeValue.AreEqual(metadata.Get(key), value))
        {
            return false;
        }

        return ApplyDocumentMetadata(metadata.Set(key, value));
    }

    /// <summary>
    /// Removes document metadata <paramref name="key"/> as one structural undo step,
    /// preserving selection and pending marks. Returns false when the editor is not editable
    /// (<see cref="IsEditable"/>) or the key is absent.
    /// </summary>
    public bool RemoveDocumentMetadata(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!IsEditable)
        {
            return false;
        }

        return RemoveDocumentMetadataCore(key);
    }

    private bool RemoveDocumentMetadataCore(string key)
    {
        var metadata = State.Document.Metadata;
        if (!metadata.ContainsKey(key))
        {
            return false;
        }

        return ApplyDocumentMetadata(metadata.Remove(key));
    }

    private bool ApplyDocumentMetadata(DocumentMetadata updated)
    {
        var current = State.Document.Metadata;
        if (ReferenceEquals(updated, current) || updated.Equals(current))
        {
            return false;
        }

        var transaction = State.CreateTransaction();
        transaction.SetDocumentMetadata(updated);
        transaction.SetPendingMarks(State.PendingMarks);
        transaction.HistoryKind = HistoryKind.Structural;
        return State.Apply(transaction);
    }
}
