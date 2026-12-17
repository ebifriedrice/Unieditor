using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Input;
using Unieditor.Avalonia.Services;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Files;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class ContentEditableUiTests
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

        return new Node(BlockTypes.Paragraph, attributes, TextDelta.FromPlainText(text), id: id);
    }

    private static void Pump(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static Button ButtonNamed(Control root, string automationName)
    {
        return root.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == automationName);
    }

    private static Button ButtonWithClass(Control root, string className)
    {
        return root.GetVisualDescendants()
            .OfType<Button>()
            .First(button => button.Classes.Contains(className));
    }

    private static Grid PageHeaderGrid(PageHeaderView header)
    {
        return header.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Classes.Contains("page-header"));
    }

    [AvaloniaFact]
    public void NonEditableBlockHidesCaretIgnoresInputKeysAndImeWhileSelectionCopyWorks()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("abc", contentEditable: false),
            Paragraph("def"),
        ]));
        var fake = new FakeEditorClipboard();
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 1);
        editor.Clipboard = fake;
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            Pump(window);
            var block = InputTestSupport.BlockAt(editor, 0);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));

            Assert.False(block.HasCaret);
            Assert.False(line.HasCaret);
            Assert.False(surface.IsCaretVisible);
            var blockView = Assert.IsAssignableFrom<Control>(surface.FindBlockView(block));
            Assert.Contains("contenteditable-false", blockView.Classes);
            Assert.False(editor.State.History.CanUndo);

            InputTestSupport.TypeText(window, "x");
            InputTestSupport.PressKey(window, Key.Back);
            InputTestSupport.PressKey(window, Key.Delete);
            InputTestSupport.PressKey(window, Key.Enter);
            InputTestSupport.PressKey(window, Key.B, RawInputModifiers.Control);
            Pump(window);

            Assert.Equal("abc", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.False(surface.IsCaretVisible);

            InputTestSupport.PressKey(window, Key.Right);
            Pump(window);
            Assert.Equal(new DocumentPosition(new NodePath(0), 2), editor.Selection!.Start);

            editor.SetSelection(new DocumentSelection(new NodePath(0), 0, 2));
            Pump(window);
            InputTestSupport.PressKey(window, Key.C, RawInputModifiers.Control);
            Pump(window);
            Assert.Equal(1, fake.SetCount);
            Assert.Equal("ab", fake.Payload?.PlainText);
            Assert.Equal("abc", InputTestSupport.TextOf(editor, 0));

            InputTestSupport.PressKey(window, Key.X, RawInputModifiers.Control);
            InputTestSupport.PressKey(window, Key.V, RawInputModifiers.Control);
            Pump(window);
            Assert.Equal(1, fake.SetCount);
            Assert.Equal("abc", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(
                new DocumentSelection(new DocumentPosition(new NodePath(0), 0), new DocumentPosition(new NodePath(0), 2)),
                editor.Selection);

            var client = Assert.IsType<EditorImeClient>(surface.ImeClient);
            var preeditSelection = client.Selection;
            client.SetPreeditText("x");
            client.Selection = new TextSelection(0, 3);
            Pump(window);
            Assert.Equal("abc", InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Input.IsComposing);
            Assert.Equal(preeditSelection, client.Selection);
            Assert.Equal(0, editor.State.History.UndoCount);

            var request = new TextInputMethodClientRequestedEventArgs
            {
                RoutedEvent = InputElement.TextInputMethodClientRequestedEvent,
            };
            surface.RaiseEvent(request);
            Assert.Null(request.Client);

            editor.SetCaret(new DocumentPosition(new NodePath(1), 0));
            Pump(window);
            InputTestSupport.TypeText(window, "X");
            Pump(window);
            Assert.Equal("Xdef", InputTestSupport.TextOf(editor, 1));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NonEditableBlockLinkClickOpensExternallyWithoutEditing()
    {
        var delta = new TextDelta(
            new TextInsert("site", BlockTestSupport.Attrs((InlineKeys.Href, "https://example.com"))));
        var node = BlockTestSupport.RichTextBlock(
            BlockTypes.Paragraph,
            delta,
            attributes: NonEditable());
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(node),
            new NodePath(0),
            0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var opened = new List<Uri>();
            surface.LaunchUriAsyncOverride = uri =>
            {
                opened.Add(uri);
                return Task.FromResult(true);
            };
            InputTestSupport.FocusSurface(surface);
            Pump(window);
            var block = InputTestSupport.BlockAt(editor, 0);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
            var point = InputTestSupport.CharCenterSurfacePoint(surface, line, 1);
            var windowPoint = surface.TranslatePoint(point, window);
            Assert.NotNull(windowPoint);

            InputTestSupport.Click(window, windowPoint!.Value);
            Pump(window);

            Assert.Single(opened);
            Assert.Equal("https://example.com/", opened[0].ToString());
            Assert.Equal("site", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.False(block.HasCaret);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ExplicitTrueChildUnderNonEditableContainerIsEditableInSurface()
    {
        var island = Paragraph("island", contentEditable: true);
        var column = new Node(BlockTypes.Column, NonEditable(), children: [island]);
        var document = new Document(new Node(BlockTypes.Page, children: [column]));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0, 0), 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            Pump(window);
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0].Children[0]);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));

            Assert.True(block.IsContentEditable);
            Assert.True(block.HasCaret);
            Assert.True(line.HasCaret);
            Assert.True(surface.IsCaretVisible);

            InputTestSupport.TypeText(window, "X");
            Pump(window);
            Assert.Equal("Xisland", editor.State.Document.GetNode(new NodePath(0, 0)).Delta!.PlainText);

            InputTestSupport.PressKey(window, Key.Enter);
            Pump(window);
            Assert.Equal("Xisland", editor.State.Document.GetNode(new NodePath(0, 0)).Delta!.PlainText);
            Assert.Single(editor.Blocks);

            InputTestSupport.PressKey(window, Key.Back);
            Pump(window);
            Assert.Equal("island", editor.State.Document.GetNode(new NodePath(0, 0)).Delta!.PlainText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void GutterShowsContentEditableOffAffordanceAndMenuTogglesEditability()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            Assert.True(editor.SetBlockContentEditable(new NodePath(1), false));
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.HoverBlock(window, view, block);

            Assert.True(view.IsGutterVisible);
            Assert.False(view.GutterPlusButton.IsVisible);
            Assert.True(view.GutterContentEditableButton.IsVisible);
            Assert.Contains("contenteditable-off", view.GutterPanel.Classes);
            Assert.True(ButtonExistsWithIcon(view.GutterContentEditableButton, "pencil-off"));
            var lockedHint = Assert.IsType<TooltipHint>(ToolTip.GetTip(view.GutterDragHandle));
            Assert.Equal("Contenteditable: off", lockedHint.Primary);
            var buttonHint = Assert.IsType<TooltipHint>(ToolTip.GetTip(view.GutterContentEditableButton));
            Assert.Equal("Contenteditable: off", buttonHint.Primary);

            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterContentEditableButton);

            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.Same(block, view.ActionsMenuView.TargetBlock);
            var toggle = BlockOverlayTestSupport.ActionRowNamed(view, "Contenteditable");
            Assert.True(toggle.IsEnabled);
            Assert.True(BlockOverlayTestSupport.MenuRows(view)
                .Where(row => AutomationProperties.GetName(row) is "Duplicate" or "Move up" or "Move down" or "Delete" or "Turn into")
                .All(row => !row.IsEnabled));
            Assert.Equal("1 word, 5 characters", view.ActionsMenuView.FooterText);
            Assert.Contains(
                "non-editable",
                AutomationProperties.GetHelpText(toggle),
                StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(
                toggle.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("menu-check"));

            BlockOverlayTestSupport.ClickControlInView(window, view, toggle);

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(block.IsContentEditable);
            Assert.True(editor.IsContentEditable(new NodePath(1)));
            Assert.False(editor.State.Document.GetNode(new NodePath(1)).Attributes.ContainsKey(AttributeKeys.ContentEditable));
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            Assert.True(view.GutterPlusButton.IsVisible);
            Assert.False(view.GutterContentEditableButton.IsVisible);
            Assert.DoesNotContain("contenteditable-off", view.GutterPanel.Classes);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ActionsMenuRefreshesWhenTargetBecomesNonEditableAndDragIsDisabled()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            BlockOverlayTestSupport.OpenActionsByHandle(window, view, block);
            var toggleBefore = BlockOverlayTestSupport.ActionRowNamed(view, "Contenteditable");
            Assert.Contains(
                toggleBefore.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("menu-check"));
            Assert.True(BlockOverlayTestSupport.ActionRowNamed(view, "Duplicate").IsEnabled);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            Pump(window);

            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.False(BlockOverlayTestSupport.ActionRowNamed(view, "Duplicate").IsEnabled);
            Assert.False(BlockOverlayTestSupport.ActionRowNamed(view, "Delete").IsEnabled);
            var toggleAfter = BlockOverlayTestSupport.ActionRowNamed(view, "Contenteditable");
            Assert.True(toggleAfter.IsEnabled);
            Assert.DoesNotContain(
                toggleAfter.GetVisualDescendants().OfType<Icon>(),
                icon => icon.Classes.Contains("menu-check"));
            BlockOverlayTestSupport.ClickControlInView(window, view, toggleAfter);
            Assert.True(block.IsContentEditable);
            Assert.False(view.IsBlockActionsMenuOpen);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            var undoBeforeDrag = editor.State.History.UndoCount;
            BlockOverlayTestSupport.HoverBlock(window, view, block);
            var start = BlockOverlayTestSupport.ControlRectInView(view, view.GutterDragHandle).Center;
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var drop = new Point(targetRect.Left + 100d, targetRect.Top + 8d);
            var startWindow = BlockOverlayTestSupport.WindowPoint(view, window, start);
            var dropWindow = BlockOverlayTestSupport.WindowPoint(view, window, drop);
            window.MouseDown(startWindow, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(dropWindow, RawInputModifiers.LeftMouseButton);
            window.UpdateLayout();
            Assert.False(view.IsBlockDragActive);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.DropIndicator.IsVisible);
            window.MouseUp(dropWindow, MouseButton.Left, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.Equal(["alpha", "bravo", "charlie"], editor.State.Document.Root.Children.Select(n => n.Delta!.PlainText));
            Assert.Equal(undoBeforeDrag, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static bool ButtonExistsWithIcon(Button button, string iconKey)
    {
        return button.GetVisualDescendants()
            .OfType<Icon>()
            .Any(icon => string.Equals(icon.IconKey, iconKey, StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void BlockViewsDisableMutatingControlsForNonEditableBlocks()
    {
        var fileAttachment = FileAttachmentAttributes.CreatePatch(
            new StoredFileAttachment("file:///tmp/x.txt", "x.txt", 12, "text/plain", FileMediaKind.Generic));
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            BlockTestSupport.TextBlock(
                BlockTypes.TodoList,
                "task",
                BlockTestSupport.Attrs((AttributeKeys.ContentEditable, false), (AttributeKeys.Checked, false))),
            BlockTestSupport.TextBlock(
                BlockTypes.Callout,
                "callout",
                BlockTestSupport.Attrs((AttributeKeys.ContentEditable, false), (AttributeKeys.Icon, "💡"))),
            BlockTestSupport.TextBlock(
                BlockTypes.Code,
                "code",
                BlockTestSupport.Attrs((AttributeKeys.ContentEditable, false), (AttributeKeys.Language, "csharp"))),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Math,
                NonEditable(Attributes.Empty.Set(AttributeKeys.Latex, "x^2"))),
            BlockTestSupport.NonTextBlock(BlockTypes.Image, NonEditable()),
            BlockTestSupport.NonTextBlock(BlockTypes.File, NonEditable(fileAttachment)),
            TableCommands.CreateTableNode(2, 2),
        ]));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var window = TestThemeSupport.ShowEditor(editor, width: 1000, height: 1200);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);

            var todoView = Assert.IsType<TodoBlockView>(surface.FindBlockView(editor.Blocks[0]));
            var checkbox = todoView.GetVisualDescendants().OfType<CheckBox>().Single();
            Assert.False(checkbox.IsEnabled);

            var calloutView = Assert.IsType<CalloutBlockView>(surface.FindBlockView(editor.Blocks[1]));
            Assert.False(ButtonWithClass(calloutView, "callout-icon-button").IsEnabled);

            var codeView = Assert.IsType<CodeBlockView>(surface.FindBlockView(editor.Blocks[2]));
            Assert.False(ButtonWithClass(codeView, "code-language-button").IsEnabled);

            var mathView = Assert.IsType<MathBlockView>(surface.FindBlockView(editor.Blocks[3]));
            Assert.False(ButtonNamed(mathView, "Add equation").IsEnabled);

            var imageView = Assert.IsType<ImageBlockView>(surface.FindBlockView(editor.Blocks[4]));
            Assert.False(ButtonWithClass(imageView, "file-upload-browse-button").IsEnabled);
            Assert.All(
                imageView.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("file-upload-area")),
                button => Assert.False(button.IsEnabled));

            var fileView = Assert.IsType<FileBlockView>(surface.FindBlockView(editor.Blocks[5]));
            Assert.True(ButtonNamed(fileView, "Open file").IsEnabled);
            Assert.False(ButtonNamed(fileView, "Replace file").IsEnabled);
            Assert.False(ButtonNamed(fileView, "Remove file").IsEnabled);

            Assert.False(Assert.IsType<FileBlockViewModel>(editor.Blocks[5]).IsContentEditable);
            editor.SetBlockContentEditable(new NodePath(1), true);
            Pump(window);
            Assert.True(ButtonWithClass(calloutView, "callout-icon-button").IsEnabled);
            editor.SetBlockContentEditable(new NodePath(2), true);
            Pump(window);
            Assert.True(ButtonWithClass(codeView, "code-language-button").IsEnabled);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TableAndColumnControlsAndSplittersDisableWhenBlockOrDescendantIsNonEditable()
    {
        var table = TableCommands.CreateTableNode(2, 2);
        var columnList = new Node(
            BlockTypes.ColumnList,
            children:
            [
                new Node(BlockTypes.Column, children: [Paragraph("left")]),
                new Node(BlockTypes.Column, children: [Paragraph("right")]),
            ]);
        var document = new Document(new Node(BlockTypes.Page, children: [table, columnList]));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0))));
        var window = TestThemeSupport.ShowEditor(editor, width: 1000, height: 900);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(editor.Blocks[0]));
            var tablePanel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var columnView = Assert.IsType<ColumnListBlockView>(surface.FindBlockView(editor.Blocks[1]));
            var columnPanel = Assert.Single(columnView.GetVisualDescendants().OfType<ColumnListPanel>());
            Assert.Equal(2, tableView.RowHandleCount);
            Assert.Equal(2, tableView.ColumnHandleCount);
            Assert.True(tableView.FitToWidthButton.IsEnabled);
            Assert.True(tableView.GetRowHandle(0)!.IsEnabled);
            Assert.True(tablePanel.IsResizeEnabled);
            Assert.True(columnPanel.IsResizeEnabled);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            Assert.True(editor.SetBlockContentEditable(new NodePath(1), false));
            Pump(window);
            Assert.False(tableView.FitToWidthButton.IsEnabled);
            Assert.True(tableView.GetRowHandle(0)!.IsEnabled);
            Assert.True(tableView.GetColumnHandle(0)!.IsEnabled);
            Assert.False(tablePanel.IsResizeEnabled);
            Assert.False(columnPanel.IsResizeEnabled);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), true));
            Assert.True(editor.SetBlockContentEditable(new NodePath(1), true));
            Pump(window);
            Assert.True(tableView.FitToWidthButton.IsEnabled);
            Assert.True(tablePanel.IsResizeEnabled);
            Assert.True(columnPanel.IsResizeEnabled);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0, 0), false));
            Assert.True(editor.SetBlockContentEditable(new NodePath(1, 0, 0), false));
            Pump(window);
            Assert.False(tableView.FitToWidthButton.IsEnabled);
            Assert.False(tablePanel.IsResizeEnabled);
            Assert.False(columnPanel.IsResizeEnabled);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PageHeaderControlsDisableAndTitleBecomesReadOnlyWhenPageIsNonEditable()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            Attributes.Empty
                .Set(AttributeKeys.PageTitle, "Title")
                .Set(AttributeKeys.PageIcon, "📝")
                .Set(AttributeKeys.PageCover, "violet"),
            children: [Paragraph("body")]));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var titleBox = header.GetVisualDescendants().OfType<TextBox>().Single(tb => tb.Classes.Contains("page-title"));
            var iconButton = ButtonWithClass(header, "page-icon-button");
            var changeCover = ButtonWithClass(header, "change-cover-button");
            var removeCover = ButtonWithClass(header, "remove-cover-button");
            var headerGrid = PageHeaderGrid(header);
            Assert.False(titleBox.IsReadOnly);
            Assert.True(iconButton.IsEnabled);
            Assert.True(changeCover.IsEnabled);
            Assert.True(removeCover.IsEnabled);
            Assert.DoesNotContain("page-non-editable", headerGrid.Classes);

            Assert.True(editor.SetPageContentEditable(false));
            Pump(window);

            Assert.True(titleBox.IsReadOnly);
            Assert.False(iconButton.IsEnabled);
            Assert.False(changeCover.IsEnabled);
            Assert.False(removeCover.IsEnabled);
            Assert.Contains("page-non-editable", headerGrid.Classes);
            Assert.False(editor.SetPageTitle("Changed"));
            titleBox.Text = "Blocked";
            Pump(window);
            Assert.Equal("Title", editor.PageTitle);
            Assert.Equal("Title", titleBox.Text);

            Assert.True(editor.SetPageContentEditable(true));
            Pump(window);
            Assert.False(titleBox.IsReadOnly);
            Assert.True(iconButton.IsEnabled);
            Assert.DoesNotContain("page-non-editable", headerGrid.Classes);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public async Task FileDropOverNonEditableTargetIsRejectedWithoutHighlightOrMutation()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("locked", contentEditable: false, id: "locked"),
            BlockTestSupport.NonTextBlock(BlockTypes.Image, NonEditable(), id: "image"),
            Paragraph("tail", id: "tail"),
        ]));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(2), 0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, 760, 700);
        try
        {
            FileViewTestSupport.Pump(window);
            var before = editor.State.Document;
            var point = BlockOverlayTestSupport.BlockCenterInView(view, editor.Blocks[0]);
            view.UpdateFileDragVisuals(1, point);
            Assert.False(view.IsFileDragActive);
            Assert.False(view.IsFileDropOverlayVisible);
            Assert.Null(view.FileDragTargetBlock);

            var imagePoint = BlockOverlayTestSupport.BlockCenterInView(view, editor.Blocks[1]);
            view.UpdateFileDragVisuals(1, imagePoint);
            Assert.False(view.IsFileDragActive);
            Assert.Null(view.FileDragTargetBlock);

            var result = await view.HandleFileDropAsync(
                [FileImportSource.FromBytes("notes.txt", "hello"u8.ToArray(), "text/plain")],
                point);
            Assert.Equal(0, result.SucceededCount);
            Assert.Equal("The block is not editable.", Assert.Single(result.Items).Error);
            Assert.Same(before, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MobileToolbarShowsContentEditableIndicatorAndSheetToggle()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(
            ["first", "second"],
            caretBlock: 0,
            caretOffset: 2);
        try
        {
            var mobile = editor.MobileToolbar;
            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            MobileTestSupport.Pump(window);

            Assert.True(view.IsMobileToolbarVisible);
            Assert.True(view.MobileToolbarView.ContentEditableIndicator.IsVisible);
            Assert.Equal(
                "Contenteditable: off",
                AutomationProperties.GetName(view.MobileToolbarView.ContentEditableIndicator));
            Assert.False(MobileTestSupport.ToolbarButton(view, "Bold").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Insert block").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Turn into").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Duplicate").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Delete").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Color").IsEnabled);
            Assert.True(MobileTestSupport.ToolbarButton(view, "More").IsEnabled);

            MobileTestSupport.TouchTapToolbarButton(window, view, "More");
            Assert.True(view.IsMobileSheetOpen);
            Assert.Equal(["Text", "Block"], MobileTestSupport.SheetSectionHeaders(view));
            var toggle = MobileTestSupport.SheetRow(view, "Contenteditable");
            Assert.True(toggle.IsEnabled);
            Assert.False(MobileTestSupport.SheetRow(view, "Delete").IsEnabled);
            Assert.False(MobileTestSupport.SheetRow(view, "Duplicate").IsEnabled);

            MobileTestSupport.TouchTapSheetRow(window, view, "Contenteditable");
            MobileTestSupport.Pump(window);

            Assert.False(view.IsMobileSheetOpen);
            Assert.True(editor.IsContentEditable(new NodePath(0)));
            Assert.False(editor.State.Document.GetNode(new NodePath(0)).Attributes.ContainsKey(AttributeKeys.ContentEditable));
            Assert.False(view.MobileToolbarView.ContentEditableIndicator.IsVisible);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Bold").IsEnabled);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Insert block").IsEnabled);
            Assert.True(mobile.TargetBlockIsContentEditable);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchLongPressSelectionAndCopyWorkOnNonEditableBlockButDragAndFormattingAreDisabled()
    {
        var scheduler = new FakeLongPressScheduler();
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["hello world", "second line"],
            width: 411,
            height: 740,
            longPressScheduler: scheduler);
        try
        {
            var fake = new FakeEditorClipboard();
            editor.Clipboard = fake;
            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            var undoBefore = editor.State.History.UndoCount;
            view.Surface.UpdateLayout();
            Pump(window);
            var line = Assert.IsType<RichTextLine>(
                view.Surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var bounds = line.GetRangeBounds(7, 1);
            var local = new Point(bounds.Left + bounds.Width * 0.25, bounds.Top + bounds.Height * 0.5);
            var surfacePoint = InputTestSupport.SurfacePoint(view.Surface, line, local);
            var viewPoint = view.Surface.TranslatePoint(surfacePoint, view);
            Assert.NotNull(viewPoint);
            var windowPoint = BlockOverlayTestSupport.WindowPoint(view, window, viewPoint!.Value);
            var before = editor.State.Document;

            using (var touch = window.TouchBegin(windowPoint, RawInputModifiers.None))
            {
                Assert.True(scheduler.HasPending);
                scheduler.Fire();
                window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
            }

            Pump(window);

            Assert.Equal(new DocumentSelection(new NodePath(0), 6, 11), editor.Selection);
            Assert.True(view.Surface.TryGetSelectionHandleCenters(out _, out _));
            Assert.True(editor.Toolbar.IsVisible);
            Assert.All(editor.Toolbar.FormatItems, item => Assert.False(item.IsEnabled));
            Assert.False(editor.CanCut);
            Assert.True(editor.CanCopy);
            Assert.Same(before, editor.State.Document);

            InputTestSupport.PressKey(window, Key.C, RawInputModifiers.Control);
            Pump(window);
            Assert.Equal(1, fake.SetCount);
            Assert.Equal("world", fake.Payload?.PlainText);
            Assert.Same(before, editor.State.Document);

            var sourceRect = BlockOverlayTestSupport.BlockRectInView(view, editor.Blocks[0]);
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, editor.Blocks[1]);
            var dragStart = new Point(sourceRect.Left + 40d, sourceRect.Center.Y);
            var dragEnd = new Point(targetRect.Left + 40d, targetRect.Center.Y);
            var dragStartWindow = BlockOverlayTestSupport.WindowPoint(view, window, dragStart);
            var dragEndWindow = BlockOverlayTestSupport.WindowPoint(view, window, dragEnd);
            using (var touch = window.TouchBegin(dragStartWindow, RawInputModifiers.None))
            {
                Assert.True(scheduler.HasPending);
                scheduler.Fire();
                window.TouchMove(touch, dragEndWindow, RawInputModifiers.None);
                window.UpdateLayout();
                Assert.False(view.IsDragGhostVisible);
                Assert.False(view.IsBlockDragActive);
                Assert.False(view.DropIndicator.IsVisible);
                window.TouchEnd(touch, dragEndWindow, RawInputModifiers.None);
            }

            Pump(window);
            Assert.Same(before, editor.State.Document);
            Assert.Equal(undoBefore, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void WholePageNonEditableBlocksNormalBlocksWhileExplicitTrueIslandRemainsEditable()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            NonEditable(),
            children:
            [
                Paragraph("plain"),
                Paragraph("island", contentEditable: true),
            ]));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            Pump(window);
            var plainRemoved = editor.SetBlockContentEditable(new NodePath(0), false) == false;
            Assert.True(plainRemoved);
            Assert.False(editor.IsPageContentEditable);
            Assert.False(editor.IsContentEditable(new NodePath(0)));
            Assert.True(editor.IsContentEditable(new NodePath(1)));

            InputTestSupport.TypeText(window, "X");
            InputTestSupport.PressKey(window, Key.Back);
            Pump(window);
            Assert.Equal("plain", InputTestSupport.TextOf(editor, 0));
            Assert.False(InputTestSupport.BlockAt(editor, 0).HasCaret);

            editor.SetCaret(new DocumentPosition(new NodePath(1), 0));
            InputTestSupport.TypeText(window, "I");
            Pump(window);
            Assert.Equal("Iisland", InputTestSupport.TextOf(editor, 1));
            Assert.True(InputTestSupport.BlockAt(editor, 1).HasCaret);
            Assert.True(surface.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
