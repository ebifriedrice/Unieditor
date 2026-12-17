using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class MobileToolbarViewModelTests
{
    private static EditorViewModel ThreeParagraphEditor(int caretBlock = 1)
    {
        var document = TestHelpers.Page(
            TestHelpers.Paragraph("first"),
            TestHelpers.Paragraph("second"),
            TestHelpers.Paragraph("third"));
        return new EditorViewModel(TestHelpers.Collapsed(document, new NodePath(caretBlock), 0));
    }

    [Fact]
    public void EditorOwnsMobileToolbarSharingFormatItemsAndDisposeStopsRefresh()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hello"), TestHelpers.Paragraph("world")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);
        var toolbar = editor.MobileToolbar;

        Assert.Same(editor, toolbar.Editor);
        Assert.Same(editor.Toolbar, toolbar.SelectionToolbar);
        Assert.Same(editor.Toolbar.FormatItems, toolbar.FormatItems);
        Assert.True(toolbar.CanInsertBlock);
        Assert.True(toolbar.CanMoveDown);
        Assert.True(toolbar.CanTurnInto);

        int changes = 0;
        toolbar.PropertyChanged += (_, _) => changes++;
        editor.Dispose();
        editor.Dispose();
        toolbar.Dispose();
        state.SetCaret(new DocumentPosition(new NodePath(1), 0));
        editor.IsEditable = false;

        Assert.Equal(0, changes);
    }

    [Fact]
    public void AvailabilityTracksCaretSelectionAndEditableState()
    {
        using var editor = ThreeParagraphEditor();
        var toolbar = editor.MobileToolbar;

        Assert.True(toolbar.CanInsertBlock);
        Assert.True(toolbar.CanTurnInto);
        Assert.True(toolbar.CanIndent);
        Assert.False(toolbar.CanOutdent);
        Assert.True(toolbar.CanMoveUp);
        Assert.True(toolbar.CanMoveDown);
        Assert.True(toolbar.CanDuplicate);
        Assert.True(toolbar.CanDelete);
        Assert.False(toolbar.CanUndo);
        Assert.False(toolbar.CanRedo);
        Assert.Equal(new NodePath(1), toolbar.TargetBlockPath);
        Assert.Equal("1 word, 6 characters", toolbar.TargetBlockCountText);
        Assert.True(toolbar.TryGetTargetBlock(out var block));
        Assert.Equal("second", Assert.IsType<ParagraphBlockViewModel>(block).Content.Text);

        editor.SetCaret(new DocumentPosition(new NodePath(0), 0));

        Assert.False(toolbar.CanMoveUp);
        Assert.True(toolbar.CanMoveDown);
        Assert.False(toolbar.CanIndent);
        Assert.Equal(new NodePath(0), toolbar.TargetBlockPath);
        Assert.Equal("1 word, 5 characters", toolbar.TargetBlockCountText);

        editor.SetCaret(new DocumentPosition(new NodePath(2), 0));
        Assert.True(toolbar.CanMoveUp);
        Assert.False(toolbar.CanMoveDown);

        editor.SetCaret(new DocumentPosition(new NodePath(1), 0));
        Assert.True(toolbar.IndentCommand.CanExecute(null));
        toolbar.IndentCommand.Execute(null);
        Assert.True(toolbar.CanOutdent);
        Assert.Equal(new NodePath(0, 0), toolbar.TryGetTargetPath(out var nested) ? nested : default);

        editor.IsEditable = false;
        Assert.False(toolbar.CanInsertBlock);
        Assert.False(toolbar.CanTurnInto);
        Assert.False(toolbar.CanIndent);
        Assert.False(toolbar.CanOutdent);
        Assert.False(toolbar.CanMoveUp);
        Assert.False(toolbar.CanMoveDown);
        Assert.False(toolbar.CanDuplicate);
        Assert.False(toolbar.CanDelete);
        Assert.False(toolbar.IndentCommand.CanExecute(null));
    }

    [Fact]
    public void SheetItemsReuseCatalogAndActionsMetadata()
    {
        using var editor = ThreeParagraphEditor();
        var toolbar = editor.MobileToolbar;

        var insertItems = toolbar.GetInsertSheetItems();
        var insertCatalog = BlockMenuCatalog.CreateDefault();
        Assert.Equal(insertCatalog.Count, insertItems.Count);
        for (var i = 0; i < insertCatalog.Count; i++)
        {
            Assert.Same(insertCatalog[i], insertItems[i].BlockItem);
            Assert.Equal(insertCatalog[i].Key, insertItems[i].Key);
            Assert.Equal(insertCatalog[i].Title, insertItems[i].Title);
            Assert.Equal(insertCatalog[i].IconKey, insertItems[i].IconKey);
            Assert.Equal(insertCatalog[i].Group, insertItems[i].Group);
            Assert.Equal(insertCatalog[i].ShortcutHint, insertItems[i].ShortcutHint);
            Assert.True(insertItems[i].IsEnabled);
            Assert.Equal("insert", insertItems[i].ActionKey);
        }

        var turnIntoItems = toolbar.GetTurnIntoSheetItems();
        var turnIntoCatalog = BlockMenuCatalog.CreateTurnInto();
        Assert.Equal(turnIntoCatalog.Count, turnIntoItems.Count);
        Assert.Equal(
            turnIntoCatalog.Select(item => item.Group),
            turnIntoItems.Select(item => item.Group));
        var textRow = turnIntoItems.Single(item => item.Key == "text");
        Assert.True(textRow.IsActive);
        Assert.True(textRow.IsEnabled);
        var headingRow = turnIntoItems.Single(item => item.Key == "heading-1");
        Assert.False(headingRow.IsActive);
        Assert.True(headingRow.IsEnabled);
        Assert.All(turnIntoItems, item => Assert.Equal("convert", item.ActionKey));

        var actions = toolbar.GetActionSheetItems();
        Assert.Equal(
            ["Turn into", "Color", "Insert below", "Duplicate", "Move up", "Move down", "Contenteditable", "Delete"],
            actions.Select(item => item.Title));
        Assert.Equal(
            ["turn-into", "color", "insert-below", "duplicate", "move-up", "move-down", "toggle-contenteditable", "delete"],
            actions.Select(item => item.ActionKey));
        Assert.Equal(
            ["Text", "Text", "Text", "", "", "", "Block", ""],
            actions.Select(item => item.Group));
        Assert.True(actions[0].ShowChevron);
        Assert.True(actions[1].ShowChevron);
        Assert.True(actions[^1].IsDestructive);
        Assert.All(actions, item => Assert.True(item.IsEnabled));

        editor.SetCaret(new DocumentPosition(new NodePath(0), 0));
        var firstBlockActions = toolbar.GetActionSheetItems();
        Assert.True(firstBlockActions.Single(item => item.ActionKey == "turn-into").IsEnabled);
        Assert.False(firstBlockActions.Single(item => item.ActionKey == "move-up").IsEnabled);
        Assert.True(firstBlockActions.Single(item => item.ActionKey == "move-down").IsEnabled);
    }

    [Fact]
    public void TurnIntoAndInsertItemsProjectAvailability()
    {
        var codeDocument = TestHelpers.Page(
            TestHelpers.TextBlock(
                BlockTypes.Code,
                "code",
                children: [TestHelpers.Paragraph("child")]));
        var codeEditor = new EditorViewModel(
            TestHelpers.Collapsed(codeDocument, new NodePath(0), 0));
        using var _ = codeEditor;
        var codeToolbar = codeEditor.MobileToolbar;

        Assert.True(codeToolbar.CanTurnInto);
        var codeItems = codeToolbar.GetTurnIntoSheetItems();
        var codeRow = codeItems.Single(item => item.Key == "code-block");
        Assert.True(codeRow.IsActive);
        Assert.True(codeRow.IsEnabled);
        var calloutRow = codeItems.Single(item => item.Key == "callout");
        Assert.False(calloutRow.IsActive);
        Assert.False(calloutRow.IsEnabled);
        Assert.True(codeItems.Single(item => item.Key == "text").IsEnabled);
        Assert.True(codeItems.Single(item => item.Key == "heading-1").IsEnabled);
        Assert.False(codeToolbar.ConvertBlock(
            BlockMenuCatalog.CreateTurnInto().Single(item => item.Key == "callout")));
        Assert.False(codeToolbar.ConvertBlock(
            BlockMenuCatalog.CreateTurnInto().Single(item => item.Key == "code-block")));
        Assert.True(codeToolbar.ConvertBlock(
            BlockMenuCatalog.CreateTurnInto().Single(item => item.Key == "text")));
        Assert.Equal(BlockTypes.Paragraph, codeEditor.State.Document.Root.Children[0].Type);
        Assert.Single(codeEditor.State.Document.Root.Children[0].Children);

        var editor = ThreeParagraphEditor(caretBlock: 0);
        using var __ = editor;
        var toolbar = editor.MobileToolbar;
        Assert.True(toolbar.CanTurnInto);
        var currentItems = toolbar.GetTurnIntoSheetItems();
        Assert.True(currentItems.Single(item => item.Key == "text").IsActive);
        Assert.True(currentItems.Single(item => item.Key == "heading-1").IsEnabled);
        Assert.False(toolbar.ConvertBlock(
            BlockMenuCatalog.CreateTurnInto().Single(item => item.Key == "text")));
        Assert.True(toolbar.ConvertBlock(
            BlockMenuCatalog.CreateTurnInto().Single(item => item.Key == "heading-1")));
        Assert.Equal(BlockTypes.Heading, editor.State.Document.Root.Children[0].Type);
        Assert.True(editor.CanUndo);
    }

    [Fact]
    public void CommandsMutateTargetBlockWithUndoSemantics()
    {
        using var editor = ThreeParagraphEditor();
        var toolbar = editor.MobileToolbar;

        Assert.True(toolbar.InsertBelow());
        Assert.Equal(4, editor.Blocks.Count);
        Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);
        Assert.True(toolbar.CanUndo);
        toolbar.UndoCommand.Execute(null);
        Assert.Equal(3, editor.Blocks.Count);

        editor.SetCaret(new DocumentPosition(new NodePath(1), 0));
        Assert.True(toolbar.ExecuteAction("duplicate"));
        Assert.Equal(4, editor.Blocks.Count);
        Assert.Equal("second", Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]).Content.Text);
        toolbar.UndoCommand.Execute(null);

        editor.SetCaret(new DocumentPosition(new NodePath(1), 0));
        Assert.True(toolbar.ExecuteAction("move-up"));
        Assert.Equal("second", Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]).Content.Text);
        Assert.Equal("first", Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]).Content.Text);
        toolbar.UndoCommand.Execute(null);

        editor.SetCaret(new DocumentPosition(new NodePath(1), 0));
        Assert.True(toolbar.ExecuteAction("move-down"));
        Assert.Equal("third", Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]).Content.Text);
        Assert.Equal("second", Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]).Content.Text);
        toolbar.UndoCommand.Execute(null);

        editor.SetCaret(new DocumentPosition(new NodePath(1), 0));
        Assert.True(toolbar.ExecuteAction("delete"));
        Assert.Equal(2, editor.Blocks.Count);
        Assert.Equal("third", Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]).Content.Text);
        toolbar.UndoCommand.Execute(null);
        Assert.Equal(3, editor.Blocks.Count);

        Assert.False(toolbar.ExecuteAction("unknown"));
        Assert.False(toolbar.ExecuteAction("turn-into"));
        Assert.False(toolbar.ExecuteAction("color"));
    }

    [Fact]
    public void LinkEditorLifecycleValidatesNormalizesRemovesAndClosesOnSelectionChange()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello world")),
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        using var editor = new EditorViewModel(state);
        var toolbar = editor.MobileToolbar;

        Assert.False(toolbar.IsLinkEditorOpen);
        toolbar.OpenLinkEditorCommand.Execute(null);
        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.Equal(string.Empty, toolbar.LinkUrl);
        Assert.False(toolbar.CanRemoveLink);

        toolbar.LinkUrl = "not a url";
        toolbar.ApplyLinkCommand.Execute(null);
        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.Equal("Enter a valid http, https, or mailto link.", toolbar.LinkError);
        Assert.Null(FormattingCommands.GetLinkAtSelection(state));

        toolbar.LinkUrl = "example.com";
        toolbar.ApplyLinkCommand.Execute(null);
        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.Null(toolbar.LinkError);
        Assert.Equal("https://example.com", toolbar.LinkUrl);
        Assert.True(toolbar.CanRemoveLink);
        Assert.Equal("https://example.com", FormattingCommands.GetLinkAtSelection(state));
        Assert.True(editor.CanUndo);

        toolbar.OpenLinkEditorCommand.Execute(null);
        Assert.Equal("https://example.com", toolbar.LinkUrl);
        Assert.True(toolbar.CanRemoveLink);
        toolbar.RemoveLinkCommand.Execute(null);
        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.False(toolbar.CanRemoveLink);
        Assert.Null(FormattingCommands.GetLinkAtSelection(state));

        toolbar.OpenLinkEditorCommand.Execute(null);
        toolbar.LinkUrl = "mailto:user@example.com";
        toolbar.ApplyLinkCommand.Execute(null);
        Assert.Equal("mailto:user@example.com", FormattingCommands.GetLinkAtSelection(state));

        toolbar.OpenLinkEditorCommand.Execute(null);
        toolbar.LinkUrl = "   ";
        toolbar.ApplyLinkCommand.Execute(null);
        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.Null(FormattingCommands.GetLinkAtSelection(state));

        toolbar.OpenLinkEditorCommand.Execute(null);
        toolbar.LinkUrl = "not a url";
        toolbar.ApplyLinkCommand.Execute(null);
        Assert.NotNull(toolbar.LinkError);
        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 4));
        Assert.False(toolbar.IsLinkEditorOpen);
        Assert.Null(toolbar.LinkError);

        toolbar.OpenLinkEditorCommand.Execute(null);
        toolbar.CancelLinkEditorCommand.Execute(null);
        Assert.False(toolbar.IsLinkEditorOpen);
    }

    [Fact]
    public void ApplyLinkOnCollapsedCaretReportsValidationError()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            2);
        using var editor = new EditorViewModel(state);
        var toolbar = editor.MobileToolbar;

        toolbar.OpenLinkEditorCommand.Execute(null);
        toolbar.LinkUrl = "example.com";
        toolbar.ApplyLinkCommand.Execute(null);

        Assert.True(toolbar.IsLinkEditorOpen);
        Assert.Equal("The link could not be applied to the current selection.", toolbar.LinkError);
        Assert.Null(FormattingCommands.GetLinkAtSelection(state));
    }
}
