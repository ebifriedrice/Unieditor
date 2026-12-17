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
    private static readonly string[] ClearFormattingKeys =
    [
        InlineKeys.Bold,
        InlineKeys.Italic,
        InlineKeys.Underline,
        InlineKeys.Strikethrough,
        InlineKeys.Code,
        InlineKeys.Href,
        InlineKeys.FontColor,
        InlineKeys.BgColor,
    ];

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
        if (selection is null ||
            !ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        return selection.IsCollapsed
            ? ToggleMarkAtCaret(state, key, value)
            : ToggleMarkInRange(state, selection, key, value);
    }

    /// <summary>
    /// Sets or removes an inline attribute. Null, an empty string or a false boolean express
    /// removal and are patched with a null retain value so the key disappears from the run
    /// attributes. A range applies the patch to every non-empty intersecting slice and records
    /// a structural undo step, leaving the selection untouched. At a collapsed caret the
    /// attribute becomes a pending override; links are range-only and ignored at a caret.
    /// </summary>
    public static bool SetInlineAttribute(EditorState state, string key, JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(key);
        var selection = state.Selection;
        if (selection is null ||
            !ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        return selection.IsCollapsed
            ? SetInlineAttributeAtCaret(state, key, value)
            : ApplyRangeAttribute(state, DocumentText.GetSelectionSlices(state.Document, selection), key, value);
    }

    /// <summary>
    /// Sets the href of the selected range after trimming surrounding whitespace. Null, empty
    /// or whitespace-only text removes the link. Because links are never inherited and require
    /// an explicit range, calls with a collapsed caret are no-ops.
    /// </summary>
    public static bool SetLink(EditorState state, string? url)
    {
        ArgumentNullException.ThrowIfNull(state);
        var trimmed = url?.Trim();
        return string.IsNullOrEmpty(trimmed)
            ? SetInlineAttribute(state, InlineKeys.Href, null)
            : SetInlineAttribute(state, InlineKeys.Href, JsonValue.Create(trimmed));
    }

    /// <summary>
    /// Sets the inline font color on the selected range, or stores a pending caret override
    /// when the selection is collapsed. The color is trimmed and may be any non-empty string
    /// such as a CSS hex value or named color; null, empty or whitespace-only input removes
    /// the color. Range formatting preserves unrelated attributes and records one structural
    /// undo step, while collapsed formatting records no history and follows the pending-mark
    /// conventions of <see cref="SetInlineAttribute"/>. Returns false when nothing changed.
    /// </summary>
    public static bool SetTextColor(EditorState state, string? color)
    {
        ArgumentNullException.ThrowIfNull(state);
        var normalized = NormalizeInlineValue(color);
        return SetInlineAttribute(
            state,
            InlineKeys.FontColor,
            normalized is null ? null : JsonValue.Create(normalized));
    }

    /// <summary>
    /// Removes the inline font color from the selected range, or suppresses inherited color
    /// with a pending mark at a collapsed caret. Returns false when there was nothing to
    /// change.
    /// </summary>
    public static bool RemoveTextColor(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return SetTextColor(state, null);
    }

    /// <summary>
    /// Sets the inline background color on the selected range, or stores a pending caret
    /// override when the selection is collapsed. The color is trimmed and may be any
    /// non-empty string such as a CSS hex value or named color; null, empty or
    /// whitespace-only input removes the color. Range formatting preserves unrelated
    /// attributes and records one structural undo step, while collapsed formatting records
    /// no history. Returns false when nothing changed.
    /// </summary>
    public static bool SetBackgroundColor(EditorState state, string? color)
    {
        ArgumentNullException.ThrowIfNull(state);
        var normalized = NormalizeInlineValue(color);
        return SetInlineAttribute(
            state,
            InlineKeys.BgColor,
            normalized is null ? null : JsonValue.Create(normalized));
    }

    /// <summary>
    /// Removes the inline background color from the selected range, or suppresses inherited
    /// background color with a pending mark at a collapsed caret. Returns false when there
    /// was nothing to change.
    /// </summary>
    public static bool RemoveBackgroundColor(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return SetBackgroundColor(state, null);
    }

    /// <summary>
    /// Applies a block alignment to every text block intersected by the selection, or to the
    /// caret block when the selection is collapsed. Values are trimmed and normalised to
    /// lower case; "center" and "right" set the <c>align</c> attribute, while null, empty,
    /// whitespace-only input and the default value "left" remove it. Any other value is
    /// rejected with false and records no history. Unrelated block attributes are preserved,
    /// selection is unchanged and all blocks update in one structural undo step.
    /// </summary>
    public static bool SetAlignment(EditorState state, string? alignment)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryNormalizeAlignment(alignment, out var normalized, out var remove))
        {
            return false;
        }

        return ApplyBlockAttribute(state, AttributeKeys.Align, remove ? null : normalized);
    }

    /// <summary>
    /// Applies a block text direction to every text block intersected by the selection, or
    /// to the caret block when the selection is collapsed. Values are trimmed and normalised
    /// to lower case and must be "auto", "ltr" or "rtl"; null, empty or whitespace-only input
    /// removes the <c>textDirection</c> attribute. Any other value is rejected with false and
    /// records no history. Unrelated block attributes are preserved, selection is unchanged
    /// and all blocks update in one structural undo step.
    /// </summary>
    public static bool SetTextDirection(EditorState state, string? direction)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryNormalizeTextDirection(direction, out var normalized))
        {
            return false;
        }

        return ApplyBlockAttribute(state, AttributeKeys.TextDirection, normalized);
    }

    /// <summary>
    /// Removes bold, italic, underline, strikethrough, inline code, link, font color and
    /// background color from every non-empty selected slice, preserving unrelated attributes
    /// and recording one structural undo step. At a collapsed caret only pending overrides
    /// are cleared, without editing the document or recording history. Returns false when
    /// nothing changed.
    /// </summary>
    public static bool ClearFormatting(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null ||
            !ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        if (selection.IsCollapsed)
        {
            if (state.PendingMarks.IsEmpty)
            {
                return false;
            }

            var pendingTransaction = state.CreateTransaction();
            pendingTransaction.HistoryKind = HistoryKind.None;
            pendingTransaction.SetPendingMarks(Attributes.Empty);
            return state.Apply(pendingTransaction);
        }

        var entries = new List<KeyValuePair<string, JsonNode?>>(ClearFormattingKeys.Length);
        foreach (var key in ClearFormattingKeys)
        {
            entries.Add(new KeyValuePair<string, JsonNode?>(key, null));
        }

        var patch = Attributes.From(entries, includeNulls: true);
        return ApplyRangePatch(state, DocumentText.GetSelectionSlices(state.Document, selection), patch);
    }

    /// <summary>
    /// Returns the font color shared by every non-empty selected character, the effective
    /// color at a collapsed caret with pending overrides applied, or null when the selection
    /// is mixed, uncolored, empty or missing.
    /// </summary>
    public static string? GetTextColorAtSelection(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetCommonStringAttribute(state, InlineKeys.FontColor);
    }

    /// <summary>
    /// Returns true when the effective font color across the selection matches
    /// <paramref name="color"/> after trimming, comparing case-insensitively. Mixed,
    /// uncolored and empty selections are inactive.
    /// </summary>
    public static bool IsTextColorActive(EditorState state, string color)
    {
        ArgumentNullException.ThrowIfNull(state);
        var normalized = NormalizeInlineValue(color);
        return normalized is not null &&
            string.Equals(GetTextColorAtSelection(state), normalized, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns the background color shared by every non-empty selected character, the
    /// effective color at a collapsed caret with pending overrides applied, or null when the
    /// selection is mixed, uncolored, empty or missing.
    /// </summary>
    public static string? GetBackgroundColorAtSelection(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetCommonStringAttribute(state, InlineKeys.BgColor);
    }

    /// <summary>
    /// Returns true when the effective background color across the selection matches
    /// <paramref name="color"/> after trimming, comparing case-insensitively. Mixed,
    /// uncolored and empty selections are inactive.
    /// </summary>
    public static bool IsBackgroundColorActive(EditorState state, string color)
    {
        ArgumentNullException.ThrowIfNull(state);
        var normalized = NormalizeInlineValue(color);
        return normalized is not null &&
            string.Equals(GetBackgroundColorAtSelection(state), normalized, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns the alignment shared by every text block touched by the selection (or the
    /// caret block). Missing, empty and explicit "left" attributes all mean the default and
    /// are returned as null; "center" or "right" is returned only when every affected block
    /// agrees. Mixed alignments, missing selections and empty block sets return null.
    /// </summary>
    public static string? GetAlignment(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetCommonBlockStringValue(state, AttributeKeys.Align, ResolveAlignmentValue);
    }

    /// <summary>
    /// Returns true when every text block touched by the selection (or the caret block)
    /// resolves to <paramref name="alignment"/>. Null, empty and "left" address the default
    /// alignment; "center" and "right" match their explicit attribute case-insensitively.
    /// Invalid arguments, mixed alignments and empty or missing selections return false.
    /// </summary>
    public static bool IsAlignmentActive(EditorState state, string alignment)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryNormalizeAlignment(alignment, out var normalized, out var remove))
        {
            return false;
        }

        var slices = GetSelectedSlices(state);
        if (slices.Count == 0)
        {
            return false;
        }

        var expected = remove ? null : normalized;
        foreach (var slice in slices)
        {
            var actual = ResolveAlignmentValue(slice.Node.Attributes.GetString(AttributeKeys.Align));
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns the text direction shared by every text block touched by the selection (or
    /// the caret block), normalised to lower case. Missing, empty and mixed values return
    /// null, as do missing selections; an explicit "auto" shared by every block returns
    /// "auto".
    /// </summary>
    public static string? GetTextDirection(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return GetCommonBlockStringValue(state, AttributeKeys.TextDirection, ResolveTextDirectionValue);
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

    /// <summary>
    /// Returns the href shared by every non-empty selected character, trimmed of surrounding
    /// whitespace, or null when the selection is empty, collapsed without an effective link,
    /// mixed or unlinked. Links spanning multiple blocks return the common value only when all
    /// selected text carries the same href string.
    /// </summary>
    public static string? GetLinkAtSelection(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return null;
        }

        if (selection.IsCollapsed)
        {
            return GetTrimmedHref(GetEffectiveAttributesAtCaret(state));
        }

        var slices = DocumentText.GetSelectionSlices(state.Document, selection);
        string? common = null;
        var any = false;
        foreach (var slice in slices)
        {
            if (slice.Length == 0)
            {
                continue;
            }

            foreach (var attributes in EnumerateSliceRunAttributes(slice))
            {
                if (!attributes.TryGetValue(InlineKeys.Href, out var hrefValue) ||
                    hrefValue is not JsonValue jsonValue ||
                    !jsonValue.TryGetValue<string>(out var href))
                {
                    return null;
                }

                if (!any)
                {
                    any = true;
                    common = href;
                }
                else if (!string.Equals(common, href, StringComparison.Ordinal))
                {
                    return null;
                }
            }
        }

        if (!any || common is null)
        {
            return null;
        }

        var trimmed = common.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public static bool ToggleBold(EditorState state, bool? value = null)
    {
        return ToggleMark(state, InlineKeys.Bold, value);
    }

    public static bool ToggleItalic(EditorState state, bool? value = null)
    {
        return ToggleMark(state, InlineKeys.Italic, value);
    }

    public static bool ToggleUnderline(EditorState state, bool? value = null)
    {
        return ToggleMark(state, InlineKeys.Underline, value);
    }

    public static bool ToggleStrikethrough(EditorState state, bool? value = null)
    {
        return ToggleMark(state, InlineKeys.Strikethrough, value);
    }

    public static bool ToggleInlineCode(EditorState state, bool? value = null)
    {
        return ToggleMark(state, InlineKeys.Code, value);
    }

    public static bool IsBoldActive(EditorState state)
    {
        return IsMarkActive(state, InlineKeys.Bold);
    }

    public static bool IsItalicActive(EditorState state)
    {
        return IsMarkActive(state, InlineKeys.Italic);
    }

    public static bool IsUnderlineActive(EditorState state)
    {
        return IsMarkActive(state, InlineKeys.Underline);
    }

    public static bool IsStrikethroughActive(EditorState state)
    {
        return IsMarkActive(state, InlineKeys.Strikethrough);
    }

    public static bool IsCodeActive(EditorState state)
    {
        return IsMarkActive(state, InlineKeys.Code);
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

    private static bool SetInlineAttributeAtCaret(EditorState state, string key, JsonNode? value)
    {
        if (string.Equals(key, InlineKeys.Href, StringComparison.Ordinal))
        {
            return false;
        }

        var inherited = GetInheritedAttributesAtCaret(state);
        var inheritedActive = inherited.TryGetValue(key, out var inheritedValue) && !IsSuppressed(inheritedValue);
        var removal = IsRemovedValue(value);
        Attributes updated;
        if (removal)
        {
            updated = inheritedActive
                ? state.PendingMarks.Set(key, JsonValue.Create(false))
                : state.PendingMarks.Remove(key);
        }
        else if (inheritedActive && Attributes.JsonNodeEquals(inheritedValue, value))
        {
            updated = state.PendingMarks.Remove(key);
        }
        else
        {
            updated = state.PendingMarks.Set(key, value);
        }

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
        return ApplyRangePatch(state, slices, patch);
    }

    private static bool ApplyRangePatch(
        EditorState state,
        IReadOnlyList<TextBlockSlice> slices,
        Attributes patch)
    {
        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, state.Selection))
        {
            return false;
        }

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

    private static bool ApplyBlockAttribute(EditorState state, string key, string? value)
    {
        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, state.Selection))
        {
            return false;
        }

        var slices = GetSelectedSlices(state);
        if (slices.Count == 0)
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        var changed = false;
        foreach (var slice in slices)
        {
            var node = transaction.Document.GetNode(slice.Path);
            var updatedAttributes = value is null
                ? node.Attributes.Remove(key)
                : node.Attributes.Set(key, JsonValue.Create(value));
            if (updatedAttributes.Equals(node.Attributes))
            {
                continue;
            }

            transaction.SetNode(slice.Path, node.WithAttributes(updatedAttributes));
            changed = true;
        }

        if (!changed)
        {
            return false;
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static IReadOnlyList<TextBlockSlice> GetSelectedSlices(EditorState state)
    {
        var selection = state.Selection;
        return selection is null
            ? Array.Empty<TextBlockSlice>()
            : DocumentText.GetSelectionSlices(state.Document, selection);
    }

    private static string? GetCommonStringAttribute(EditorState state, string key)
    {
        var value = GetCommonMarks(state).GetString(key);
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static string? GetCommonBlockStringValue(
        EditorState state,
        string key,
        Func<string?, string?> resolve)
    {
        var slices = GetSelectedSlices(state);
        if (slices.Count == 0)
        {
            return null;
        }

        var first = true;
        string? common = null;
        foreach (var slice in slices)
        {
            var value = resolve(slice.Node.Attributes.GetString(key));
            if (first)
            {
                first = false;
                common = value;
            }
            else if (!string.Equals(common, value, StringComparison.Ordinal))
            {
                return null;
            }
        }

        return common;
    }

    private static string? NormalizeInlineValue(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static bool TryNormalizeAlignment(string? alignment, out string? normalized, out bool remove)
    {
        normalized = null;
        remove = false;
        var trimmed = alignment?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            remove = true;
            return true;
        }

        var lower = trimmed.ToLowerInvariant();
        if (string.Equals(lower, "left", StringComparison.Ordinal))
        {
            remove = true;
            return true;
        }

        if (lower is "center" or "right")
        {
            normalized = lower;
            return true;
        }

        return false;
    }

    private static string? ResolveAlignmentValue(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        var lower = trimmed.ToLowerInvariant();
        return string.Equals(lower, "left", StringComparison.Ordinal) ? null : lower;
    }

    private static bool TryNormalizeTextDirection(string? direction, out string? normalized)
    {
        normalized = null;
        var trimmed = direction?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return true;
        }

        var lower = trimmed.ToLowerInvariant();
        if (lower is "auto" or "ltr" or "rtl")
        {
            normalized = lower;
            return true;
        }

        return false;
    }

    private static string? ResolveTextDirectionValue(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.ToLowerInvariant();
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

    private static string? GetTrimmedHref(Attributes attributes)
    {
        if (!attributes.TryGetValue(InlineKeys.Href, out var value) ||
            value is not JsonValue jsonValue ||
            !jsonValue.TryGetValue<string>(out var href))
        {
            return null;
        }

        var trimmed = href.Trim();
        return trimmed.Length == 0 ? null : trimmed;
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
