using System.Collections;

namespace Unieditor.Core.Documents;

/// <summary>
/// An immutable map of attribute names to typed values. Values are immutable so shared
/// entries are safe across document snapshots. Null entries are allowed in the map because
/// delta retain patches use them to express attribute removal; node attributes and text
/// insert attributes strip null entries at their boundaries.
/// </summary>
public sealed record Attributes : IEnumerable<KeyValuePair<string, AttributeValue?>>
{
    private readonly Dictionary<string, AttributeValue?> _values;

    public static Attributes Empty { get; } = new(new Dictionary<string, AttributeValue?>(StringComparer.Ordinal), takeOwnership: true);

    public Attributes(IEnumerable<KeyValuePair<string, AttributeValue?>>? values = null, bool includeNulls = false)
        : this(BuildDictionary(values, includeNulls), takeOwnership: true)
    {
    }

    private Attributes(Dictionary<string, AttributeValue?> values, bool takeOwnership)
    {
        _values = takeOwnership ? values : new Dictionary<string, AttributeValue?>(values, StringComparer.Ordinal);
    }

    public int Count => _values.Count;

    public bool IsEmpty => _values.Count == 0;

    public IEnumerable<string> Keys => _values.Keys;

    public AttributeValue? this[string key] => Get(key);

    public bool ContainsKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.ContainsKey(key);
    }

    public static Attributes From(IEnumerable<KeyValuePair<string, AttributeValue?>>? values, bool includeNulls = false)
    {
        var dictionary = BuildDictionary(values, includeNulls);
        return dictionary.Count == 0 ? Empty : new Attributes(dictionary, takeOwnership: true);
    }

    public bool TryGetValue(string key, out AttributeValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var stored))
        {
            value = stored;
            return true;
        }

        value = null;
        return false;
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

    /// <summary>
    /// Reads a 64-bit integer attribute. Integer values are accepted when they fit in
    /// <see cref="long"/>; integral floating-point values are accepted as well. Missing keys,
    /// non-numeric values and out-of-range numbers return <paramref name="defaultValue"/>.
    /// </summary>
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

    public Attributes Set(string key, AttributeValue? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var existing) && AttributeValue.AreEqual(existing, value))
        {
            return this;
        }

        var copy = new Dictionary<string, AttributeValue?>(_values, StringComparer.Ordinal);
        copy[key] = value;
        return new Attributes(copy, takeOwnership: true);
    }

    public Attributes Remove(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_values.ContainsKey(key))
        {
            return this;
        }

        var copy = new Dictionary<string, AttributeValue?>(_values, StringComparer.Ordinal);
        copy.Remove(key);
        return copy.Count == 0 ? Empty : new Attributes(copy, takeOwnership: true);
    }

    public Attributes WithoutNulls()
    {
        var containsNull = false;
        foreach (var pair in _values)
        {
            if (pair.Value is null)
            {
                containsNull = true;
                break;
            }
        }

        if (!containsNull)
        {
            return this;
        }

        var copy = new Dictionary<string, AttributeValue?>(StringComparer.Ordinal);
        foreach (var pair in _values)
        {
            if (pair.Value is not null)
            {
                copy[pair.Key] = pair.Value;
            }
        }

        return copy.Count == 0 ? Empty : new Attributes(copy, takeOwnership: true);
    }

    /// <summary>
    /// Returns a new map where values from <paramref name="newer"/> override values from this
    /// map. Null values in <paramref name="newer"/> are kept so delta patches can express
    /// attribute removal with a later <see cref="WithoutNulls"/> or patch application.
    /// </summary>
    public Attributes Merge(Attributes? newer)
    {
        if (newer is null || newer.IsEmpty)
        {
            return this;
        }

        var copy = new Dictionary<string, AttributeValue?>(_values, StringComparer.Ordinal);
        foreach (var pair in newer._values)
        {
            copy[pair.Key] = pair.Value;
        }

        return new Attributes(copy, takeOwnership: true);
    }

    public bool Equals(Attributes? other)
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

    public static bool ValueEquals(AttributeValue? left, AttributeValue? right) => AttributeValue.AreEqual(left, right);

    public IEnumerator<KeyValuePair<string, AttributeValue?>> GetEnumerator()
    {
        foreach (var pair in _values)
        {
            yield return new KeyValuePair<string, AttributeValue?>(pair.Key, pair.Value);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() => $"{nameof(Attributes)}({Count})";

    private static Dictionary<string, AttributeValue?> BuildDictionary(
        IEnumerable<KeyValuePair<string, AttributeValue?>>? values,
        bool includeNulls)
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
                throw new ArgumentException("Attribute keys cannot be null.", nameof(values));
            }

            if (pair.Value is null)
            {
                if (includeNulls)
                {
                    result[pair.Key] = null;
                }
                else
                {
                    result.Remove(pair.Key);
                }
            }
            else
            {
                result[pair.Key] = pair.Value;
            }
        }

        return result;
    }
}
