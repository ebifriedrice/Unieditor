using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class EditorLinkTests
{
    private static EditorViewModel CreateEditor(string text, int start, int end, out EditorState state)
    {
        state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph(text)),
            new NodePath(0),
            start,
            new NodePath(0),
            end);
        return new EditorViewModel(state);
    }

    [Fact]
    public void SetLinkTrimsUrlAndRemoveLinkClearsHref()
    {
        var editor = CreateEditor("hello", 0, 5, out var state);

        Assert.True(editor.SetLink("  https://example.com  "));

        Assert.Equal("https://example.com", FormattingCommands.GetLinkAtSelection(state));
        Assert.True(editor.CanUndo);

        Assert.True(editor.RemoveLink());

        Assert.Null(FormattingCommands.GetLinkAtSelection(state));
    }

    [Fact]
    public void SetLinkWithEmptyUrlRemovesExistingLink()
    {
        var editor = CreateEditor("hello", 0, 5, out var state);
        Assert.True(editor.SetLink("https://example.com"));

        Assert.True(editor.SetLink("   "));

        Assert.Null(FormattingCommands.GetLinkAtSelection(state));
    }
}
