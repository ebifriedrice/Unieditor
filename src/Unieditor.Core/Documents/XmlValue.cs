using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace Unieditor.Core.Documents;

/// <summary>
/// Kind of a typed XML attribute value. XML attributes themselves are textual; the document
/// model keeps a small typed value union so booleans, integer and floating-point numbers,
/// lists and nested objects keep their identity across serialization without depending on a
/// JSON runtime.
/// </summary>
public enum XmlValueKind
{
    Text,
    Boolean,
    Integer,
    FloatingPoint,
    List,
    Object,
}

/// <summary>
/// An immutable typed value used for document attributes, inline run attributes and extension
/// fields. Values are either text, a boolean, a 64-bit integer, a double-precision floating
/// point number, a list of values (null items allowed) or an object mapping string keys to
/// nullable values. The lexical form is deterministic and self-contained; instances are
/// immutable and safe to share across document snapshots.
/// </summary>
public sealed class XmlValue : IEquatable<XmlValue>
{
    private static readonly ReadOnlyDictionary<string, XmlValue?> EmptyMembers =
        new(new Dictionary<string, XmlValue?>(StringComparer.Ordinal));

    private static readonly ReadOnlyCollection<XmlValue?> EmptyItems =
        new(Array.Empty<XmlValue?>());

    private readonly string? _text;
    private readonly bool _boolean;
    private readonly long _integer;
    private readonly double _number;
    private readonly ReadOnlyCollection<XmlValue?>? _items;
    private readonly ReadOnlyDictionary<string, XmlValue?>? _members;

    private XmlValue(string text)
    {
        Kind = XmlValueKind.Text;
        _text = text;
    }

    private XmlValue(bool value)
    {
        Kind = XmlValueKind.Boolean;
        _boolean = value;
    }

    private XmlValue(long value)
    {
        Kind = XmlValueKind.Integer;
        _integer = value;
    }

    private XmlValue(double value)
    {
        Kind = XmlValueKind.FloatingPoint;
        _number = value;
    }

    private XmlValue(IEnumerable<XmlValue?> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Kind = XmlValueKind.List;
        var copy = new List<XmlValue?>();
        foreach (var item in items)
        {
            copy.Add(item);
        }

        _items = copy.Count == 0 ? EmptyItems : new ReadOnlyCollection<XmlValue?>(copy.ToArray());
    }

    private XmlValue(IEnumerable<KeyValuePair<string, XmlValue?>> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        Kind = XmlValueKind.Object;
        var copy = new Dictionary<string, XmlValue?>(StringComparer.Ordinal);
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
            ? EmptyMembers
            : new ReadOnlyDictionary<string, XmlValue?>(copy);
    }

    public XmlValueKind Kind { get; }

    public bool IsText => Kind == XmlValueKind.Text;

    public bool IsBoolean => Kind == XmlValueKind.Boolean;

    public bool IsInteger => Kind == XmlValueKind.Integer;

    public bool IsFloatingPoint => Kind == XmlValueKind.FloatingPoint;

    public bool IsList => Kind == XmlValueKind.List;

    public bool IsObject => Kind == XmlValueKind.Object;

    public static XmlValue Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new XmlValue(text);
    }

    public static XmlValue Boolean(bool value) => new(value);

    public static XmlValue Integer(long value) => new(value);

    public static XmlValue Number(double value) => new(value);

    public static XmlValue List(params XmlValue?[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new XmlValue(items);
    }

    public static XmlValue List(IEnumerable<XmlValue?> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new XmlValue(items);
    }

    public static XmlValue Object(params (string Key, XmlValue? Value)[] members)
    {
        ArgumentNullException.ThrowIfNull(members);
        var entries = new KeyValuePair<string, XmlValue?>[members.Length];
        for (var i = 0; i < members.Length; i++)
        {
            entries[i] = new KeyValuePair<string, XmlValue?>(members[i].Key, members[i].Value);
        }

        return new XmlValue(entries);
    }

    public static XmlValue Object(IEnumerable<KeyValuePair<string, XmlValue?>> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        return new XmlValue(members);
    }

    /// <summary>
    /// Converts a CLR primitive or an already typed <see cref="XmlValue"/> into a value.
    /// Returns null for null input. Used by tests and sample builders to build attribute maps
    /// without constructing the value tree by hand.
    /// </summary>
    public static XmlValue? From(object? value)
    {
        return value switch
        {
            null => null,
            XmlValue xmlValue => xmlValue,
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
            IEnumerable<XmlValue?> items => List(items),
            IEnumerable<KeyValuePair<string, XmlValue?>> members => Object(members),
            _ => throw new ArgumentException(
                $"Unsupported attribute value type '{value.GetType().Name}'.",
                nameof(value)),
        };
    }

    public static implicit operator XmlValue(string? value) => value is null ? null! : Text(value);

    public static implicit operator XmlValue(bool value) => Boolean(value);

    public static implicit operator XmlValue(int value) => Integer(value);

    public static implicit operator XmlValue(long value) => Integer(value);

    public static implicit operator XmlValue(float value) => Number(value);

    public static implicit operator XmlValue(double value) => Number(value);

    public IReadOnlyList<XmlValue?> Items => _items ?? EmptyItems;

    public IReadOnlyDictionary<string, XmlValue?> Members => _members ?? EmptyMembers;

    public int Count => Kind switch
    {
        XmlValueKind.List => _items!.Count,
        XmlValueKind.Object => _members!.Count,
        _ => 0,
    };

    /// <summary>
    /// Returns the member with <paramref name="key"/> for an object value, or null when the
    /// value is not an object or the key is missing.
    /// </summary>
    public XmlValue? this[string key]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(key);
            return _members is not null && _members.TryGetValue(key, out var value) ? value : null;
        }
    }

    /// <summary>
    /// Returns the item at <paramref name="index"/> for a list value, or null when the value
    /// is not a list or the index is out of range.
    /// </summary>
    public XmlValue? this[int index]
    {
        get
        {
            if (_items is null || index < 0 || index >= _items.Count)
            {
                return null;
            }

            return _items[index];
        }
    }

    public string? AsText()
    {
        return Kind == XmlValueKind.Text ? _text : null;
    }

    public bool TryGetBool(out bool value)
    {
        if (Kind == XmlValueKind.Boolean)
        {
            value = _boolean;
            return true;
        }

        value = false;
        return false;
    }

    public bool TryGetInt(out int value)
    {
        if (Kind == XmlValueKind.Integer)
        {
            if (_integer is >= int.MinValue and <= int.MaxValue)
            {
                value = (int)_integer;
                return true;
            }
        }
        else if (Kind == XmlValueKind.FloatingPoint &&
            double.IsFinite(_number) &&
            Math.Floor(_number) == _number &&
            _number is >= int.MinValue and <= int.MaxValue)
        {
            value = (int)_number;
            return true;
        }

        value = 0;
        return false;
    }

    public bool TryGetLong(out long value)
    {
        if (Kind == XmlValueKind.Integer)
        {
            value = _integer;
            return true;
        }

        if (Kind == XmlValueKind.FloatingPoint &&
            double.IsFinite(_number) &&
            Math.Floor(_number) == _number &&
            _number >= long.MinValue &&
            _number <= long.MaxValue)
        {
            value = (long)_number;
            return true;
        }

        value = 0;
        return false;
    }

    public bool TryGetDouble(out double value)
    {
        if (Kind == XmlValueKind.FloatingPoint)
        {
            value = _number;
            return true;
        }

        if (Kind == XmlValueKind.Integer)
        {
            value = _integer;
            return true;
        }

        value = 0d;
        return false;
    }

    public bool TryGetValue<T>(out T value)
    {
        if (typeof(T) == typeof(string))
        {
            if (TryGetStringValue(out var text))
            {
                value = (T)(object)text;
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
        else if (typeof(T) == typeof(XmlValue))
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

    private bool TryGetStringValue(out string value)
    {
        if (Kind == XmlValueKind.Text)
        {
            value = _text!;
            return true;
        }

        value = string.Empty;
        return false;
    }

    /// <summary>
    /// Parses the typed lexical form used for XML attribute values. An empty string yields a
    /// text value; <c>null</c> returns null; booleans, integers, floating point numbers,
    /// lists, objects and double-quoted strings are recognized. Any other text is returned
    /// verbatim.
    /// </summary>
    public static XmlValue? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
        {
            return Text(string.Empty);
        }

        if (text == "null")
        {
            return null;
        }

        if (text == "true")
        {
            return Boolean(true);
        }

        if (text == "false")
        {
            return Boolean(false);
        }

        if (LooksLikeInteger(text))
        {
            return ParseInteger(text);
        }

        if (LooksLikeNumber(text))
        {
            return ParseNumber(text);
        }

        if (text[0] is '[' or '{' or '"')
        {
            var parser = new ValueParser(text);
            var value = parser.ParseValue();
            parser.EnsureEnd();
            return value;
        }

        return Text(text);
    }

    /// <summary>
    /// Formats a nullable value in the typed lexical form; null is rendered as <c>null</c>.
    /// </summary>
    public static string Format(XmlValue? value)
    {
        return value is null ? "null" : value.ToXmlString();
    }

    /// <summary>
    /// Returns the deterministic typed lexical form of this value. Text is emitted bare when
    /// unambiguous and quoted with backslash escapes otherwise, so parsing the result always
    /// restores the same kind and payload.
    /// </summary>
    public string ToXmlString()
    {
        return Kind switch
        {
            XmlValueKind.Text => FormatText(_text!, nested: false),
            XmlValueKind.Boolean => _boolean ? "true" : "false",
            XmlValueKind.Integer => _integer.ToString(CultureInfo.InvariantCulture),
            XmlValueKind.FloatingPoint => FormatNumber(_number),
            XmlValueKind.List => FormatList(),
            XmlValueKind.Object => FormatObject(),
            _ => throw new InvalidOperationException($"Unknown xml value kind '{Kind}'."),
        };
    }

    public override string ToString() => ToXmlString();

    public bool Equals(XmlValue? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || Kind != other.Kind)
        {
            return false;
        }

        switch (Kind)
        {
            case XmlValueKind.Text:
                return string.Equals(_text, other._text, StringComparison.Ordinal);
            case XmlValueKind.Boolean:
                return _boolean == other._boolean;
            case XmlValueKind.Integer:
                return _integer == other._integer;
            case XmlValueKind.FloatingPoint:
                return _number.Equals(other._number);
            case XmlValueKind.List:
            {
                var left = _items!;
                var right = other._items!;
                if (left.Count != right.Count)
                {
                    return false;
                }

                for (var i = 0; i < left.Count; i++)
                {
                    if (!AreEqual(left[i], right[i]))
                    {
                        return false;
                    }
                }

                return true;
            }

            case XmlValueKind.Object:
            {
                var left = _members!;
                var right = other._members!;
                if (left.Count != right.Count)
                {
                    return false;
                }

                foreach (var pair in left)
                {
                    if (!right.TryGetValue(pair.Key, out var rightValue) ||
                        !AreEqual(pair.Value, rightValue))
                    {
                        return false;
                    }
                }

                return true;
            }

            default:
                return false;
        }
    }

    public override bool Equals(object? obj) => Equals(obj as XmlValue);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add((int)Kind);
        switch (Kind)
        {
            case XmlValueKind.Text:
                hash.Add(_text!, StringComparer.Ordinal);
                break;
            case XmlValueKind.Boolean:
                hash.Add(_boolean);
                break;
            case XmlValueKind.Integer:
                hash.Add(_integer);
                break;
            case XmlValueKind.FloatingPoint:
                hash.Add(_number == 0d ? 0d.GetHashCode() : _number.GetHashCode());
                break;
            case XmlValueKind.List:
                foreach (var item in _items!)
                {
                    hash.Add(GetNullableHashCode(item));
                }

                break;
            case XmlValueKind.Object:
            {
                var keys = new List<string>(_members!.Keys);
                keys.Sort(StringComparer.Ordinal);
                foreach (var key in keys)
                {
                    hash.Add(key, StringComparer.Ordinal);
                    hash.Add(GetNullableHashCode(_members[key]));
                }

                break;
            }
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(XmlValue? left, XmlValue? right)
    {
        return ReferenceEquals(left, right) || (left is not null && left.Equals(right));
    }

    public static bool operator !=(XmlValue? left, XmlValue? right) => !(left == right);

    public static bool AreEqual(XmlValue? left, XmlValue? right)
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

    private static int GetNullableHashCode(XmlValue? value) => value?.GetHashCode() ?? 0;

    private string FormatList()
    {
        var items = _items!;
        if (items.Count == 0)
        {
            return "[]";
        }

        var builder = new StringBuilder();
        builder.Append('[');
        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(", ");
            }

            AppendNested(builder, items[i]);
        }

        builder.Append(']');
        return builder.ToString();
    }

    private string FormatObject()
    {
        var members = _members!;
        if (members.Count == 0)
        {
            return "{}";
        }

        var keys = new List<string>(members.Keys);
        keys.Sort(StringComparer.Ordinal);
        var builder = new StringBuilder();
        builder.Append('{');
        for (var i = 0; i < keys.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(", ");
            }

            builder.Append(FormatKey(keys[i]));
            builder.Append(": ");
            AppendNested(builder, members[keys[i]]);
        }

        builder.Append('}');
        return builder.ToString();
    }

    private static void AppendNested(StringBuilder builder, XmlValue? value)
    {
        if (value is null)
        {
            builder.Append("null");
            return;
        }

        switch (value.Kind)
        {
            case XmlValueKind.Text:
                builder.Append(FormatText(value._text!, nested: true));
                break;
            case XmlValueKind.Boolean:
                builder.Append(value._boolean ? "true" : "false");
                break;
            case XmlValueKind.Integer:
                builder.Append(value._integer.ToString(CultureInfo.InvariantCulture));
                break;
            case XmlValueKind.FloatingPoint:
                builder.Append(FormatNumber(value._number));
                break;
            case XmlValueKind.List:
                builder.Append(value.FormatList());
                break;
            case XmlValueKind.Object:
                builder.Append(value.FormatObject());
                break;
        }
    }

    private static string FormatKey(string key)
    {
        return FormatText(key, nested: true, forKey: true);
    }

    private static string FormatText(string value, bool nested, bool forKey = false)
    {
        if (!NeedsQuoting(value, nested, forKey))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            switch (ch)
            {
                case '"':
                    builder.Append("\\\"");
                    continue;
                case '\\':
                    builder.Append("\\\\");
                    continue;
                case '\n':
                    builder.Append("\\n");
                    continue;
                case '\r':
                    builder.Append("\\r");
                    continue;
                case '\t':
                    builder.Append("\\t");
                    continue;
            }

            if (char.IsHighSurrogate(ch))
            {
                if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    builder.Append(ch);
                    builder.Append(value[++i]);
                }
                else
                {
                    AppendUnicodeEscape(builder, ch);
                }

                continue;
            }

            if (char.IsLowSurrogate(ch) || !IsValidXmlChar(ch))
            {
                AppendUnicodeEscape(builder, ch);
                continue;
            }

            builder.Append(ch);
        }

        builder.Append('"');
        return builder.ToString();
    }

    private static void AppendUnicodeEscape(StringBuilder builder, char ch)
    {
        builder.Append("\\u");
        builder.Append(((int)ch).ToString("X4", CultureInfo.InvariantCulture));
    }

    private static bool NeedsQuoting(string value, bool nested, bool forKey)
    {
        if (nested)
        {
            return !IsSafeBareToken(value, forKey);
        }

        if (value.Length == 0)
        {
            return false;
        }

        var first = value[0];
        if (first is '[' or '{' or '"')
        {
            return true;
        }

        if (value is "null" or "true" or "false")
        {
            return true;
        }

        if (LooksLikeInteger(value) || LooksLikeNumber(value))
        {
            return true;
        }

        return ContainsXmlInvalidText(value);
    }

    private static bool IsSafeBareToken(string value, bool forKey)
    {
        if (value.Length == 0)
        {
            return false;
        }

        if (value is "null" or "true" or "false" ||
            LooksLikeInteger(value) ||
            LooksLikeNumber(value))
        {
            return false;
        }

        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (char.IsWhiteSpace(ch) ||
                ch is ',' or '[' or ']' or '{' or '}' or '"' or '\\' ||
                (forKey && ch == ':'))
            {
                return false;
            }

            if (char.IsHighSurrogate(ch))
            {
                if (i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1]))
                {
                    return false;
                }

                i++;
                continue;
            }

            if (char.IsLowSurrogate(ch) || !IsValidXmlChar(ch))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsXmlInvalidText(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (char.IsHighSurrogate(ch))
            {
                if (i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1]))
                {
                    return true;
                }

                i++;
                continue;
            }

            if (char.IsLowSurrogate(ch) || !IsValidXmlChar(ch))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsValidXmlChar(char ch)
    {
        return ch is '\t' or '\n' or '\r' or (>= '\u0020' and <= '\uD7FF') or (>= '\uE000' and <= '\uFFFD');
    }

    internal static bool IsValidXmlCodePoint(int codePoint)
    {
        return codePoint is 0x9 or 0xA or 0xD or (>= 0x20 and <= 0xD7FF) or (>= 0xE000 and <= 0xFFFD) or (>= 0x10000 and <= 0x10FFFF);
    }

    private static string FormatNumber(double value)
    {
        if (double.IsNaN(value))
        {
            return "NaN";
        }

        if (double.IsPositiveInfinity(value))
        {
            return "Infinity";
        }

        if (double.IsNegativeInfinity(value))
        {
            return "-Infinity";
        }

        var text = value.ToString("R", CultureInfo.InvariantCulture);
        if (text.IndexOf('.') < 0 &&
            text.IndexOf('E') < 0 &&
            text.IndexOf('e') < 0)
        {
            text += ".0";
        }

        return text;
    }

    private static bool LooksLikeInteger(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        var start = text[0] is '+' or '-' ? 1 : 0;
        if (start >= text.Length)
        {
            return false;
        }

        for (var i = start; i < text.Length; i++)
        {
            if (text[i] is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    private static bool LooksLikeNumber(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        if (text is "NaN" or "Infinity" or "+Infinity" or "-Infinity")
        {
            return true;
        }

        if (text.IndexOf('.') < 0 && text.IndexOf('E') < 0 && text.IndexOf('e') < 0)
        {
            return false;
        }

        if (text[0] is not ('+' or '-' or '.' or (>= '0' and <= '9')))
        {
            return false;
        }

        var sawDigit = false;
        foreach (var ch in text)
        {
            if (ch is >= '0' and <= '9')
            {
                sawDigit = true;
            }
            else if (ch is not ('+' or '-' or '.' or 'e' or 'E'))
            {
                return false;
            }
        }

        return sawDigit;
    }

    private static XmlValue ParseInteger(string text)
    {
        if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
        {
            throw new FormatException($"Integer literal '{text}' is outside the 64-bit range.");
        }

        return Integer(value);
    }

    private static XmlValue ParseNumber(string text)
    {
        switch (text)
        {
            case "NaN":
                return Number(double.NaN);
            case "Infinity":
            case "+Infinity":
                return Number(double.PositiveInfinity);
            case "-Infinity":
                return Number(double.NegativeInfinity);
        }

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            throw new FormatException($"Number literal '{text}' is not valid.");
        }

        return Number(value);
    }

    private sealed class ValueParser
    {
        private readonly string _text;
        private int _position;

        public ValueParser(string text)
        {
            _text = text;
        }

        public XmlValue? ParseValue()
        {
            SkipWhitespace();
            if (_position >= _text.Length)
            {
                throw new FormatException("Unexpected end of value.");
            }

            var ch = _text[_position];
            switch (ch)
            {
                case '[':
                    return ParseList();
                case '{':
                    return ParseObject();
                case '"':
                    return Text(ParseQuotedString());
                default:
                    return ParseBareToken();
            }
        }

        public void EnsureEnd()
        {
            SkipWhitespace();
            if (_position < _text.Length)
            {
                throw new FormatException(
                    $"Unexpected character '{_text[_position]}' at position {_position}.");
            }
        }

        private XmlValue ParseList()
        {
            _position++;
            var items = new List<XmlValue?>();
            SkipWhitespace();
            if (TryConsume(']'))
            {
                return List(items);
            }

            while (true)
            {
                items.Add(ParseValue());
                SkipWhitespace();
                if (TryConsume(','))
                {
                    SkipWhitespace();
                    if (_position < _text.Length && _text[_position] == ']')
                    {
                        throw new FormatException("Trailing comma in list value.");
                    }

                    continue;
                }

                if (TryConsume(']'))
                {
                    break;
                }

                throw new FormatException(
                    $"Expected ',' or ']' at position {_position} in list value.");
            }

            return List(items);
        }

        private XmlValue ParseObject()
        {
            _position++;
            var members = new List<KeyValuePair<string, XmlValue?>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            SkipWhitespace();
            if (TryConsume('}'))
            {
                return Object(members);
            }

            while (true)
            {
                SkipWhitespace();
                var key = ParseKey();
                SkipWhitespace();
                if (!TryConsume(':'))
                {
                    throw new FormatException(
                        $"Expected ':' after object key at position {_position}.");
                }

                var value = ParseValue();
                if (!seen.Add(key))
                {
                    throw new FormatException($"Duplicate object key '{key}'.");
                }

                members.Add(new KeyValuePair<string, XmlValue?>(key, value));
                SkipWhitespace();
                if (TryConsume(','))
                {
                    SkipWhitespace();
                    if (_position < _text.Length && _text[_position] == '}')
                    {
                        throw new FormatException("Trailing comma in object value.");
                    }

                    continue;
                }

                if (TryConsume('}'))
                {
                    break;
                }

                throw new FormatException(
                    $"Expected ',' or '}}' at position {_position} in object value.");
            }

            return Object(members);
        }

        private string ParseKey()
        {
            if (_position >= _text.Length)
            {
                throw new FormatException("Expected an object key.");
            }

            if (_text[_position] == '"')
            {
                return ParseQuotedString();
            }

            var start = _position;
            while (_position < _text.Length && _text[_position] != ':')
            {
                _position++;
            }

            var key = _text[start.._position].Trim();
            if (key.Length == 0)
            {
                throw new FormatException($"Expected an object key at position {start}.");
            }

            return key;
        }

        private XmlValue? ParseBareToken()
        {
            var start = _position;
            while (_position < _text.Length && _text[_position] is not (',' or ']' or '}'))
            {
                _position++;
            }

            var token = _text[start.._position].Trim();
            if (token.Length == 0)
            {
                throw new FormatException($"Expected a value at position {start}.");
            }

            foreach (var ch in token)
            {
                if (char.IsWhiteSpace(ch))
                {
                    throw new FormatException(
                        "Bare value tokens cannot contain whitespace; quote the string value.");
                }
            }

            if (token == "null")
            {
                return null;
            }

            if (token == "true")
            {
                return Boolean(true);
            }

            if (token == "false")
            {
                return Boolean(false);
            }

            if (LooksLikeInteger(token))
            {
                return ParseInteger(token);
            }

            if (LooksLikeNumber(token))
            {
                return ParseNumber(token);
            }

            return Text(token);
        }

        private string ParseQuotedString()
        {
            if (!TryConsume('"'))
            {
                throw new FormatException($"Expected '\"' at position {_position}.");
            }

            var builder = new StringBuilder();
            while (_position < _text.Length)
            {
                var ch = _text[_position++];
                if (ch == '"')
                {
                    return builder.ToString();
                }

                if (ch != '\\')
                {
                    builder.Append(ch);
                    continue;
                }

                if (_position >= _text.Length)
                {
                    throw new FormatException("Unterminated escape sequence in quoted string.");
                }

                var escape = _text[_position++];
                switch (escape)
                {
                    case '"':
                        builder.Append('"');
                        break;
                    case '\\':
                        builder.Append('\\');
                        break;
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 'r':
                        builder.Append('\r');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    case 'u':
                        if (_position + 4 > _text.Length ||
                            !int.TryParse(
                                _text.AsSpan(_position, 4),
                                NumberStyles.AllowHexSpecifier,
                                CultureInfo.InvariantCulture,
                                out var codeUnit) ||
                            codeUnit is < 0 or > 0xFFFF)
                        {
                            throw new FormatException("Invalid \\u escape in quoted string.");
                        }

                        builder.Append((char)codeUnit);
                        _position += 4;
                        break;
                    default:
                        throw new FormatException($"Unknown escape sequence '\\{escape}'.");
                }
            }

            throw new FormatException("Unterminated quoted string.");
        }

        private bool TryConsume(char expected)
        {
            if (_position < _text.Length && _text[_position] == expected)
            {
                _position++;
                return true;
            }

            return false;
        }

        private void SkipWhitespace()
        {
            while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
            {
                _position++;
            }
        }
    }
}
