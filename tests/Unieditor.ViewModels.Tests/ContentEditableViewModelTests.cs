using System.Threading.Tasks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Files;
using Unieditor.Core.Input;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class ContentEditableViewModelTests
{
    private static Attributes NonEditable(Attributes? attributes = null)
    {
        return (attributes ?? Attributes.Empty).Set(AttributeKeys.ContentEditable, false);
    }

    private static Node Paragraph(
        string text,
        bool? contentEditable = null,
        string? id = null,
        Attributes? extra = null)
    {
        var attributes = extra ?? Attributes.Empty;
        if (contentEditable.HasValue)
        {
            attributes = attributes.Set(AttributeKeys.ContentEditable, contentEditable.Value);
        }

        return new Node(BlockTypes.Paragraph, attributes, Unieditor.Core.Text.TextDelta.FromPlainText(text), id: id);
    }

    private static Document NestedParagraphDocument(out Node leaf)
    {
        leaf = Paragraph("leaf", id: "leaf");
        var column = new Node(BlockTypes.Column, children: [leaf], id: "column");
        var list = new Node(BlockTypes.ColumnList, children: [column], id: "list");
        return new Document(new Node(BlockTypes.Page, children: [list, Paragraph("tail", id: "tail")]));
    }

    [Fact]
    public void BlockContentEditableTracksNearestExplicitAncestorPageHostAndReconciliation()
    {
        var document = NestedParagraphDocument(out _);
        var editor = new EditorViewModel(TestHelpers.Collapsed(document, new NodePath(0, 0, 0), 1));
        try
        {
            Assert.True(editor.IsPageContentEditable);
            Assert.True(editor.IsContentEditable(new NodePath(0)));
            Assert.True(editor.IsContentEditable(new NodePath(0, 0, 0)));
            var leaf = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0].Children[0].Children[0]);
            var list = editor.Blocks[0];
            Assert.True(leaf.IsContentEditable);
            Assert.True(leaf.IsDocumentContentEditable);
            Assert.True(leaf.IsSubtreeContentEditable);
            Assert.True(list.IsSubtreeContentEditable);

            var changed = new List<string?>();
            leaf.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));

            Assert.False(list.IsContentEditable);
            Assert.False(list.IsSubtreeContentEditable);
            Assert.False(leaf.IsContentEditable);
            Assert.False(leaf.IsDocumentContentEditable);
            Assert.False(editor.IsBlockContentEditable(new NodePath(0, 0, 0)));
            Assert.False(editor.IsSubtreeContentEditable(new NodePath(0)));
            Assert.True(editor.IsSubtreeContentEditable(new NodePath(1)));
            Assert.Contains(nameof(BlockViewModel.IsContentEditable), changed);
            Assert.False(leaf.IsContentEditable);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0, 0, 0), true));
            Assert.True(leaf.IsContentEditable);
            Assert.False(list.IsContentEditable);
            Assert.False(list.IsSubtreeContentEditable);
            Assert.True(editor.IsContentEditable(new NodePath(0, 0, 0)));
            Assert.False(editor.IsParentContentEditable(new NodePath(0, 0, 0)));
            Assert.False(editor.IsPageContentEditable == false);

            Assert.True(editor.SetPageContentEditable(false));
            Assert.False(editor.IsPageContentEditable);
            Assert.True(leaf.IsContentEditable);
            Assert.False(editor.Blocks[1].IsContentEditable);
            Assert.True(editor.SetPageContentEditable(true));
            Assert.True(editor.IsPageContentEditable);
            Assert.True(leaf.IsContentEditable);
            Assert.True(editor.Blocks[1].IsContentEditable);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), true));
            Assert.True(leaf.IsContentEditable);
            editor.IsEditable = false;
            Assert.False(leaf.IsContentEditable);
            Assert.False(editor.Blocks[1].IsContentEditable);
            Assert.False(editor.IsContentEditable(new NodePath(1)));
            Assert.False(editor.IsPageContentEditable);
            editor.IsEditable = true;
            Assert.True(leaf.IsContentEditable);
            Assert.True(editor.IsPageContentEditable);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void ContentEditableWrappersRespectHostOverrideAndPreserveSelectionAndPendingMarks()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [Paragraph("abc")]));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 1);
        var editor = new EditorViewModel(state);
        try
        {
            editor.ToggleBoldCommand.Execute(null);
            Assert.True(Unieditor.Core.Commands.FormattingCommands.IsBoldActive(state));
            var pending = state.PendingMarks;
            var selection = state.Selection;
            var changed = new List<string?>();
            editor.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

            Assert.True(editor.ToggleBlockContentEditable(new NodePath(0)));
            Assert.False(editor.IsContentEditable(new NodePath(0)));
            Assert.Equal(pending, state.PendingMarks);
            Assert.Equal(selection, state.Selection);
            Assert.True(editor.ToggleBlockContentEditable(new NodePath(0)));
            Assert.True(editor.IsContentEditable(new NodePath(0)));

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            Assert.True(editor.SetPageContentEditable(false));
            Assert.False(editor.IsPageContentEditable);
            Assert.Contains(nameof(EditorViewModel.IsPageContentEditable), changed);
            var undoBefore = state.History.UndoCount;
            editor.IsEditable = false;
            Assert.False(editor.IsSelectionContentEditable);
            Assert.False(editor.CanEditSelection);
            Assert.False(editor.SetBlockContentEditable(new NodePath(0), true));
            Assert.False(editor.ToggleBlockContentEditable(new NodePath(0)));
            Assert.False(editor.SetPageContentEditable(true));
            Assert.Equal(undoBefore, state.History.UndoCount);

            editor.IsEditable = true;
            Assert.True(editor.SetPageContentEditable(true));
            Assert.True(editor.IsPageContentEditable);
            Assert.True(editor.SetBlockContentEditable(new NodePath(0), true));
            Assert.True(editor.IsContentEditable(new NodePath(0)));
            Assert.True(editor.SetBlockContentEditable(new NodePath(0), true) == false);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task NonEditableCaretRejectsVmEditingFormattingAndClipboardCutButAllowsNavigationAndCopy()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("abc", contentEditable: false, id: "non-editable"),
            Paragraph("def", id: "editable"),
        ]));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 1);
        var fake = new FakeClipboard();
        var editor = new EditorViewModel(state) { Clipboard = fake };
        try
        {
            var documentBefore = state.Document;
            var selectionBefore = state.Selection;

            editor.InsertText("x");
            Assert.False(editor.InsertNewline());
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.Enter)));
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.Backspace)));
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.Delete)));
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.B, KeyModifiers.Control)));
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.I, KeyModifiers.Control)));
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.U, KeyModifiers.Control)));
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.K, KeyModifiers.Control)));
            editor.ToggleBoldCommand.Execute(null);
            editor.ToggleItalicCommand.Execute(null);
            Assert.False(editor.SetTextColor("#ff0000"));
            Assert.False(editor.SetBackgroundColor("#00ff00"));
            Assert.False(editor.SetAlignment("center"));
            Assert.False(editor.SetTextDirection("rtl"));
            Assert.False(editor.ClearFormatting());
            Assert.False(editor.SetLink("https://example.com"));
            Assert.False(editor.RemoveLink());
            Assert.False(editor.SetHeading(2));
            Assert.False(editor.SetParagraph());
            Assert.False(editor.SetBulletedList());
            Assert.False(editor.SetQuote());
            Assert.False(editor.InsertCodeBlock());
            Assert.False(editor.InsertCallout());
            Assert.False(editor.InsertMathBlock("x^2"));
            Assert.False(editor.InsertColumns(2));
            Assert.False(editor.InsertTable());
            Assert.False(editor.InsertBlockAtSelection(BlockTypes.Paragraph));
            Assert.False(editor.ConvertBlock(new NodePath(0), BlockTypes.Heading));
            Assert.False(editor.MoveBlockUp(new NodePath(0)));
            Assert.False(editor.MoveBlockDown(new NodePath(0)));
            Assert.False(editor.MoveBlock(new NodePath(0), new NodePath(1), before: true));
            Assert.False(editor.DuplicateBlock(new NodePath(0)));
            Assert.False(editor.DeleteBlock(new NodePath(0)));
            editor.IndentCommand.Execute(null);
            editor.OutdentCommand.Execute(null);
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.X, KeyModifiers.Control)));
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.V, KeyModifiers.Control)));
            Assert.False(editor.CanCut);
            Assert.False(editor.CanPaste);
            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.C, KeyModifiers.Control)));

            Assert.Same(documentBefore, state.Document);
            Assert.Equal(selectionBefore, state.Selection);
            Assert.Equal(0, state.History.UndoCount);
            Assert.Equal(0, fake.SetCount);
            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Right)));
            Assert.Equal(new DocumentPosition(new NodePath(0), 2), state.Selection!.Start);
            Assert.False(editor.HandleKey(new KeyGesture(EditorKey.B, KeyModifiers.Control)));

            editor.SelectAllCommand.Execute(null);
            Assert.True(editor.CanCopy);
            Assert.False(editor.CanCut);
            Assert.False(editor.CanPaste);
            Assert.NotNull(Unieditor.Core.Commands.ClipboardCommands.Copy(state));
            await editor.CutAsync(TestContext.Current.CancellationToken);
            Assert.Equal(0, fake.SetCount);
            Assert.Same(documentBefore, state.Document);

            editor.SetCaret(new DocumentPosition(new NodePath(1), 0));
            Assert.True(editor.InsertNewline());
            Assert.True(editor.CanUndo);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void ExplicitTrueDescendantUnderNonEditableContainerAllowsTextFormattingButNotStructure()
    {
        var island = Paragraph("island", contentEditable: true);
        var nonEditableColumn = new Node(BlockTypes.Column, NonEditable(), children: [island]);
        var document = new Document(new Node(BlockTypes.Page, children: [nonEditableColumn]));
        var editor = new EditorViewModel(TestHelpers.Collapsed(document, new NodePath(0, 0), 3));
        try
        {
            Assert.True(editor.IsContentEditable(new NodePath(0, 0)));
            Assert.False(editor.IsContentEditable(new NodePath(0)));
            Assert.False(editor.IsParentContentEditable(new NodePath(0, 0)));
            Assert.True(editor.IsSelectionContentEditable);
            Assert.True(editor.CanEditSelection);

            editor.InsertText("!");
            Assert.Equal("isl!and", editor.State.Document.GetNode(new NodePath(0, 0)).Delta!.PlainText);
            editor.SetSelection(new DocumentSelection(new NodePath(0, 0), 0, 3));
            editor.ToggleBoldCommand.Execute(null);
            Assert.True(Unieditor.Core.Commands.FormattingCommands.IsBoldActive(editor.State));
            Assert.True(editor.Toolbar.FormatItems.All(item => item.IsEnabled));
            Assert.True(editor.SetTextColor("#112233"));
            Assert.True(editor.ClearFormatting());

            var before = editor.State.Document;
            Assert.False(editor.InsertNewline());
            Assert.False(editor.InsertBlockAfter(new NodePath(0, 0), BlockTypes.Paragraph));
            Assert.False(editor.InsertBlockAtSelection(BlockTypes.Paragraph));
            Assert.False(editor.InsertTable());
            Assert.False(editor.InsertColumns(2));
            Assert.False(editor.InsertBlockAtSelection(BlockTypes.Paragraph));
            Assert.False(editor.DuplicateBlock(new NodePath(0, 0)));
            Assert.False(editor.DeleteBlock(new NodePath(0, 0)));
            Assert.False(editor.MoveBlock(new NodePath(0, 0), new NodePath(0), before: true));
            Assert.Same(before, editor.State.Document);

            Assert.True(editor.ToggleBlockContentEditable(new NodePath(0, 0)));
            Assert.False(editor.IsContentEditable(new NodePath(0, 0)));
            Assert.True(editor.ToggleBlockContentEditable(new NodePath(0, 0)));
            Assert.True(editor.IsContentEditable(new NodePath(0, 0)));
            Assert.False(editor.IsContentEditable(new NodePath(0)));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void SelectionToolbarDisablesFormattingWhenSelectionIntersectsNonEditableBlock()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("one"),
            Paragraph("two", contentEditable: false),
            Paragraph("three"),
        ]));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(2), 2));
        var editor = new EditorViewModel(new EditorState(document, selection));
        try
        {
            Assert.False(editor.CanEditSelection);
            Assert.False(editor.IsSelectionContentEditable);
            Assert.True(editor.Toolbar.IsVisible);
            Assert.False(editor.Toolbar.IsSelectionContentEditable);
            Assert.False(editor.Toolbar.CanFormatSelection);
            Assert.All(editor.Toolbar.FormatItems, item => Assert.False(item.IsEnabled));
            Assert.All(editor.Toolbar.BlockTypes, item => Assert.False(item.IsEnabled));
            Assert.False(editor.Toolbar.OpenBlockTypePickerCommand.CanExecute(null));
            Assert.False(editor.Toolbar.ToggleColorMenuCommand.CanExecute(null));
            Assert.False(editor.Toolbar.OpenLinkEditorCommand.CanExecute(null));
            editor.Toolbar.OpenColorMenu();
            editor.Toolbar.OpenLinkEditor();
            Assert.False(editor.Toolbar.IsColorMenuOpen);
            Assert.False(editor.Toolbar.IsLinkEditorOpen);
            Assert.False(editor.SetTextColor("#ff0000"));
            editor.ToggleBoldCommand.Execute(null);
            Assert.False(Unieditor.Core.Commands.FormattingCommands.IsBoldActive(editor.State));

            editor.SetBlockContentEditable(new NodePath(1), true);

            Assert.True(editor.CanEditSelection);
            Assert.True(editor.IsSelectionContentEditable);
            Assert.True(editor.Toolbar.IsSelectionContentEditable);
            Assert.True(editor.Toolbar.CanFormatSelection);
            Assert.All(editor.Toolbar.FormatItems, item => Assert.True(item.IsEnabled));
            Assert.All(editor.Toolbar.BlockTypes, item => Assert.True(item.IsEnabled));
            Assert.True(editor.Toolbar.OpenBlockTypePickerCommand.CanExecute(null));
            Assert.True(editor.Toolbar.ToggleColorMenuCommand.CanExecute(null));
            Assert.True(editor.Toolbar.OpenLinkEditorCommand.CanExecute(null));
            editor.Toolbar.OpenColorMenu();
            Assert.True(editor.Toolbar.IsColorMenuOpen);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void SlashSessionRejectsAndClosesOnNonEditableBlock()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [Paragraph("/")]));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 1);
        var editor = new EditorViewModel(state);
        try
        {
            Assert.True(editor.TryOpenAt(new NodePath(0), 0));
            Assert.True(editor.Slash.IsOpen);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));

            Assert.False(editor.Slash.IsOpen);
            Assert.False(editor.TryOpenAt(new NodePath(0), 0));
            Assert.False(editor.Slash.ExecuteSelected());

            editor.SetBlockContentEditable(new NodePath(0), true);
            Assert.True(editor.TryOpenAt(new NodePath(0), 0));
            Assert.True(editor.Slash.IsOpen);
            editor.InsertText("head");
            Assert.True(editor.Slash.IsOpen);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void PageHeaderSettersAreBlockedByNonEditablePage()
    {
        var document = new Document(
            new Node(
                BlockTypes.Page,
                Attributes.Empty.Set(AttributeKeys.PageTitle, "Title"),
                children: [Paragraph("body")]));
        var editor = new EditorViewModel(TestHelpers.Collapsed(document, new NodePath(0), 1));
        try
        {
            var changed = new List<string?>();
            editor.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
            Assert.Equal("Title", editor.PageTitle);
            Assert.True(editor.SetPageTitle("Changed"));
            Assert.Equal("Changed", editor.PageTitle);

            Assert.True(editor.SetPageContentEditable(false));
            Assert.False(editor.IsPageContentEditable);
            Assert.Contains(nameof(EditorViewModel.IsPageContentEditable), changed);
            Assert.False(editor.SetPageTitle("Blocked"));
            Assert.False(editor.SetPageIcon("📝"));
            Assert.False(editor.SetPageCover("violet"));
            Assert.Equal("Changed", editor.PageTitle);
            Assert.Equal(string.Empty, editor.PageIcon);
            Assert.Equal(string.Empty, editor.PageCover);
            Assert.True(editor.SetPageContentEditable(true));

            editor.IsEditable = false;
            Assert.False(editor.SetPageTitle("Still blocked"));
            Assert.False(editor.SetPageContentEditable(false));
            editor.IsEditable = true;
            Assert.True(editor.IsPageContentEditable);
            Assert.True(editor.SetPageIcon("📝"));
            Assert.Equal("📝", editor.PageIcon);
            Assert.True(editor.SetPageCover("violet"));
            Assert.Equal("violet", editor.PageCover);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void BlockViewModelsRespectContentEditableForTodoCalloutCodeMathAndAttachments()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            TestHelpers.TextBlock(BlockTypes.TodoList, "task", TestHelpers.Attrs((AttributeKeys.Checked, false))),
            TestHelpers.TextBlock(BlockTypes.Callout, "callout", TestHelpers.Attrs((AttributeKeys.Icon, "💡"))),
            TestHelpers.TextBlock(BlockTypes.Code, "code", TestHelpers.Attrs((AttributeKeys.Language, "csharp"))),
            TestHelpers.NonTextBlock(BlockTypes.Math, TestHelpers.Attrs((AttributeKeys.Latex, "x^2"))),
            TestHelpers.NonTextBlock(BlockTypes.Image),
            TestHelpers.NonTextBlock(BlockTypes.File),
            Paragraph("tail"),
        ]));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 0);
        var editor = new EditorViewModel(state);
        try
        {
            var todo = Assert.IsType<TodoBlockViewModel>(editor.Blocks[0]);
            var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[1]);
            var code = Assert.IsType<CodeBlockViewModel>(editor.Blocks[2]);
            var math = Assert.IsType<MathBlockViewModel>(editor.Blocks[3]);
            var image = Assert.IsType<ImageBlockViewModel>(editor.Blocks[4]);
            var file = Assert.IsType<FileBlockViewModel>(editor.Blocks[5]);

            foreach (var index in Enumerable.Range(0, 6))
            {
                Assert.True(editor.SetBlockContentEditable(new NodePath(index), false));
            }

            var undoCount = state.History.UndoCount;
            var attachment = new StoredFileAttachment(
                "file:///tmp/attachments/a.png",
                "a.png",
                100,
                "image/png",
                FileMediaKind.Image);

            todo.ToggleCommand.Execute(null);
            Assert.False(todo.IsChecked);
            Assert.False(editor.ToggleTodo(todo));
            Assert.False(callout.SetIcon("🔥"));
            Assert.Equal("💡", callout.Icon);
            Assert.False(code.SetCodeLanguage("python"));
            Assert.Equal("csharp", code.Language);
            math.BeginEditCommand.Execute(null);
            Assert.False(math.IsEditing);
            math.BeginEdit();
            math.DraftLatex = "y";
            math.CommitEdit();
            Assert.Equal("x^2", math.Latex);
            Assert.False(image.SetAttachment(attachment));
            Assert.False(image.ClearAttachment());
            Assert.False(file.SetAttachment(attachment with
            {
                Url = "file:///tmp/attachments/a.txt",
                FileName = "a.txt",
                MimeType = "text/plain",
                MediaKind = FileMediaKind.Generic,
            }));
            Assert.False(file.ClearAttachment());
            Assert.Equal(undoCount, state.History.UndoCount);
            Assert.True(editor.IsContentEditable(new NodePath(6)));

            editor.SetBlockContentEditable(new NodePath(3), true);
            math.BeginEditCommand.Execute(null);
            Assert.True(math.IsEditing);
            editor.SetBlockContentEditable(new NodePath(3), false);
            Assert.False(math.IsEditing);
            Assert.Equal("x^2", math.DraftLatex);
            Assert.True(editor.SetBlockContentEditable(new NodePath(1), true));
            Assert.True(callout.SetIcon("🔥"));
            Assert.Equal("🔥", callout.Icon);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void MobileToolbarReflectsContentEditableAndExposesToggleAction()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("first"),
            Paragraph("second"),
        ]));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 2);
        var editor = new EditorViewModel(state);
        try
        {
            var mobile = editor.MobileToolbar;
            Assert.True(mobile.CanInsertBlock);
            Assert.True(mobile.CanTurnInto);
            Assert.True(mobile.CanDuplicate);
            Assert.True(mobile.CanDelete);
            Assert.True(mobile.CanMoveDown);
            Assert.True(mobile.CanToggleContentEditable);
            Assert.True(mobile.TargetBlockIsContentEditable);
            Assert.True(mobile.IsSelectionContentEditable);
            var initialActions = mobile.GetActionSheetItems();
            var initialToggle = initialActions.Single(item => item.ActionKey == "toggle-contenteditable");
            Assert.Equal("Contenteditable", initialToggle.Title);
            Assert.True(initialToggle.IsActive);
            Assert.True(initialToggle.IsEnabled);

            Assert.True(mobile.ExecuteAction("toggle-contenteditable"));
            Assert.False(mobile.TargetBlockIsContentEditable);
            Assert.False(editor.Blocks[0].IsContentEditable);
            Assert.True(mobile.CanToggleContentEditable);
            Assert.False(mobile.CanInsertBlock);
            Assert.False(mobile.CanTurnInto);
            Assert.False(mobile.CanMoveUp);
            Assert.False(mobile.CanMoveDown);
            Assert.False(mobile.CanDuplicate);
            Assert.False(mobile.CanDelete);
            Assert.False(mobile.CanIndent);
            Assert.False(mobile.CanOutdent);
            Assert.False(mobile.IsSelectionContentEditable);
            Assert.False(mobile.CanEditSelection);
            Assert.False(mobile.InsertBelow());
            Assert.False(mobile.InsertBlockItem(BlockMenuCatalog.CreateDefault().Single(item => item.Key == "text")));
            Assert.All(mobile.GetInsertSheetItems(), item => Assert.False(item.IsEnabled));
            Assert.All(mobile.GetTurnIntoSheetItems(), item => Assert.False(item.IsEnabled));
            Assert.All(mobile.FormatItems, item => Assert.False(item.IsEnabled));
            var nonEditableActions = mobile.GetActionSheetItems();
            var toggle = nonEditableActions.Single(item => item.ActionKey == "toggle-contenteditable");
            Assert.Equal("Contenteditable", toggle.Title);
            Assert.False(toggle.IsActive);
            Assert.True(toggle.IsEnabled);
            Assert.False(nonEditableActions.Single(item => item.ActionKey == "delete").IsEnabled);
            Assert.False(nonEditableActions.Single(item => item.ActionKey == "duplicate").IsEnabled);
            Assert.False(nonEditableActions.Single(item => item.ActionKey == "insert-below").IsEnabled);
            Assert.False(nonEditableActions.Single(item => item.ActionKey == "color").IsEnabled);

            Assert.True(mobile.ExecuteAction("make-editable"));
            Assert.True(mobile.TargetBlockIsContentEditable);
            Assert.True(mobile.CanInsertBlock);
            Assert.True(mobile.CanDuplicate);
            Assert.True(mobile.CanDelete);
            Assert.True(mobile.CanUndo);
            Assert.True(mobile.ExecuteAction("make-non-editable"));
            Assert.False(mobile.TargetBlockIsContentEditable);
            Assert.True(mobile.ExecuteAction("toggle-contenteditable"));
            Assert.True(mobile.TargetBlockIsContentEditable);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void MobileToolbarSupportsExplicitTrueOverrideUnderNonEditableAncestor()
    {
        var document = NestedParagraphDocument(out _);
        var state = TestHelpers.Collapsed(document, new NodePath(0, 0, 0), 1);
        var editor = new EditorViewModel(state);
        try
        {
            var mobile = editor.MobileToolbar;
            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            Assert.False(mobile.TargetBlockIsContentEditable);
            Assert.True(mobile.CanToggleContentEditable);
            Assert.False(mobile.IsSelectionContentEditable);
            var actions = mobile.GetActionSheetItems();
            var toggle = actions.Single(item => item.ActionKey == "toggle-contenteditable");
            Assert.Equal("Contenteditable", toggle.Title);
            Assert.False(toggle.IsActive);
            Assert.True(toggle.IsEnabled);
            Assert.All(mobile.FormatItems, item => Assert.False(item.IsEnabled));

            Assert.True(mobile.ExecuteAction("toggle-contenteditable"));
            Assert.True(mobile.TargetBlockIsContentEditable);
            Assert.True(editor.IsContentEditable(new NodePath(0, 0, 0)));
            Assert.True(editor.State.Document.GetNode(new NodePath(0, 0, 0)).Attributes.GetBool(AttributeKeys.ContentEditable));
            Assert.False(editor.IsContentEditable(new NodePath(0)));
            Assert.True(mobile.IsSelectionContentEditable);
            Assert.True(mobile.CanEditSelection);
            Assert.False(mobile.CanInsertBlock);
            Assert.False(mobile.CanDuplicate);
            Assert.False(mobile.CanDelete);
            Assert.All(mobile.FormatItems, item => Assert.True(item.IsEnabled));

            Assert.True(mobile.ExecuteAction("make-non-editable"));
            Assert.False(mobile.TargetBlockIsContentEditable);
            Assert.True(mobile.ExecuteAction("make-editable"));
            Assert.True(mobile.TargetBlockIsContentEditable);
        }
        finally
        {
            editor.Dispose();
        }
    }
}
