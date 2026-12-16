using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Input;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class MobileBackTests
{
    private static string[] BlockTexts(EditorViewModel editor)
    {
        return editor.State.Document.Root.Children
            .Select(node => node.Delta?.PlainText ?? string.Empty)
            .ToArray();
    }

    [AvaloniaFact]
    public void DispatcherRoutesToAttachedViewAndRegistrationIsIdempotent()
    {
        int calls = 0;
        bool CountingHandler()
        {
            calls++;
            return true;
        }

        PlatformBackDispatcher.Register(CountingHandler);
        try
        {
            PlatformBackDispatcher.Register(CountingHandler);
            Assert.True(PlatformBackDispatcher.HandleBack());
            Assert.Equal(1, calls);

            PlatformBackDispatcher.Unregister(CountingHandler);
            PlatformBackDispatcher.HandleBack();
            Assert.Equal(1, calls);
        }
        finally
        {
            PlatformBackDispatcher.Unregister(CountingHandler);
        }

        var (window, view, editor) = MobileTestSupport.ShowPhone(["alpha"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            Assert.True(view.IsMobileToolbarVisible);

            Assert.True(PlatformBackDispatcher.HandleBack());
            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.Surface.IsFocused);
            Assert.False(PlatformBackDispatcher.HandleBack());
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HandleBackRequestIsSafeForReadOnlyAndMissingEditors()
    {
        Assert.False(new UnieditorView().HandleBackRequest());

        var (window, view, editor) = MobileTestSupport.ShowPhone(["alpha"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            Assert.True(view.IsMobileToolbarVisible);

            editor.IsEditable = false;
            MobileTestSupport.Pump(window);
            Assert.False(view.IsMobileToolbarVisible);
            var selection = editor.Selection;

            Assert.False(view.HandleBackRequest());
            Assert.False(PlatformBackDispatcher.HandleBack());
            Assert.Equal(selection, editor.Selection);
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BackClosesMobileSheetsBeforeHidingToolbarAndPreservesSelection()
    {
        int platformHides = 0;
        KeyboardDismissal.HidePlatformKeyboard = () => platformHides++;
        var (window, view, editor) = MobileTestSupport.ShowPhone(
            ["hello world", "second"],
            caretBlock: 1,
            caretOffset: 2);
        try
        {
            var sheets = new[]
            {
                ("Insert block", MobileSheetKind.InsertBlock),
                ("Turn into", MobileSheetKind.TurnInto),
                ("More", MobileSheetKind.Actions),
            };

            foreach (var (toolbarButton, expectedKind) in sheets)
            {
                MobileTestSupport.TouchTapSurface(window, view, 1, 0.4);
                Assert.True(view.IsMobileToolbarVisible);
                var selection = DocumentSelection.Create(new NodePath(1), 1, 4);
                editor.SetSelection(selection);
                MobileTestSupport.Pump(window);

                MobileTestSupport.TouchTapToolbarButton(window, view, toolbarButton);
                Assert.True(view.IsMobileSheetOpen);
                Assert.Equal(expectedKind, view.ActiveMobileSheet);
                Assert.True(view.MobileSheetOverlay.IsVisible);
                Assert.True(view.MobileSheetView.IsVisible);
                Assert.True(view.Surface.IsFocused);

                var textsBefore = BlockTexts(editor);
                var undoBefore = editor.State.History.UndoCount;
                Assert.True(PlatformBackDispatcher.HandleBack());

                Assert.False(view.IsMobileSheetOpen);
                Assert.Equal(MobileSheetKind.None, view.ActiveMobileSheet);
                Assert.False(view.MobileSheetOverlay.IsVisible);
                Assert.False(view.MobileSheetView.IsVisible);
                Assert.Equal(selection, editor.Selection);
                Assert.Equal(textsBefore, BlockTexts(editor));
                Assert.Equal(undoBefore, editor.State.History.UndoCount);
                Assert.True(view.Surface.IsFocused);
                Assert.True(view.IsMobileToolbarVisible);
                Assert.Equal(0, platformHides);
            }

            var selectionBeforeHide = editor.Selection;
            var hidesBefore = platformHides;
            Assert.True(PlatformBackDispatcher.HandleBack());

            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.MobileToolbarView.IsVisible);
            Assert.False(view.Surface.IsFocused);
            Assert.Equal(selectionBeforeHide, editor.Selection);
            Assert.Equal(hidesBefore + 1, platformHides);
            Assert.False(PlatformBackDispatcher.HandleBack());
        }
        finally
        {
            KeyboardDismissal.HidePlatformKeyboard = null;
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BackClosesColorAndLinkPopoversWithoutApplyingChanges()
    {
        int platformHides = 0;
        KeyboardDismissal.HidePlatformKeyboard = () => platformHides++;
        var (window, view, editor) = MobileTestSupport.ShowPhone(["hello world"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            var selection = DocumentSelection.Create(new NodePath(0), 0, 5);
            editor.SetSelection(selection);
            MobileTestSupport.Pump(window);
            var textsBefore = BlockTexts(editor);
            var undoBefore = editor.State.History.UndoCount;

            MobileTestSupport.TouchTapToolbarButton(window, view, "Color");
            Assert.True(view.IsMobileColorPickerOpen);
            Assert.True(view.MobilePopoverOverlay.IsVisible);
            Assert.True(view.MobileColorSheetView.IsVisible);
            Assert.False(view.MobileLinkEditorView.IsVisible);

            Assert.True(view.HandleBackRequest());

            Assert.False(view.IsMobileColorPickerOpen);
            Assert.False(view.MobilePopoverOverlay.IsVisible);
            Assert.False(view.MobileColorSheetView.IsVisible);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal(textsBefore, BlockTexts(editor));
            Assert.Null(editor.GetTextColorAtSelection());
            Assert.Null(editor.GetBackgroundColorAtSelection());
            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            Assert.True(view.Surface.IsFocused);
            Assert.True(view.IsMobileToolbarVisible);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Link");
            Assert.True(view.IsMobileLinkEditorOpen);
            Assert.True(view.MobileLinkEditorView.IsVisible);
            Assert.True(view.MobileLinkEditorView.UrlBox.IsFocused);
            view.MobileLinkEditorView.UrlBox.Text = "example.com";
            MobileTestSupport.Pump(window);

            Assert.True(view.HandleBackRequest());

            Assert.False(view.IsMobileLinkEditorOpen);
            Assert.False(view.MobileLinkEditorView.IsVisible);
            Assert.False(view.MobilePopoverOverlay.IsVisible);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal(textsBefore, BlockTexts(editor));
            Assert.Null(FormattingCommands.GetLinkAtSelection(editor.State));
            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            Assert.True(view.Surface.IsFocused);
            Assert.True(view.IsMobileToolbarVisible);
            Assert.Equal(0, platformHides);

            Assert.True(view.HandleBackRequest());
            Assert.False(view.IsMobileToolbarVisible);
            Assert.Equal(1, platformHides);
            Assert.False(view.HandleBackRequest());
        }
        finally
        {
            KeyboardDismissal.HidePlatformKeyboard = null;
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BackDismissesActionsMenuAndGutterInsertMenuWithoutMutation()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            height: 800);
        try
        {
            var hovered = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.HoverBlock(window, view, hovered);
            var selection = editor.Selection;
            var textsBefore = BlockTexts(editor);
            var undoBefore = editor.State.History.UndoCount;

            InputTestSupport.PressKey(window, Key.Oem2, RawInputModifiers.Control);
            window.UpdateLayout();
            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.True(view.ActionsMenuView.SearchBox.IsFocused);

            Assert.True(PlatformBackDispatcher.HandleBack());
            window.UpdateLayout();

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(view.ActionsMenuOverlay.IsVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal(textsBefore, BlockTexts(editor));
            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            Assert.False(PlatformBackDispatcher.HandleBack());

            BlockOverlayTestSupport.HoverBlock(window, view, hovered);
            Assert.True(view.GutterPlusButton.IsVisible);
            BlockOverlayTestSupport.ClickControlInView(window, view, view.GutterPlusButton);
            window.UpdateLayout();
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.NotNull(view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);
            var menuSelection = editor.Selection;

            Assert.True(view.HandleBackRequest());
            window.UpdateLayout();

            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(menuSelection, editor.Selection);
            Assert.Equal(textsBefore, BlockTexts(editor));
            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            Assert.False(view.HandleBackRequest());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BackDismissesSlashMenuLeavingQueryTextLikeEscape()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone([string.Empty]);
        try
        {
            InputTestSupport.TypeText(window, "/");
            InputTestSupport.TypeText(window, "head");
            MobileTestSupport.Pump(window);
            Assert.True(editor.Slash.IsOpen);
            Assert.True(view.IsBlockInsertMenuOpen);
            var undoBefore = editor.State.History.UndoCount;

            Assert.True(PlatformBackDispatcher.HandleBack());
            MobileTestSupport.Pump(window);

            Assert.False(editor.Slash.IsOpen);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.Equal("/head", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
                editor.State.Selection);
            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            Assert.True(view.Surface.IsFocused);
            Assert.False(view.IsMobileToolbarVisible);

            InputTestSupport.TypeText(window, "x");
            MobileTestSupport.Pump(window);
            Assert.Equal("/headx", InputTestSupport.TextOf(editor, 0));
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(PlatformBackDispatcher.HandleBack());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BackCancelsMouseDragWithoutMutation()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            height: 800);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            BlockOverlayTestSupport.HoverBlock(window, view, source);
            var handleCenter = BlockOverlayTestSupport.ControlRectInView(view, view.GutterDragHandle).Center;
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);
            var selection = editor.Selection;
            var textsBefore = BlockTexts(editor);
            var undoBefore = editor.State.History.UndoCount;

            window.MouseDown(
                BlockOverlayTestSupport.WindowPoint(view, window, handleCenter),
                MouseButton.Left,
                RawInputModifiers.None);
            window.MouseMove(
                BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                RawInputModifiers.LeftMouseButton);
            window.UpdateLayout();
            Assert.True(view.IsBlockDragActive);
            Assert.True(view.DropIndicator.IsVisible);

            Assert.True(PlatformBackDispatcher.HandleBack());
            window.UpdateLayout();

            Assert.False(view.IsBlockDragActive);
            Assert.False(view.DropIndicator.IsVisible);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal(textsBefore, BlockTexts(editor));
            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            Assert.True(view.Surface.IsFocused);

            window.MouseUp(
                BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                MouseButton.Left,
                RawInputModifiers.None);
            window.UpdateLayout();

            Assert.False(view.IsBlockDragActive);
            Assert.Equal(textsBefore, BlockTexts(editor));
            Assert.False(PlatformBackDispatcher.HandleBack());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BackCancelsTouchDragWithoutMutationAndThenHidesToolbar()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            width: 411,
            height: 740);
        try
        {
            var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            MobileTestSupport.TouchTapPoint(
                window,
                view,
                BlockOverlayTestSupport.BlockCenterInView(view, source));
            Assert.True(view.IsTouchDragHandleVisible);
            Assert.True(view.IsMobileToolbarVisible);

            var handleCenter = BlockOverlayTestSupport.ControlRectInView(view, view.TouchDragHandle).Center;
            var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
            var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);
            var textsBefore = BlockTexts(editor);
            var undoBefore = editor.State.History.UndoCount;
            var start = BlockOverlayTestSupport.WindowPoint(view, window, handleCenter);
            var drop = BlockOverlayTestSupport.WindowPoint(view, window, dropPoint);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            window.TouchMove(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.True(view.IsBlockDragActive);
            Assert.True(view.IsDragGhostVisible);

            Assert.True(view.HandleBackRequest());
            window.UpdateLayout();

            Assert.False(view.IsBlockDragActive);
            Assert.False(view.IsDragGhostVisible);
            Assert.False(view.DropIndicator.IsVisible);
            Assert.Equal(textsBefore, BlockTexts(editor));
            Assert.Equal(undoBefore, editor.State.History.UndoCount);

            window.TouchEnd(touch, drop, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.False(view.IsBlockDragActive);
            Assert.Equal(textsBefore, BlockTexts(editor));
            Assert.True(view.IsMobileToolbarVisible);

            Assert.True(view.HandleBackRequest());
            Assert.False(view.IsTouchDragHandleVisible);
            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.HandleBackRequest());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
