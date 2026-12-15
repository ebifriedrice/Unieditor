using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Tests;

internal static class EditingTestHelpers
{
    public static Node Paragraph(string text)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text));
    }

    public static Node Divider()
    {
        return new Node(BlockTypes.Divider);
    }

    public static Document ParagraphDocument(params string[] texts)
    {
        return new Document(new Node(BlockTypes.Page, children: texts.Select(Paragraph)));
    }

    public static Document SingleParagraphDocument(string text = "Hello")
    {
        return ParagraphDocument(text);
    }

    public static Document TwoParagraphDocument(string first = "Hello", string second = "World")
    {
        return ParagraphDocument(first, second);
    }

    public static Document BlankPage()
    {
        return new Document(new Node(BlockTypes.Page));
    }

    public static Transaction TypingInsert(EditorState state, NodePath path, int index, string text)
    {
        var node = state.Document.GetNode(path);
        var delta = node.Delta!.Insert(index, text);
        var transaction = state.CreateTransaction();
        transaction.SetDelta(path, delta);
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, index + text.Length)));
        transaction.HistoryKind = HistoryKind.Typing;
        return transaction;
    }
}
