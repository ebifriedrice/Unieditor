using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SelectionToolbarLinkTests
{
    private static SelectionToolbarViewModel CreateToolbar(
        int start,
        int end,
        out EditorViewModel editor,
        out EditorState state)
    {
        state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            start,
            new NodePath(0),
            end);
        editor = new EditorViewModel(state);
        return new SelectionToolbarViewModel(editor);
    }

    [Fact]
    public void OpenLinkEditorPrefillsExistingLinkAndRemovalState()
    {
        using var toolbar = CreateToolbar(0, 5, out var editor, out _);

        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.Equal(string.Empty, toolbar.LinkUrl);
        Assert.False(toolbar.CanRemoveLink);
        Assert.Null(toolbar.LinkError);

        toolbar.OpenLinkEditorCommand.Execute(null);

        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.Equal(string.Empty, toolbar.LinkUrl);
        Assert.False(toolbar.CanRemoveLink);
        Assert.Null(toolbar.LinkError);

        toolbar.CancelLinkEditorCommand.Execute(null);
        Assert.False(toolbar.IsLinkEditorOpen);

        Assert.True(editor.SetLink("https://example.com"));
        toolbar.OpenLinkEditorCommand.Execute(null);

        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.Equal("https://example.com", toolbar.LinkUrl);
        Assert.True(toolbar.CanRemoveLink);
        Assert.Null(toolbar.LinkError);
    }
}
