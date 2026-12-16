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
        Assert.All(toolbar.FormatItems, item => Assert.Contains("(Ctrl+", item.ToolTip));
        Assert.Equal(
            ["bold", "italic", "underline", "strikethrough", "code-inline"],
            toolbar.FormatItems.Select(item => item.IconKey));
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

        Assert.Equal(10, toolbar.BlockTypes.Count);
        Assert.Equal(
            [
                "paragraph",
                "heading1",
                "heading2",
                "heading3",
                "bulleted",
                "numbered",
                "todo",
                "quote",
                "callout",
                "code",
            ],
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
                "Callout",
                "Code block",
            ],
            toolbar.BlockTypes.Select(item => item.Label));
        Assert.Equal(
            [
                "text",
                "heading1",
                "heading2",
                "heading3",
                "bulleted",
                "numbered",
                "todo",
                "quote",
                "callout",
                "code",
            ],
            toolbar.BlockTypes.Select(item => item.IconKey));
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
                BlockTypes.Callout,
                BlockTypes.Code,
            ],
            toolbar.BlockTypes.Select(item => item.Type));
        Assert.Equal(
            [null, 1, 2, 3, null, null, null, null, null, null],
            toolbar.BlockTypes.Select(item => item.HeadingLevel));
        Assert.All(toolbar.BlockTypes, item => Assert.True(item.IsEnabled));
        Assert.All(toolbar.BlockTypes, item => Assert.NotNull(item.Command));
    }

    [Fact]
    public void BlockTypesTrackActiveTypeHeadingLevelAndMixedSelection()
    {
        var document = TestHelpers.Page(
            TestHelpers.Paragraph("plain"),
            TestHelpers.TextBlock(
                BlockTypes.Heading,
                "two",
                TestHelpers.Attrs((AttributeKeys.Level, 2))),
            TestHelpers.TextBlock(BlockTypes.Heading, "one"),
            TestHelpers.TextBlock(BlockTypes.BulletedList, "bullet"),
            TestHelpers.TextBlock(BlockTypes.NumberedList, "number"),
            TestHelpers.TextBlock(BlockTypes.TodoList, "task"),
            TestHelpers.TextBlock(BlockTypes.Quote, "quote"));
        var state = TestHelpers.Ranged(document, new NodePath(0), 0, new NodePath(0), 5);
        using var toolbar = CreateToolbar(state, out _);

        AssertActiveBlockType(toolbar, "paragraph");
        AssertBlockTypeSelection(state, 1, 3);
        AssertActiveBlockType(toolbar, "heading2");
        AssertBlockTypeSelection(state, 2, 3);
        AssertActiveBlockType(toolbar, "heading1");
        AssertBlockTypeSelection(state, 3, 6);
        AssertActiveBlockType(toolbar, "bulleted");
        AssertBlockTypeSelection(state, 4, 6);
        AssertActiveBlockType(toolbar, "numbered");
        AssertBlockTypeSelection(state, 5, 4);
        AssertActiveBlockType(toolbar, "todo");
        AssertBlockTypeSelection(state, 6, 5);
        AssertActiveBlockType(toolbar, "quote");

        state.SetSelection(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 0),
                new DocumentPosition(new NodePath(1), 2)));
        Assert.All(toolbar.BlockTypes, item => Assert.False(item.IsActive));

        state.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 1)));
        Assert.False(toolbar.IsVisible);
        AssertActiveBlockType(toolbar, "heading2");
    }

    private static void AssertBlockTypeSelection(EditorState state, int pathIndex, int length)
    {
        state.SetSelection(DocumentSelection.Create(new NodePath(pathIndex), 0, length));
    }

    private static void AssertActiveBlockType(SelectionToolbarViewModel toolbar, string expectedKey)
    {
        foreach (var item in toolbar.BlockTypes)
        {
            Assert.Equal(item.Key == expectedKey, item.IsActive);
        }
    }

    [Fact]
    public void BlockTypeCommandsConvertSelectionAndRefreshActiveState()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("one"), TestHelpers.Paragraph("two")),
            new NodePath(0),
            0,
            new NodePath(1),
            3);
        using var toolbar = CreateToolbar(state, out _);
        var heading2 = toolbar.BlockTypes.Single(item => item.Key == "heading2");
        var bulleted = toolbar.BlockTypes.Single(item => item.Key == "bulleted");
        var todo = toolbar.BlockTypes.Single(item => item.Key == "todo");
        var quote = toolbar.BlockTypes.Single(item => item.Key == "quote");
        var paragraph = toolbar.BlockTypes.Single(item => item.Key == "paragraph");
        var heading1 = toolbar.BlockTypes.Single(item => item.Key == "heading1");

        AssertActiveBlockType(toolbar, "paragraph");

        heading2.Command.Execute(null);

        Assert.All(state.Document.Root.Children, node =>
        {
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(2, node.Attributes.GetInt(AttributeKeys.Level));
        });
        AssertActiveBlockType(toolbar, "heading2");

        bulleted.Command.Execute(null);

        Assert.All(state.Document.Root.Children, node => Assert.Equal(BlockTypes.BulletedList, node.Type));
        AssertActiveBlockType(toolbar, "bulleted");

        todo.Command.Execute(null);

        Assert.All(state.Document.Root.Children, node => Assert.Equal(BlockTypes.TodoList, node.Type));
        AssertActiveBlockType(toolbar, "todo");

        quote.Command.Execute(null);

        Assert.All(state.Document.Root.Children, node => Assert.Equal(BlockTypes.Quote, node.Type));
        AssertActiveBlockType(toolbar, "quote");

        paragraph.Command.Execute(null);

        Assert.All(state.Document.Root.Children, node =>
        {
            Assert.Equal(BlockTypes.Paragraph, node.Type);
            Assert.False(node.Attributes.ContainsKey(AttributeKeys.Level));
        });
        AssertActiveBlockType(toolbar, "paragraph");

        heading1.Command.Execute(null);

        Assert.All(state.Document.Root.Children, node =>
        {
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(1, node.Attributes.GetInt(AttributeKeys.Level));
        });
        AssertActiveBlockType(toolbar, "heading1");
    }

    [Fact]
    public void IsEditableFalseHidesToolbarDisablesItemsAndCommands()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        using var toolbar = CreateToolbar(state, out var editor);
        var bold = toolbar.FormatItems.Single(item => item.Key == "bold");
        var heading = toolbar.BlockTypes.Single(item => item.Key == "heading2");
        toolbar.OpenLinkEditorCommand.Execute(null);
        Assert.True(toolbar.IsVisible);
        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.True(bold.IsEnabled);
        Assert.True(heading.IsEnabled);
        Assert.True(heading.Command.CanExecute(null));

        editor.IsEditable = false;

        Assert.False(toolbar.IsVisible);
        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.False(toolbar.IsBlockTypePickerOpen);
        Assert.False(toolbar.IsColorMenuOpen);
        Assert.All(toolbar.FormatItems, item => Assert.False(item.IsEnabled));
        Assert.All(toolbar.BlockTypes, item => Assert.False(item.IsEnabled));
        Assert.All(toolbar.BlockTypes, item => Assert.False(item.Command.CanExecute(null)));
        Assert.All(toolbar.ColorSwatches, item => Assert.False(item.Command.CanExecute(null)));
        Assert.False(toolbar.OpenLinkEditorCommand.CanExecute(null));
        Assert.False(toolbar.ApplyLinkCommand.CanExecute(null));
        Assert.False(toolbar.RemoveLinkCommand.CanExecute(null));
        Assert.False(toolbar.ToggleBlockTypePickerCommand.CanExecute(null));
        Assert.False(toolbar.ToggleColorMenuCommand.CanExecute(null));
        Assert.False(toolbar.ResetColorCommand.CanExecute(null));
        Assert.True(toolbar.CancelLinkEditorCommand.CanExecute(null));
        Assert.True(toolbar.CloseColorMenuCommand.CanExecute(null));

        var documentBefore = state.Document;
        bold.Command.Execute(null);
        heading.Command.Execute(null);

        Assert.Same(documentBefore, state.Document);

        editor.IsEditable = true;

        Assert.True(toolbar.IsVisible);
        Assert.True(bold.IsEnabled);
        Assert.True(heading.IsEnabled);
        Assert.True(heading.Command.CanExecute(null));
        Assert.True(toolbar.OpenLinkEditorCommand.CanExecute(null));
        Assert.True(toolbar.ToggleBlockTypePickerCommand.CanExecute(null));
        Assert.True(toolbar.ToggleColorMenuCommand.CanExecute(null));
    }

    [Fact]
    public void ItemCollectionsAndInstancesRemainStableAcrossRefreshes()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        using var toolbar = CreateToolbar(state, out var editor);
        var formatCollection = toolbar.FormatItems;
        var blockCollection = toolbar.BlockTypes;
        var formatSnapshot = toolbar.FormatItems.ToArray();
        var blockSnapshot = toolbar.BlockTypes.ToArray();

        Assert.True(editor.SetHeading(2));
        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 3));
        editor.ToggleBoldCommand.Execute(null);
        editor.IsEditable = false;
        toolbar.Refresh();
        editor.IsEditable = true;
        toolbar.Refresh();

        Assert.Same(formatCollection, toolbar.FormatItems);
        Assert.Same(blockCollection, toolbar.BlockTypes);
        Assert.Equal(formatSnapshot.Length, toolbar.FormatItems.Count);
        Assert.Equal(blockSnapshot.Length, toolbar.BlockTypes.Count);
        for (var i = 0; i < formatSnapshot.Length; i++)
        {
            Assert.Same(formatSnapshot[i], toolbar.FormatItems[i]);
        }

        for (var i = 0; i < blockSnapshot.Length; i++)
        {
            Assert.Same(blockSnapshot[i], toolbar.BlockTypes[i]);
        }

        Assert.Same(formatSnapshot[0].Command, toolbar.FormatItems[0].Command);
        Assert.True(toolbar.FormatItems.Single(item => item.Key == "bold").IsActive);
        Assert.True(toolbar.BlockTypes.Single(item => item.Key == "heading2").IsActive);
    }

    [Fact]
    public void BlockTypesIncludeCalloutAndCodeAndCommandsCloseThePicker()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        using var toolbar = CreateToolbar(state, out _);
        var callout = toolbar.BlockTypes.Single(item => item.Key == "callout");
        var code = toolbar.BlockTypes.Single(item => item.Key == "code");

        toolbar.ToggleBlockTypePickerCommand.Execute(null);
        Assert.True(toolbar.IsBlockTypePickerOpen);

        callout.Command.Execute(null);

        Assert.Equal(BlockTypes.Callout, state.Document.Root.Children[0].Type);
        Assert.False(toolbar.IsBlockTypePickerOpen);
        Assert.True(callout.IsActive);
        Assert.All(toolbar.BlockTypes.Where(item => item != callout), item => Assert.False(item.IsActive));

        toolbar.OpenBlockTypePickerCommand.Execute(null);
        Assert.True(toolbar.IsBlockTypePickerOpen);

        code.Command.Execute(null);

        Assert.Equal(BlockTypes.Code, state.Document.Root.Children[0].Type);
        Assert.False(toolbar.IsBlockTypePickerOpen);
        Assert.True(code.IsActive);
        Assert.False(callout.IsActive);
    }

    [Fact]
    public void PopoverStateIsSingleSurfaceClosedBySelectionChangeAndToggles()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        using var toolbar = CreateToolbar(state, out var editor);

        toolbar.OpenBlockTypePickerCommand.Execute(null);
        Assert.True(toolbar.IsBlockTypePickerOpen);

        toolbar.OpenColorMenuCommand.Execute(null);
        Assert.True(toolbar.IsColorMenuOpen);
        Assert.False(toolbar.IsBlockTypePickerOpen);

        toolbar.OpenLinkEditorCommand.Execute(null);
        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.False(toolbar.IsColorMenuOpen);

        toolbar.ToggleBlockTypePickerCommand.Execute(null);
        Assert.True(toolbar.IsBlockTypePickerOpen);
        Assert.False(toolbar.IsLinkEditorOpen);

        toolbar.ToggleBlockTypePickerCommand.Execute(null);
        Assert.False(toolbar.IsBlockTypePickerOpen);

        toolbar.OpenLinkEditorCommand.Execute(null);
        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 4));

        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.False(toolbar.IsBlockTypePickerOpen);
        Assert.False(toolbar.IsColorMenuOpen);

        toolbar.OpenColorMenuCommand.Execute(null);
        Assert.True(toolbar.IsColorMenuOpen);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 4));
        Assert.False(toolbar.IsColorMenuOpen);

        toolbar.OpenColorMenuCommand.Execute(null);
        editor.IsEditable = false;
        Assert.False(toolbar.IsColorMenuOpen);
        Assert.False(toolbar.ToggleColorMenuCommand.CanExecute(null));
    }

    [Fact]
    public void FormatItemsRefreshForPendingMarksAtCollapsedCaret()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hi")),
            new NodePath(0),
            2);
        using var toolbar = CreateToolbar(state, out var editor);
        var bold = toolbar.FormatItems.Single(item => item.Key == "bold");
        Assert.False(toolbar.IsVisible);
        Assert.False(bold.IsActive);

        editor.ToggleBoldCommand.Execute(null);

        Assert.False(toolbar.IsVisible);
        Assert.True(bold.IsActive);
        Assert.True(state.PendingMarks.GetBool(InlineKeys.Bold));

        editor.ToggleBoldCommand.Execute(null);

        Assert.False(bold.IsActive);
        Assert.False(toolbar.IsVisible);
    }

    [Fact]
    public void DisposeStopsRefreshingFromEditorChanges()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        var toolbar = CreateToolbar(state, out var editor);
        var bold = toolbar.FormatItems.Single(item => item.Key == "bold");
        Assert.True(toolbar.IsVisible);
        Assert.False(bold.IsActive);
        Assert.True(bold.IsEnabled);

        toolbar.Dispose();
        toolbar.Dispose();

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 2));
        editor.ToggleBoldCommand.Execute(null);
        editor.IsEditable = false;

        Assert.True(toolbar.IsVisible);
        Assert.True(bold.IsEnabled);
        Assert.False(bold.IsActive);
    }
}
