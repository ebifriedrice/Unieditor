namespace Unieditor.Core.Documents;

/// <summary>
/// Immutable address of a node inside a document tree. The root path is empty; each segment
/// is a child index. Paths compare in document order (lexicographic, prefixes first).
/// </summary>
public readonly struct NodePath : IEquatable<NodePath>, IComparable<NodePath>
{
    private readonly int[]? _segments;

    public NodePath(params int[] segments)
    {
        if (segments is null)
        {
            throw new ArgumentNullException(nameof(segments));
        }

        for (var i = 0; i < segments.Length; i++)
        {
            if (segments[i] < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(segments),
                    segments[i],
                    "Path segments cannot be negative.");
            }
        }

        _segments = segments.Length == 0 ? null : (int[])segments.Clone();
    }

    public static NodePath Root => default;

    /// <summary>
    /// Number of segments in this path; zero for the root.
    /// </summary>
    public int Count => _segments?.Length ?? 0;

    public bool IsRoot => _segments is null || _segments.Length == 0;

    public IReadOnlyList<int> Segments
    {
        get
        {
            if (_segments is null || _segments.Length == 0)
            {
                return Array.Empty<int>();
            }

            return Array.AsReadOnly((int[])_segments.Clone());
        }
    }

    public NodePath? Parent
    {
        get
        {
            if (_segments is null || _segments.Length == 0)
            {
                return null;
            }

            if (_segments.Length == 1)
            {
                return Root;
            }

            var parentSegments = new int[_segments.Length - 1];
            Array.Copy(_segments, parentSegments, parentSegments.Length);
            return new NodePath(parentSegments);
        }
    }

    public NodePath Append(int index)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Path segment cannot be negative.");
        }

        if (_segments is null || _segments.Length == 0)
        {
            return new NodePath(index);
        }

        var next = new int[_segments.Length + 1];
        Array.Copy(_segments, next, _segments.Length);
        next[^1] = index;
        return new NodePath(next);
    }

    /// <summary>
    /// Returns true when this path is a strict ancestor of <paramref name="other"/>.
    /// </summary>
    public bool IsAncestorOf(NodePath other)
    {
        var count = Count;
        var otherCount = other.Count;
        if (count >= otherCount)
        {
            return false;
        }

        for (var i = 0; i < count; i++)
        {
            if (GetSegment(i) != other.GetSegment(i))
            {
                return false;
            }
        }

        return true;
    }

    public int CompareTo(NodePath other)
    {
        var count = Count;
        var otherCount = other.Count;
        var shared = Math.Min(count, otherCount);
        for (var i = 0; i < shared; i++)
        {
            var comparison = GetSegment(i).CompareTo(other.GetSegment(i));
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return count.CompareTo(otherCount);
    }

    public bool Equals(NodePath other)
    {
        var count = Count;
        if (count != other.Count)
        {
            return false;
        }

        for (var i = 0; i < count; i++)
        {
            if (GetSegment(i) != other.GetSegment(i))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is NodePath other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            var count = Count;
            hash = hash * 31 + count;
            for (var i = 0; i < count; i++)
            {
                hash = hash * 31 + GetSegment(i);
            }

            return hash;
        }
    }

    public static bool operator ==(NodePath left, NodePath right) => left.Equals(right);

    public static bool operator !=(NodePath left, NodePath right) => !left.Equals(right);

    public static bool operator <(NodePath left, NodePath right) => left.CompareTo(right) < 0;

    public static bool operator <=(NodePath left, NodePath right) => left.CompareTo(right) <= 0;

    public static bool operator >(NodePath left, NodePath right) => left.CompareTo(right) > 0;

    public static bool operator >=(NodePath left, NodePath right) => left.CompareTo(right) >= 0;

    public override string ToString()
    {
        if (_segments is null || _segments.Length == 0)
        {
            return "/";
        }

        return "/" + string.Join('/', _segments);
    }

    private int GetSegment(int index)
    {
        return _segments is null ? 0 : _segments[index];
    }
}
