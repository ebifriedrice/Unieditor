using System.Collections;
using System.Text.Json.Nodes;

namespace Unieditor.Core.Documents;

/// <summary>
/// An immutable map of attribute names to JSON values. Values are cloned on the way in and
/// on the way out so callers can never mutate shared state. Null entries are allowed in the
/// map because delta retain patches use them to express attribute removal; node attributes
/// and text insert attributes strip null entries at their boundaries.
/// </summary>
public sealed class Attributes : IEquatable<Attributes>, IEnumerable<KeyValuePair<string, JsonNode?>>
{
    private readonly Dictionary<string, JsonNode?> _values;

    public static Attributes Empty { get; } = new(new Dictionary<string, JsonNode?>(StringComparer.Ordinal), takeOwnership: true);

    public Attributes(IEnumerable<KeyValuePair<string, JsonNode?>>? values = null, bool includeNulls = false)
        : this(BuildDictionary(values, includeNulls), takeOwnership: true)
    {
    }

    private Attributes(Dictionary<string, JsonNode?> values, bool takeOwnership)
    {
        _values = takeOwnership ? values : new Dictionary<string, JsonNode?>(values, StringComparer.Ordinal);
    }

    public int Count => _values.Count;

    public bool IsEmpty => _values.Count == 0;

    public IEnumerable<string> Keys => _values.Keys;

    public bool ContainsKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.ContainsKey(key);
    }

    public static Attributes From(IEnumerable<KeyValuePair<string, JsonNode?>>? values, bool includeNulls = false)
    {
        var dictionary = BuildDictionary(values, includeNulls);
        return dictionary.Count == 0 ? Empty : new Attributes(dictionary, takeOwnership: true);
    }

    public static Attributes FromJsonObject(JsonObject? json, bool includeNulls = false)
    {
        if (json is null)
        {
            return Empty;
        }

        return From(json, includeNulls);
    }

    public static Attributes FromJson(JsonNode? json, bool includeNulls = false)
    {
        if (json is null)
        {
            return Empty;
        }

        if (json is not JsonObject obj)
        {
            throw new FormatException("Attributes JSON must be an object.");
        }

        return FromJsonObject(obj, includeNulls);
    }

    public bool TryGetValue(string key, out JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var stored))
        {
            value = Clone(stored);
            return true;
        }

        value = null;
        return false;
    }

    public JsonNode? Get(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _values.TryGetValue(key, out var value) ? Clone(value) : null;
    }

    public string? GetString(string key, string? defaultValue = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var node) && TryGetPrimitive(node, out string? value) && value is not null)
        {
            return value;
        }

        return defaultValue;
    }

    public bool GetBool(string key, bool defaultValue = false)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var node) && TryGetPrimitive(node, out bool value))
        {
            return value;
        }

        return defaultValue;
    }

    public int GetInt(string key, int defaultValue = 0)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var node))
        {
            if (TryGetPrimitive(node, out int value))
            {
                return value;
            }

            if (node is JsonValue jsonValue)
            {
                if (jsonValue.TryGetValue<long>(out var longValue) && longValue is >= int.MinValue and <= int.MaxValue)
                {
                    return (int)longValue;
                }

                if (jsonValue.TryGetValue<double>(out var doubleValue) &&
                    double.IsFinite(doubleValue) &&
                    Math.Floor(doubleValue) == doubleValue &&
                    doubleValue is >= int.MinValue and <= int.MaxValue)
                {
                    return (int)doubleValue;
                }
            }
        }

        return defaultValue;
    }

    /// <summary>
    /// Reads a 64-bit integer attribute. Values stored as JSON numbers are accepted when they
    /// fit in <see cref="long"/>; missing keys, non-numeric values and out-of-range numbers
    /// return <paramref name="defaultValue"/>.
    /// </summary>
    public long GetLong(string key, long defaultValue = 0)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_values.TryGetValue(key, out var node))
        {
            return defaultValue;
        }

        if (node is JsonValue jsonValue)
        {
            if (jsonValue.TryGetValue<long>(out var longValue))
            {
                return longValue;
            }

            if (jsonValue.TryGetValue<int>(out var intValue))
            {
                return intValue;
            }

            if (jsonValue.TryGetValue<double>(out var doubleValue) &&
                double.IsFinite(doubleValue) &&
                Math.Floor(doubleValue) == doubleValue &&
                doubleValue >= long.MinValue &&
                doubleValue <= long.MaxValue)
            {
                return (long)doubleValue;
            }
        }

        return defaultValue;
    }

    public Attributes Set(string key, JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var existing) && JsonNodeEquals(existing, value))
        {
            return this;
        }

        var copy = new Dictionary<string, JsonNode?>(_values, StringComparer.Ordinal);
        copy[key] = Clone(value);
        return new Attributes(copy, takeOwnership: true);
    }

    public Attributes Remove(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_values.ContainsKey(key))
        {
            return this;
        }

        var copy = new Dictionary<string, JsonNode?>(_values, StringComparer.Ordinal);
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

        var copy = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var pair in _values)
        {
            if (pair.Value is not null)
            {
                copy[pair.Key] = Clone(pair.Value);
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

        var copy = new Dictionary<string, JsonNode?>(_values, StringComparer.Ordinal);
        foreach (var pair in newer._values)
        {
            copy[pair.Key] = Clone(pair.Value);
        }

        return new Attributes(copy, takeOwnership: true);
    }

    public JsonObject ToJsonObject(bool includeNulls = true)
    {
        var result = new JsonObject();
        foreach (var pair in _values)
        {
            if (pair.Value is null)
            {
                if (includeNulls)
                {
                    result[pair.Key] = null;
                }
            }
            else
            {
                result[pair.Key] = pair.Value.DeepClone();
            }
        }

        return result;
    }

    public string ToJsonString(bool indented = false)
    {
        return ToJsonObject().ToJsonString(new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = indented,
        });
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
                !JsonNodeEquals(pair.Value, otherValue))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as Attributes);

    public override int GetHashCode()
    {
        var keys = new List<string>(_values.Keys);
        keys.Sort(StringComparer.Ordinal);

        var hash = new HashCode();
        hash.Add(_values.Count);
        foreach (var key in keys)
        {
            hash.Add(key, StringComparer.Ordinal);
            hash.Add(JsonNodeHash.Compute(_values[key]));
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(Attributes? left, Attributes? right)
    {
        return ReferenceEquals(left, right) || (left is not null && left.Equals(right));
    }

    public static bool operator !=(Attributes? left, Attributes? right) => !(left == right);

    public IEnumerator<KeyValuePair<string, JsonNode?>> GetEnumerator()
    {
        foreach (var pair in _values)
        {
            yield return new KeyValuePair<string, JsonNode?>(pair.Key, Clone(pair.Value));
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() => ToJsonString();

    private static Dictionary<string, JsonNode?> BuildDictionary(
        IEnumerable<KeyValuePair<string, JsonNode?>>? values,
        bool includeNulls)
    {
        var result = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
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
                result[pair.Key] = Clone(pair.Value);
            }
        }

        return result;
    }

    private static bool TryGetPrimitive<T>(JsonNode? node, out T value)
    {
        if (node is JsonValue jsonValue && jsonValue.TryGetValue<T>(out var parsed))
        {
            value = parsed!;
            return true;
        }

        value = default!;
        return false;
    }

    private static JsonNode? Clone(JsonNode? node) => node?.DeepClone();

    internal static bool JsonNodeEquals(JsonNode? left, JsonNode? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        return JsonNode.DeepEquals(left, right);
    }
}

internal static class JsonNodeHash
{
    public static int Compute(JsonNode? node)
    {
        if (node is null)
        {
            return 0;
        }

        var hash = new HashCode();
        switch (node)
        {
            case JsonObject obj:
                hash.Add(1);
                var keys = new List<string>();
                foreach (var pair in obj)
                {
                    keys.Add(pair.Key);
                }

                keys.Sort(StringComparer.Ordinal);
                foreach (var key in keys)
                {
                    hash.Add(key, StringComparer.Ordinal);
                    hash.Add(Compute(obj[key]));
                }

                break;

            case JsonArray array:
                hash.Add(2);
                foreach (var item in array)
                {
                    hash.Add(Compute(item));
                }

                break;

            case JsonValue value:
                hash.Add(3);
                hash.Add(value.ToJsonString(), StringComparer.Ordinal);
                break;

            default:
                hash.Add(4);
                break;
        }

        return hash.ToHashCode();
    }
}
