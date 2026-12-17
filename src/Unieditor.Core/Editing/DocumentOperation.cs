using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// Base type for immutable descriptions of document mutations queued by a transaction.
/// </summary>
public abstract record DocumentOperation;

/// <summary>
/// Children were inserted under <see cref="ParentPath"/> at <see cref="Index"/>.
/// </summary>
public sealed record InsertChildrenOperation : DocumentOperation
{
    public InsertChildrenOperation(NodePath ParentPath, int Index, IReadOnlyList<Node> Nodes)
    {
        this.ParentPath = ParentPath;
        this.Index = Index;
        this.Nodes = OperationNodes.Copy(Nodes);
    }

    public NodePath ParentPath { get; init; }

    public int Index { get; init; }

    public IReadOnlyList<Node> Nodes { get; init; }

    public void Deconstruct(out NodePath parentPath, out int index, out IReadOnlyList<Node> nodes)
    {
        parentPath = ParentPath;
        index = Index;
        nodes = Nodes;
    }
}

/// <summary>
/// Children were removed from <see cref="ParentPath"/> starting at <see cref="Index"/>.
/// </summary>
public sealed record RemoveChildrenOperation : DocumentOperation
{
    public RemoveChildrenOperation(NodePath ParentPath, int Index, IReadOnlyList<Node> Nodes)
    {
        this.ParentPath = ParentPath;
        this.Index = Index;
        this.Nodes = OperationNodes.Copy(Nodes);
    }

    public NodePath ParentPath { get; init; }

    public int Index { get; init; }

    public IReadOnlyList<Node> Nodes { get; init; }

    public void Deconstruct(out NodePath parentPath, out int index, out IReadOnlyList<Node> nodes)
    {
        parentPath = ParentPath;
        index = Index;
        nodes = Nodes;
    }
}

/// <summary>
/// The node at <see cref="Path"/> was replaced.
/// </summary>
public sealed record UpdateNodeOperation : DocumentOperation
{
    public UpdateNodeOperation(NodePath Path, Node OldNode, Node NewNode)
    {
        ArgumentNullException.ThrowIfNull(OldNode);
        ArgumentNullException.ThrowIfNull(NewNode);
        this.Path = Path;
        this.OldNode = OldNode;
        this.NewNode = NewNode;
    }

    public NodePath Path { get; init; }

    public Node OldNode { get; init; }

    public Node NewNode { get; init; }

    public void Deconstruct(out NodePath path, out Node oldNode, out Node newNode)
    {
        path = Path;
        oldNode = OldNode;
        newNode = NewNode;
    }
}

/// <summary>
/// Document-level metadata was replaced with a new immutable map.
/// </summary>
public sealed record UpdateDocumentMetadataOperation : DocumentOperation
{
    public UpdateDocumentMetadataOperation(DocumentMetadata OldMetadata, DocumentMetadata NewMetadata)
    {
        ArgumentNullException.ThrowIfNull(OldMetadata);
        ArgumentNullException.ThrowIfNull(NewMetadata);
        this.OldMetadata = OldMetadata;
        this.NewMetadata = NewMetadata;
    }

    public DocumentMetadata OldMetadata { get; init; }

    public DocumentMetadata NewMetadata { get; init; }

    public void Deconstruct(out DocumentMetadata oldMetadata, out DocumentMetadata newMetadata)
    {
        oldMetadata = OldMetadata;
        newMetadata = NewMetadata;
    }
}

internal static class OperationNodes
{
    public static IReadOnlyList<Node> Copy(IReadOnlyList<Node> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        var copy = new Node[nodes.Count];
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            if (node is null)
            {
                throw new ArgumentException("Node collections cannot contain null.", nameof(nodes));
            }

            copy[i] = node;
        }

        return Array.AsReadOnly(copy);
    }
}
