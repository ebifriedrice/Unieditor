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

    [Fact]
    public void SetBlockTypeUsesCaretBlockAndConvertsEmptyTextBlocks()
    {
        var document = Doc(Paragraph("A"), Paragraph(), Paragraph("B"));
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.SetBlockType(state, BlockTypes.Heading, 2));

        Assert.Equal(BlockTypes.Paragraph, state.Document.GetNode(new NodePath(0)).Type);
        var emptyHeading = state.Document.GetNode(new NodePath(1));
        Assert.Equal(BlockTypes.Heading, emptyHeading.Type);
        Assert.Equal(2, emptyHeading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal(0, emptyHeading.Delta!.Length);
        Assert.Equal(BlockTypes.Paragraph, state.Document.GetNode(new NodePath(2)).Type);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        var noSelection = new EditorState(EditingTestHelpers.BlankPage());
        Assert.Null(noSelection.Selection);
        Assert.False(BlockCommands.SetBlockType(noSelection, BlockTypes.Heading));
    }

    [Fact]
    public void SetBlockTypeConvertsAllIntersectingTextBlocksAndRejectsInvalidTargets()
    {
        var document = Doc(
            Paragraph("A"),
            new Node(BlockTypes.Divider),
            TextBlock(BlockTypes.BulletedList, "B"),
            TextBlock(BlockTypes.Heading, "C", Attrs((AttributeKeys.Level, 2))));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 0),
            new DocumentPosition(new NodePath(3), 1));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.SetBlockType(state, BlockTypes.Paragraph));

        Assert.Equal(BlockTypes.Paragraph, state.Document.GetNode(new NodePath(0)).Type);
        Assert.Equal(BlockTypes.Divider, state.Document.GetNode(new NodePath(1)).Type);
        var list = state.Document.GetNode(new NodePath(2));
        Assert.Equal(BlockTypes.Paragraph, list.Type);
        Assert.False(list.Attributes.ContainsKey(AttributeKeys.Level));
        var heading = state.Document.GetNode(new NodePath(3));
        Assert.Equal(BlockTypes.Paragraph, heading.Type);
        Assert.False(heading.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(4, state.Document.Root.Children.Count);
        Assert.False(BlockCommands.SetBlockType(state, BlockTypes.Paragraph));
        Assert.Equal(1, state.History.UndoCount);

        var documentBeforeRejects = state.Document;
        var undoCount = state.History.UndoCount;
        Assert.False(BlockCommands.SetBlockType(state, BlockTypes.Divider));
        Assert.False(BlockCommands.SetBlockType(state, BlockTypes.Page));
        Assert.False(BlockCommands.SetBlockType(state, "mystery"));
        Assert.Same(documentBeforeRejects, state.Document);
        Assert.Equal(undoCount, state.History.UndoCount);
    }

    [Fact]
    public void SetBlockTypeRejectsTargetThatDisallowsChildrenWhenBlocksHaveChildren()
    {
        var registry = RegistryWith(
            TextDefinition("callout_locked", allowsChildren: false),
            TextDefinition("callout_container", allowsChildren: true));
        var child = Paragraph("Child", id: "child-id");
        var parent = Paragraph("Parent", children: [child], id: "parent-id");
        var plain = Paragraph("Plain", id: "plain-id");
        var document = Doc(parent, plain);

        var withChildren = new EditorState(
            document,
            new DocumentSelection(new DocumentPosition(new NodePath(0), 0), new DocumentPosition(new NodePath(1), 1)),
            registry);
        Assert.False(BlockCommands.SetBlockType(withChildren, "callout_locked"));
        Assert.Same(document, withChildren.Document);
        Assert.Equal(0, withChildren.History.UndoCount);

        var singleParent = new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            registry);
        Assert.False(BlockCommands.SetBlockType(singleParent, "callout_locked"));
        Assert.Same(document, singleParent.Document);

        var singlePlain = new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            registry);
        Assert.True(BlockCommands.SetBlockType(singlePlain, "callout_locked"));
        var converted = singlePlain.Document.GetNode(new NodePath(1));
        Assert.Equal("callout_locked", converted.Type);
        Assert.Equal("plain-id", converted.Id);
        Assert.Empty(converted.Children);

        Assert.True(BlockCommands.SetBlockType(singleParent, "callout_container"));
        var container = singleParent.Document.GetNode(new NodePath(0));
        Assert.Equal("callout_container", container.Type);
        Assert.Equal("parent-id", container.Id);
        Assert.Same(child, container.Children[0]);
    }

    [Fact]
    public void ToggleTodoFlipsCheckedPreservingOtherStateAndSupportsUndoRedo()
    {
        var attributes = Attrs((AttributeKeys.Align, "center"), ("unknown", "keep"));
        var child = Paragraph("Child", id: "child-id");
        var todo = TextBlock(BlockTypes.TodoList, "Task", attributes, [child], id: "todo-id");
        var document = Doc(todo);
        var path = new NodePath(0);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(path, 2));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.CanToggleTodo(state, path));
        Assert.True(BlockCommands.ToggleTodo(state, path));

        var toggled = state.Document.GetNode(path);
        Assert.Equal("todo-id", toggled.Id);
        Assert.Equal("Task", toggled.Delta!.PlainText);
        Assert.Same(child, toggled.Children[0]);
        Assert.True(toggled.Attributes.GetBool(AttributeKeys.Checked));
        Assert.Equal("center", toggled.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("keep", toggled.Attributes.GetString("unknown"));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(BlockCommands.ToggleTodo(state, path));
        Assert.False(state.Document.GetNode(path).Attributes.GetBool(AttributeKeys.Checked));
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.True(state.Document.GetNode(path).Attributes.GetBool(AttributeKeys.Checked));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.False(state.Document.GetNode(path).Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(state.Redo());
        Assert.True(state.Document.GetNode(path).Attributes.GetBool(AttributeKeys.Checked));
        Assert.True(state.Redo());
        Assert.False(state.Document.GetNode(path).Attributes.GetBool(AttributeKeys.Checked));
    }

    [Fact]
    public void ToggleTodoOnlyAcceptsTextChecklistBlocks()
    {
        var registry = RegistryWith(TextDefinition("custom_todo", isChecklist: true));
        var document = Doc(
            TextBlock(BlockTypes.TodoList, "Checked", Attrs((AttributeKeys.Checked, true))),
            Paragraph("Plain"),
            new Node(BlockTypes.Divider),
            new Node(BlockTypes.TodoList),
            TextBlock("custom_todo", "Custom"));
        var state = new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            registry);

        Assert.True(BlockCommands.CanToggleTodo(state, new NodePath(0)));
        Assert.True(BlockCommands.ToggleTodo(state, new NodePath(0)));
        Assert.False(state.Document.GetNode(new NodePath(0)).Attributes.GetBool(AttributeKeys.Checked));

        Assert.False(BlockCommands.CanToggleTodo(state, new NodePath(1)));
        Assert.False(BlockCommands.ToggleTodo(state, new NodePath(1)));
        Assert.False(BlockCommands.CanToggleTodo(state, new NodePath(2)));
        Assert.False(BlockCommands.ToggleTodo(state, new NodePath(2)));
        Assert.False(BlockCommands.CanToggleTodo(state, new NodePath(3)));
        Assert.False(BlockCommands.ToggleTodo(state, new NodePath(3)));
        Assert.False(BlockCommands.CanToggleTodo(state, NodePath.Root));
        Assert.False(BlockCommands.CanToggleTodo(state, new NodePath(99)));
        Assert.False(BlockCommands.ToggleTodo(state, new NodePath(99)));

        Assert.True(BlockCommands.CanToggleTodo(state, new NodePath(4)));
        Assert.True(BlockCommands.ToggleTodo(state, new NodePath(4)));
        Assert.True(state.Document.GetNode(new NodePath(4)).Attributes.GetBool(AttributeKeys.Checked));

        var unknownRegistryNode = new EditorState(
            Doc(TextBlock("mystery", "Unknown")),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)));
        Assert.False(BlockCommands.CanToggleTodo(unknownRegistryNode, new NodePath(0)));
        Assert.False(BlockCommands.ToggleTodo(unknownRegistryNode, new NodePath(0)));
    }

    [Fact]
    public void IndentMovesSingleBlockWithChildrenAfterPreviousSiblingsChildrenAndUndoes()
    {
        var a1 = Paragraph("A1", id: "a1-id");
        var b1 = Paragraph("B1", id: "b1-id");
        var a = Paragraph("A", children: [a1], id: "a-id");
        var b = Paragraph("Bb", children: [b1], id: "b-id");
        var c = TextBlock(BlockTypes.BulletedList, "C", id: "c-id");
        var d = Paragraph("D", id: "d-id");
        var document = Doc(a, b, c, d);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 1));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.CanIndent(state));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(BlockCommands.Indent(state));

        var root = state.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Equal("a-id", root.Children[0].Id);
        Assert.Equal("c-id", root.Children[1].Id);
        Assert.Equal("d-id", root.Children[2].Id);
        Assert.Equal(2, root.Children[0].Children.Count);
        Assert.Equal("a1-id", root.Children[0].Children[0].Id);
        Assert.Equal("b-id", root.Children[0].Children[1].Id);
        Assert.Same(b1, root.Children[0].Children[1].Children[0]);
        Assert.Equal("b-id", state.Document.GetNode(new NodePath(0, 1)).Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(state.Redo());
        Assert.Equal("b-id", state.Document.GetNode(new NodePath(0, 1)).Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1), 1)),
            state.Selection);
    }

    [Fact]
    public void IndentMovesMultipleBlocksInOrderAndMapsRangeSelectionEndpoints()
    {
        var a1 = Paragraph("A1", id: "a1-id");
        var a = Paragraph("A", children: [a1], id: "a-id");
        var b = Paragraph("BB", id: "b-id");
        var c = TextBlock(BlockTypes.BulletedList, "CC", id: "c-id");
        var d = Paragraph("DD", id: "d-id");
        var document = Doc(a, b, c, d);
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(1), 0),
            new DocumentPosition(new NodePath(2), 1));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.Indent(state));

        var root = state.Document.Root;
        Assert.Equal(2, root.Children.Count);
        Assert.Equal(3, root.Children[0].Children.Count);
        Assert.Equal("a1-id", root.Children[0].Children[0].Id);
        Assert.Equal("b-id", root.Children[0].Children[1].Id);
        Assert.Equal("c-id", root.Children[0].Children[2].Id);
        Assert.Equal("d-id", root.Children[1].Id);
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0, 1), 0),
                new DocumentPosition(new NodePath(0, 2), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void IndentEnforcesFirstChildPreviousSiblingAndIndentableBlockPreconditions()
    {
        var document = Doc(Paragraph("A"), Paragraph("B"));
        var firstChild = Collapsed(document, new NodePath(0), 0);
        Assert.False(BlockCommands.CanIndent(firstChild));
        Assert.False(BlockCommands.Indent(firstChild));
        Assert.Same(document, firstChild.Document);
        Assert.Equal(0, firstChild.History.UndoCount);

        var dividerDocument = Doc(new Node(BlockTypes.Divider), Paragraph("B"));
        var afterDivider = Collapsed(dividerDocument, new NodePath(1), 0);
        Assert.False(BlockCommands.CanIndent(afterDivider));
        Assert.False(BlockCommands.Indent(afterDivider));
        Assert.Same(dividerDocument, afterDivider.Document);

        var headingDocument = Doc(
            Paragraph("A"),
            TextBlock(BlockTypes.Heading, "H", Attrs((AttributeKeys.Level, 1))));
        var headingState = Collapsed(headingDocument, new NodePath(1), 0);
        Assert.False(BlockCommands.CanIndent(headingState));
        Assert.False(BlockCommands.Indent(headingState));
        Assert.Same(headingDocument, headingState.Document);

        var headingPreviousDocument = Doc(TextBlock(BlockTypes.Heading, "H"), Paragraph("P"));
        var underHeading = Collapsed(headingPreviousDocument, new NodePath(1), 0);
        Assert.True(BlockCommands.CanIndent(underHeading));
        Assert.True(BlockCommands.Indent(underHeading));
        Assert.Equal(BlockTypes.Paragraph, underHeading.Document.GetNode(new NodePath(0, 0)).Type);
    }

    [Fact]
    public void IndentMovesNestedSubtreesAndTrimsSelectionToFirstParent()
    {
        var a1 = Paragraph("A1", id: "a1-id");
        var a = Paragraph("AA", children: [a1], id: "a-id");
        var b = Paragraph("BB", id: "b-id");
        var document = Doc(Paragraph("Prev"), a, b);
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(1), 1),
            new DocumentPosition(new NodePath(2), 1));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.CanIndent(state));
        Assert.True(BlockCommands.Indent(state));

        var root = state.Document.Root;
        Assert.Single(root.Children);
        Assert.Equal("Prev", root.Children[0].Delta!.PlainText);
        Assert.Equal(2, root.Children[0].Children.Count);
        Assert.Equal("a-id", root.Children[0].Children[0].Id);
        Assert.Equal("b-id", root.Children[0].Children[1].Id);
        Assert.Equal("a1-id", root.Children[0].Children[0].Children[0].Id);
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0, 0), 1),
                new DocumentPosition(new NodePath(0, 1), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        var grandA = Paragraph("GrandA", id: "grand-a");
        var grandB = Paragraph("GrandB", id: "grand-b");
        var child = TextBlock(BlockTypes.BulletedList, "Child", children: [grandA, grandB], id: "child-id");
        var nestedDocument = Doc(Paragraph("Root", children: [child]));
        var nestedSelection = new DocumentSelection(
            new DocumentPosition(new NodePath(0, 0, 1), 0),
            new DocumentPosition(new NodePath(0, 0, 1), 2));
        var nested = new EditorState(nestedDocument, nestedSelection);

        Assert.True(BlockCommands.CanIndent(nested));
        Assert.True(BlockCommands.Indent(nested));

        var movedGrandB = nested.Document.GetNode(new NodePath(0, 0, 0, 0));
        Assert.Equal("grand-b", movedGrandB.Id);
        Assert.Equal("GrandB", movedGrandB.Delta!.PlainText);
        Assert.Equal("grand-a", nested.Document.GetNode(new NodePath(0, 0, 0)).Id);
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0, 0, 0, 0), 0),
                new DocumentPosition(new NodePath(0, 0, 0, 0), 2)),
            nested.Selection);
    }

    [Fact]
    public void IndentMapsSelectionEndpointInsideMovedSubtreeAndIgnoresDeeperBlocks()
    {
        var a1 = Paragraph("A1", id: "a1-id");
        var a = Paragraph("AA", children: [a1], id: "a-id");
        var document = Doc(Paragraph("Prev", id: "prev-id"), a);
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(1), 1),
            new DocumentPosition(new NodePath(1, 0), 1));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.CanIndent(state));
        Assert.True(BlockCommands.Indent(state));

        var root = state.Document.Root;
        Assert.Single(root.Children);
        Assert.Equal("prev-id", root.Children[0].Id);
        Assert.Equal("a-id", root.Children[0].Children[0].Id);
        Assert.Equal("a1-id", root.Children[0].Children[0].Children[0].Id);
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0, 0), 1),
                new DocumentPosition(new NodePath(0, 0, 0), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void OutdentMovesSingleAndMultipleBlocksAfterParentPreservingChildrenAndSelection()
    {
        var b = Paragraph("BB", children: [Paragraph("B1", id: "b1-id")], id: "b-id");
        var c = TextBlock(BlockTypes.BulletedList, "CC", id: "c-id");
        var d = Paragraph("DD", id: "d-id");
        var a = Paragraph("AA", children: [b, c, d], id: "a-id");
        var e = Paragraph("EE", id: "e-id");
        var document = Doc(a, e);

        var singleSelection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0), 1));
        var single = new EditorState(document, singleSelection);
        Assert.True(BlockCommands.CanOutdent(single));
        Assert.True(BlockCommands.Outdent(single));

        var root = single.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Equal("a-id", root.Children[0].Id);
        Assert.Equal("b-id", root.Children[1].Id);
        Assert.Equal("e-id", root.Children[2].Id);
        Assert.Equal(2, root.Children[0].Children.Count);
        Assert.Equal("c-id", root.Children[0].Children[0].Id);
        Assert.Equal("d-id", root.Children[0].Children[1].Id);
        Assert.Equal("b1-id", root.Children[1].Children[0].Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 1)),
            single.Selection);
        Assert.Equal(HistoryKind.Structural, single.History.UndoEntries[^1].Kind);

        Assert.True(single.Undo());
        Assert.Same(document, single.Document);
        Assert.Equal(singleSelection, single.Selection);
        Assert.True(single.Redo());
        Assert.Equal("b-id", single.Document.GetNode(new NodePath(1)).Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 1)),
            single.Selection);

        var multiSelection = new DocumentSelection(
            new DocumentPosition(new NodePath(0, 0), 1),
            new DocumentPosition(new NodePath(0, 1), 1));
        var multi = new EditorState(document, multiSelection);
        Assert.True(BlockCommands.Outdent(multi));

        root = multi.Document.Root;
        Assert.Equal(4, root.Children.Count);
        Assert.Equal("a-id", root.Children[0].Id);
        Assert.Equal("b-id", root.Children[1].Id);
        Assert.Equal("c-id", root.Children[2].Id);
        Assert.Equal("e-id", root.Children[3].Id);
        Assert.Equal("d-id", root.Children[0].Children[0].Id);
        Assert.Equal("b1-id", root.Children[1].Children[0].Id);
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(1), 1),
                new DocumentPosition(new NodePath(2), 1)),
            multi.Selection);
        Assert.Equal(1, multi.History.UndoCount);
    }

    [Fact]
    public void OutdentRejectsTopLevelBlocksAndRemapsSiblingEndpointsOutsideTheMovedRun()
    {
        var topLevel = Doc(Paragraph("A"), Paragraph("B"));
        var topState = Collapsed(topLevel, new NodePath(1), 0);
        Assert.False(BlockCommands.CanOutdent(topState));
        Assert.False(BlockCommands.Outdent(topState));
        Assert.Same(topLevel, topState.Document);
        Assert.Equal(0, topState.History.UndoCount);

        var noSelection = new EditorState(EditingTestHelpers.BlankPage());
        Assert.False(BlockCommands.CanOutdent(noSelection));
        Assert.False(BlockCommands.Outdent(noSelection));

        var b = Paragraph("BB", id: "b-id");
        var container = new Node(BlockTypes.Table, children: [b], id: "table-id");
        var e = Paragraph("EE", id: "e-id");
        var document = Doc(container, e);
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0, 0), 1),
            new DocumentPosition(new NodePath(1), 1));
        var state = new EditorState(document, selection);

        Assert.True(BlockCommands.CanOutdent(state));
        Assert.True(BlockCommands.Outdent(state));

        var root = state.Document.Root;
        Assert.Equal(3, root.Children.Count);
        Assert.Equal("table-id", root.Children[0].Id);
        Assert.Equal("b-id", root.Children[1].Id);
        Assert.Equal("e-id", root.Children[2].Id);
        Assert.Empty(root.Children[0].Children);
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(1), 1),
                new DocumentPosition(new NodePath(2), 1)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Same(document, state.Document);
        Assert.Equal(selection, state.Selection);
        Assert.True(state.Redo());
        Assert.Equal("b-id", state.Document.GetNode(new NodePath(1)).Id);
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(1), 1),
                new DocumentPosition(new NodePath(2), 1)),
            state.Selection);
    }

    [Fact]
    public void CanIndentAndCanOutdentRejectRunsContainingNonIndentableOrCustomBlocksCorrectly()
    {
        var callout = TextDefinition("callout", allowsChildren: true, isIndentable: true);
        var special = TextDefinition("special", allowsChildren: true, isIndentable: false);
        var registry = RegistryWith(callout, special);

        var heading = TextBlock(BlockTypes.Heading, "H", Attrs((AttributeKeys.Level, 1)));
        var first = Paragraph("P", id: "p-id");
        var nestedSpecial = TextBlock("special", "S");
        var third = Paragraph("Q");
        var container = Paragraph("Parent", children: [first, heading, third]);
        var document = Doc(container);
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0, 0), 0),
            new DocumentPosition(new NodePath(0, 2), 1));
        var state = new EditorState(document, selection, registry);
        Assert.False(BlockCommands.CanIndent(state));
        Assert.False(BlockCommands.Indent(state));
        Assert.False(BlockCommands.CanOutdent(state));
        Assert.False(BlockCommands.Outdent(state));
        Assert.Same(document, state.Document);

        var specialDocument = Doc(
            Paragraph("A"),
            TextBlock("special", "S"),
            Paragraph("B"));
        var specialState = new EditorState(
            specialDocument,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            registry);
        Assert.False(BlockCommands.CanIndent(specialState));
        Assert.False(BlockCommands.Indent(specialState));

        var customDocument = Doc(Paragraph("A"), TextBlock("callout", "C", id: "callout-id"));
        var customState = new EditorState(
            customDocument,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 1)),
            registry);
        Assert.True(BlockCommands.CanIndent(customState));
        Assert.True(BlockCommands.Indent(customState));
        Assert.Equal("callout-id", customState.Document.GetNode(new NodePath(0, 0)).Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0), 1)),
            customState.Selection);

        var previousSpecialDocument = Doc(TextBlock("special", "S"), Paragraph("P"));
        var previousSpecialState = new EditorState(
            previousSpecialDocument,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            registry);
        Assert.True(BlockCommands.CanIndent(previousSpecialState));
        Assert.True(BlockCommands.Indent(previousSpecialState));
        Assert.Equal(BlockTypes.Paragraph, previousSpecialState.Document.GetNode(new NodePath(0, 0)).Type);

        var nonIndentableCustomPrevious = Doc(
            Paragraph("A"),
            TextBlock("special", "S"),
            TextBlock("callout", "C"));
        var mixedCustomState = new EditorState(
            nonIndentableCustomPrevious,
            new DocumentSelection(
                new DocumentPosition(new NodePath(1), 0),
                new DocumentPosition(new NodePath(2), 1)),
            registry);
        Assert.False(BlockCommands.CanIndent(mixedCustomState));
        Assert.False(BlockCommands.Indent(mixedCustomState));

        Assert.True(BlockCommands.CanOutdent(new EditorState(
            Doc(new Node(BlockTypes.Table, children: [TextBlock("callout", "C")])),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0), 0)),
            registry)));
        Assert.False(BlockCommands.CanOutdent(new EditorState(
            Doc(new Node(BlockTypes.Table, children: [TextBlock("special", "S")])),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0), 0)),
            registry)));
    }
}
