using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class BlockCommandsTests
{
    private static JsonNode? JNode(object? value)
    {
        return value switch
        {
            null => null,
            JsonNode node => node,
            bool boolean => JsonValue.Create(boolean),
            string text => JsonValue.Create(text),
            int number => JsonValue.Create(number),
            _ => throw new ArgumentException("Unsupported test attribute value."),
        };
    }

    private static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, JsonNode?>>();
        foreach (var (key, value) in pairs)
        {
            entries.Add(new KeyValuePair<string, JsonNode?>(key, JNode(value)));
        }

        return Attributes.From(entries);
    }

    private static Node TextBlock(
        string type,
        string text = "",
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

    private static Node Paragraph(
        string text = "",
        Attributes? attributes = null,
        IEnumerable<Node>? children = null,
        string? id = null)
    {
        return TextBlock(BlockTypes.Paragraph, text, attributes, children, id);
    }

    private static Document Doc(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    private static EditorState Collapsed(Document document, NodePath path, int offset)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    private static EditorState Ranged(
        Document document,
        NodePath startPath,
        int startOffset,
        NodePath endPath,
        int endOffset)
    {
        return new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(startPath, startOffset),
                new DocumentPosition(endPath, endOffset)));
    }

    private static BlockRegistry RegistryWith(params BlockDefinition[] definitions)
    {
        var registry = BlockRegistry.CreateDefault();
        foreach (var definition in definitions)
        {
            registry.Register(definition);
        }

        return registry;
    }

    private static BlockDefinition TextDefinition(
        string type,
        bool allowsChildren = true,
        bool isIndentable = true,
        bool isChecklist = false)
    {
        return new BlockDefinition
        {
            Type = type,
            IsTextBlock = true,
            AllowsChildren = allowsChildren,
            IsIndentable = isIndentable,
            IsListLike = isChecklist,
            IsChecklist = isChecklist,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = type,
        };
    }

    [Fact]
    public void SetBlockTypeConvertsParagraphAndHeadingPreservingIdentityChildrenAndUnknownAttributes()
    {
        var unknown = JsonNode.Parse("""{"nested":true}""")!;
        var attributes = Attrs(
            (AttributeKeys.Align, "center"),
            (AttributeKeys.TextDirection, "rtl"),
            ("unknown", unknown));
        var child = Paragraph("Child", id: "child-id");
        var original = Paragraph("Title", attributes, [child], id: "block-id");
        var document = Doc(original);
        var path = new NodePath(0);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(path, 2));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.SetBlockType(state, BlockTypes.Heading));

        var heading = state.Document.GetNode(path);
        Assert.Equal(BlockTypes.Heading, heading.Type);
        Assert.Equal("block-id", heading.Id);
        Assert.Equal("Title", heading.Delta!.PlainText);
        Assert.Same(child, heading.Children[0]);
        Assert.Equal(1, heading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("center", heading.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("rtl", heading.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.True(JsonNode.DeepEquals(unknown, heading.Attributes.Get("unknown")));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(BlockCommands.SetBlockType(state, BlockTypes.Heading, 3));
        heading = state.Document.GetNode(path);
        Assert.Equal(3, heading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("block-id", heading.Id);
        Assert.Same(child, heading.Children[0]);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(2, state.History.UndoCount);

        Assert.False(BlockCommands.SetBlockType(state, BlockTypes.Heading, 3));
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(BlockCommands.SetBlockType(state, BlockTypes.Paragraph));
        var paragraph = state.Document.GetNode(path);
        Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
        Assert.False(paragraph.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.Equal("center", paragraph.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("rtl", paragraph.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.True(JsonNode.DeepEquals(unknown, paragraph.Attributes.Get("unknown")));
        Assert.Equal("block-id", paragraph.Id);
        Assert.Same(child, paragraph.Children[0]);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(3, state.History.UndoCount);

        var documentBeforeValidation = state.Document;
        Assert.Throws<ArgumentOutOfRangeException>(
            () => BlockCommands.SetBlockType(state, BlockTypes.Heading, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => BlockCommands.SetBlockType(state, BlockTypes.Heading, 7));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => BlockCommands.SetBlockType(state, BlockTypes.Heading, -1));
        Assert.Same(documentBeforeValidation, state.Document);
        Assert.Equal(3, state.History.UndoCount);

        Assert.True(BlockCommands.SetBlockType(state, BlockTypes.BulletedList, 99));
        Assert.Equal(BlockTypes.BulletedList, state.Document.GetNode(path).Type);
    }

    [Fact]
    public void SetBlockTypeManagesLevelAndCheckedWhilePreservingOtherBlockAttributes()
    {
        var paragraph = Paragraph(
            "Task",
            Attrs((AttributeKeys.Align, "left"), ("custom", "keep")));
        var todoChecked = TextBlock(
            BlockTypes.TodoList,
            "Done",
            Attrs((AttributeKeys.Checked, true), (AttributeKeys.Align, "right")));
        var todoMissing = TextBlock(
            BlockTypes.TodoList,
            "Missing",
            Attrs((AttributeKeys.Align, "center")));
        var heading = TextBlock(
            BlockTypes.Heading,
            "Head",
            Attrs((AttributeKeys.Level, 2), ("custom", "keep")));
        var document = Doc(paragraph, todoChecked, todoMissing, heading);

        var first = Collapsed(document, new NodePath(0), 1);
        Assert.True(BlockCommands.SetBlockType(first, BlockTypes.TodoList));
        var converted = first.Document.GetNode(new NodePath(0));
        Assert.Equal(BlockTypes.TodoList, converted.Type);
        Assert.False(converted.Attributes.GetBool(AttributeKeys.Checked, true));
        Assert.Equal("left", converted.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("keep", converted.Attributes.GetString("custom"));

        var second = Collapsed(document, new NodePath(1), 1);
        Assert.False(BlockCommands.SetBlockType(second, BlockTypes.TodoList));
        Assert.Equal(0, second.History.UndoCount);
        Assert.True(second.Document.GetNode(new NodePath(1)).Attributes.GetBool(AttributeKeys.Checked));
        Assert.True(BlockCommands.SetBlockType(second, BlockTypes.BulletedList));
        converted = second.Document.GetNode(new NodePath(1));
        Assert.Equal(BlockTypes.BulletedList, converted.Type);
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal("right", converted.Attributes.GetString(AttributeKeys.Align));

        var third = Collapsed(document, new NodePath(2), 1);
        Assert.True(BlockCommands.SetBlockType(third, BlockTypes.TodoList));
        Assert.False(third.Document.GetNode(new NodePath(2)).Attributes.GetBool(AttributeKeys.Checked, true));
        Assert.True(BlockCommands.SetBlockType(third, BlockTypes.Paragraph));
        converted = third.Document.GetNode(new NodePath(2));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal("center", converted.Attributes.GetString(AttributeKeys.Align));

        var fourth = Collapsed(document, new NodePath(3), 1);
        Assert.True(BlockCommands.SetBlockType(fourth, BlockTypes.TodoList, 5));
        converted = fourth.Document.GetNode(new NodePath(3));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.False(converted.Attributes.GetBool(AttributeKeys.Checked, true));
        Assert.Equal("keep", converted.Attributes.GetString("custom"));
    }
}
