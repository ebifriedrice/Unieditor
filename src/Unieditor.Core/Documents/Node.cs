using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using Unieditor.Core.Text;

namespace Unieditor.Core.Documents;

/// <summary>
/// Immutable node in a document tree. The <see cref="Id"/> is runtime-only and is never
/// serialized; it is generated when a node is constructed without one and survives
/// with-style copies so views can reconcile by identity across document snapshots.
/// </summary>
public sealed class Node
{
    private static readonly IReadOnlyDictionary<string, JsonNode?> EmptyExtraFields =
        new ReadOnlyDictionary<string, JsonNode?>(new Dictionary<string, JsonNode?>(StringComparer.Ordinal));

    private readonly ReadOnlyCollection<Node> _children;
    private readonly Dictionary<string, JsonNode?> _extraFields;

    public Node(
        string type,
        Attributes? attributes = null,
        TextDelta? delta = null,
        IEnumerable<Node>? children = null,
        string? id = null,
        IReadOnlyDictionary<string, JsonNode?>? extraFields = null)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            throw new ArgumentException("Node type must be a non-empty string.", nameof(type));
        }

        Type = type;
        Id = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id;

        var normalizedAttributes = (attributes ?? Attributes.Empty)
            .WithoutNulls()
            .Remove(AttributeKeys.Delta);
        Attributes = normalizedAttributes;
        Delta = delta;

        var childList = new List<Node>();
        if (children is not null)
        {
            foreach (var child in children)
            {
                if (child is null)
                {
                    throw new ArgumentException("Children cannot contain null nodes.", nameof(children));
                }

                childList.Add(child);
            }
        }

        _children = Array.AsReadOnly(childList.ToArray());

        _extraFields = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        if (extraFields is not null)
        {
            foreach (var pair in extraFields)
            {
                if (pair.Key is null)
                {
                    throw new ArgumentException("Extra field keys cannot be null.", nameof(extraFields));
                }

                if (pair.Key is "type" or "data" or "children" or "id")
                {
                    continue;
                }

                _extraFields[pair.Key] = pair.Value?.DeepClone();
            }
        }
    }

    public string Id { get; }

    public string Type { get; }

    public Attributes Attributes { get; }

    public TextDelta? Delta { get; }

    public IReadOnlyList<Node> Children => _children;

    public bool IsTextBlock => Delta is not null;

    /// <summary>
    /// Unknown top-level node fields preserved from JSON for lossless round-trips.
    /// </summary>
    public IReadOnlyDictionary<string, JsonNode?> ExtraFields
    {
        get
        {
            if (_extraFields.Count == 0)
            {
                return EmptyExtraFields;
            }

            var copy = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
            foreach (var pair in _extraFields)
            {
                copy[pair.Key] = pair.Value?.DeepClone();
            }

            return new ReadOnlyDictionary<string, JsonNode?>(copy);
        }
    }

    public Node WithType(string type)
    {
        return new Node(type, Attributes, Delta, _children, Id, _extraFields);
    }

    public Node WithAttributes(Attributes? attributes)
    {
        return new Node(Type, attributes, Delta, _children, Id, _extraFields);
    }

    public Node WithDelta(TextDelta? delta)
    {
        return new Node(Type, Attributes, delta, _children, Id, _extraFields);
    }

    public Node WithoutDelta()
    {
        return new Node(Type, Attributes, delta: null, _children, Id, _extraFields);
    }

    public Node WithChildren(IEnumerable<Node>? children)
    {
        return new Node(Type, Attributes, Delta, children, Id, _extraFields);
    }

    public Node WithId(string? id)
    {
        return new Node(Type, Attributes, Delta, _children, id, _extraFields);
    }

    /// <summary>
    /// Clones this node and its whole subtree with freshly generated IDs. Attributes, deltas
    /// and unknown fields are immutable and may be shared with the original subtree.
    /// </summary>
    public Node CloneWithNewIds()
    {
        var clonedChildren = new Node[_children.Count];
        for (var i = 0; i < _children.Count; i++)
        {
            clonedChildren[i] = _children[i].CloneWithNewIds();
        }

        return new Node(Type, Attributes, Delta, clonedChildren, id: null, extraFields: _extraFields);
    }
}
