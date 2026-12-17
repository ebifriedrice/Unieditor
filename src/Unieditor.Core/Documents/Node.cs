using System.Collections.ObjectModel;
using Unieditor.Core.Text;

namespace Unieditor.Core.Documents;

/// <summary>
/// Immutable node in a document tree. The <see cref="Id"/> is runtime-only and is never
/// serialized; it is generated when a node is constructed without one and survives
/// with-style copies so views can reconcile by identity across document snapshots.
/// </summary>
public sealed class Node
{
    private static readonly IReadOnlyDictionary<string, XmlValue?> EmptyExtraFields =
        new ReadOnlyDictionary<string, XmlValue?>(new Dictionary<string, XmlValue?>(StringComparer.Ordinal));

    private readonly ReadOnlyCollection<Node> _children;
    private readonly Dictionary<string, XmlValue?> _extraFields;

    public Node(
        string type,
        Attributes? attributes = null,
        TextDelta? delta = null,
        IEnumerable<Node>? children = null,
        string? id = null,
        IReadOnlyDictionary<string, XmlValue?>? extraFields = null)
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

        _extraFields = new Dictionary<string, XmlValue?>(StringComparer.Ordinal);
        if (extraFields is not null)
        {
            foreach (var pair in extraFields)
            {
                if (pair.Key is null)
                {
                    throw new ArgumentException("Extra field keys cannot be null.", nameof(extraFields));
                }

                _extraFields[pair.Key] = pair.Value;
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
    /// Unknown extension fields preserved on the node for lossless round-trips. The XML
    /// document format stores these as <c>&lt;extension&gt;</c> child elements carrying typed
    /// values.
    /// </summary>
    public IReadOnlyDictionary<string, XmlValue?> ExtraFields
    {
        get
        {
            if (_extraFields.Count == 0)
            {
                return EmptyExtraFields;
            }

            var copy = new Dictionary<string, XmlValue?>(StringComparer.Ordinal);
            foreach (var pair in _extraFields)
            {
                copy[pair.Key] = pair.Value;
            }

            return new ReadOnlyDictionary<string, XmlValue?>(copy);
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
    /// and extension fields are immutable and may be shared with the original subtree.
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
