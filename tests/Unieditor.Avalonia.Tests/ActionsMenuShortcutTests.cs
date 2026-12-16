using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class ActionsMenuShortcutTests
{
    [AvaloniaFact]
    public void CtrlSlashOpensActionsMenuForHoveredGutterBlockAndEscapeDismisses()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            height: 800);
        try
        {
            var hovered = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            BlockOverlayTestSupport.HoverBlock(window, view, hovered);
            Assert.True(view.IsGutterVisible);
            var selection = editor.Selection;

            InputTestSupport.PressKey(window, Key.Oem2, RawInputModifiers.Control);
            window.UpdateLayout();

            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.True(view.ActionsMenuOverlay.IsVisible);
            Assert.True(view.ActionsMenuView.IsVisible);
            Assert.Same(hovered, view.ActionsMenuView.TargetBlock);
            Assert.True(view.ActionsMenuView.SearchBox.IsFocused);
            Assert.Equal(selection, editor.Selection);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.Equal("1 word, 5 characters", view.ActionsMenuView.FooterText);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.False(view.ActionsMenuOverlay.IsVisible);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CtrlSlashWithoutGutterHoverUsesCaretBlockAndOutsideClickDismisses()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo", "charlie"],
            height: 800);
        try
        {
            InputTestSupport.FocusSurface(view.Surface);
            var caretSelection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 3));
            editor.SetSelection(caretSelection);
            window.UpdateLayout();
            Assert.False(view.IsGutterVisible);

            InputTestSupport.PressKey(window, Key.OemQuestion, RawInputModifiers.Control);
            window.UpdateLayout();

            Assert.True(view.IsBlockActionsMenuOpen);
            var expected = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            Assert.Same(expected, view.ActionsMenuView.TargetBlock);
            Assert.True(view.ActionsMenuView.SearchBox.IsFocused);
            Assert.Equal(caretSelection, editor.Selection);
            Assert.Equal("1 word, 7 characters", view.ActionsMenuView.FooterText);

            var outside = new Point(view.Bounds.Width - 4d, view.Bounds.Height - 4d);
            BlockOverlayTestSupport.ClickAt(window, view, outside);
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(caretSelection, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CtrlSlashSupportsOem5AliasAndMacMetaPlatformHelper()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo"],
            height: 800);
        try
        {
            editor.SetCaret(new DocumentPosition(new NodePath(1), 0));
            window.UpdateLayout();

            InputTestSupport.PressKey(window, Key.Oem5, RawInputModifiers.Control);
            window.UpdateLayout();
            Assert.True(view.IsBlockActionsMenuOpen);
            Assert.Same(editor.Blocks[1], view.ActionsMenuView.TargetBlock);
            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.True(UnieditorView.IsActionsMenuShortcut(Key.Oem2, KeyModifiers.Meta, isMacOS: true));
            Assert.True(UnieditorView.IsActionsMenuShortcut(Key.OemQuestion, KeyModifiers.Meta, isMacOS: true));
            Assert.False(UnieditorView.IsActionsMenuShortcut(Key.Oem2, KeyModifiers.Control, isMacOS: true));
            Assert.True(UnieditorView.IsActionsMenuShortcut(Key.Oem2, KeyModifiers.Control, isMacOS: false));
            Assert.False(UnieditorView.IsActionsMenuShortcut(Key.Oem2, KeyModifiers.Meta, isMacOS: false));
            Assert.False(UnieditorView.IsActionsMenuShortcut(Key.Oem2, KeyModifiers.None, isMacOS: false));
            Assert.False(UnieditorView.IsActionsMenuShortcut(Key.A, KeyModifiers.Control, isMacOS: false));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CtrlSlashIsIgnoredForReadOnlyAndMissingEditorAndSlashMenu()
    {
        var (window, view, editor) = BlockOverlayTestSupport.ShowView(
            ["alpha", "bravo"],
            height: 800);
        try
        {
            editor.SetCaret(new DocumentPosition(new NodePath(0), 2));
            editor.IsEditable = false;
            window.UpdateLayout();

            InputTestSupport.PressKey(window, Key.Oem2, RawInputModifiers.Control);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.Equal(new NodePath(0), editor.Selection!.Start.Path);

            editor.IsEditable = true;
            editor.SetCaret(new DocumentPosition(new NodePath(0), 0));
            window.UpdateLayout();
            InputTestSupport.FocusSurface(view.Surface);
            InputTestSupport.TypeText(window, "/");
            window.UpdateLayout();
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.True(editor.Slash.IsOpen);

            InputTestSupport.PressKey(window, Key.Oem2, RawInputModifiers.Control);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.True(editor.Slash.IsOpen);

            view.Editor = null;
            window.UpdateLayout();
            InputTestSupport.PressKey(window, Key.Oem2, RawInputModifiers.Control);
            window.UpdateLayout();
            Assert.False(view.IsBlockActionsMenuOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
