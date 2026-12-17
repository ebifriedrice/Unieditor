using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Input;

/// <summary>
/// Converts a paragraph block to a heading, list, todo or quote when a markdown block prefix
/// followed by a space is typed at the end of the block. The prefix text is removed, the
/// block keeps its identity and unrelated attributes, and the caret collapses at offset zero.
/// </summary>
public sealed class BlockPrefixShortcutRule : ICharacterShortcutRule
{
    public string Id => "block-prefix";

    public bool TryHandle(CharacterShortcutContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!ContentEditablePolicy.IsSelectionContentEditable(context.State.Document, context.State.Selection))
        {
            return false;
        }

        if (!string.Equals(context.Input, " ", StringComparison.Ordinal))
        {
            return false;
        }

        if (!context.TryGetCollapsedBlock(out var caret, out var block))
        {
            return false;
        }

        var node = block.Node;
        if (!string.Equals(node.Type, BlockTypes.Paragraph, StringComparison.Ordinal) ||
            node.Children.Count != 0 ||
            caret.Offset != node.Delta!.Length)
        {
            return false;
        }

        var text = node.Delta.PlainText;
        if (!TryResolveTarget(text, out var targetType, out var headingLevel, out var checkedState))
        {
            return false;
        }

        if (!context.State.BlockRegistry.TryGet(targetType, out var definition) ||
            !definition.IsTextBlock)
        {
            return false;
        }

        var attributes = node.Attributes
            .Remove(AttributeKeys.Level)
            .Remove(AttributeKeys.Checked);
        if (headingLevel.HasValue)
        {
            attributes = attributes.Set(AttributeKeys.Level, JsonValue.Create(headingLevel.Value));
        }

        if (checkedState.HasValue)
        {
            attributes = attributes.Set(AttributeKeys.Checked, JsonValue.Create(checkedState.Value));
        }

        var converted = node
            .WithType(targetType)
            .WithAttributes(attributes)
            .WithDelta(TextDelta.Empty);
        var transaction = context.State.CreateTransaction();
        transaction.SetNode(caret.Path, converted);
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(caret.Path, 0)));
        transaction.HistoryKind = HistoryKind.Structural;
        return context.State.Apply(transaction);
    }

    private static bool TryResolveTarget(
        string text,
        out string targetType,
        out int? headingLevel,
        out bool? checkedState)
    {
        targetType = string.Empty;
        headingLevel = null;
        checkedState = null;
        if (text.Length == 0)
        {
            return false;
        }

        if (IsHeadingPrefix(text, out var level))
        {
            targetType = BlockTypes.Heading;
            headingLevel = level;
            return true;
        }

        if (text is "-" or "*" or "+")
        {
            targetType = BlockTypes.BulletedList;
            return true;
        }

        if (IsNumberedPrefix(text))
        {
            targetType = BlockTypes.NumberedList;
            return true;
        }

        if (text is "[]" or "[ ]")
        {
            targetType = BlockTypes.TodoList;
            checkedState = false;
            return true;
        }

        if (text is "[x]" or "[X]")
        {
            targetType = BlockTypes.TodoList;
            checkedState = true;
            return true;
        }

        if (text == ">")
        {
            targetType = BlockTypes.Quote;
            return true;
        }

        return false;
    }

    private static bool IsHeadingPrefix(string text, out int level)
    {
        level = 0;
        if (text.Length is < 1 or > 6)
        {
            return false;
        }

        foreach (var character in text)
        {
            if (character != '#')
            {
                return false;
            }
        }

        level = text.Length;
        return true;
    }

    private static bool IsNumberedPrefix(string text)
    {
        if (text.Length < 2 || text[^1] != '.')
        {
            return false;
        }

        for (var i = 0; i < text.Length - 1; i++)
        {
            if (text[i] is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }
}
