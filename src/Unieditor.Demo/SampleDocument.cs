using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Text;

namespace Unieditor.Demo;

internal static class SampleDocument
{
    public static Document Create()
    {
        var nodes = new Node[]
        {
            Heading(1, "Unieditor Demo"),
            new Node(
                BlockTypes.Paragraph,
                delta: new TextDelta(
                    new TextInsert("Build documents with "),
                    new TextInsert("bold", Attrs((InlineKeys.Bold, true))),
                    new TextInsert(", "),
                    new TextInsert("italic", Attrs((InlineKeys.Italic, true))),
                    new TextInsert(", "),
                    new TextInsert("underline", Attrs((InlineKeys.Underline, true))),
                    new TextInsert(", "),
                    new TextInsert("strikethrough", Attrs((InlineKeys.Strikethrough, true))),
                    new TextInsert(", "),
                    new TextInsert("inline code", Attrs((InlineKeys.Code, true))),
                    new TextInsert(", "),
                    new TextInsert("a link", Attrs((InlineKeys.Href, "https://example.com/docs"))),
                    new TextInsert(", "),
                    new TextInsert("colored text", Attrs((InlineKeys.FontColor, "#0F766E"))),
                    new TextInsert(", "),
                    new TextInsert("highlighted text", Attrs((InlineKeys.BgColor, "#FDE68A"))),
                    new TextInsert("."))),
            Heading(2, "Lists and structure"),
            new Node(
                BlockTypes.BulletedList,
                delta: TextDelta.FromPlainText("Plan the editor surface"),
                children:
                [
                    new Node(
                        BlockTypes.BulletedList,
                        delta: TextDelta.FromPlainText("Nested items stay under their parent")),
                ]),
            new Node(BlockTypes.NumberedList, delta: TextDelta.FromPlainText("Type to edit blocks")),
            new Node(BlockTypes.NumberedList, delta: TextDelta.FromPlainText("Select text to open the toolbar")),
            new Node(
                BlockTypes.TodoList,
                attributes: Attrs((AttributeKeys.Checked, true)),
                delta: TextDelta.FromPlainText("Wire the demo shell")),
            new Node(
                BlockTypes.TodoList,
                attributes: Attrs((AttributeKeys.Checked, false)),
                delta: TextDelta.FromPlainText("Publish the Android build")),
            new Node(
                BlockTypes.Quote,
                delta: new TextDelta(
                    new TextInsert("Good tools get "),
                    new TextInsert("out of the way", Attrs((InlineKeys.Italic, true))),
                    new TextInsert(" of the writing."))),
            new Node(BlockTypes.Divider),
            Heading(3, "Keep writing"),
            new Node(
                BlockTypes.Paragraph,
                delta: TextDelta.FromPlainText(
                    "This sample is editable. Highlight text to format it, or save the document as JSON.")),
            new Node(
                BlockTypes.Paragraph,
                delta: TextDelta.Empty),
        };

        return new Document(new Node(BlockTypes.Page, children: nodes));
    }

    private static Node Heading(int level, string text)
    {
        return new Node(
            BlockTypes.Heading,
            attributes: Attrs((AttributeKeys.Level, level)),
            delta: TextDelta.FromPlainText(text));
    }

    private static Attributes Attrs(params (string Key, object Value)[] pairs)
    {
        var entries = new KeyValuePair<string, JsonNode?>[pairs.Length];
        for (var i = 0; i < pairs.Length; i++)
        {
            var (key, value) = pairs[i];
            JsonNode? node = value switch
            {
                bool boolean => JsonValue.Create(boolean),
                int number => JsonValue.Create(number),
                string text => JsonValue.Create(text),
                _ => throw new ArgumentException($"Unsupported sample attribute value for '{key}'.", nameof(pairs)),
            };
            entries[i] = new KeyValuePair<string, JsonNode?>(key, node);
        }

        return Attributes.From(entries);
    }
}
