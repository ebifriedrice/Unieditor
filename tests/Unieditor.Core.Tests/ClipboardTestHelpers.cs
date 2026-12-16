using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

internal static class ClipboardTestHelpers
{
    public static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, JsonNode?>>();
        foreach (var (key, value) in pairs)
        {
            JsonNode? node = value switch
            {
                null => null,
                bool boolean => JsonValue.Create(boolean),
                string text => JsonValue.Create(text),
                int number => JsonValue.Create(number),
                _ => throw new ArgumentException("Unsupported test attribute value."),
            };
            entries.Add(new KeyValuePair<string, JsonNode?>(key, node));
        }

        return Attributes.From(entries, includeNulls: true);
    }

    public static Node Paragraph(params (string Text, Attributes? Attributes)[] runs)
    {
        if (runs.Length == 0)
        {
            return new Node(BlockTypes.Paragraph, delta: TextDelta.Empty);
        }

        var operations = new List<TextOperation>();
        foreach (var (text, attributes) in runs)
        {
            operations.Add(new TextInsert(text, attributes));
        }

        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromOperations(operations));
    }

    public static Node Paragraph(string text, string type = BlockTypes.Paragraph)
    {
        return new Node(type, delta: TextDelta.FromPlainText(text));
    }

    public static Node TextNode(string type, params (string Text, Attributes? Attributes)[] runs)
    {
        var operations = new List<TextOperation>();
        foreach (var (text, attributes) in runs)
        {
            operations.Add(new TextInsert(text, attributes));
        }

        return new Node(type, delta: TextDelta.FromOperations(operations));
    }

    public static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    public static EditorState State(
        Document document,
        NodePath startPath,
        int startOffset,
        NodePath endPath,
        int endOffset,
        BlockRegistry? registry = null)
    {
        return new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(startPath, startOffset),
                new DocumentPosition(endPath, endOffset)),
            registry);
    }

    public static EditorState Caret(Document document, NodePath path, int offset, BlockRegistry? registry = null)
    {
        return new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(path, offset)),
            registry);
    }

    public static Document ParseRich(ClipboardPayload payload, BlockRegistry? registry = null)
    {
        Assert.False(string.IsNullOrWhiteSpace(payload.RichJson));
        return DocumentJson.Deserialize(payload.RichJson!, registry ?? BlockRegistry.CreateDefault());
    }
}
