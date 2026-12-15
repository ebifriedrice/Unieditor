using System.Collections.ObjectModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Unieditor.Core.Documents;

namespace Unieditor.Core.Text;

/// <summary>
/// An immutable sequence of Quill-style insert/retain/delete operations. The internal
/// representation is always normalised: zero-length operations are dropped and adjacent
/// operations of the same kind with equal attributes are merged. Offsets are UTF-16
/// code-unit counts, matching .NET strings and AppFlowy.
/// </summary>
public sealed class TextDelta : IEquatable<TextDelta>
{
    private readonly ReadOnlyCollection<TextOperation> _operations;
    private readonly int _insertedLength;

    public static TextDelta Empty { get; } = CreateNormalized(Array.Empty<TextOperation>());

    public TextDelta(params TextOperation[] operations)
        : this(Normalize(operations ?? throw new ArgumentNullException(nameof(operations))), normalized: true)
    {
    }

    private TextDelta(TextOperation[] normalizedOperations, bool normalized)
    {
        _operations = Array.AsReadOnly(normalizedOperations);
        var length = 0;
        foreach (var operation in normalizedOperations)
        {
            if (operation is TextInsert insert)
            {
                length += insert.Text.Length;
            }
        }

        _insertedLength = length;
    }

    public static TextDelta FromOperations(IEnumerable<TextOperation> operations)
    {
        ArgumentNullException.ThrowIfNull(operations);
        return new TextDelta(Normalize(operations), normalized: true);
    }

    public IReadOnlyList<TextOperation> Operations => _operations;

    /// <summary>
    /// Total length of all inserted text in this delta.
    /// </summary>
    public int Length => _insertedLength;

    public bool IsEmpty => _operations.Count == 0;

    public bool IsInsertOnly
    {
        get
        {
            foreach (var operation in _operations)
            {
                if (operation is not TextInsert)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public string PlainText
    {
        get
        {
            var builder = new StringBuilder(_insertedLength);
            foreach (var operation in _operations)
            {
                if (operation is TextInsert insert)
                {
                    builder.Append(insert.Text);
                }
            }

            return builder.ToString();
        }
    }

    /// <summary>
    /// Returns the inserted runs with null attributes represented as <see cref="Attributes.Empty"/>.
    /// Consecutive inserts with equal attributes are merged.
    /// </summary>
    public IReadOnlyList<TextRun> Runs
    {
        get
        {
            if (_operations.Count == 0)
            {
                return Array.Empty<TextRun>();
            }

            var runs = new List<TextRun>();
            var previousWasInsert = false;
            foreach (var operation in _operations)
            {
                if (operation is not TextInsert insert || insert.Text.Length == 0)
                {
                    previousWasInsert = false;
                    continue;
                }

                var attributes = insert.Attributes?.WithoutNulls() ?? Attributes.Empty;
                if (previousWasInsert &&
                    runs.Count > 0 &&
                    runs[^1].Attributes.Equals(attributes))
                {
                    var previous = runs[^1];
                    runs[^1] = new TextRun(previous.Text + insert.Text, previous.Attributes);
                }
                else
                {
                    runs.Add(new TextRun(insert.Text, attributes));
                }

                previousWasInsert = true;
            }

            return runs.Count == 0 ? Array.Empty<TextRun>() : Array.AsReadOnly(runs.ToArray());
        }
    }

    public static TextDelta FromPlainText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length == 0 ? Empty : new TextDelta(new TextInsert(text));
    }

    public static TextDelta FromJson(JsonNode? json)
    {
        if (json is null)
        {
            return Empty;
        }

        if (json is not JsonArray array)
        {
            throw new FormatException("Text delta JSON must be an array of operations.");
        }

        var operations = new List<TextOperation>(array.Count);
        for (var i = 0; i < array.Count; i++)
        {
            if (array[i] is not JsonObject operationObject)
            {
                throw new FormatException($"Text delta operation at index {i} must be an object.");
            }

            operations.Add(ParseOperation(operationObject, i));
        }

        return CreateNormalized(operations.ToArray());
    }

    public static TextDelta Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException("Text delta JSON is not valid JSON.", ex);
        }

        return FromJson(node);
    }

    public JsonArray ToJson()
    {
        var result = new JsonArray();
        foreach (var operation in _operations)
        {
            var operationObject = new JsonObject();
            switch (operation)
            {
                case TextInsert insert:
                    operationObject["insert"] = insert.Text;
                    if (insert.Attributes is { IsEmpty: false } insertAttributes)
                    {
                        operationObject["attributes"] = insertAttributes.ToJsonObject(includeNulls: false);
                    }

                    break;

                case TextRetain retain:
                    operationObject["retain"] = retain.Length;
                    if (retain.Attributes is { IsEmpty: false } retainAttributes)
                    {
                        operationObject["attributes"] = retainAttributes.ToJsonObject(includeNulls: true);
                    }

                    break;

                case TextDelete delete:
                    operationObject["delete"] = delete.Length;
                    break;
            }

            result.Add(operationObject);
        }

        return result;
    }

    public string ToJsonString(bool indented = false)
    {
        return ToJson().ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = indented,
        });
    }

    /// <summary>
    /// Returns the portion of this delta covering the document range
    /// [<paramref name="start"/>, <paramref name="start"/> + <paramref name="length"/>).
    /// Insert and retain operations advance the position; delete operations are zero-width
    /// and are kept when they fall inside the range.
    /// </summary>
    public TextDelta Slice(int start, int length)
    {
        if (start < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "Start cannot be negative.");
        }

        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Length cannot be negative.");
        }

        var span = 0;
        foreach (var operation in _operations)
        {
            if (operation is TextInsert insert)
            {
                span += insert.Text.Length;
            }
            else if (operation is TextRetain retain)
            {
                span += retain.Length;
            }
        }

        if (start > span)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "Start exceeds the delta span.");
        }

        if (length > span - start)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Length exceeds the delta span.");
        }

        if (length == 0)
        {
            return Empty;
        }

        var end = start + length;
        var result = new List<TextOperation>();
        var position = 0;

        foreach (var operation in _operations)
        {
            switch (operation)
            {
                case TextDelete delete:
                    if (position >= start && position < end)
                    {
                        result.Add(delete);
                    }

                    break;

                case TextInsert insert:
                {
                    var operationLength = insert.Text.Length;
                    var overlapStart = Math.Max(start, position);
                    var overlapEnd = Math.Min(end, position + operationLength);
                    if (overlapEnd > overlapStart)
                    {
                        var text = insert.Text.Substring(overlapStart - position, overlapEnd - overlapStart);
                        result.Add(new TextInsert(text, insert.Attributes));
                    }

                    position += operationLength;
                    break;
                }

                case TextRetain retain:
                {
                    var overlapStart = Math.Max(start, position);
                    var overlapEnd = Math.Min(end, position + retain.Length);
                    if (overlapEnd > overlapStart)
                    {
                        result.Add(new TextRetain(overlapEnd - overlapStart, retain.Attributes));
                    }

                    position += retain.Length;
                    break;
                }
            }
        }

        return CreateNormalized(result.Count == 0 ? Array.Empty<TextOperation>() : result.ToArray());
    }

    /// <summary>
    /// Returns a new insert-only delta with <paramref name="text"/> inserted at
    /// <paramref name="index"/>.
    /// </summary>
    public TextDelta Insert(int index, string text, Attributes? attributes = null)
    {
        EnsureInsertOnly(nameof(Insert));
        ArgumentNullException.ThrowIfNull(text);
        if (index < 0 || index > Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                index,
                $"Insert index must be between 0 and {Length}.");
        }

        if (text.Length == 0)
        {
            return this;
        }

        var change = BuildRetainAndInsertChange(index, text, attributes);
        return Compose(change);
    }

    /// <summary>
    /// Returns a new insert-only delta with <paramref name="length"/> characters removed
    /// starting at <paramref name="index"/>.
    /// </summary>
    public TextDelta Delete(int index, int length)
    {
        EnsureInsertOnly(nameof(Delete));
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Delete index cannot be negative.");
        }

        if (index > Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                index,
                $"Delete index must be between 0 and {Length}.");
        }

        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Delete length cannot be negative.");
        }

        if (length > Length - index)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                length,
                $"Delete range extends beyond the delta length of {Length}.");
        }

        if (length == 0)
        {
            return this;
        }

        var operations = new List<TextOperation>();
        if (index > 0)
        {
            operations.Add(new TextRetain(index));
        }

        operations.Add(new TextDelete(length));
        return Compose(CreateNormalized(operations.ToArray()));
    }

    /// <summary>
    /// Returns a new insert-only delta where the attribute <paramref name="patch"/> is applied
    /// to [start, start + length). Null values in the patch remove those attributes.
    /// </summary>
    public TextDelta Format(int start, int length, Attributes patch)
    {
        EnsureInsertOnly(nameof(Format));
        ArgumentNullException.ThrowIfNull(patch);
        if (start < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "Format start cannot be negative.");
        }

        if (start > Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(start),
                start,
                $"Format start must be between 0 and {Length}.");
        }

        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Format length cannot be negative.");
        }

        if (length > Length - start)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                length,
                $"Format range extends beyond the delta length of {Length}.");
        }

        if (length == 0 || patch.IsEmpty)
        {
            return this;
        }

        var operations = new List<TextOperation>();
        if (start > 0)
        {
            operations.Add(new TextRetain(start));
        }

        operations.Add(new TextRetain(length, patch));
        return Compose(CreateNormalized(operations.ToArray()));
    }

    /// <summary>
    /// Returns the delta that undoes this change when applied after it to
    /// <paramref name="baseDelta"/>. The base must be insert-only; stores of the base text and
    /// its attributes are used to restore anything this delta inserts, deletes or reformats.
    /// </summary>
    public TextDelta Invert(TextDelta baseDelta)
    {
        ArgumentNullException.ThrowIfNull(baseDelta);
        if (!baseDelta.IsInsertOnly)
        {
            throw new ArgumentException("Base delta must be insert-only.", nameof(baseDelta));
        }

        var baseCursor = new InsertRunCursor(baseDelta.Runs);
        var result = new List<TextOperation>();

        foreach (var operation in _operations)
        {
            switch (operation)
            {
                case TextInsert insert:
                    result.Add(new TextDelete(insert.Text.Length));
                    break;

                case TextDelete delete:
                    foreach (var piece in baseCursor.Consume(delete.Length))
                    {
                        result.Add(new TextInsert(piece.Text, piece.Attributes));
                    }

                    break;

                case TextRetain retain:
                    if (retain.Attributes is null || retain.Attributes.IsEmpty)
                    {
                        baseCursor.Skip(retain.Length);
                        result.Add(new TextRetain(retain.Length));
                    }
                    else
                    {
                        foreach (var piece in baseCursor.Consume(retain.Length))
                        {
                            var inversePatch = InvertAttributes(retain.Attributes, piece.Attributes);
                            result.Add(new TextRetain(piece.Text.Length, inversePatch));
                        }
                    }

                    break;
            }
        }

        return CreateNormalized(result.Count == 0 ? Array.Empty<TextOperation>() : result.ToArray());
    }

    public bool Equals(TextDelta? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || _operations.Count != other._operations.Count)
        {
            return false;
        }

        for (var i = 0; i < _operations.Count; i++)
        {
            if (!_operations[i].Equals(other._operations[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as TextDelta);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_operations.Count);
        foreach (var operation in _operations)
        {
            hash.Add(operation);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(TextDelta? left, TextDelta? right)
    {
        return ReferenceEquals(left, right) || (left is not null && left.Equals(right));
    }

    public static bool operator !=(TextDelta? left, TextDelta? right) => !(left == right);

    public override string ToString() => ToJsonString();

    private static TextOperation ParseOperation(JsonObject operation, int index)
    {
        var hasInsert = operation.TryGetPropertyValue("insert", out var insertNode);
        var hasRetain = operation.TryGetPropertyValue("retain", out var retainNode);
        var hasDelete = operation.TryGetPropertyValue("delete", out var deleteNode);
        var kindCount = (hasInsert ? 1 : 0) + (hasRetain ? 1 : 0) + (hasDelete ? 1 : 0);
        if (kindCount != 1)
        {
            throw new FormatException(
                $"Text delta operation at index {index} must contain exactly one of 'insert', 'retain' or 'delete'.");
        }

        var attributes = ParseAttributes(operation, index, allowNulls: !hasInsert);
        if (hasInsert)
        {
            if (insertNode is not JsonValue insertValue ||
                !insertValue.TryGetValue<string>(out var text) ||
                text is null)
            {
                throw new FormatException(
                    $"Text delta operation at index {index} must use a string 'insert'; only string inserts are supported.");
            }

            return new TextInsert(text, attributes);
        }

        if (hasRetain)
        {
            var length = ParseLength(retainNode, index, "retain");
            return new TextRetain(length, attributes);
        }

        if (attributes is not null)
        {
            throw new FormatException(
                $"Text delta operation at index {index} cannot carry attributes on a 'delete' operation.");
        }

        return new TextDelete(ParseLength(deleteNode, index, "delete"));
    }

    private static Attributes? ParseAttributes(JsonObject operation, int index, bool allowNulls)
    {
        if (!operation.TryGetPropertyValue("attributes", out var attributesNode) || attributesNode is null)
        {
            return null;
        }

        if (attributesNode is not JsonObject attributesObject)
        {
            throw new FormatException(
                $"Text delta operation at index {index} must have an object 'attributes' property.");
        }

        var attributes = Attributes.FromJsonObject(attributesObject, includeNulls: allowNulls);
        return attributes.IsEmpty ? null : attributes;
    }

    private static int ParseLength(JsonNode? node, int index, string kind)
    {
        if (node is null)
        {
            throw new FormatException(
                $"Text delta operation at index {index} has a null '{kind}' length.");
        }

        if (node is JsonValue value)
        {
            if (value.TryGetValue<int>(out var intLength))
            {
                if (intLength < 0)
                {
                    throw new FormatException(
                        $"Text delta operation at index {index} has a negative '{kind}' length.");
                }

                return intLength;
            }

            if (value.TryGetValue<long>(out var longLength) &&
                longLength is >= 0 and <= int.MaxValue)
            {
                return (int)longLength;
            }

            if (value.TryGetValue<double>(out var doubleLength) &&
                double.IsFinite(doubleLength) &&
                doubleLength >= 0 &&
                doubleLength <= int.MaxValue &&
                Math.Floor(doubleLength) == doubleLength)
            {
                return (int)doubleLength;
            }
        }

        throw new FormatException(
            $"Text delta operation at index {index} must have a non-negative integer '{kind}' length.");
    }

    /// <summary>
    /// Composes this delta followed by <paramref name="other"/>, following Quill's delta
    /// semantics. When this delta is insert-only and the other delta consists of retains,
    /// inserts and deletes, the result is insert-only as well.
    /// </summary>
    public TextDelta Compose(TextDelta other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (IsEmpty)
        {
            return other;
        }

        if (other.IsEmpty)
        {
            return this;
        }

        var thisCursor = new OperationCursor(_operations);
        var otherCursor = new OperationCursor(other._operations);
        var result = new List<TextOperation>();

        while (thisCursor.HasNext || otherCursor.HasNext)
        {
            // An insert in the change delta happens before existing content at this position.
            if (otherCursor.HasNext && otherCursor.Current is TextInsert)
            {
                result.Add(otherCursor.Next(otherCursor.RemainingLength));
                continue;
            }

            // A delete in the base delta is carried through untouched.
            if (thisCursor.HasNext && thisCursor.Current is TextDelete)
            {
                result.Add(thisCursor.Next(thisCursor.RemainingLength));
                continue;
            }

            if (!thisCursor.HasNext)
            {
                result.Add(otherCursor.Next(otherCursor.RemainingLength));
                continue;
            }

            if (!otherCursor.HasNext)
            {
                result.Add(thisCursor.Next(thisCursor.RemainingLength));
                continue;
            }

            var length = Math.Min(thisCursor.RemainingLength, otherCursor.RemainingLength);
            var thisOperation = thisCursor.Next(length);
            var otherOperation = otherCursor.Next(length);

            switch (otherOperation)
            {
                case TextRetain otherRetain:
                    switch (thisOperation)
                    {
                        case TextInsert thisInsert:
                        {
                            var attributes = ApplyPatchToInsertAttributes(thisInsert.Attributes, otherRetain.Attributes);
                            result.Add(new TextInsert(thisInsert.Text, attributes));
                            break;
                        }

                        case TextRetain thisRetain:
                        {
                            var attributes = MergeRetainAttributes(thisRetain.Attributes, otherRetain.Attributes);
                            result.Add(new TextRetain(thisRetain.Length, attributes));
                            break;
                        }
                    }

                    break;

                case TextDelete:
                    if (thisOperation is TextRetain)
                    {
                        result.Add(new TextDelete(length));
                    }

                    // Deleting an insert from the base discards it completely.
                    break;

                case TextInsert:
                    result.Add(otherOperation);
                    break;
            }
        }

        return CreateNormalized(result.Count == 0 ? Array.Empty<TextOperation>() : result.ToArray());
    }

    internal static int OperationLength(TextOperation operation)
    {
        return operation switch
        {
            TextInsert insert => insert.Text.Length,
            TextRetain retain => retain.Length,
            TextDelete delete => delete.Length,
            _ => throw new ArgumentException("Unknown text delta operation type.", nameof(operation)),
        };
    }

    private void EnsureInsertOnly(string operationName)
    {
        if (!IsInsertOnly)
        {
            throw new InvalidOperationException(
                $"TextDelta.{operationName} requires an insert-only delta.");
        }
    }

    private static TextDelta BuildRetainAndInsertChange(int index, string text, Attributes? attributes)
    {
        var operations = new List<TextOperation>();
        if (index > 0)
        {
            operations.Add(new TextRetain(index));
        }

        operations.Add(new TextInsert(text, attributes));
        return CreateNormalized(operations.ToArray());
    }

    private static Attributes? InvertAttributes(Attributes patch, Attributes baseAttributes)
    {
        var entries = new List<KeyValuePair<string, JsonNode?>>();
        foreach (var pair in patch)
        {
            var baseHasKey = baseAttributes.TryGetValue(pair.Key, out var baseValue);
            if (pair.Value is null)
            {
                if (baseHasKey)
                {
                    entries.Add(new KeyValuePair<string, JsonNode?>(pair.Key, baseValue));
                }
            }
            else if (baseHasKey)
            {
                if (!Attributes.JsonNodeEquals(pair.Value, baseValue))
                {
                    entries.Add(new KeyValuePair<string, JsonNode?>(pair.Key, baseValue));
                }
            }
            else
            {
                entries.Add(new KeyValuePair<string, JsonNode?>(pair.Key, null));
            }
        }

        if (entries.Count == 0)
        {
            return null;
        }

        var attributes = Attributes.From(entries, includeNulls: true);
        return attributes.IsEmpty ? null : attributes;
    }

    private sealed class InsertRunCursor
    {
        private readonly IReadOnlyList<TextRun> _runs;
        private int _runIndex;
        private int _offset;

        public InsertRunCursor(IReadOnlyList<TextRun> runs)
        {
            _runs = runs;
        }

        public List<TextRun> Consume(int length)
        {
            var pieces = new List<TextRun>();
            ConsumeInto(length, pieces);
            return pieces;
        }

        public void Skip(int length)
        {
            ConsumeInto(length, null);
        }

        private void ConsumeInto(int length, List<TextRun>? pieces)
        {
            if (length < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length), length, "Consume length cannot be negative.");
            }

            var remaining = length;
            while (remaining > 0)
            {
                if (_runIndex >= _runs.Count)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(length),
                        length,
                        "The change delta references more text than the base delta contains.");
                }

                var run = _runs[_runIndex];
                var available = run.Text.Length - _offset;
                var take = Math.Min(remaining, available);
                if (take > 0 && pieces is not null)
                {
                    pieces.Add(new TextRun(run.Text.Substring(_offset, take), run.Attributes));
                }

                _offset += take;
                remaining -= take;
                if (_offset >= run.Text.Length)
                {
                    _runIndex++;
                    _offset = 0;
                }
            }
        }
    }

    private static Attributes? ApplyPatchToInsertAttributes(Attributes? baseAttributes, Attributes? patch)
    {
        if (patch is null || patch.IsEmpty)
        {
            return baseAttributes;
        }

        var result = baseAttributes ?? Attributes.Empty;
        foreach (var pair in patch)
        {
            result = pair.Value is null
                ? result.Remove(pair.Key)
                : result.Set(pair.Key, pair.Value);
        }

        var cleaned = result.WithoutNulls();
        return cleaned.IsEmpty ? null : cleaned;
    }

    private static Attributes? MergeRetainAttributes(Attributes? baseAttributes, Attributes? patch)
    {
        if (patch is null || patch.IsEmpty)
        {
            return baseAttributes;
        }

        if (baseAttributes is null || baseAttributes.IsEmpty)
        {
            return patch;
        }

        var merged = baseAttributes.Merge(patch);
        return merged.IsEmpty ? null : merged;
    }

    private sealed class OperationCursor
    {
        private readonly IReadOnlyList<TextOperation> _operations;
        private int _index;
        private int _offset;

        public OperationCursor(IReadOnlyList<TextOperation> operations)
        {
            _operations = operations;
        }

        public bool HasNext => _index < _operations.Count;

        public TextOperation Current => _operations[_index];

        public int RemainingLength => OperationLength(Current) - _offset;

        public TextOperation Next(int length)
        {
            if (length <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length), length, "Operation slice length must be positive.");
            }

            var operation = _operations[_index];
            var operationLength = OperationLength(operation);
            var available = operationLength - _offset;
            if (length > available)
            {
                length = available;
            }

            TextOperation piece = operation switch
            {
                TextInsert insert => new TextInsert(insert.Text.Substring(_offset, length), insert.Attributes),
                TextRetain retain => new TextRetain(length, retain.Attributes),
                TextDelete => new TextDelete(length),
                _ => throw new InvalidOperationException("Unknown text delta operation type."),
            };

            _offset += length;
            if (_offset >= operationLength)
            {
                _index++;
                _offset = 0;
            }

            return piece;
        }
    }

    private static TextDelta CreateNormalized(TextOperation[] operations) => new(Normalize(operations), normalized: true);

    private static TextOperation[] Normalize(IEnumerable<TextOperation> operations)
    {
        var result = new List<TextOperation>();
        foreach (var operation in operations)
        {
            if (operation is null)
            {
                throw new ArgumentException("Text delta operations cannot contain null.", nameof(operations));
            }

            switch (operation)
            {
                case TextInsert insert:
                    if (insert.Text.Length == 0)
                    {
                        continue;
                    }

                    if (result.Count > 0 &&
                        result[^1] is TextInsert previousInsert &&
                        AttributesEqual(previousInsert.Attributes, insert.Attributes))
                    {
                        result[^1] = new TextInsert(previousInsert.Text + insert.Text, previousInsert.Attributes);
                    }
                    else
                    {
                        result.Add(insert);
                    }

                    break;

                case TextRetain retain:
                    if (retain.Length == 0)
                    {
                        continue;
                    }

                    if (result.Count > 0 &&
                        result[^1] is TextRetain previousRetain &&
                        AttributesEqual(previousRetain.Attributes, retain.Attributes))
                    {
                        result[^1] = new TextRetain(previousRetain.Length + retain.Length, previousRetain.Attributes);
                    }
                    else
                    {
                        result.Add(retain);
                    }

                    break;

                case TextDelete delete:
                    if (delete.Length == 0)
                    {
                        continue;
                    }

                    if (result.Count > 0 && result[^1] is TextDelete previousDelete)
                    {
                        result[^1] = new TextDelete(previousDelete.Length + delete.Length);
                    }
                    else
                    {
                        result.Add(delete);
                    }

                    break;

                default:
                    throw new ArgumentException(
                        $"Unknown text delta operation type '{operation.GetType().Name}'.",
                        nameof(operations));
            }
        }

        return result.Count == 0 ? Array.Empty<TextOperation>() : result.ToArray();
    }

    private static bool AttributesEqual(Attributes? left, Attributes? right)
    {
        var leftEmpty = left is null || left.IsEmpty;
        var rightEmpty = right is null || right.IsEmpty;
        if (leftEmpty || rightEmpty)
        {
            return leftEmpty && rightEmpty;
        }

        return left!.Equals(right);
    }
}

/// <summary>
/// A contiguous run of inserted text with its effective inline attributes.
/// </summary>
public sealed record TextRun(string Text, Attributes Attributes);
