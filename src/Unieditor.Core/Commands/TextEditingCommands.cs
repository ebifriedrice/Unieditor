using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Commands;

/// <summary>
/// Text editing commands operating on <see cref="EditorState"/> through a single
/// <see cref="Transaction"/> per command. Commands resolve insertion attributes from the
/// surrounding inline formatting and pending marks, preserve block structure unless the
/// command explicitly splits, merges or converts blocks, and leave page root nodes untouched.
/// </summary>
public static class TextEditingCommands
{
    private static readonly string[] InheritableInlineKeys =
    [
        InlineKeys.Bold,
        InlineKeys.Italic,
        InlineKeys.Underline,
        InlineKeys.Strikethrough,
        InlineKeys.FontColor,
        InlineKeys.BgColor,
        InlineKeys.Code,
    ];

    /// <summary>
    /// Resolves inline attributes for text inserted at a collapsed caret position. The
    /// formatting of the character immediately before the caret is inherited for the
    /// inherit-safe inline keys; at offset zero the character at the caret is used instead so
    /// typing at the start of formatted text continues that formatting. Pending marks override
    /// inherited values, with true setting a mark and false or null suppressing it. Only
    /// inherit-safe keys without null or false values are returned; links and unknown keys are
    /// never inherited.
    /// </summary>
    public static Attributes ResolveInsertAttributes(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!DocumentText.TryGetTextBlock(state.Document, position.Path, out var block))
        {
            return Attributes.Empty;
        }

        var delta = block.Node.Delta!;
        var offset = Math.Clamp(position.Offset, 0, delta.Length);
        Attributes inherited;
        if (offset > 0)
        {
            inherited = GetRunAttributes(delta, offset - 1);
        }
        else if (delta.Length > 0)
        {
            inherited = GetRunAttributes(delta, 0);
        }
        else
        {
            inherited = Attributes.Empty;
        }

        var resolved = ExtractInheritableAttributes(inherited);
        return ApplyPendingMarks(resolved, state.PendingMarks);
    }

    private static Attributes ResolveRangeInsertAttributes(EditorState state, DocumentPosition selectionStart)
    {
        if (!DocumentText.TryGetTextBlock(state.Document, selectionStart.Path, out var block))
        {
            return Attributes.Empty;
        }

        var delta = block.Node.Delta!;
        var offset = Math.Clamp(selectionStart.Offset, 0, delta.Length);
        Attributes inherited;
        if (delta.Length == 0)
        {
            inherited = Attributes.Empty;
        }
        else if (offset < delta.Length)
        {
            inherited = GetRunAttributes(delta, offset);
        }
        else
        {
            inherited = GetRunAttributes(delta, offset - 1);
        }

        var resolved = ExtractInheritableAttributes(inherited);
        return ApplyPendingMarks(resolved, state.PendingMarks);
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

    private static Attributes ExtractInheritableAttributes(Attributes source)
    {
        if (source.IsEmpty)
        {
            return Attributes.Empty;
        }

        var result = Attributes.Empty;
        foreach (var key in InheritableInlineKeys)
        {
            if (source.TryGetValue(key, out var value) && !IsSuppressedValue(value))
            {
                result = result.Set(key, value);
            }
        }

        return result;
    }

    private static Attributes ApplyPendingMarks(Attributes inherited, Attributes pending)
    {
        if (pending.IsEmpty)
        {
            return inherited;
        }

        var result = inherited;
        foreach (var pair in pending)
        {
            if (!IsInheritableInlineKey(pair.Key))
            {
                continue;
            }

            result = IsSuppressedValue(pair.Value)
                ? result.Remove(pair.Key)
                : result.Set(pair.Key, pair.Value);
        }

        return result;
    }

    private static bool IsInheritableInlineKey(string key)
    {
        foreach (var candidate in InheritableInlineKeys)
        {
            if (string.Equals(candidate, key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSuppressedValue(JsonNode? value)
    {
        if (value is null)
        {
            return true;
        }

        return value is JsonValue jsonValue &&
            jsonValue.TryGetValue<bool>(out var flag) &&
            !flag;
    }
}
