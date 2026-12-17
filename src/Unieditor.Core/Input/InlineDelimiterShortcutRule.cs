using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Input;

/// <summary>
/// Converts markdown-style inline delimiters immediately before the caret when the closing
/// delimiter is typed. The rule matches a suffix of the block text up to the caret plus the
/// typed character, replaces the delimited span with its content carrying the merged mark
/// attribute, and leaves the caret collapsed after the content.
/// </summary>
public sealed class InlineDelimiterShortcutRule : ICharacterShortcutRule
{
    private static readonly InlinePattern[] Patterns =
    [
        new("**", InlineKeys.Bold, IsDouble: true),
        new("~~", InlineKeys.Strikethrough, IsDouble: true),
        new("`", InlineKeys.Code, IsDouble: false),
        new("*", InlineKeys.Italic, IsDouble: false),
        new("_", InlineKeys.Italic, IsDouble: false),
    ];

    public string Id => "inline-delimiter";

    public bool TryHandle(CharacterShortcutContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!ContentEditablePolicy.IsSelectionContentEditable(context.State.Document, context.State.Selection))
        {
            return false;
        }

        var input = context.Input;
        if (input.Length != 1)
        {
            return false;
        }

        if (!context.TryGetCollapsedBlock(out var caret, out var block))
        {
            return false;
        }

        var delta = block.Node.Delta!;
        var text = delta.PlainText;
        var offset = caret.Offset;
        var combined = text.Substring(0, Math.Min(offset, text.Length)) + input;
        foreach (var pattern in Patterns)
        {
            if (pattern.Delimiter[0] != input[0] ||
                !TryMatch(combined, pattern, out var openerStart, out var contentStart, out var contentEnd))
            {
                continue;
            }

            var contentLength = contentEnd - contentStart;
            var prefix = delta.Slice(0, openerStart);
            var content = delta
                .Slice(contentStart, contentLength)
                .Format(0, contentLength, Attributes.Empty.Set(pattern.MarkKey, JsonValue.Create(true)));
            var suffix = delta.Slice(offset, delta.Length - offset);
            var operations = new List<TextOperation>(
                prefix.Operations.Count + content.Operations.Count + suffix.Operations.Count);
            operations.AddRange(prefix.Operations);
            operations.AddRange(content.Operations);
            operations.AddRange(suffix.Operations);
            var updated = TextDelta.FromOperations(operations);

            var transaction = context.State.CreateTransaction();
            transaction.SetDelta(caret.Path, updated);
            transaction.SetSelection(DocumentSelection.Collapsed(
                new DocumentPosition(caret.Path, openerStart + contentLength)));
            transaction.HistoryKind = HistoryKind.Structural;
            return context.State.Apply(transaction);
        }

        return false;
    }

    private static bool TryMatch(
        string combined,
        InlinePattern pattern,
        out int openerStart,
        out int contentStart,
        out int contentEnd)
    {
        openerStart = 0;
        contentStart = 0;
        contentEnd = 0;
        var delimiter = pattern.Delimiter;
        if (!combined.EndsWith(delimiter, StringComparison.Ordinal))
        {
            return false;
        }

        var delimiterChar = delimiter[0];
        var contentTerminator = combined.Length - delimiter.Length;
        if (contentTerminator <= 0)
        {
            return false;
        }

        int openerIndex;
        if (pattern.IsDouble)
        {
            openerIndex = contentTerminator - 1;
            while (openerIndex >= 0 &&
                   combined[openerIndex] != delimiterChar &&
                   combined[openerIndex] != '\n' &&
                   combined[openerIndex] != '\r')
            {
                openerIndex--;
            }

            if (openerIndex < 1 || combined[openerIndex] != delimiterChar)
            {
                return false;
            }

            if (combined[openerIndex - 1] != delimiterChar)
            {
                return false;
            }

            openerStart = openerIndex - 1;
            contentStart = openerIndex + 1;
        }
        else
        {
            openerIndex = contentTerminator - 1;
            while (openerIndex >= 0 &&
                   combined[openerIndex] != delimiterChar &&
                   combined[openerIndex] != '\n' &&
                   combined[openerIndex] != '\r')
            {
                openerIndex--;
            }

            if (openerIndex < 0 || combined[openerIndex] != delimiterChar)
            {
                return false;
            }

            if (openerIndex > 0 && IsWordCharacter(combined[openerIndex - 1]))
            {
                return false;
            }

            openerStart = openerIndex;
            contentStart = openerIndex + 1;
        }

        contentEnd = contentTerminator;
        if (contentEnd <= contentStart)
        {
            return false;
        }

        if (contentStart < openerStart || contentEnd > combined.Length)
        {
            return false;
        }

        var content = combined.Substring(contentStart, contentEnd - contentStart);
        if (content.Length == 0)
        {
            return false;
        }

        if (content.IndexOf(delimiterChar) >= 0 ||
            content.IndexOf('\n') >= 0 ||
            content.IndexOf('\r') >= 0)
        {
            return false;
        }

        if (char.IsWhiteSpace(content[0]) || char.IsWhiteSpace(content[^1]))
        {
            return false;
        }

        return true;
    }

    private static bool IsWordCharacter(char value)
    {
        return char.IsLetterOrDigit(value) || value == '_';
    }

    private sealed record InlinePattern(string Delimiter, string MarkKey, bool IsDouble);
}
