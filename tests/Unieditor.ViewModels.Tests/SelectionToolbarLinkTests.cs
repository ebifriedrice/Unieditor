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

    [Theory]
    [InlineData("example.com", "https://example.com")]
    [InlineData("  example.com/docs  ", "https://example.com/docs")]
    [InlineData("http://example.com/path", "http://example.com/path")]
    [InlineData("https://example.com", "https://example.com")]
    [InlineData("mailto:user@example.com", "mailto:user@example.com")]
    [InlineData("localhost:3000", "https://localhost:3000")]
    public void ApplyLinkNormalizesAcceptedUrlsAndClosesEditor(string input, string expected)
    {
        using var toolbar = CreateToolbar(0, 5, out _, out var state);
        toolbar.OpenLinkEditorCommand.Execute(null);
        toolbar.LinkUrl = input;

        toolbar.ApplyLinkCommand.Execute(null);

        Assert.Null(toolbar.LinkError);
        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.Equal(expected, toolbar.LinkUrl);
        Assert.True(toolbar.CanRemoveLink);
        Assert.Equal(expected, FormattingCommands.GetLinkAtSelection(state));
    }

    [Theory]
    [InlineData("ftp://example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not a url")]
    [InlineData("mailto:")]
    [InlineData("http://")]
    [InlineData("https://")]
    [InlineData("://bad")]
    public void ApplyLinkRejectsInvalidUrlsAndKeepsEditorOpen(string input)
    {
        using var toolbar = CreateToolbar(0, 5, out _, out var state);
        toolbar.OpenLinkEditorCommand.Execute(null);
        toolbar.LinkUrl = input;

        toolbar.ApplyLinkCommand.Execute(null);

        Assert.NotNull(toolbar.LinkError);
        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.Equal(input, toolbar.LinkUrl);
        Assert.False(toolbar.CanRemoveLink);
        Assert.Null(FormattingCommands.GetLinkAtSelection(state));
    }

    [Fact]
    public void ApplyLinkWithBlankUrlRemovesExistingLinkAndCloses()
    {
        using var toolbar = CreateToolbar(0, 5, out var editor, out var state);
        Assert.True(editor.SetLink("https://example.com"));
        toolbar.OpenLinkEditorCommand.Execute(null);
        Assert.True(toolbar.CanRemoveLink);
        toolbar.LinkUrl = "   ";

        toolbar.ApplyLinkCommand.Execute(null);

        Assert.Null(toolbar.LinkError);
        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.False(toolbar.CanRemoveLink);
        Assert.Null(FormattingCommands.GetLinkAtSelection(state));
    }

    [Fact]
    public void RemoveLinkCommandClearsHrefAndClosesEditor()
    {
        using var toolbar = CreateToolbar(0, 5, out var editor, out var state);
        Assert.True(editor.SetLink("https://example.com"));
        toolbar.OpenLinkEditorCommand.Execute(null);
        Assert.True(toolbar.CanRemoveLink);

        toolbar.RemoveLinkCommand.Execute(null);

        Assert.Null(toolbar.LinkError);
        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.False(toolbar.CanRemoveLink);
        Assert.Null(FormattingCommands.GetLinkAtSelection(state));
    }

    [Fact]
    public void CancelLinkEditorClosesAndClearsError()
    {
        using var toolbar = CreateToolbar(0, 5, out _, out _);
        toolbar.OpenLinkEditorCommand.Execute(null);
        toolbar.LinkUrl = "not a url";
        toolbar.ApplyLinkCommand.Execute(null);
        Assert.NotNull(toolbar.LinkError);
        Assert.True(toolbar.IsLinkEditorOpen);

        toolbar.CancelLinkEditorCommand.Execute(null);

        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.Null(toolbar.LinkError);
    }

    [Fact]
    public void LinkEditorClosesOnSelectionChangeButSurvivesFormattingEdit()
    {
        using var toolbar = CreateToolbar(0, 5, out var editor, out var state);
        toolbar.OpenLinkEditorCommand.Execute(null);
        toolbar.LinkUrl = "not a url";
        toolbar.ApplyLinkCommand.Execute(null);
        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.NotNull(toolbar.LinkError);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 4));

        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.Null(toolbar.LinkError);

        toolbar.OpenLinkEditorCommand.Execute(null);
        state.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)));
        Assert.False(toolbar.IsLinkEditorOpen);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 5));
        toolbar.OpenLinkEditorCommand.Execute(null);
        Assert.True(toolbar.IsLinkEditorOpen);

        editor.ToggleBoldCommand.Execute(null);

        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.True(toolbar.IsVisible);
    }
}
