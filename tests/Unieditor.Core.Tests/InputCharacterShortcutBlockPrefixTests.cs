using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InputCharacterShortcutBlockPrefixTests
{
    private static EditorState StateWithPrefix(string prefix, NodePath? path = null)
    {
        var block = InputTestHelpers.Paragraph(prefix);
        return InputTestHelpers.StateAt(InputTestHelpers.Page(block), prefix.Length, path);
    }

    [Theory]
    [InlineData("#", 1)]
    [InlineData("##", 2)]
    [InlineData("###", 3)]
    [InlineData("####", 4)]
    [InlineData("#####", 5)]
    [InlineData("######", 6)]
    public void HeadingPrefixConvertsToHeadingWithLevelAndEmptyDelta(string prefix, int expectedLevel)
    {
        var state = StateWithPrefix(prefix);
        var id = state.Document.Root.Children[0].Id;

        Assert.True(TextEditingCommands.InsertText(state, " "));

        var block = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Heading, block.Type);
        Assert.Equal(id, block.Id);
        Assert.Equal(TextDelta.Empty, block.Delta);
        Assert.Equal(expectedLevel, block.Attributes.GetInt(AttributeKeys.Level));
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Theory]
    [InlineData("-")]
    [InlineData("*")]
    [InlineData("+")]
    public void BulletPrefixConvertsToBulletedList(string prefix)
    {
        var state = StateWithPrefix(prefix);

        Assert.True(TextEditingCommands.InsertText(state, " "));

        var block = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.BulletedList, block.Type);
        Assert.Equal(TextDelta.Empty, block.Delta);
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal(0, state.Selection!.Start.Offset);
    }

    [Theory]
    [InlineData("1.")]
    [InlineData("12.")]
    [InlineData("007.")]
    public void NumberedPrefixConvertsToNumberedList(string prefix)
    {
        var state = StateWithPrefix(prefix);

        Assert.True(TextEditingCommands.InsertText(state, " "));

        var block = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.NumberedList, block.Type);
        Assert.Equal(TextDelta.Empty, block.Delta);
    }

    [Theory]
    [InlineData("[]", false)]
    [InlineData("[ ]", false)]
    [InlineData("[x]", true)]
    [InlineData("[X]", true)]
    public void TodoPrefixConvertsToTodoListWithCheckedState(string prefix, bool expectedChecked)
    {
        var state = StateWithPrefix(prefix);

        Assert.True(TextEditingCommands.InsertText(state, " "));

        var block = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.TodoList, block.Type);
        Assert.Equal(TextDelta.Empty, block.Delta);
        Assert.True(block.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal(expectedChecked, block.Attributes.GetBool(AttributeKeys.Checked));
        Assert.False(block.Attributes.ContainsKey(AttributeKeys.Level));
    }

    [Fact]
    public void QuotePrefixConvertsToQuote()
    {
        var state = StateWithPrefix(">");

        Assert.True(TextEditingCommands.InsertText(state, " "));

        var block = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Quote, block.Type);
        Assert.Equal(TextDelta.Empty, block.Delta);
        Assert.Equal(0, state.Selection!.Start.Offset);
    }

    [Fact]
    public void BlockPrefixPreservesUnrelatedAttributesAndNodeIdentity()
    {
        var attributes = InputTestHelpers.Attrs(
            (AttributeKeys.Align, "center"),
            (AttributeKeys.TextDirection, "rtl"),
            (AttributeKeys.Level, 4),
            (AttributeKeys.Checked, true),
            ("custom", "keep"));
        var block = new Node(
            BlockTypes.Paragraph,
            attributes,
            Unieditor.Core.Text.TextDelta.FromPlainText("##"));
        var state = InputTestHelpers.StateAt(InputTestHelpers.Page(block), 2);
        var id = block.Id;

        Assert.True(TextEditingCommands.InsertText(state, " "));

        var converted = state.Document.Root.Children[0];
        Assert.Equal(id, converted.Id);
        Assert.Equal(BlockTypes.Heading, converted.Type);
        Assert.Equal("center", converted.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("rtl", converted.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("keep", converted.Attributes.GetString("custom"));
        Assert.Equal(2, converted.Attributes.GetInt(AttributeKeys.Level));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Checked));
    }

    [Fact]
    public void TodoPrefixOverridesExistingStaleCheckedAttribute()
    {
        var attributes = InputTestHelpers.Attrs(
            (AttributeKeys.Checked, true),
            (AttributeKeys.Level, 3));
        var block = new Node(
            BlockTypes.Paragraph,
            attributes,
            Unieditor.Core.Text.TextDelta.FromPlainText("[]"));
        var state = InputTestHelpers.StateAt(InputTestHelpers.Page(block), 2);

        Assert.True(TextEditingCommands.InsertText(state, " "));

        var converted = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.TodoList, converted.Type);
        Assert.False(converted.Attributes.GetBool(AttributeKeys.Checked));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Level));
    }

    [Fact]
    public void BlockPrefixRequiresCaretAtEndAndNoChildren()
    {
        var caretNotAtEnd = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("#tail")),
            1);
        Assert.False(CharacterShortcutPipeline.Default.TryHandle(caretNotAtEnd, " "));
        Assert.True(TextEditingCommands.InsertText(caretNotAtEnd, " "));
        Assert.Equal("# tail", caretNotAtEnd.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, caretNotAtEnd.Document.Root.Children[0].Type);

        var child = InputTestHelpers.Paragraph("child");
        var withChild = new Node(
            BlockTypes.Paragraph,
            delta: Unieditor.Core.Text.TextDelta.FromPlainText("#"),
            children: [child]);
        var childState = InputTestHelpers.StateAt(InputTestHelpers.Page(withChild), 1);
        Assert.False(CharacterShortcutPipeline.Default.TryHandle(childState, " "));
        Assert.True(TextEditingCommands.InsertText(childState, " "));
        Assert.Equal("# ", childState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, childState.Document.Root.Children[0].Type);
    }

    [Fact]
    public void NonParagraphBlocksFallThroughToNormalSpaceInsertion()
    {
        var heading = InputTestHelpers.Block(BlockTypes.Heading, "#");
        var state = InputTestHelpers.StateAt(InputTestHelpers.Page(heading), 1);

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, " "));
        Assert.True(TextEditingCommands.InsertText(state, " "));
        Assert.Equal(BlockTypes.Heading, state.Document.Root.Children[0].Type);
        Assert.Equal("# ", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);
    }

    [Theory]
    [InlineData("#x")]
    [InlineData("#######")]
    [InlineData("1")]
    [InlineData("1.x")]
    [InlineData("a.")]
    [InlineData("-x")]
    [InlineData("[y]")]
    [InlineData(">x")]
    public void MismatchedPrefixFallsThroughInsertingSpace(string text)
    {
        var state = StateWithPrefix(text);

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, " "));
        Assert.True(TextEditingCommands.InsertText(state, " "));
        Assert.Equal(text + " ", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
    }

    [Fact]
    public void BlockPrefixIsNotTriggeredAtNonCollapsedSelection()
    {
        var state = new EditorState(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("#")),
            new DocumentSelection(new NodePath(0), 0, 1));

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, " "));
        Assert.True(TextEditingCommands.InsertText(state, " "));
        Assert.Equal(" ", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
    }

    [Fact]
    public void BlockPrefixConversionUndoesAndRedoesAsOneStructuralStep()
    {
        var state = StateWithPrefix("###");
        var originalId = state.Document.Root.Children[0].Id;

        Assert.True(TextEditingCommands.InsertText(state, " "));
        Assert.Equal(BlockTypes.Heading, state.Document.Root.Children[0].Type);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
        Assert.Equal("###", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(originalId, state.Document.Root.Children[0].Id);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), state.Selection!.Start);

        Assert.True(state.Redo());
        Assert.Equal(BlockTypes.Heading, state.Document.Root.Children[0].Type);
        Assert.Equal(TextDelta.Empty, state.Document.Root.Children[0].Delta);
    }
}
