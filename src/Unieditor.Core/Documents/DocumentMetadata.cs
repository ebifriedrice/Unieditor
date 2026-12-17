using System.Collections;

namespace Unieditor.Core.Documents;

/// <summary>
/// Immutable map of document-level metadata keys to typed values. Unlike node attributes, an
/// entry may explicitly hold a null value: the presence of a key mapped to null is distinct
/// from an absent key and survives copies and persistent updates. Instances are immutable so
/// they can be shared safely between persistent document snapshots.
/// </summary>
public sealed record DocumentMetadata : IReadOnlyDictionary<string, AttributeValue?>
{
    private readonly Dictionary<string, AttributeValue?> _values;

    public static DocumentMetadata Empty { get; } =
        new(new Dictionary<string, AttributeValue?>(StringComparer.Ordinal), takeOwnership: true);

    public DocumentMetadata(IEnumerable<KeyValuePair<string, AttributeValue?>>? values = null)
        : this(BuildDictionary(values), takeOwnership: true)
    {
    }

    private DocumentMetadata(Dictionary<string, AttributeValue?> values, bool takeOwnership)
    {
        _values = takeOwnership
            ? values
            : new Dictionary<string, AttributeValue?>(values, StringComparer.Ordinal);
    }

    public static DocumentMetadata From(IEnumerable<KeyValuePair<string, AttributeValue?>>? values)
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

    public IEnumerable<AttributeValue?> Values
    {
        get
        {
            var copy = new AttributeValue?[_values.Count];
            _values.Values.CopyTo(copy, 0);
            return Array.AsReadOnly(copy);
        }
    }

    public AttributeValue? this[string key] => Get(key);

    public bool ContainsKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.ContainsKey(key);
    }

    public bool TryGetValue(string key, out AttributeValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.TryGetValue(key, out value);
    }

    public AttributeValue? Get(string key)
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

    public DocumentMetadata Set(string key, AttributeValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var existing) && AttributeValue.AreEqual(existing, value))
        {
            return this;
        }

        var copy = new Dictionary<string, AttributeValue?>(_values, StringComparer.Ordinal)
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

        var copy = new Dictionary<string, AttributeValue?>(_values, StringComparer.Ordinal);
        copy.Remove(key);
        return copy.Count == 0 ? Empty : new DocumentMetadata(copy, takeOwnership: true);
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
                !AttributeValue.AreEqual(pair.Value, otherValue))
            {
                return false;
            }
        }

        return true;
    }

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

    public IEnumerator<KeyValuePair<string, AttributeValue?>> GetEnumerator()
    {
        foreach (var pair in _values)
        {
            yield return new KeyValuePair<string, AttributeValue?>(pair.Key, pair.Value);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() => $"{nameof(DocumentMetadata)}({Count})";

    private static Dictionary<string, AttributeValue?> BuildDictionary(
        IEnumerable<KeyValuePair<string, AttributeValue?>>? values)
    {
        var result = new Dictionary<string, AttributeValue?>(StringComparer.Ordinal);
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
