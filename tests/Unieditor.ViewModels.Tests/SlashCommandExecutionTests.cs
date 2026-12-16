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

    [Fact]
    public void ExecuteOnNonEmptyBlockPreservesRemainingTextChildrenAndUnrelatedAttributes()
    {
        var path = new NodePath(0);
        var child = TestHelpers.TextBlock(BlockTypes.Paragraph, "child", id: "child-id");
        var attributes = TestHelpers.Attrs(
            (AttributeKeys.Align, "center"),
            (AttributeKeys.TextDirection, "rtl"),
            ("custom", "keep"),
            (AttributeKeys.Language, "csharp"),
            (AttributeKeys.Icon, "🔥"),
            (AttributeKeys.BackgroundColor, "#fff"));
        var block = TestHelpers.TextBlock(
            BlockTypes.Paragraph,
            "Prefix /head rest",
            attributes,
            [child],
            "block-id");
        var editor = SlashTestHelpers.EditorAt(path, 12, block);
        Assert.True(editor.TryOpenAt(path, 7));
        Assert.Equal("head", editor.Slash.Query);
        var undoBefore = editor.State.History.UndoCount;

        Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Heading2)));

        Assert.False(editor.Slash.IsOpen);
        Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
        var converted = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Heading, converted.Type);
        Assert.Equal("block-id", converted.Id);
        Assert.Equal("Prefix  rest", converted.Delta!.PlainText);
        Assert.Same(child, Assert.Single(converted.Children));
        Assert.Equal(2, converted.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("center", converted.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("rtl", converted.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("keep", converted.Attributes.GetString("custom"));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Language));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Icon));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.BackgroundColor));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 7)),
            editor.State.Selection);

        editor.UndoCommand.Execute(null);

        Assert.False(editor.Slash.IsOpen);
        var restored = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, restored.Type);
        Assert.Equal("block-id", restored.Id);
        Assert.Equal("Prefix /head rest", restored.Delta!.PlainText);
        Assert.Same(child, Assert.Single(restored.Children));
        Assert.Equal("center", restored.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("csharp", restored.Attributes.GetString(AttributeKeys.Language));
        Assert.Equal("🔥", restored.Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal("#fff", restored.Attributes.GetString(AttributeKeys.BackgroundColor));
        Assert.False(restored.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 12)),
            editor.State.Selection);

        editor.RedoCommand.Execute(null);

        var redone = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Heading, redone.Type);
        Assert.Equal("Prefix  rest", redone.Delta!.PlainText);
        Assert.Same(child, Assert.Single(redone.Children));
    }

    [Fact]
    public void ExecuteCodeAndCalloutAllowBlocksWithChildren()
    {
        (BlockInsertKind Kind, string Type)[] cases =
        [
            (BlockInsertKind.CodeBlock, BlockTypes.Code),
            (BlockInsertKind.Callout, BlockTypes.Callout),
        ];

        foreach (var (kind, expectedType) in cases)
        {
            var path = new NodePath(0);
            var child = TestHelpers.TextBlock(BlockTypes.Paragraph, "child", id: "child-id");
            var block = TestHelpers.TextBlock(
                BlockTypes.Paragraph,
                "/query",
                children: [child],
                id: "block-id");
            var editor = SlashTestHelpers.EditorAt(path, 6, block);
            Assert.True(editor.TryOpenAt(path, 0));
            Assert.Equal("query", editor.Slash.Query);

            Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(kind)));

            Assert.False(editor.Slash.IsOpen);
            var converted = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(expectedType, converted.Type);
            Assert.Equal("block-id", converted.Id);
            Assert.Equal(string.Empty, converted.Delta!.PlainText);
            Assert.Same(child, Assert.Single(converted.Children));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
                editor.State.Selection);
        }
    }
}
