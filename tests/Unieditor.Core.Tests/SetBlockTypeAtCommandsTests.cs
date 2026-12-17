using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class SetBlockTypeAtCommandsTests
{
    private static AttributeValue? JNode(object? value)
    {
        return value switch
        {
            null => null,
            AttributeValue node => node,
            bool boolean => AttributeValue.From(boolean),
            string text => AttributeValue.From(text),
            int number => AttributeValue.From(number),
            _ => throw new ArgumentException("Unsupported test attribute value."),
        };
    }

    private static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, AttributeValue?>>();
        foreach (var (key, value) in pairs)
        {
            entries.Add(new KeyValuePair<string, AttributeValue?>(key, JNode(value)));
        }

        return Attributes.From(entries, includeNulls: true);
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

    private static Node Paragraph(string text = "", Attributes? attributes = null, IEnumerable<Node>? children = null, string? id = null)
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

    [Fact]
    public void ConvertsTextBlockPreservingIdentityDeltaChildrenAndUnrelatedAttributes()
    {
        var child = Paragraph("Child", id: "child-id");
        var original = Paragraph(
            "Title",
            Attrs((AttributeKeys.Align, "center"), (AttributeKeys.TextDirection, "rtl"), ("custom", "keep")),
            [child],
            id: "block-id");
        var other = Paragraph("Other", id: "other-id");
        var document = Doc(original, other);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 2));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Heading, 3));

        var heading = state.Document.GetNode(new NodePath(0));
        Assert.Equal(BlockTypes.Heading, heading.Type);
        Assert.Equal("block-id", heading.Id);
        Assert.Equal("Title", heading.Delta!.PlainText);
        Assert.Same(child, heading.Children[0]);
        Assert.Equal(3, heading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("center", heading.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("rtl", heading.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("keep", heading.Attributes.GetString("custom"));
        Assert.Same(other, state.Document.GetNode(new NodePath(1)));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.TodoList));

        var todo = state.Document.GetNode(new NodePath(0));
        Assert.Equal(BlockTypes.TodoList, todo.Type);
        Assert.False(todo.Attributes.GetBool(AttributeKeys.Checked, true));
        Assert.False(todo.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.Equal("center", todo.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("keep", todo.Attributes.GetString("custom"));
        Assert.Equal("block-id", todo.Id);
        Assert.Same(child, todo.Children[0]);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(BlockTypes.Heading, state.Document.GetNode(new NodePath(0)).Type);
        Assert.True(state.Undo());
        var restored = state.Document.GetNode(new NodePath(0));
        Assert.Equal(BlockTypes.Paragraph, restored.Type);
        Assert.Equal("center", restored.Attributes.GetString(AttributeKeys.Align));
        Assert.Same(child, restored.Children[0]);
        Assert.Same(original, restored);
        Assert.True(state.Redo());
        Assert.Equal(BlockTypes.Heading, state.Document.GetNode(new NodePath(0)).Type);
        Assert.Equal(selection, state.Selection);
    }

    [Fact]
    public void ConvertsSimpleTextBlocksToCodeAndCalloutPreservingAttributes()
    {
        var document = Doc(
            Paragraph(
                "code",
                Attrs((AttributeKeys.Align, "left"), ("custom", "keep")),
                id: "code-id"),
            Paragraph("callout", id: "callout-id"));
        var state = Collapsed(document, new NodePath(0), 1);

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Code));

        var code = state.Document.GetNode(new NodePath(0));
        Assert.Equal(BlockTypes.Code, code.Type);
        Assert.Equal("code-id", code.Id);
        Assert.Equal("code", code.Delta!.PlainText);
        Assert.Equal("left", code.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("keep", code.Attributes.GetString("custom"));

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(1), BlockTypes.Callout));

        var callout = state.Document.GetNode(new NodePath(1));
        Assert.Equal(BlockTypes.Callout, callout.Type);
        Assert.Equal("callout-id", callout.Id);
        Assert.Equal("callout", callout.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            state.Selection);
    }

    [Fact]
    public void KeepsExistingCheckedStateUpdatesHeadingLevelAndRemovesStaleAttributes()
    {
        var checkedTodo = TextBlock(
            BlockTypes.TodoList,
            "Done",
            Attrs((AttributeKeys.Checked, true), (AttributeKeys.Align, "right"), (AttributeKeys.Language, "csharp"), (AttributeKeys.Icon, "🔥"), (AttributeKeys.BackgroundColor, "#fff")),
            id: "todo-id");
        var heading = TextBlock(
            BlockTypes.Heading,
            "Head",
            Attrs((AttributeKeys.Level, 2), ("custom", "keep")),
            id: "heading-id");
        var document = Doc(checkedTodo, heading);
        var state = Collapsed(document, new NodePath(0), 1);

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Heading));

        var convertedHeading = state.Document.GetNode(new NodePath(0));
        Assert.Equal(BlockTypes.Heading, convertedHeading.Type);
        Assert.Equal(1, convertedHeading.Attributes.GetInt(AttributeKeys.Level));
        Assert.False(convertedHeading.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal("right", convertedHeading.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("todo-id", convertedHeading.Id);

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Heading, 5));
        Assert.Equal(5, state.Document.GetNode(new NodePath(0)).Attributes.GetInt(AttributeKeys.Level));

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(1), BlockTypes.TodoList));
        var convertedTodo = state.Document.GetNode(new NodePath(1));
        Assert.Equal(BlockTypes.TodoList, convertedTodo.Type);
        Assert.False(convertedTodo.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.False(convertedTodo.Attributes.GetBool(AttributeKeys.Checked, true));
        Assert.Equal("keep", convertedTodo.Attributes.GetString("custom"));

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Paragraph, 99));
        var paragraph = state.Document.GetNode(new NodePath(0));
        Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
        Assert.False(paragraph.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.Equal("right", paragraph.Attributes.GetString(AttributeKeys.Align));
    }

    [Fact]
    public void RejectsRootMissingPathsNonTextSourcesAndNonTextTargets()
    {
        var paragraph = Paragraph("Text", id: "p-id");
        var divider = new Node(BlockTypes.Divider, id: "d-id");
        var document = Doc(paragraph, divider);
        var state = Collapsed(document, new NodePath(0), 1);

        Assert.False(BlockCommands.SetBlockTypeAt(state, NodePath.Root, BlockTypes.Heading));
        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(5), BlockTypes.Heading));
        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Divider));
        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Page));
        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(0), "mystery"));
        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(1), BlockTypes.Paragraph));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void RejectsTargetDisallowingChildrenOnlyWhenBlockHasChildren()
    {
        var child = Paragraph("Child", id: "child-id");
        var parent = Paragraph("Parent", children: [child], id: "parent-id");
        var plain = Paragraph("Plain", id: "plain-id");
        var document = Doc(parent, plain);
        var state = Collapsed(document, new NodePath(0), 1);

        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Code));
        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Callout));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(1), BlockTypes.Code));
        Assert.Equal(BlockTypes.Code, state.Document.GetNode(new NodePath(1)).Type);
        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(1), BlockTypes.Callout));
        Assert.Equal(BlockTypes.Callout, state.Document.GetNode(new NodePath(1)).Type);
        Assert.Equal("plain-id", state.Document.GetNode(new NodePath(1)).Id);
    }

    [Fact]
    public void ValidatesHeadingLevelAndNoOpsWhenTypeAndAttributesAlreadyMatch()
    {
        var paragraph = Paragraph("Title", id: "p-id");
        var document = Doc(paragraph);
        var state = Collapsed(document, new NodePath(0), 0);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Heading, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Heading, 7));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Heading, 2));
        var historyCount = state.History.UndoCount;
        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Heading, 2));
        Assert.Equal(historyCount, state.History.UndoCount);
        Assert.Equal(2, state.Document.GetNode(new NodePath(0)).Attributes.GetInt(AttributeKeys.Level));

        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Heading, 4));
        Assert.Equal(4, state.Document.GetNode(new NodePath(0)).Attributes.GetInt(AttributeKeys.Level));
        Assert.True(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Paragraph));
        historyCount = state.History.UndoCount;
        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Paragraph));
        Assert.Equal(historyCount, state.History.UndoCount);
        Assert.Equal(0, state.Selection!.Start.Offset);
        Assert.Equal(new NodePath(0), state.Selection.Start.Path);
    }
}
