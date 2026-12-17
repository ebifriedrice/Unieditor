using System.Collections.ObjectModel;
using Unieditor.Core.Text;

namespace Unieditor.Core.Documents;

/// <summary>
/// Immutable node in a document tree. The <see cref="Id"/> is runtime-only and is generated
/// when a node is constructed without one; it survives with-copies and clones retain identity
/// for view reconciliation across document snapshots.
/// </summary>
public sealed record Node
{
    private static readonly IReadOnlyDictionary<string, XmlValue?> EmptyExtraFields =
        new ReadOnlyDictionary<string, XmlValue?>(new Dictionary<string, XmlValue?>(StringComparer.Ordinal));

    private static readonly ReadOnlyCollection<Node> EmptyChildren = Array.AsReadOnly(Array.Empty<Node>());

    private string _id = string.Empty;
    private string _type = string.Empty;
    private Attributes _attributes = Attributes.Empty;
    private TextDelta? _delta;
    private ReadOnlyCollection<Node> _children = EmptyChildren;
    private readonly Dictionary<string, XmlValue?> _extraFields;

    public Node(
        string type,
        Attributes? attributes = null,
        TextDelta? delta = null,
        IEnumerable<Node>? children = null,
        string? id = null,
        IReadOnlyDictionary<string, XmlValue?>? extraFields = null)
    {
        _type = ValidateType(type);
        _id = NormalizeId(id);
        _attributes = NormalizeAttributes(attributes);
        _delta = delta;
        _children = NormalizeChildren(children, nameof(children));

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
            _children.Count != other._children.Count ||
            !ExtraFieldsEqual(_extraFields, other._extraFields))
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

        hash.Add(_extraFields.Count);
        foreach (var pair in _extraFields.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            hash.Add(pair.Key, StringComparer.Ordinal);
            hash.Add(pair.Value);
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

    private static bool ExtraFieldsEqual(
        Dictionary<string, XmlValue?> left,
        Dictionary<string, XmlValue?> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        foreach (var pair in left)
        {
            if (!right.TryGetValue(pair.Key, out var rightValue) ||
                !XmlValue.AreEqual(pair.Value, rightValue))
            {
                return false;
            }
        }

        return true;
    }
}
