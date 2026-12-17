using System.Collections.ObjectModel;
using Unieditor.Core.Text;

namespace Unieditor.Core.Documents;

/// <summary>
/// Immutable node in a document tree. The <see cref="Id"/> is runtime-only and is generated
/// when a node is constructed without one; it survives with-copies while clones retain
/// identity for view reconciliation across document snapshots.
/// </summary>
public sealed record Node
{
    private static readonly ReadOnlyCollection<Node> EmptyChildren = Array.AsReadOnly(Array.Empty<Node>());

    private string _id = string.Empty;
    private string _type = string.Empty;
    private Attributes _attributes = Attributes.Empty;
    private TextDelta? _delta;
    private ReadOnlyCollection<Node> _children = EmptyChildren;

    public Node(
        string type,
        Attributes? attributes = null,
        TextDelta? delta = null,
        IEnumerable<Node>? children = null,
        string? id = null)
    {
        _type = ValidateType(type);
        _id = NormalizeId(id);
        _attributes = NormalizeAttributes(attributes);
        _delta = delta;
        _children = NormalizeChildren(children, nameof(children));
    }

    public string Id
    {
        get => _id;
        init => _id = NormalizeId(value);
    }

    public string Type
    {
        get => _type;
        init => _type = ValidateType(value);
    }

    public Attributes Attributes
    {
        get => _attributes;
        init => _attributes = NormalizeAttributes(value);
    }

    public TextDelta? Delta
    {
        get => _delta;
        init => _delta = value;
    }

    public IReadOnlyList<Node> Children
    {
        get => _children;
        init => _children = NormalizeChildren(value, nameof(Children));
    }

    public bool IsTextBlock => Delta is not null;

    public bool Equals(Node? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null ||
            !string.Equals(_id, other._id, StringComparison.Ordinal) ||
            !string.Equals(_type, other._type, StringComparison.Ordinal) ||
            !_attributes.Equals(other._attributes) ||
            !Equals(_delta, other._delta) ||
            _children.Count != other._children.Count)
        {
            return false;
        }

        for (var i = 0; i < _children.Count; i++)
        {
            if (!_children[i].Equals(other._children[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_id, StringComparer.Ordinal);
        hash.Add(_type, StringComparer.Ordinal);
        hash.Add(_attributes);
        hash.Add(_delta);
        foreach (var child in _children)
        {
            hash.Add(child);
        }

        return hash.ToHashCode();
    }

    public Node WithType(string type)
    {
        return this with { Type = type };
    }

    public Node WithAttributes(Attributes? attributes)
    {
        return this with { Attributes = attributes ?? Attributes.Empty };
    }

    public Node WithDelta(TextDelta? delta)
    {
        return this with { Delta = delta };
    }

    public Node WithoutDelta()
    {
        return this with { Delta = null };
    }

    public Node WithChildren(IEnumerable<Node>? children)
    {
        return this with { Children = NormalizeChildren(children, nameof(children)) };
    }

    public Node WithId(string? id)
    {
        return this with { Id = id ?? string.Empty };
    }

    /// <summary>
    /// Clones this node and its whole subtree with freshly generated IDs. Attributes and
    /// deltas are immutable and may be shared with the original subtree.
    /// </summary>
    public Node CloneWithNewIds()
    {
        var clonedChildren = new Node[_children.Count];
        for (var i = 0; i < _children.Count; i++)
        {
            clonedChildren[i] = _children[i].CloneWithNewIds();
        }

        return new Node(Type, Attributes, Delta, clonedChildren, id: null);
    }

    private static string ValidateType(string type)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            throw new ArgumentException("Node type must be a non-empty string.", "type");
        }

        return type;
    }

    private static string NormalizeId(string? id)
    {
        return string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id;
    }

    private static Attributes NormalizeAttributes(Attributes? attributes)
    {
        return (attributes ?? Attributes.Empty)
            .WithoutNulls()
            .Remove(AttributeKeys.Delta);
    }

    private static ReadOnlyCollection<Node> NormalizeChildren(IEnumerable<Node>? children, string paramName)
    {
        if (children is null)
        {
            return EmptyChildren;
        }

        if (children is ReadOnlyCollection<Node> collection && collection.Count == 0)
        {
            return EmptyChildren;
        }

        var childList = new List<Node>();
        foreach (var child in children)
        {
            if (child is null)
            {
                throw new ArgumentException("Children cannot contain null nodes.", paramName);
            }

            childList.Add(child);
        }

        return childList.Count == 0
            ? EmptyChildren
            : Array.AsReadOnly(childList.ToArray());
    }
}
