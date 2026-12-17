using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Input;

/// <summary>
/// Converts a paragraph whose entire text is <c>---</c>, <c>***</c> or <c>___</c> into a
/// divider followed by a fresh empty paragraph when Enter is typed. The original block keeps
/// its identity; the caret moves to the start of the new paragraph.
/// </summary>
public sealed class HorizontalRuleShortcutRule : ICharacterShortcutRule
{
    public string Id => "horizontal-rule";

    public bool TryHandle(CharacterShortcutContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!ContentEditablePolicy.IsSelectionContentEditable(context.State.Document, context.State.Selection))
        {
            return false;
        }

        if (!string.Equals(context.Input, "\n", StringComparison.Ordinal))
        {
            return false;
        }

        if (!context.TryGetCollapsedBlock(out var caret, out var block) ||
            !ContentEditablePolicy.IsParentContentEditable(context.State.Document, caret.Path))
        {
            return false;
        }

        var node = block.Node;
        if (!string.Equals(node.Type, BlockTypes.Paragraph, StringComparison.Ordinal) ||
            node.Children.Count != 0)
        {
            return false;
        }

        var text = node.Delta!.PlainText;
        if (text is not ("---" or "***" or "___"))
        {
            return false;
        }

        var parentPath = caret.Path.Parent;
        if (parentPath is null)
        {
            return false;
        }

        var index = caret.Path.Segments[^1];
        var divider = node
            .WithType(BlockTypes.Divider)
            .WithAttributes(Attributes.Empty)
            .WithoutDelta();
        var paragraph = new Node(BlockTypes.Paragraph, delta: TextDelta.Empty);
        var transaction = context.State.CreateTransaction();
        transaction.SetNode(caret.Path, divider);
        transaction.InsertChildren(parentPath.Value, index + 1, paragraph);
        transaction.SetSelection(DocumentSelection.Collapsed(
            new DocumentPosition(parentPath.Value.Append(index + 1), 0)));
        transaction.HistoryKind = HistoryKind.Structural;
        return context.State.Apply(transaction);
    }
}
