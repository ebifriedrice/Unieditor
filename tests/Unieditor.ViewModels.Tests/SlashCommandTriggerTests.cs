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
}
