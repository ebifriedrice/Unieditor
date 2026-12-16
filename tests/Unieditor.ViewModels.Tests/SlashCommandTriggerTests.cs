using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SlashCommandTriggerTests
{
    [Fact]
    public void TypingSlashAtBlockStartInsertsSlashAndOpensSessionAtSlashOffset()
    {
        var editor = SlashTestHelpers.EditorAt();

        Assert.False(editor.Slash.IsOpen);
        editor.InsertText("/");

        Assert.Equal("/", SlashTestHelpers.BlockText(editor.State.Document, new NodePath(0)));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            editor.State.Selection);
        var slash = editor.Slash;
        Assert.True(slash.IsOpen);
        Assert.Equal(string.Empty, slash.Query);
        Assert.Equal(string.Empty, slash.Menu.Query);
        Assert.Equal(0, slash.StartOffset);
        Assert.Equal(new NodePath(0), slash.BlockPath);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), slash.StartPosition);
        Assert.Equal(slash.Menu.AllItems, slash.Menu.Items);
        Assert.Equal(0, slash.Menu.SelectedIndex);
        Assert.NotNull(slash.Menu.SelectedItem);
        Assert.True(slash.Menu.HasItems);
    }

    [Fact]
    public void TypingSlashAfterWhitespaceOpensSessionWhileKeepingSurroundingText()
    {
        var atEnd = SlashTestHelpers.EditorAt("hello ", 6);

        atEnd.InsertText("/");

        Assert.Equal("hello /", SlashTestHelpers.BlockText(atEnd.State.Document, new NodePath(0)));
        Assert.True(atEnd.Slash.IsOpen);
        Assert.Equal(6, atEnd.Slash.StartOffset);
        Assert.Equal(new DocumentPosition(new NodePath(0), 6), atEnd.Slash.StartPosition);
        Assert.Equal(string.Empty, atEnd.Slash.Query);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 7)),
            atEnd.State.Selection);

        var middle = SlashTestHelpers.EditorAt("hello world", 6);

        middle.InsertText("/");

        Assert.Equal("hello /world", SlashTestHelpers.BlockText(middle.State.Document, new NodePath(0)));
        Assert.True(middle.Slash.IsOpen);
        Assert.Equal(6, middle.Slash.StartOffset);
        Assert.Equal(string.Empty, middle.Slash.Query);
        Assert.Equal(7, middle.State.Selection!.Start.Offset);

        middle.InsertText("code");

        Assert.Equal("hello /codeworld", SlashTestHelpers.BlockText(middle.State.Document, new NodePath(0)));
        Assert.Equal("code", middle.Slash.Query);
        Assert.Equal([BlockInsertKind.CodeBlock], middle.Slash.Menu.Items.Select(item => item.Kind));
        Assert.Equal(11, middle.State.Selection!.Start.Offset);
    }

    [Fact]
    public void TypingSlashInsideWordOrUrlDoesNotOpenSession()
    {
        var midWord = SlashTestHelpers.EditorAt("abc", 3);

        midWord.InsertText("/");

        Assert.Equal("abc/", SlashTestHelpers.BlockText(midWord.State.Document, new NodePath(0)));
        Assert.False(midWord.Slash.IsOpen);
        Assert.Equal(string.Empty, midWord.Slash.Query);
        Assert.Equal(midWord.Slash.Menu.AllItems, midWord.Slash.Menu.Items);

        var url = SlashTestHelpers.EditorAt("https:", 6);

        url.InsertText("/");

        Assert.Equal("https:/", SlashTestHelpers.BlockText(url.State.Document, new NodePath(0)));
        Assert.False(url.Slash.IsOpen);
        Assert.Equal(string.Empty, url.Slash.Query);
    }

    [Fact]
    public void TypingSlashWithRangeSelectionOrNoTextBlockDoesNotOpenSession()
    {
        var rangedState = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("ab")),
            new NodePath(0),
            0,
            new NodePath(0),
            1);
        var rangedEditor = new EditorViewModel(rangedState);

        rangedEditor.InsertText("/");

        Assert.Equal("/b", SlashTestHelpers.BlockText(rangedState.Document, new NodePath(0)));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            rangedState.Selection);
        Assert.False(rangedEditor.Slash.IsOpen);

        var noTextEditor = new EditorViewModel(
            TestHelpers.Page(TestHelpers.NonTextBlock(BlockTypes.Divider)));
        Assert.Null(noTextEditor.State.Selection);

        noTextEditor.InsertText("/");

        var divider = Assert.Single(noTextEditor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Divider, divider.Type);
        Assert.Null(divider.Delta);
        Assert.False(noTextEditor.Slash.IsOpen);
        Assert.Equal(0, noTextEditor.State.History.UndoCount);
    }
}
