using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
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

    [Fact]
    public void FormatItemsExposeSemanticKeysLabelsTooltipsAndEditorCommands()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            3);
        using var toolbar = CreateToolbar(state, out var editor);

        Assert.Equal(5, toolbar.FormatItems.Count);
        Assert.Equal(
            ["bold", "italic", "underline", "strikethrough", "code"],
            toolbar.FormatItems.Select(item => item.Key));
        Assert.Equal(
            ["Bold", "Italic", "Underline", "Strikethrough", "Inline code"],
            toolbar.FormatItems.Select(item => item.Label));
        Assert.All(toolbar.FormatItems, item => Assert.False(string.IsNullOrWhiteSpace(item.ToolTip)));
        Assert.All(toolbar.FormatItems, item => Assert.True(item.IsEnabled));
        Assert.Same(editor.ToggleBoldCommand, toolbar.FormatItems[0].Command);
        Assert.Same(editor.ToggleItalicCommand, toolbar.FormatItems[1].Command);
        Assert.Same(editor.ToggleUnderlineCommand, toolbar.FormatItems[2].Command);
        Assert.Same(editor.ToggleStrikethroughCommand, toolbar.FormatItems[3].Command);
        Assert.Same(editor.ToggleInlineCodeCommand, toolbar.FormatItems[4].Command);
        Assert.Same(editor, toolbar.Editor);
    }

    [Fact]
    public void FormatItemsTrackActiveMarksAcrossSelectionAndToggleCommands()
    {
        var document = TestHelpers.Page(
            new Node(
                BlockTypes.Paragraph,
                delta: TextDelta.FromOperations(
                [
                    new TextInsert("ab", TestHelpers.Attrs((InlineKeys.Bold, true))),
                    new TextInsert("cd"),
                    new TextInsert("ef", TestHelpers.Attrs((InlineKeys.Bold, true))),
                ])));
        var state = TestHelpers.Ranged(document, new NodePath(0), 0, new NodePath(0), 2);
        using var toolbar = CreateToolbar(state, out var editor);
        var bold = toolbar.FormatItems.Single(item => item.Key == "bold");
        var italic = toolbar.FormatItems.Single(item => item.Key == "italic");

        Assert.True(bold.IsActive);
        Assert.False(italic.IsActive);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 2));
        Assert.True(bold.IsActive);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 2, 4));
        Assert.False(bold.IsActive);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 5));
        Assert.False(bold.IsActive);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 2, 4));
        bold.Command.Execute(null);

        Assert.True(bold.IsActive);
        Assert.True(FormattingCommands.IsBoldActive(state));

        bold.Command.Execute(null);

        Assert.False(bold.IsActive);
        Assert.False(FormattingCommands.IsBoldActive(state));

        italic.Command.Execute(null);

        Assert.True(italic.IsActive);
        Assert.True(FormattingCommands.IsItalicActive(state));
        Assert.False(bold.IsActive);
    }

    [Fact]
    public void BlockTypesExposeSemanticKeysLabelsTypesAndHeadingLevels()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        using var toolbar = CreateToolbar(state, out _);

        Assert.Equal(8, toolbar.BlockTypes.Count);
        Assert.Equal(
            ["paragraph", "heading1", "heading2", "heading3", "bulleted", "numbered", "todo", "quote"],
            toolbar.BlockTypes.Select(item => item.Key));
        Assert.Equal(
            [
                "Paragraph",
                "Heading 1",
                "Heading 2",
                "Heading 3",
                "Bulleted list",
                "Numbered list",
                "To-do list",
                "Quote",
            ],
            toolbar.BlockTypes.Select(item => item.Label));
        Assert.Equal(
            [
                BlockTypes.Paragraph,
                BlockTypes.Heading,
                BlockTypes.Heading,
                BlockTypes.Heading,
                BlockTypes.BulletedList,
                BlockTypes.NumberedList,
                BlockTypes.TodoList,
                BlockTypes.Quote,
            ],
            toolbar.BlockTypes.Select(item => item.Type));
        Assert.Equal(
            [null, 1, 2, 3, null, null, null, null],
            toolbar.BlockTypes.Select(item => item.HeadingLevel));
        Assert.All(toolbar.BlockTypes, item => Assert.True(item.IsEnabled));
        Assert.All(toolbar.BlockTypes, item => Assert.NotNull(item.Command));
    }
}
