using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Commands;

/// <summary>
/// Inline formatting commands and queries. Range formatting writes retain patches into every
/// intersecting text block slice, preserving unrelated inline attributes and creating one
/// structural undo step per command. Collapsed formatting is expressed through pending marks
/// with <see cref="HistoryKind.None"/> so toolbar toggles never edit the document or pollute
/// undo history; the pending state is consumed by the next insertion and cleared by manual
/// selection moves. Queries follow the same precedence as insertion: explicit pending
/// overrides win at a collapsed caret, otherwise the character before the caret (or the first
/// character when the caret sits at offset zero) supplies the inherited formatting.
/// </summary>
public static class FormattingCommands
{
    /// <summary>
    /// Toggles a boolean inline mark. A null <paramref name="value"/> toggles: a selection
    /// where every selected non-empty character already carries a truthy mark has the mark
    /// removed, while a mixed or unformatted selection gets it set to true. An explicit value
    /// forces that state instead. Empty slices (empty blocks inside a range) do not influence
    /// the decision, and a selection covering only empty blocks is a no-op returning false.
    /// At a collapsed caret the explicit pending override is set to the opposite effective
    /// state, simplified back to inherited behavior whenever the desired state matches the
    /// inherited formatting.
    /// </summary>
    public static bool ToggleMark(EditorState state, string key, bool? value = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(key);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        return selection.IsCollapsed
            ? ToggleMarkAtCaret(state, key, value)
            : ToggleMarkInRange(state, selection, key, value);
    }

    /// <summary>
    /// Returns true when the mark is active across the selection. A collapsed caret checks the
    /// pending override first and then the inherited character formatting. A range is active
    /// only when every non-empty selected character has a truthy value for the mark; mixed,
    /// empty and missing selections are inactive.
    /// </summary>
    public static bool IsMarkActive(EditorState state, string key)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(key);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (selection.IsCollapsed)
        {
            if (state.PendingMarks.TryGetValue(key, out var pending))
            {
                return IsTruthy(pending);
            }

            var inherited = GetInheritedAttributesAtCaret(state);
            return inherited.TryGetValue(key, out var inheritedValue) && IsTruthy(inheritedValue);
        }

        var slices = DocumentText.GetSelectionSlices(state.Document, selection);
        var any = false;
        foreach (var slice in slices)
        {
            if (slice.Length == 0)
            {
                continue;
            }

            any = true;
            if (!AllCharactersHaveTruthyAttribute(slice, key))
            {
                return false;
            }
        }

        return any;
    }

    /// <summary>
    /// Returns the effective inline attributes at the selection start with pending overrides
    /// applied. Pending true or concrete values replace inherited values, while pending false
    /// and null values suppress them; suppressed and null-valued attributes are filtered out
    /// of the returned map.
    /// </summary>
    public static Attributes GetEffectiveAttributesAtCaret(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return Attributes.Empty;
        }

        var result = GetInheritedAttributes(state.Document, selection.Start);
        foreach (var pair in state.PendingMarks)
        {
            result = IsSuppressed(pair.Value)
                ? result.Remove(pair.Key)
                : result.Set(pair.Key, pair.Value);
        }

        return FilterSuppressed(result);
    }

    /// <summary>
    /// Returns the attributes shared by all non-empty selected characters. For a collapsed
    /// caret this is the effective attribute set at the caret. Empty selections and ranges
    /// covering only empty blocks produce an empty map.
    /// </summary>
    public static Attributes GetCommonMarks(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return Attributes.Empty;
        }

        if (selection.IsCollapsed)
        {
            return GetEffectiveAttributesAtCaret(state);
        }

        var slices = DocumentText.GetSelectionSlices(state.Document, selection);
        Attributes? common = null;
        foreach (var slice in slices)
        {
            if (slice.Length == 0)
            {
                continue;
            }

            foreach (var attributes in EnumerateSliceRunAttributes(slice))
            {
                var effective = FilterSuppressed(attributes);
                common = common is null
                    ? effective
                    : IntersectAttributes(common, effective);
                if (common.IsEmpty)
                {
                    return Attributes.Empty;
                }
            }
        }

        return common ?? Attributes.Empty;
    }

    private static bool ToggleMarkInRange(
        EditorState state,
        DocumentSelection selection,
        string key,
        bool? value)
    {
        var slices = DocumentText.GetSelectionSlices(state.Document, selection);
        var any = false;
        var allTruthy = true;
        foreach (var slice in slices)
        {
            if (slice.Length == 0)
            {
                continue;
            }

            any = true;
            if (!AllCharactersHaveTruthyAttribute(slice, key))
            {
                allTruthy = false;
            }
        }

        if (!any)
        {
            return false;
        }

        var desired = value ?? !allTruthy;
        return ApplyRangeAttribute(state, slices, key, desired ? JsonValue.Create(true) : null);
    }

    private static bool ToggleMarkAtCaret(EditorState state, string key, bool? value)
    {
        var inherited = GetInheritedAttributesAtCaret(state);
        var inheritedActive = inherited.TryGetValue(key, out var inheritedValue) && IsTruthy(inheritedValue);
        var current = state.PendingMarks.TryGetValue(key, out var pendingValue)
            ? IsTruthy(pendingValue)
            : inheritedActive;
        var desired = value ?? !current;

        var updated = desired == inheritedActive
            ? state.PendingMarks.Remove(key)
            : state.PendingMarks.Set(key, JsonValue.Create(desired));
        if (updated.Equals(state.PendingMarks))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        transaction.HistoryKind = HistoryKind.None;
        transaction.SetPendingMarks(updated);
        return state.Apply(transaction);
    }

    private static bool ApplyRangeAttribute(
        EditorState state,
        IReadOnlyList<TextBlockSlice> slices,
        string key,
        JsonNode? value)
    {
        var removal = IsRemovedValue(value);
        var patch = Attributes.From(
            [new KeyValuePair<string, JsonNode?>(key, removal ? null : value)],
            includeNulls: true);
        var transaction = state.CreateTransaction();
        var changed = false;
        foreach (var slice in slices)
        {
            if (slice.Length == 0)
            {
                continue;
            }

            var node = transaction.Document.GetNode(slice.Path);
            var delta = node.Delta!;
            var updated = delta.Format(slice.Start, slice.Length, patch);
            if (updated.Equals(delta))
            {
                continue;
            }

            transaction.SetDelta(slice.Path, updated);
            changed = true;
        }

        if (!changed)
        {
            return false;
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static bool AllCharactersHaveTruthyAttribute(TextBlockSlice slice, string key)
    {
        foreach (var attributes in EnumerateSliceRunAttributes(slice))
        {
            if (!attributes.TryGetValue(key, out var value) || !IsTruthy(value))
            {
                return false;
            }
        }

        return true;
    }

    private static IEnumerable<Attributes> EnumerateSliceRunAttributes(TextBlockSlice slice)
    {
        var delta = slice.Node.Delta!;
        var position = 0;
        foreach (var run in delta.Runs)
        {
            var runEnd = position + run.Text.Length;
            var overlapStart = Math.Max(position, slice.Start);
            var overlapEnd = Math.Min(runEnd, slice.End);
            if (overlapEnd > overlapStart)
            {
                yield return run.Attributes;
            }

            position = runEnd;
            if (position >= slice.End)
            {
                yield break;
            }
        }
    }

    private static Attributes GetInheritedAttributesAtCaret(EditorState state)
    {
        var selection = state.Selection;
        return selection is null
            ? Attributes.Empty
            : GetInheritedAttributes(state.Document, selection.Start);
    }

    private static Attributes GetInheritedAttributes(Document document, DocumentPosition position)
    {
        if (!DocumentText.TryGetTextBlock(document, position.Path, out var block))
        {
            return Attributes.Empty;
        }

        var delta = block.Node.Delta!;
        if (delta.Length == 0)
        {
            return Attributes.Empty;
        }

        var offset = Math.Clamp(position.Offset, 0, delta.Length);
        var index = offset > 0 ? offset - 1 : 0;
        return GetRunAttributes(delta, index);
    }

    private static Attributes GetRunAttributes(TextDelta delta, int index)
    {
        var position = 0;
        foreach (var run in delta.Runs)
        {
            var next = position + run.Text.Length;
            if (index >= position && index < next)
            {
                return run.Attributes;
            }

            position = next;
        }

        return Attributes.Empty;
    }

    private static Attributes IntersectAttributes(Attributes left, Attributes right)
    {
        if (left.IsEmpty || right.IsEmpty)
        {
            return Attributes.Empty;
        }

        var entries = new List<KeyValuePair<string, JsonNode?>>();
        foreach (var pair in left)
        {
            if (right.TryGetValue(pair.Key, out var rightValue) &&
                Attributes.JsonNodeEquals(pair.Value, rightValue))
            {
                entries.Add(new KeyValuePair<string, JsonNode?>(pair.Key, pair.Value));
            }
        }

        return entries.Count == 0 ? Attributes.Empty : Attributes.From(entries);
    }

    private static Attributes FilterSuppressed(Attributes source)
    {
        if (source.IsEmpty)
        {
            return Attributes.Empty;
        }

        var needsFilter = false;
        foreach (var pair in source)
        {
            if (IsSuppressed(pair.Value))
            {
                needsFilter = true;
                break;
            }
        }

        if (!needsFilter)
        {
            return source;
        }

        var entries = new List<KeyValuePair<string, JsonNode?>>();
        foreach (var pair in source)
        {
            if (!IsSuppressed(pair.Value))
            {
                entries.Add(new KeyValuePair<string, JsonNode?>(pair.Key, pair.Value));
            }
        }

        return entries.Count == 0 ? Attributes.Empty : Attributes.From(entries);
    }

    private static bool IsRemovedValue(JsonNode? value)
    {
        if (IsSuppressed(value))
        {
            return true;
        }

        return value is JsonValue jsonValue &&
            jsonValue.TryGetValue<string>(out var text) &&
            text.Length == 0;
    }

    private static bool IsSuppressed(JsonNode? value)
    {
        if (value is null)
        {
            return true;
        }

        return value is JsonValue jsonValue &&
            jsonValue.TryGetValue<bool>(out var flag) &&
            !flag;
    }

    private static bool IsTruthy(JsonNode? value)
    {
        return !IsSuppressed(value);
    }
}
