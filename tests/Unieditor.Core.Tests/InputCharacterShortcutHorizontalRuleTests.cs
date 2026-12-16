using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InputCharacterShortcutHorizontalRuleTests
{
    [Theory]
    [InlineData("---")]
    [InlineData("***")]
    [InlineData("___")]
    public void NewlineOnRuleMarkupConvertsParagraphToDividerAndInsertsParagraph(string markup)
    {
        var attributes = InputTestHelpers.Attrs(
            (AttributeKeys.Align, "center"),
            (AttributeKeys.TextDirection, "ltr"),
            ("custom", "kept"));
        var block = new Node(
            BlockTypes.Paragraph,
            attributes,
            TextDelta.FromPlainText(markup));
        var document = InputTestHelpers.Page(block);
        var state = InputTestHelpers.StateAt(document, markup.Length);
        var id = block.Id;

        Assert.True(TextEditingCommands.InsertNewline(state));

        Assert.Equal(2, state.Document.Root.Children.Count);
        var divider = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Divider, divider.Type);
        Assert.Equal(id, divider.Id);
        Assert.Null(divider.Delta);
        Assert.Equal(Attributes.Empty, divider.Attributes);

        var paragraph = state.Document.Root.Children[1];
        Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
        Assert.Equal(TextDelta.Empty, paragraph.Delta);
        Assert.NotEqual(id, paragraph.Id);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Theory]
    [InlineData("----")]
    [InlineData("--")]
    [InlineData("--- ")]
    [InlineData(" ---")]
    [InlineData("**")]
    [InlineData("")]
    [InlineData("abc")]
    public void NonMatchingParagraphTextFallsThroughToNormalNewline(string text)
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph(text)),
            text.Length);

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, "\n"));
        Assert.True(TextEditingCommands.InsertNewline(state));
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[1].Type);
        Assert.Equal(text, state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Same(TextDelta.Empty, state.Document.Root.Children[1].Delta);
    }

    [Fact]
    public void NonParagraphBlockWithRuleTextDoesNotConvert()
    {
        var block = InputTestHelpers.Block(BlockTypes.Quote, "---");
        var state = InputTestHelpers.StateAt(InputTestHelpers.Page(block), 3);

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, "\n"));
        Assert.True(TextEditingCommands.InsertNewline(state));
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Quote, state.Document.Root.Children[0].Type);
        Assert.Equal("---", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.Quote, state.Document.Root.Children[1].Type);
    }

    [Fact]
    public void ParagraphWithChildrenDoesNotConvertToHorizontalRule()
    {
        var child = InputTestHelpers.Paragraph("child");
        var block = new Node(
            BlockTypes.Paragraph,
            delta: TextDelta.FromPlainText("---"),
            children: [child]);
        var state = InputTestHelpers.StateAt(InputTestHelpers.Page(block), 3);

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, "\n"));
        Assert.True(TextEditingCommands.InsertNewline(state));
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
        Assert.Single(state.Document.Root.Children[0].Children);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[1].Type);
    }

    [Fact]
    public void RangeSelectionBypassesHorizontalRuleAndReplacesSelectionNormally()
    {
        var state = new EditorState(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("---")),
            new DocumentSelection(new NodePath(0), 1, 2));

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, "\n"));
        Assert.True(TextEditingCommands.InsertNewline(state));
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal("-", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("-", state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
    }

    [Fact]
    public void HorizontalRuleUndoRestoresParagraphAndSelectionAndRedoReapplies()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("---")),
            3);
        var originalId = state.Document.Root.Children[0].Id;

        Assert.True(TextEditingCommands.InsertNewline(state));
        Assert.Equal(BlockTypes.Divider, state.Document.Root.Children[0].Type);
        Assert.Equal(2, state.Document.Root.Children.Count);

        Assert.True(state.Undo());
        Assert.Single(state.Document.Root.Children);
        var restored = state.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Paragraph, restored.Type);
        Assert.Equal(originalId, restored.Id);
        Assert.Equal("---", restored.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 3)),
            state.Selection);

        Assert.True(state.Redo());
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Divider, state.Document.Root.Children[0].Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
    }

    [Fact]
    public void HorizontalRuleInNestedBlockInsertsParagraphAsNextSibling()
    {
        var nested = InputTestHelpers.Paragraph("---");
        var parent = new Node(
            BlockTypes.BulletedList,
            delta: TextDelta.FromPlainText("parent"),
            children: [nested]);
        var state = InputTestHelpers.StateAt(InputTestHelpers.Page(parent), 3, new NodePath(0, 0));

        Assert.True(TextEditingCommands.InsertNewline(state));

        var parentBlock = state.Document.Root.Children[0];
        Assert.Equal(2, parentBlock.Children.Count);
        Assert.Equal(BlockTypes.Divider, parentBlock.Children[0].Type);
        Assert.Equal(BlockTypes.Paragraph, parentBlock.Children[1].Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 1), 0)),
            state.Selection);
    }
}
