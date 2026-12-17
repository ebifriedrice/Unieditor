using Unieditor.Core.Documents;
using Unieditor.Core.Text;

namespace Unieditor.Core.Editing;

/// <summary>
/// A mutable builder that applies a sequence of edits to an immutable document working copy
/// and records each successful mutation as an operation. The builder never changes the
/// document it was created from; the resulting document is adopted by <see cref="EditorState"/>.
/// </summary>
public sealed class Transaction
{
    private readonly List<DocumentOperation> _operations = new();
    private Document _document;

    public Transaction(Document document, DocumentSelection? beforeSelection = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        _document = document;
        BeforeSelection = beforeSelection;
    }

    public Document Document => _document;

    public DocumentSelection? BeforeSelection { get; }

    public DocumentSelection? AfterSelection { get; private set; }

    public bool HasAfterSelection { get; private set; }

    public IReadOnlyList<DocumentOperation> Operations => _operations.AsReadOnly();

    public HistoryKind HistoryKind { get; set; } = Unieditor.Core.Editing.HistoryKind.Structural;

    public Attributes? PendingMarks { get; private set; }

    public bool HasPendingMarks { get; private set; }

    /// <summary>
    /// Requests that the selection become <paramref name="selection"/> when the transaction is
    /// applied. Passing null explicitly clears the selection.
    /// </summary>
    public void SetSelection(DocumentSelection? selection)
    {
        AfterSelection = selection;
        HasAfterSelection = true;
    }

    /// <summary>
    /// Requests that pending inline marks become <paramref name="attributes"/> when the
    /// transaction is applied. Empty attributes clear pending formatting.
    /// </summary>
    public void SetPendingMarks(Attributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        PendingMarks = attributes;
        HasPendingMarks = true;
    }

    public void InsertChildren(NodePath parentPath, int index, IEnumerable<Node> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        var materialized = MaterializeNodes(nodes, nameof(nodes));
        var next = _document.InsertChildren(parentPath, index, materialized);
        _document = next;
        if (materialized.Count > 0)
        {
            _operations.Add(new InsertChildrenOperation(parentPath, index, materialized));
        }
    }

    public void InsertChildren(NodePath parentPath, int index, Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        InsertChildren(parentPath, index, new[] { node });
    }

    public void ReplaceChildren(
        NodePath parentPath,
        int index,
        int removeCount,
        IEnumerable<Node> replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        var materialized = MaterializeNodes(replacement, nameof(replacement));

        var afterRemoval = _document.RemoveChildren(parentPath, index, removeCount, out var removed);
        var afterInsertion = afterRemoval.InsertChildren(parentPath, index, materialized);

        _document = afterInsertion;
        if (removed.Count > 0)
        {
            _operations.Add(new RemoveChildrenOperation(parentPath, index, removed));
        }

        if (materialized.Count > 0)
        {
            _operations.Add(new InsertChildrenOperation(parentPath, index, materialized));
        }
    }

    public IReadOnlyList<Node> RemoveChildren(NodePath parentPath, int index, int count)
    {
        var next = _document.RemoveChildren(parentPath, index, count, out var removed);
        _document = next;
        if (removed.Count > 0)
        {
            _operations.Add(new RemoveChildrenOperation(parentPath, index, removed));
        }

        return removed;
    }

    public void SetNode(NodePath path, Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        var oldNode = _document.GetNode(path);
        var next = _document.SetNode(path, node);
        _document = next;
        if (!ReferenceEquals(oldNode, node))
        {
            _operations.Add(new UpdateNodeOperation(path, oldNode, node));
        }
    }

    public void UpdateNode(NodePath path, Func<Node, Node> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        var oldNode = _document.GetNode(path);
        var next = _document.UpdateNode(path, update);
        var newNode = next.GetNode(path);
        _document = next;
        if (!ReferenceEquals(oldNode, newNode))
        {
            _operations.Add(new UpdateNodeOperation(path, oldNode, newNode));
        }
    }

    public void SetDocumentMetadata(string key, AttributeValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ApplyDocumentMetadata(_document.Metadata.Set(key, value));
    }

    public void RemoveDocumentMetadata(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        ApplyDocumentMetadata(_document.Metadata.Remove(key));
    }

    public void SetDocumentMetadata(DocumentMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ApplyDocumentMetadata(metadata);
    }

    public void SetDelta(NodePath path, TextDelta delta)
    {
        ArgumentNullException.ThrowIfNull(delta);
        var oldNode = _document.GetNode(path);
        if (oldNode.Delta is not null && oldNode.Delta.Equals(delta))
        {
            return;
        }

        var newNode = oldNode.WithDelta(delta);
        var next = _document.SetNode(path, newNode);
        _document = next;
        _operations.Add(new UpdateNodeOperation(path, oldNode, newNode));
    }

    private void ApplyDocumentMetadata(DocumentMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var oldMetadata = _document.Metadata;
        if (ReferenceEquals(oldMetadata, metadata) || oldMetadata.Equals(metadata))
        {
            return;
        }

        _document = _document.WithMetadata(metadata);
        _operations.Add(new UpdateDocumentMetadataOperation(oldMetadata, metadata));
    }

    private static IReadOnlyList<Node> MaterializeNodes(IEnumerable<Node> nodes, string paramName)
    {
        var result = new List<Node>();
        foreach (var node in nodes)
        {
            if (node is null)
            {
                throw new ArgumentException("Node collections cannot contain null.", paramName);
            }

            result.Add(node);
        }

        return result;
    }
}
