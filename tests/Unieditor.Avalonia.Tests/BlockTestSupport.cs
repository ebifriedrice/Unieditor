using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Presentation;

namespace Unieditor.Avalonia.Tests;

internal static class BlockTestSupport
{
    public static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, AttributeValue?>>();
        foreach (var (key, value) in pairs)
        {
            AttributeValue? node = value switch
            {
                null => null,
                AttributeValue typedValue => typedValue,
                bool boolean => AttributeValue.From(boolean),
                string text => AttributeValue.From(text),
                int number => AttributeValue.From(number),
                _ => throw new ArgumentException("Unsupported test attribute value.", nameof(pairs)),
            };
            entries.Add(new KeyValuePair<string, AttributeValue?>(key, node));
        }

        return Attributes.From(entries, includeNulls: true);
    }

    public static Node TextBlock(
        string type,
        string text,
        Attributes? attributes = null,
        IEnumerable<Node>? children = null,
        string? id = null)
    {
        return new Node(
            type,
            attributes: attributes,
            delta: TextDelta.FromPlainText(text),
            children: children,
            id: id);
    }

    public static Node RichTextBlock(
        string type,
        TextDelta delta,
        Attributes? attributes = null,
        IEnumerable<Node>? children = null,
        string? id = null)
    {
        return new Node(type, attributes: attributes, delta: delta, children: children, id: id);
    }

    public static Node NonTextBlock(
        string type,
        Attributes? attributes = null,
        IEnumerable<Node>? children = null,
        string? id = null)
    {
        return new Node(type, attributes: attributes, children: children, id: id);
    }

    public static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    public static EditorViewModel EditorAt(Document document, NodePath path, int offset)
    {
        return new EditorViewModel(new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, offset))));
    }

    public static Document CreateComplexDocument()
    {
        var inlineDelta = new TextDelta(
            new TextInsert("plain "),
            new TextInsert("bold", Attrs((InlineKeys.Bold, true))),
            new TextInsert("italic", Attrs((InlineKeys.Italic, true))),
            new TextInsert("code", Attrs((InlineKeys.Code, true))),
            new TextInsert("link", Attrs((InlineKeys.Href, "https://example.com"))),
            new TextInsert("decorated", Attrs((InlineKeys.Underline, true), (InlineKeys.Strikethrough, true))),
            new TextInsert("\uFFFC", Attrs((InlineRun.InlineMathKey, "x^2"))));

        var paragraph = RichTextBlock(
            BlockTypes.Paragraph,
            inlineDelta,
            children: [TextBlock(BlockTypes.Paragraph, "nested paragraph")]);

        var headings = new List<Node>();
        for (var level = 1; level <= 6; level++)
        {
            headings.Add(TextBlock(
                BlockTypes.Heading,
                $"Heading {level}",
                Attrs((AttributeKeys.Level, level))));
        }

        var bullet = TextBlock(
            BlockTypes.BulletedList,
            "bullet item",
            children: [TextBlock(BlockTypes.BulletedList, "nested bullet")]);
        var numberedOne = TextBlock(
            BlockTypes.NumberedList,
            "numbered one",
            children: [TextBlock(BlockTypes.NumberedList, "nested number")]);
        var numberedTwo = TextBlock(BlockTypes.NumberedList, "numbered two");
        var checkedTodo = TextBlock(
            BlockTypes.TodoList,
            "checked task",
            Attrs((AttributeKeys.Checked, true)),
            children: [TextBlock(BlockTypes.Paragraph, "todo child")]);
        var openTodo = TextBlock(BlockTypes.TodoList, "open task");
        var quote = TextBlock(
            BlockTypes.Quote,
            "quoted text",
            children: [TextBlock(BlockTypes.Paragraph, "quote child")]);
        var divider = NonTextBlock(BlockTypes.Divider);
        var unsupported = NonTextBlock(
            "card",
            children: [TextBlock(BlockTypes.Paragraph, "callout child")]);

        var blocks = new List<Node> { paragraph };
        blocks.AddRange(headings);
        blocks.Add(bullet);
        blocks.Add(numberedOne);
        blocks.Add(numberedTwo);
        blocks.Add(checkedTodo);
        blocks.Add(openTodo);
        blocks.Add(quote);
        blocks.Add(divider);
        blocks.Add(unsupported);
        return Page(blocks.ToArray());
    }

    public static BlockViewModel FindBlock(EditorViewModel editor, string text)
    {
        return editor.EnumerateBlocks().OfType<TextBlockViewModel>()
            .First(block => block.Content.Text == text);
    }
}
