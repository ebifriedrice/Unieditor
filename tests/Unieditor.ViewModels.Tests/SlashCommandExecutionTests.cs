using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SlashCommandExecutionTests
{
    [Fact]
    public void ExecuteSelectedConvertsEmptyBlockToHeadingWithSingleUndoAndRedo()
    {
        var editor = SlashTestHelpers.EditorAt();
        var path = new NodePath(0);
        editor.InsertText("/");
        editor.InsertText("head");
        var slash = editor.Slash;
        Assert.True(slash.IsOpen);
        Assert.Equal(BlockInsertKind.Heading1, slash.Menu.SelectedItem?.Kind);
        var undoBefore = editor.State.History.UndoCount;

        Assert.True(slash.ExecuteSelected());

        Assert.False(slash.IsOpen);
        Assert.Equal(string.Empty, slash.Query);
        Assert.Equal(string.Empty, slash.Menu.Query);
        Assert.Equal(slash.Menu.AllItems, slash.Menu.Items);
        Assert.Equal(0, slash.Menu.SelectedIndex);
        Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
            editor.State.Selection);

        var block = Assert.IsType<HeadingBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(BlockTypes.Heading, block.Type);
        Assert.Equal(1, block.Level);
        Assert.Equal(string.Empty, block.Content.Text);
        Assert.Equal(0, block.CaretOffset);
        Assert.True(block.HasCaret);
        Assert.Equal(0, editor.State.Document.Root.Children[0].Delta!.Length);
        Assert.False(slash.ExecuteSelected());

        editor.UndoCommand.Execute(null);

        Assert.False(slash.IsOpen);
        Assert.Equal(undoBefore, editor.State.History.UndoCount);
        var restored = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal("/head", restored.Content.Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 5)),
            editor.State.Selection);
        Assert.Equal(5, restored.CaretOffset);
        Assert.True(restored.HasCaret);

        editor.RedoCommand.Execute(null);

        Assert.False(slash.IsOpen);
        var redone = Assert.IsType<HeadingBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(1, redone.Level);
        Assert.Equal(string.Empty, redone.Content.Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
            editor.State.Selection);
        Assert.True(redone.HasCaret);
        Assert.Equal(0, redone.CaretOffset);
    }

    [Fact]
    public void ExecuteConvertsEmptySlashBlockToEveryTextKindWithPlaceholderCaret()
    {
        (BlockInsertKind Kind, string Type, int? Level, bool? Checked)[] cases =
        [
            (BlockInsertKind.Paragraph, BlockTypes.Paragraph, null, null),
            (BlockInsertKind.Heading1, BlockTypes.Heading, 1, null),
            (BlockInsertKind.Heading2, BlockTypes.Heading, 2, null),
            (BlockInsertKind.Heading3, BlockTypes.Heading, 3, null),
            (BlockInsertKind.BulletedList, BlockTypes.BulletedList, null, null),
            (BlockInsertKind.NumberedList, BlockTypes.NumberedList, null, null),
            (BlockInsertKind.TodoList, BlockTypes.TodoList, null, false),
            (BlockInsertKind.Quote, BlockTypes.Quote, null, null),
            (BlockInsertKind.Callout, BlockTypes.Callout, null, null),
            (BlockInsertKind.CodeBlock, BlockTypes.Code, null, null),
        ];

        foreach (var (kind, expectedType, level, checkedState) in cases)
        {
            var editor = SlashTestHelpers.EditorAt();
            var path = new NodePath(0);
            editor.InsertText("/");
            var slash = editor.Slash;
            Assert.True(slash.IsOpen);
            var undoBefore = editor.State.History.UndoCount;

            Assert.True(slash.Execute(SlashTestHelpers.CatalogItem(kind)));

            Assert.False(slash.IsOpen);
            Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
            Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);
            var node = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(expectedType, node.Type);
            Assert.Equal(string.Empty, node.Delta!.PlainText);
            if (level.HasValue)
            {
                Assert.Equal(level.Value, node.Attributes.GetInt(AttributeKeys.Level));
            }
            else
            {
                Assert.False(node.Attributes.ContainsKey(AttributeKeys.Level));
            }

            if (checkedState.HasValue)
            {
                Assert.True(node.Attributes.ContainsKey(AttributeKeys.Checked));
                Assert.Equal(checkedState.Value, node.Attributes.GetBool(AttributeKeys.Checked));
            }
            else
            {
                Assert.False(node.Attributes.ContainsKey(AttributeKeys.Checked));
            }

            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
                editor.State.Selection);
            Assert.True(editor.TryFindBlock(path, out var block));
            var textBlock = Assert.IsAssignableFrom<TextBlockViewModel>(block);
            Assert.True(textBlock.HasCaret);
            Assert.Equal(0, textBlock.CaretOffset);
            Assert.True(textBlock.Content.IsEmpty);
        }
    }
}
