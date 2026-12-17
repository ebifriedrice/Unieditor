using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Input;

/// <summary>
/// Converts dollar-delimited text into an inline math atom when the closing <c>$</c> is
/// typed. The rule looks backward from the caret for the nearest valid unescaped opener on
/// the same logical line, requires non-empty content without dollar signs or newlines whose
/// edges are not whitespace, and replaces the delimited span with a single U+FFFC placeholder
/// carrying the LaTeX source in the <c>inline_math</c> attribute.
/// </summary>
public sealed class InlineMathShortcutRule : ICharacterShortcutRule
{
    private const char Delimiter = '$';

    public string Id => "inline-math";

    public bool TryHandle(CharacterShortcutContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!ContentEditablePolicy.IsSelectionContentEditable(context.State.Document, context.State.Selection))
        {
            return false;
        }

        if (!string.Equals(context.Input, "$", StringComparison.Ordinal))
        {
            return false;
        }

        if (!context.TryGetCollapsedBlock(out var caret, out var block))
        {
            return false;
        }

        var delta = block.Node.Delta!;
        var text = delta.PlainText;
        var offset = Math.Clamp(caret.Offset, 0, text.Length);
        var combined = text.Substring(0, offset) + Delimiter;
        var closingIndex = combined.Length - 1;
        if (IsEscaped(combined, closingIndex))
        {
            return false;
        }

        if (!TryFindOpener(combined, closingIndex, out var openerIndex, out var content))
        {
            return false;
        }

        var prefix = delta.Slice(0, openerIndex);
        var suffix = delta.Slice(offset, delta.Length - offset);
        var atom = new TextInsert(InlineMathFormat.Placeholder, InlineMathFormat.CreateAttributes(content));
        var operations = new List<TextOperation>(prefix.Operations.Count + 1 + suffix.Operations.Count);
        operations.AddRange(prefix.Operations);
        operations.Add(atom);
        operations.AddRange(suffix.Operations);
        var updated = TextDelta.FromOperations(operations);

        var transaction = context.State.CreateTransaction();
        transaction.SetDelta(caret.Path, updated);
        transaction.SetSelection(DocumentSelection.Collapsed(
            new DocumentPosition(caret.Path, openerIndex + 1)));
        transaction.HistoryKind = HistoryKind.Structural;
        return context.State.Apply(transaction);
    }

    private static bool TryFindOpener(
        string combined,
        int closingIndex,
        out int openerIndex,
        out string content)
    {
        openerIndex = -1;
        content = string.Empty;
        for (var i = closingIndex - 1; i >= 0; i--)
        {
            var character = combined[i];
            if (character is '\n' or '\r')
            {
                break;
            }

            if (character != Delimiter || IsEscaped(combined, i))
            {
                continue;
            }

            var contentStart = i + 1;
            var contentLength = closingIndex - contentStart;
            if (contentLength <= 0)
            {
                continue;
            }

            var candidate = combined.Substring(contentStart, contentLength);
            if (candidate.IndexOf(Delimiter) >= 0 ||
                candidate.IndexOf('\n') >= 0 ||
                candidate.IndexOf('\r') >= 0)
            {
                continue;
            }

            if (char.IsWhiteSpace(candidate[0]) || char.IsWhiteSpace(candidate[^1]))
            {
                continue;
            }

            openerIndex = i;
            content = candidate;
            return true;
        }

        return false;
    }

    private static bool IsEscaped(string text, int index)
    {
        var backslashes = 0;
        for (var i = index - 1; i >= 0 && text[i] == '\\'; i--)
        {
            backslashes++;
        }

        return (backslashes & 1) == 1;
    }
}
