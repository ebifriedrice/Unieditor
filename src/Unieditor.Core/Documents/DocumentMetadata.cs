using System.Collections;

namespace Unieditor.Core.Documents;

/// <summary>
/// Immutable map of document-level metadata keys to typed XML values. Unlike node
/// attributes, an entry may explicitly hold a null value: the presence of a key mapped to
/// null is distinct from an absent key and survives XML serialization. Instances are
/// immutable so they can be shared safely between persistent document snapshots.
/// </summary>
public sealed class DocumentMetadata : IReadOnlyDictionary<string, XmlValue?>, IEquatable<DocumentMetadata>
{
    private readonly Dictionary<string, XmlValue?> _values;

    public static DocumentMetadata Empty { get; } =
        new(new Dictionary<string, XmlValue?>(StringComparer.Ordinal), takeOwnership: true);

    public DocumentMetadata(IEnumerable<KeyValuePair<string, XmlValue?>>? values = null)
        : this(BuildDictionary(values), takeOwnership: true)
    {
    }

    private DocumentMetadata(Dictionary<string, XmlValue?> values, bool takeOwnership)
    {
        _values = takeOwnership
            ? values
            : new Dictionary<string, XmlValue?>(values, StringComparer.Ordinal);
    }

    public static DocumentMetadata From(IEnumerable<KeyValuePair<string, XmlValue?>>? values)
    {
        if (values is null)
        {
            return Empty;
        }

        if (values is DocumentMetadata metadata)
        {
            return metadata;
        }

        var dictionary = BuildDictionary(values);
        return dictionary.Count == 0
            ? Empty
            : new DocumentMetadata(dictionary, takeOwnership: true);
    }

    public int Count => _values.Count;

    public bool IsEmpty => _values.Count == 0;

    public IEnumerable<string> Keys => _values.Keys;

    public IEnumerable<XmlValue?> Values
    {
        get
        {
            var copy = new XmlValue?[_values.Count];
            _values.Values.CopyTo(copy, 0);
            return Array.AsReadOnly(copy);
        }
    }

    public XmlValue? this[string key] => Get(key);

    public bool ContainsKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.ContainsKey(key);
    }

    public bool TryGetValue(string key, out XmlValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.TryGetValue(key, out value);
    }

    public XmlValue? Get(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.TryGetValue(key, out var value) ? value : null;
    }

    public string? GetString(string key, string? defaultValue = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var value) &&
            value is not null &&
            value.TryGetValue<string>(out var text))
        {
            return text;
        }

        return defaultValue;
    }

    public bool GetBool(string key, bool defaultValue = false)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var value) &&
            value is not null &&
            value.TryGetBool(out var boolean))
        {
            return boolean;
        }

        return defaultValue;
    }

    public int GetInt(string key, int defaultValue = 0)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var value) &&
            value is not null &&
            value.TryGetInt(out var integer))
        {
            return integer;
        }

        return defaultValue;
    }

    public long GetLong(string key, long defaultValue = 0)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var value) &&
            value is not null &&
            value.TryGetLong(out var integer))
        {
            return integer;
        }

        return defaultValue;
    }

    public double GetDouble(string key, double defaultValue = 0d)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var value) &&
            value is not null &&
            value.TryGetDouble(out var number))
        {
            return number;
        }

        return defaultValue;
    }

    public DocumentMetadata Set(string key, XmlValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var existing) && XmlValue.AreEqual(existing, value))
        {
            return this;
        }

        var copy = new Dictionary<string, XmlValue?>(_values, StringComparer.Ordinal)
        {
            [key] = value,
        };
        return new DocumentMetadata(copy, takeOwnership: true);
    }

    public DocumentMetadata Remove(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_values.ContainsKey(key))
        {
            return this;
        }

        var copy = new Dictionary<string, XmlValue?>(_values, StringComparer.Ordinal);
        copy.Remove(key);
        return copy.Count == 0 ? Empty : new DocumentMetadata(copy, takeOwnership: true);
    }

    /// <summary>
    /// Returns the deterministic typed lexical form of the metadata map, matching the object
    /// literal syntax used by <see cref="XmlValue"/>.
    /// </summary>
    public string ToXmlString()
    {
        var entries = new List<KeyValuePair<string, XmlValue?>>(_values.Count);
        foreach (var pair in _values)
        {
            entries.Add(pair);
        }

        return XmlValue.Object(entries).ToXmlString();
    }

    public bool Equals(DocumentMetadata? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || _values.Count != other._values.Count)
        {
            return false;
        }

        foreach (var pair in _values)
        {
            if (!other._values.TryGetValue(pair.Key, out var otherValue) ||
                !XmlValue.AreEqual(pair.Value, otherValue))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as DocumentMetadata);

    public override int GetHashCode()
    {
        var keys = new List<string>(_values.Keys);
        keys.Sort(StringComparer.Ordinal);

        var hash = new HashCode();
        hash.Add(_values.Count);
        foreach (var key in keys)
        {
            hash.Add(key, StringComparer.Ordinal);
            hash.Add(_values[key]?.GetHashCode() ?? 0);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(DocumentMetadata? left, DocumentMetadata? right)
    {
        return ReferenceEquals(left, right) || (left is not null && left.Equals(right));
    }

    public static bool operator !=(DocumentMetadata? left, DocumentMetadata? right) => !(left == right);

    public IEnumerator<KeyValuePair<string, XmlValue?>> GetEnumerator()
    {
        foreach (var pair in _values)
        {
            yield return new KeyValuePair<string, XmlValue?>(pair.Key, pair.Value);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() => ToXmlString();

    private static Dictionary<string, XmlValue?> BuildDictionary(
        IEnumerable<KeyValuePair<string, XmlValue?>>? values)
    {
        var result = new Dictionary<string, XmlValue?>(StringComparer.Ordinal);
        if (values is null)
        {
            return result;
        }

        foreach (var pair in values)
        {
            if (pair.Key is null)
            {
                throw new ArgumentException("Metadata keys cannot be null.", nameof(values));
            }

            result[pair.Key] = pair.Value;
        }

        return result;
    }
}
