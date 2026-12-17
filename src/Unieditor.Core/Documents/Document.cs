using Unieditor.Core.Text;

namespace Unieditor.Core.Documents;

/// <summary>
/// An immutable document tree. Edits are persistent (copy-on-write): only nodes on the path
/// from the root to the edit are recreated, while untouched subtrees keep their instances
/// and node IDs intact so old snapshots remain valid and cheap to retain.
/// </summary>
public sealed record Document
{
    private Node _root = null!;
    private DocumentMetadata _metadata = DocumentMetadata.Empty;

    public Document(Node root, IEnumerable<KeyValuePair<string, AttributeValue?>>? metadata = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        Root = root;
        Metadata = DocumentMetadata.From(metadata);
    }

    public Node Root
    {
        get => _root;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _root = value;
        }
    }

    /// <summary>
    /// Immutable document-level metadata map. Metadata is preserved across every document
    /// mutation, including <see cref="SetRoot"/>, and defaults to empty for newly constructed
    /// documents. Entries may hold typed <see cref="AttributeValue"/> instances or explicit nulls.
    /// </summary>
    public DocumentMetadata Metadata
    {
        get => _metadata;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _metadata = value;
        }
    }

    public bool Equals(Document? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null &&
            Root.Equals(other.Root) &&
            Metadata.Equals(other.Metadata);
    }

    public override int GetHashCode() => HashCode.Combine(Root, Metadata);

    /// <summary>
    /// Returns a document with <paramref name="metadata"/> replacing the current metadata and
    /// the same root node. Passing null clears the metadata map. Returns the same instance
    /// when the normalized metadata equals the current map.
    /// </summary>
    public Document WithMetadata(IEnumerable<KeyValuePair<string, AttributeValue?>>? metadata)
    {
        var updated = DocumentMetadata.From(metadata);
        return updated.Equals(Metadata) ? this : new Document(Root, updated);
    }

    /// <summary>
    /// Sets the document-level metadata key to <paramref name="value"/> (which may be an
    /// explicit null entry) and returns the updated immutable document, or this instance when
    /// the key already holds an equal value.
    /// </summary>
    public Document SetMetadata(string key, AttributeValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        var updated = Metadata.Set(key, value);
        return ReferenceEquals(updated, Metadata) ? this : new Document(Root, updated);
    }

    /// <summary>
    /// Removes the document-level metadata key and returns the updated immutable document, or
    /// this instance when the key is absent.
    /// </summary>
    public Document RemoveMetadata(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var updated = Metadata.Remove(key);
        return ReferenceEquals(updated, Metadata) ? this : new Document(Root, updated);
    }

    public static Document Blank(bool withInitialText = true)
    {
        Node[] children = withInitialText
            ? [new Node(BlockTypes.Paragraph, delta: TextDelta.Empty)]
            : [];
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    public Node GetNode(NodePath path)
    {
        if (!TryGetNode(path, out var node) || node is null)
        {
            throw new KeyNotFoundException($"No node exists at path '{path}'.");
        }

        return node;
    }

    public bool TryGetNode(NodePath path, out Node? node)
    {
        var current = Root;
        foreach (var segment in path.Segments)
        {
            if (segment < 0 || segment >= current.Children.Count)
            {
                node = null;
                return false;
            }

            current = current.Children[segment];
        }

        node = current;
        return true;
    }

    public Node? GetParent(NodePath path)
    {
        _ = GetNode(path);
        if (path.IsRoot)
        {
            return null;
        }

        var parent = path.Parent;
        return parent is null ? null : GetNode(parent.Value);
    }

    public int GetChildCount(NodePath path)
    {
        return GetNode(path).Children.Count;
    }

    public Document SetRoot(Node root)
    {
        ArgumentNullException.ThrowIfNull(root);
        return ReferenceEquals(root, Root) ? this : new Document(root, Metadata);
    }

    public Document SetNode(NodePath path, Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return UpdateAt(path, _ => node);
    }

    public Document UpdateNode(NodePath path, Func<Node, Node> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        return UpdateAt(path, node =>
        {
            var updated = update(node);
            if (updated is null)
            {
                throw new InvalidOperationException("The node update function returned null.");
            }

            return updated;
        });
    }

    public Document InsertChildren(NodePath parentPath, int index, IEnumerable<Node> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        var inserted = MaterializeNodes(nodes, nameof(nodes));
        return UpdateChildren(parentPath, children =>
        {
            ValidateInsertIndex(index, children.Count);
            if (inserted.Length == 0)
            {
                return children;
            }

            var result = new Node[children.Count + inserted.Length];
            for (var i = 0; i < index; i++)
            {
                result[i] = children[i];
            }

            for (var i = 0; i < inserted.Length; i++)
            {
                result[index + i] = inserted[i];
            }

            for (var i = index; i < children.Count; i++)
            {
                result[i + inserted.Length] = children[i];
            }

            return result;
        });
    }

    public Document ReplaceChildren(
        NodePath parentPath,
        int index,
        int removeCount,
        IEnumerable<Node> replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        var replacementNodes = MaterializeNodes(replacement, nameof(replacement));
        return UpdateChildren(parentPath, children =>
        {
            ValidateRange(children.Count, index, removeCount);
            if (removeCount == 0 && replacementNodes.Length == 0)
            {
                return children;
            }

            var result = new Node[children.Count - removeCount + replacementNodes.Length];
            for (var i = 0; i < index; i++)
            {
                result[i] = children[i];
            }

            for (var i = 0; i < replacementNodes.Length; i++)
            {
                result[index + i] = replacementNodes[i];
            }

            for (var i = index + removeCount; i < children.Count; i++)
            {
                result[i - removeCount + replacementNodes.Length] = children[i];
            }

            return result;
        });
    }

    public Document RemoveChildren(NodePath parentPath, int index, int count)
    {
        return RemoveChildren(parentPath, index, count, out _);
    }

    public Document RemoveChildren(
        NodePath parentPath,
        int index,
        int count,
        out IReadOnlyList<Node> removed)
    {
        IReadOnlyList<Node>? removedNodes = null;
        var document = UpdateChildren(parentPath, children =>
        {
            ValidateRange(children.Count, index, count);
            if (count == 0)
            {
                removedNodes = Array.Empty<Node>();
                return children;
            }

            var removedArray = new Node[count];
            for (var i = 0; i < count; i++)
            {
                removedArray[i] = children[index + i];
            }

            removedNodes = Array.AsReadOnly(removedArray);
            var result = new Node[children.Count - count];
            for (var i = 0; i < index; i++)
            {
                result[i] = children[i];
            }

            for (var i = index + count; i < children.Count; i++)
            {
                result[i - count] = children[i];
            }

            return result;
        });

        removed = removedNodes ?? Array.Empty<Node>();
        return document;
    }

    /// <summary>
    /// Pre-order traversal of the tree. The root has the empty path and depth -1; its
    /// top-level block children have depth 0.
    /// </summary>
    public IEnumerable<DocumentNode> Enumerate()
    {
        return EnumerateRecursive(Root, NodePath.Root, -1);
    }

    public Node? FindById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        foreach (var item in Enumerate())
        {
            if (string.Equals(item.Node.Id, id, StringComparison.Ordinal))
            {
                return item.Node;
            }
        }

        return null;
    }

    private Document UpdateAt(NodePath path, Func<Node, Node> update)
    {
        if (path.IsRoot)
        {
            var updatedRoot = update(Root);
            if (updatedRoot is null)
            {
                throw new InvalidOperationException("The node update function returned null.");
            }

            return ReferenceEquals(updatedRoot, Root) ? this : new Document(updatedRoot, Metadata);
        }

        var segments = path.Segments;
        var newRoot = UpdateAtRecursive(Root, path, segments, 0, update);
        return ReferenceEquals(newRoot, Root) ? this : new Document(newRoot, Metadata);
    }

    private static Node UpdateAtRecursive(
        Node node,
        NodePath path,
        IReadOnlyList<int> segments,
        int depth,
        Func<Node, Node> update)
    {
        var index = segments[depth];
        var children = node.Children;
        if (index < 0 || index >= children.Count)
        {
            throw new KeyNotFoundException($"No node exists at path '{path}'.");
        }

        var child = children[index];
        var updatedChild = depth == segments.Count - 1
            ? update(child)
            : UpdateAtRecursive(child, path, segments, depth + 1, update);

        if (updatedChild is null)
        {
            throw new InvalidOperationException("The node update function returned null.");
        }

        if (ReferenceEquals(updatedChild, child))
        {
            return node;
        }

        var newChildren = new Node[children.Count];
        for (var i = 0; i < children.Count; i++)
        {
            newChildren[i] = i == index ? updatedChild : children[i];
        }

        return node.WithChildren(newChildren);
    }

    private Document UpdateChildren(
        NodePath parentPath,
        Func<IReadOnlyList<Node>, IReadOnlyList<Node>> transform)
    {
        return UpdateAt(parentPath, parent =>
        {
            var current = parent.Children;
            var updated = transform(current);
            if (ReferenceEquals(updated, current))
            {
                return parent;
            }

            return parent.WithChildren(updated);
        });
    }

    private static void ValidateInsertIndex(int index, int childCount)
    {
        if (index < 0 || index > childCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                index,
                $"Index must be between 0 and {childCount}.");
        }
    }

    private static void ValidateRange(int childCount, int index, int removeCount)
    {
        if (index < 0 || index > childCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                index,
                $"Index must be between 0 and {childCount}.");
        }

        if (removeCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(removeCount),
                removeCount,
                "Count cannot be negative.");
        }

        if (removeCount > childCount - index)
        {
            throw new ArgumentOutOfRangeException(
                nameof(removeCount),
                removeCount,
                $"Range at index {index} with count {removeCount} exceeds the child count of {childCount}.");
        }
    }

    private static Node[] MaterializeNodes(IEnumerable<Node> nodes, string paramName)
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

        return result.ToArray();
    }

    private static IEnumerable<DocumentNode> EnumerateRecursive(Node node, NodePath path, int depth)
    {
        yield return new DocumentNode(node, path, depth);
        var children = node.Children;
        for (var i = 0; i < children.Count; i++)
        {
            foreach (var item in EnumerateRecursive(children[i], path.Append(i), depth + 1))
            {
                yield return item;
            }
        }
    }
}
