using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SelectionToolbarTests
{
    private static SelectionToolbarViewModel CreateToolbar(EditorState state, out EditorViewModel editor)
    {
        editor = new EditorViewModel(state);
        return new SelectionToolbarViewModel(editor);
    }

    [Fact]
    public void IsVisibleOnlyForEditableNonEmptyTextSelection()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            1,
            new NodePath(0),
            4);
        using var toolbar = CreateToolbar(state, out var editor);

        Assert.True(toolbar.IsVisible);

        state.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)));
        Assert.False(toolbar.IsVisible);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 5));
        Assert.True(toolbar.IsVisible);

        editor.IsEditable = false;
        Assert.False(toolbar.IsVisible);

        editor.IsEditable = true;
        Assert.True(toolbar.IsVisible);

        state.SetSelection(null);
        Assert.False(toolbar.IsVisible);

        var emptyState = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph(string.Empty), TestHelpers.Paragraph(string.Empty)),
            new NodePath(0),
            0,
            new NodePath(1),
            0);
        using var emptyToolbar = CreateToolbar(emptyState, out _);
        Assert.False(emptyToolbar.IsVisible);
    }
}
