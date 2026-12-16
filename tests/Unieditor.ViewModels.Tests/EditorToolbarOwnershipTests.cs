using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class EditorToolbarOwnershipTests
{
    [Fact]
    public void EditorOwnsSingleToolbarInstanceWiredToItsState()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        using var editor = new EditorViewModel(state);

        Assert.NotNull(editor.Toolbar);
        Assert.Same(editor, editor.Toolbar.Editor);
        Assert.True(editor.Toolbar.IsVisible);

        var bold = editor.Toolbar.FormatItems.Single(item => item.Key == "bold");
        bold.Command.Execute(null);

        Assert.True(bold.IsActive);
        Assert.True(editor.IsBoldActive);
        Assert.Contains(
            "hello",
            editor.State.Document.Root.Children[0].Delta!.PlainText,
            StringComparison.Ordinal);
    }

    [Fact]
    public void DisposingEditorDisposesOwnedToolbarAndStopsRefreshingIt()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        var editor = new EditorViewModel(state);
        var toolbar = editor.Toolbar;
        toolbar.OpenLinkEditorCommand.Execute(null);
        Assert.True(toolbar.IsVisible);
        Assert.True(toolbar.IsLinkEditorOpen);

        editor.Dispose();
        editor.Dispose();
        toolbar.Dispose();

        state.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)));
        editor.IsEditable = false;

        Assert.True(toolbar.IsVisible);
        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.All(toolbar.FormatItems, item => Assert.True(item.IsEnabled));
    }

    [Fact]
    public void ToolbarStillObservesStateChangesBeforeEditorDisposal()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        using var editor = new EditorViewModel(state);
        var toolbar = editor.Toolbar;

        state.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)));
        Assert.False(toolbar.IsVisible);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 3));
        Assert.True(toolbar.IsVisible);

        editor.IsEditable = false;
        Assert.False(toolbar.IsVisible);
        Assert.All(toolbar.FormatItems, item => Assert.False(item.IsEnabled));
    }
}
