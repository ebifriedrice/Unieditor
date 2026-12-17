using System.Collections.ObjectModel;

namespace Unieditor.Core.Documents;

/// <summary>
/// Kind of a typed attribute value used for document attributes, inline run attributes and
/// document metadata. The kinds mirror the small value union so text, booleans, integer and
/// floating-point numbers, lists and nested objects keep their identity in the AST.
/// </summary>
public enum AttributeValueKind
{
    Text,
    Boolean,
    Integer,
    FloatingPoint,
    List,
    Object,
}

/// <summary>
/// An immutable typed value used for document attributes, inline run attributes and document
/// metadata. A value is either text, a boolean, a 64-bit integer, a double-precision floating
/// point number, an ordered list of nullable values, or an object mapping string keys to
/// nullable values. Instances are immutable, safe to share across document snapshots and
/// implement deep value equality and hashing.
/// </summary>
public abstract record AttributeValue
{
    private static readonly IReadOnlyList<AttributeValue?> EmptyItems =
        Array.AsReadOnly(Array.Empty<AttributeValue?>());

    private static readonly IReadOnlyDictionary<string, AttributeValue?> EmptyMembers =
        new ReadOnlyDictionary<string, AttributeValue?>(new Dictionary<string, AttributeValue?>(StringComparer.Ordinal));

    public abstract AttributeValueKind Kind { get; }

    public bool IsText => Kind == AttributeValueKind.Text;

    public bool IsBoolean => Kind == AttributeValueKind.Boolean;

    public bool IsInteger => Kind == AttributeValueKind.Integer;

    public bool IsFloatingPoint => Kind == AttributeValueKind.FloatingPoint;

    public bool IsList => Kind == AttributeValueKind.List;

    public bool IsObject => Kind == AttributeValueKind.Object;

    public static AttributeValue Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new TextValue(text);
    }

    public static AttributeValue Boolean(bool value) => new BooleanValue(value);

    public static AttributeValue Integer(long value) => new IntegerValue(value);

    public static AttributeValue Number(double value) => new FloatingPointValue(value);

    public static AttributeValue List(params AttributeValue?[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new ListValue(items);
    }

    public static AttributeValue List(IEnumerable<AttributeValue?> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new ListValue(items);
    }

    public static AttributeValue Object(params (string Key, AttributeValue? Value)[] members)
    {
        ArgumentNullException.ThrowIfNull(members);
        var entries = new KeyValuePair<string, AttributeValue?>[members.Length];
        for (var i = 0; i < members.Length; i++)
        {
            entries[i] = new KeyValuePair<string, AttributeValue?>(members[i].Key, members[i].Value);
        }

        return new ObjectValue(entries);
    }

    public static AttributeValue Object(IEnumerable<KeyValuePair<string, AttributeValue?>> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        return new ObjectValue(members);
    }

    /// <summary>
    /// Converts a CLR primitive or an already typed <see cref="AttributeValue"/> into a value.
    /// Returns null for null input. Used to build attribute maps without constructing the value
    /// tree by hand.
    /// </summary>
    public static AttributeValue? From(object? value)
    {
        return value switch
        {
            null => null,
            AttributeValue attributeValue => attributeValue,
            string text => Text(text),
            bool boolean => Boolean(boolean),
            int number => Integer(number),
            long number => Integer(number),
            short number => Integer(number),
            byte number => Integer(number),
            sbyte number => Integer(number),
            ushort number => Integer(number),
            uint number => Integer(number),
            double number => Number(number),
            float number => Number(number),
            decimal number => Number((double)number),
            IEnumerable<AttributeValue?> items => List(items),
            IEnumerable<KeyValuePair<string, AttributeValue?>> members => Object(members),
            _ => throw new ArgumentException(
                $"Unsupported attribute value type '{value.GetType().Name}'.",
                nameof(value)),
        };
    }

    public static implicit operator AttributeValue(string? value) => value is null ? null! : Text(value);

    public static implicit operator AttributeValue(bool value) => Boolean(value);

    public static implicit operator AttributeValue(int value) => Integer(value);

    public static implicit operator AttributeValue(long value) => Integer(value);

    public static implicit operator AttributeValue(float value) => Number(value);

    public static implicit operator AttributeValue(double value) => Number(value);

    public virtual IReadOnlyList<AttributeValue?> Items => EmptyItems;

    public virtual IReadOnlyDictionary<string, AttributeValue?> Members => EmptyMembers;

    public int Count => Kind switch
    {
        AttributeValueKind.List => Items.Count,
        AttributeValueKind.Object => Members.Count,
        _ => 0,
    };

    /// <summary>
    /// Returns the member with <paramref name="key"/> for an object value, or null when the
    /// value is not an object or the key is missing.
    /// </summary>
    public AttributeValue? this[string key]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(key);
            return Members.TryGetValue(key, out var value) ? value : null;
        }
    }

    /// <summary>
    /// Returns the item at <paramref name="index"/> for a list value, or null when the value
    /// is not a list or the index is out of range.
    /// </summary>
    public AttributeValue? this[int index]
    {
        get
        {
            var items = Items;
            if (index < 0 || index >= items.Count)
            {
                return null;
            }

            return items[index];
        }
    }

    public string? AsText()
    {
        return this is TextValue text ? text.Value : null;
    }

    public bool TryGetBool(out bool value)
    {
        if (this is BooleanValue boolean)
        {
            value = boolean.Value;
            return true;
        }

        value = false;
        return false;
    }

    public bool TryGetInt(out int value)
    {
        switch (this)
        {
            case IntegerValue integer when integer.Value is >= int.MinValue and <= int.MaxValue:
                value = (int)integer.Value;
                return true;
            case FloatingPointValue number when
                double.IsFinite(number.Value) &&
                Math.Floor(number.Value) == number.Value &&
                number.Value is >= int.MinValue and <= int.MaxValue:
                value = (int)number.Value;
                return true;
            default:
                value = 0;
                return false;
        }
    }

    public bool TryGetLong(out long value)
    {
        switch (this)
        {
            case IntegerValue integer:
                value = integer.Value;
                return true;
            case FloatingPointValue number when
                double.IsFinite(number.Value) &&
                Math.Floor(number.Value) == number.Value &&
                number.Value >= long.MinValue &&
                number.Value <= long.MaxValue:
                value = (long)number.Value;
                return true;
            default:
                value = 0;
                return false;
        }
    }

    public bool TryGetDouble(out double value)
    {
        switch (this)
        {
            case FloatingPointValue number:
                value = number.Value;
                return true;
            case IntegerValue integer:
                value = integer.Value;
                return true;
            default:
                value = 0d;
                return false;
        }
    }

    public bool TryGetValue<T>(out T value)
    {
        if (typeof(T) == typeof(string))
        {
            if (this is TextValue text)
            {
                value = (T)(object)text.Value;
                return true;
            }
        }
        else if (typeof(T) == typeof(bool))
        {
            if (TryGetBool(out var boolean))
            {
                value = (T)(object)boolean;
                return true;
            }
        }
        else if (typeof(T) == typeof(int))
        {
            if (TryGetInt(out var integer))
            {
                value = (T)(object)integer;
                return true;
            }
        }
        else if (typeof(T) == typeof(long))
        {
            if (TryGetLong(out var longValue))
            {
                value = (T)(object)longValue;
                return true;
            }
        }
        else if (typeof(T) == typeof(double))
        {
            if (TryGetDouble(out var doubleValue))
            {
                value = (T)(object)doubleValue;
                return true;
            }
        }
        else if (typeof(T) == typeof(float))
        {
            if (TryGetDouble(out var doubleValue))
            {
                value = (T)(object)(float)doubleValue;
                return true;
            }
        }
        else if (typeof(T) == typeof(decimal))
        {
            if (TryGetDouble(out var doubleValue) && double.IsFinite(doubleValue))
            {
                value = (T)(object)(decimal)doubleValue;
                return true;
            }
        }
        else if (typeof(T) == typeof(AttributeValue))
        {
            value = (T)(object)this;
            return true;
        }

        value = default!;
        return false;
    }

    public T GetValue<T>()
    {
        if (TryGetValue<T>(out var value))
        {
            return value;
        }

        throw new InvalidOperationException(
            $"Value of kind '{Kind}' cannot be converted to '{typeof(T).Name}'.");
    }

    public static bool AreEqual(AttributeValue? left, AttributeValue? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        return left.Equals(right);
    }

    public sealed record TextValue : AttributeValue
    {
        private string _value;

        public TextValue(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            _value = value;
        }

        public string Value
        {
            get => _value;
            init
            {
                ArgumentNullException.ThrowIfNull(value);
                _value = value;
            }
        }

        public override AttributeValueKind Kind => AttributeValueKind.Text;
    }

    public sealed record BooleanValue : AttributeValue
    {
        public BooleanValue(bool value)
        {
            Value = value;
        }

        public bool Value { get; init; }

        public override AttributeValueKind Kind => AttributeValueKind.Boolean;
    }

    public sealed record IntegerValue : AttributeValue
    {
        public IntegerValue(long value)
        {
            Value = value;
        }

        public long Value { get; init; }

        public override AttributeValueKind Kind => AttributeValueKind.Integer;
    }

    public sealed record FloatingPointValue : AttributeValue
    {
        public FloatingPointValue(double value)
        {
            Value = value;
        }

        public double Value { get; init; }

        public override AttributeValueKind Kind => AttributeValueKind.FloatingPoint;
    }

    public sealed record ListValue : AttributeValue
    {
        private readonly ReadOnlyCollection<AttributeValue?> _items;

        public ListValue(IEnumerable<AttributeValue?> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            var copy = new List<AttributeValue?>();
            foreach (var item in items)
            {
                copy.Add(item);
            }

            _items = Array.AsReadOnly(copy.ToArray());
        }

        public override AttributeValueKind Kind => AttributeValueKind.List;

        public override IReadOnlyList<AttributeValue?> Items => _items;

        public bool Equals(ListValue? other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (other is null || _items.Count != other._items.Count)
            {
                return false;
            }

            for (var i = 0; i < _items.Count; i++)
            {
                if (!AreEqual(_items[i], other._items[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add((int)Kind);
            foreach (var item in _items)
            {
                hash.Add(item);
            }

            return hash.ToHashCode();
        }
    }

    public sealed record ObjectValue : AttributeValue
    {
        private static readonly IReadOnlyDictionary<string, AttributeValue?> EmptyObjectMembers =
            new ReadOnlyDictionary<string, AttributeValue?>(new Dictionary<string, AttributeValue?>(StringComparer.Ordinal));

        private readonly IReadOnlyDictionary<string, AttributeValue?> _members;

        public ObjectValue(IEnumerable<KeyValuePair<string, AttributeValue?>> members)
        {
            ArgumentNullException.ThrowIfNull(members);
            var copy = new Dictionary<string, AttributeValue?>(StringComparer.Ordinal);
            foreach (var pair in members)
            {
                if (pair.Key is null)
                {
                    throw new ArgumentException("Object member names cannot be null.", nameof(members));
                }

                if (!copy.TryAdd(pair.Key, pair.Value))
                {
                    throw new ArgumentException(
                        $"Object member '{pair.Key}' is specified more than once.",
                        nameof(members));
                }
            }

            _members = copy.Count == 0
                ? EmptyObjectMembers
                : new ReadOnlyDictionary<string, AttributeValue?>(copy);
        }

        public override AttributeValueKind Kind => AttributeValueKind.Object;

        public override IReadOnlyDictionary<string, AttributeValue?> Members => _members;

        public bool Equals(ObjectValue? other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (other is null || _members.Count != other._members.Count)
            {
                return false;
            }

            foreach (var pair in _members)
            {
                if (!other._members.TryGetValue(pair.Key, out var otherValue) ||
                    !AreEqual(pair.Value, otherValue))
                {
                    return false;
                }
            }

            return true;
        }

        public override int GetHashCode()
        {
            var keys = new List<string>(_members.Keys);
            keys.Sort(StringComparer.Ordinal);
            var hash = new HashCode();
            hash.Add((int)Kind);
            foreach (var key in keys)
            {
                hash.Add(key, StringComparer.Ordinal);
                hash.Add(_members[key]);
            }

            return hash.ToHashCode();
        }
    }
}
