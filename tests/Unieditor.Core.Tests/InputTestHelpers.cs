using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Tests;

internal static class InputTestHelpers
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

    public static Node Paragraph(string text)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text));
    }

    public static Node Paragraph(params (string Text, Attributes? Attributes)[] runs)
    {
        var operations = new List<TextOperation>();
        foreach (var (text, attributes) in runs)
        {
            operations.Add(new TextInsert(text, attributes));
        }

        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromOperations(operations));
    }

    public static Node Block(string type, string text, Attributes? attributes = null)
    {
        return new Node(type, attributes, TextDelta.FromPlainText(text));
    }

    public static Document Page(params Node[] blocks)
    {
        return new Document(new Node(BlockTypes.Page, children: blocks));
    }

    public static EditorState StateAt(
        Document document,
        int offset,
        NodePath? path = null,
        Blocks.BlockRegistry? registry = null)
    {
        return new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(path ?? new NodePath(0), offset)),
            registry);
    }
}
