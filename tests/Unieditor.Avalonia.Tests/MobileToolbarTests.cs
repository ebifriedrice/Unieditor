using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Input;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class MobileToolbarTests
{
    [AvaloniaFact]
    public void TouchTapShowsDockedToolbarAtBottomAndShrinksSurfaceViewport()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(
        [
            "first block",
            "second block",
        ]);
        try
        {
            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.MobileToolbarView.IsVisible);
            Assert.False(view.IsMobileToolbarActive);
            Assert.Equal(view.Bounds.Height, view.Surface.Bounds.Height, precision: 1);

            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);

            Assert.True(view.Surface.IsFocused);
            Assert.True(view.IsMobileToolbarActive);
            Assert.True(view.IsMobileToolbarVisible);
            Assert.True(view.MobileToolbarView.IsVisible);
            Assert.NotNull(editor.Selection);
            Assert.True(editor.Selection!.IsCollapsed);
            Assert.True(view.Surface.IsFocused);

            var surfaceRect = BlockOverlayTestSupport.ControlRectInView(view, view.Surface);
            var toolbarRect = BlockOverlayTestSupport.ControlRectInView(view, view.MobileToolbarView);
            Assert.InRange(toolbarRect.Height, 48d, 60d);
            Assert.Equal(view.Bounds.Height, toolbarRect.Bottom, precision: 1);
            Assert.Equal(0d, toolbarRect.Left, precision: 1);
            Assert.Equal(view.Bounds.Width, toolbarRect.Width, precision: 1);
            Assert.Equal(toolbarRect.Top, surfaceRect.Bottom, precision: 1);
            Assert.Equal(view.Bounds.Height - toolbarRect.Height, view.Surface.Bounds.Height, precision: 1);

            var bold = MobileTestSupport.ToolbarButton(view, "Bold");
            Assert.Equal(40d, bold.Bounds.Width, precision: 1);
            Assert.Equal(40d, bold.Bounds.Height, precision: 1);

            foreach (var icon in view.MobileToolbarView.GetVisualDescendants().OfType<Icon>())
            {
                Assert.NotNull(icon.ResolvedGeometry);
            }

            var scroller = view.MobileToolbarView.Scroller;
            Assert.Equal(ScrollBarVisibility.Hidden, scroller.HorizontalScrollBarVisibility);
            Assert.True(
                scroller.Extent.Width > scroller.Viewport.Width + 20d,
                $"Expected horizontal scroll extent {scroller.Extent.Width} > viewport {scroller.Viewport.Width}.");
            scroller.Offset = new Vector(60, 0);
            window.UpdateLayout();
            Assert.Equal(60d, scroller.Offset.X, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MouseInputReadOnlyAndReplacingEditorKeepToolbarHidden()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["first block", "second block"]);
        try
        {
            MobileTestSupport.MouseClickSurface(window, view, 0, 0.3);
            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.IsMobileToolbarActive);
            Assert.True(view.Surface.IsFocused);

            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            Assert.True(view.IsMobileToolbarVisible);

            MobileTestSupport.MouseClickSurface(window, view, 1, 0.3);
            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.IsMobileToolbarActive);

            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            Assert.True(view.IsMobileToolbarVisible);

            editor.IsEditable = false;
            MobileTestSupport.Pump(window);
            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.IsMobileToolbarActive);

            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.IsMobileToolbarActive);

            editor.IsEditable = true;
            MobileTestSupport.Pump(window);
            Assert.False(view.IsMobileToolbarVisible);

            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            Assert.True(view.IsMobileToolbarVisible);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HorizontalTouchDragScrollsToolbarWithoutTriggeringButtons()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["first block", "second block"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            Assert.True(view.IsMobileToolbarVisible);
            var scroller = view.MobileToolbarView.Scroller;
            var scrollerRect = BlockOverlayTestSupport.ControlRectInView(view, view.MobileToolbarView.Scroller);
            var selectionBefore = editor.Selection;
            var textBefore = MobileTestSupport.PlainText(editor, new NodePath(0));
            var undoBefore = editor.CanUndo;

            var start = new Point(scrollerRect.Right - 24d, scrollerRect.Center.Y);
            var end = new Point(scrollerRect.Left + 24d, scrollerRect.Center.Y);
            MobileTestSupport.TouchDrag(window, view, start, end);

            Assert.True(scroller.Offset.X > 20d, $"Toolbar did not scroll: offset {scroller.Offset.X}.");
            Assert.False(view.IsMobileSheetOpen);
            Assert.False(view.IsMobileColorPickerOpen);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.Equal(textBefore, MobileTestSupport.PlainText(editor, new NodePath(0)));
            Assert.Equal(undoBefore, editor.CanUndo);
            Assert.True(view.Surface.IsFocused);

            var hideRect = BlockOverlayTestSupport.ControlRectInView(
                view,
                view.MobileToolbarView.HideKeyboardButton);
            Assert.True(hideRect.Left >= scrollerRect.Right - 0.5d);
            Assert.True(hideRect.Right <= view.Bounds.Width + 0.5d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ToolbarButtonsKeepFocusSelectionAndTogglePendingMarks()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["hello world"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            var selectionBefore = editor.Selection;
            Assert.NotNull(selectionBefore);
            Assert.True(selectionBefore!.IsCollapsed);

            var bold = MobileTestSupport.ToolbarButton(view, "Bold");
            MobileTestSupport.TouchTapToolbarButton(window, view, "Bold");

            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(editor.IsBoldActive);
            Assert.Contains("active", bold.Classes);
            Assert.True(editor.Toolbar.FormatItems.Single(item => item.Key == "bold").IsActive);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Bold");
            Assert.False(editor.IsBoldActive);
            Assert.DoesNotContain("active", bold.Classes);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(selectionBefore, editor.Selection);

            var expectations = new (string Name, string Key, Func<bool> Active)[]
            {
                ("Italic", "italic", () => editor.IsItalicActive),
                ("Underline", "underline", () => editor.IsUnderlineActive),
                ("Strikethrough", "strikethrough", () => editor.IsStrikethroughActive),
                ("Inline code", "code", () => editor.IsInlineCodeActive),
            };
            foreach (var (name, key, active) in expectations)
            {
                var button = MobileTestSupport.ToolbarButton(view, name);
                MobileTestSupport.TouchTapToolbarButton(window, view, name);
                Assert.True(active(), $"{name} did not activate.");
                Assert.True(editor.Toolbar.FormatItems.Single(item => item.Key == key).IsActive);
                Assert.Contains("active", button.Classes);
                Assert.True(view.Surface.IsFocused);
                Assert.Equal(selectionBefore, editor.Selection);
            }

            var preview = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            Assert.True(preview.HasCaret);
            Assert.True(view.IsMobileToolbarVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ToolbarMarksOperateOnSelectionAndUndoRestoresRange()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["hello world"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            var selection = DocumentSelection.Create(new NodePath(0), 0, 5);
            editor.SetSelection(selection);
            MobileTestSupport.Pump(window);
            Assert.True(view.IsMobileToolbarVisible);
            Assert.Equal(selection, editor.Selection);

            var italic = MobileTestSupport.ToolbarButton(view, "Italic");
            MobileTestSupport.TouchTapToolbarButton(window, view, "Italic");

            Assert.True(editor.IsItalicActive);
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);
            Assert.Contains("active", italic.Classes);
            Assert.True(editor.CanUndo);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");

            Assert.False(editor.IsItalicActive);
            Assert.Equal(selection, editor.Selection);
            Assert.True(view.Surface.IsFocused);
            var redo = MobileTestSupport.ToolbarButton(view, "Redo");
            Assert.True(redo.IsEnabled);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void StructuralActionsReflectStateAndExecuteUndoably()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(
            ["first", "second", "third"],
            caretBlock: 1,
            caretOffset: 0);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 1, 0.3);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Move up").IsEnabled);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Move down").IsEnabled);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Indent").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Outdent").IsEnabled);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Duplicate").IsEnabled);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Delete").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Undo").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Redo").IsEnabled);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Indent");
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Single(editor.Blocks[0].Children);
            Assert.Equal("second", Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[0].Children[0]).Content.Text);
            Assert.True(view.MobileToolbarView.IsVisible);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Outdent").IsEnabled);
            Assert.True(view.Surface.IsFocused);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal(3, editor.Blocks.Count);
            Assert.Empty(editor.Blocks[0].Children);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Redo").IsEnabled);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Redo");
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Single(editor.Blocks[0].Children);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Outdent");
            Assert.Equal(3, editor.Blocks.Count);
            Assert.Equal("first", InputTestSupport.TextOf(editor, 0));
            Assert.Equal("second", InputTestSupport.TextOf(editor, 1));
            Assert.Equal("third", InputTestSupport.TextOf(editor, 2));

            MobileTestSupport.SetCaret(window, editor, new NodePath(1), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Move up");
            Assert.Equal("second", InputTestSupport.TextOf(editor, 0));
            Assert.Equal("first", InputTestSupport.TextOf(editor, 1));
            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal("first", InputTestSupport.TextOf(editor, 0));

            MobileTestSupport.SetCaret(window, editor, new NodePath(1), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Move down");
            Assert.Equal("third", InputTestSupport.TextOf(editor, 1));
            Assert.Equal("second", InputTestSupport.TextOf(editor, 2));
            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");

            MobileTestSupport.SetCaret(window, editor, new NodePath(1), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Duplicate");
            Assert.Equal(4, editor.Blocks.Count);
            Assert.Equal("second", InputTestSupport.TextOf(editor, 1));
            Assert.Equal("second", InputTestSupport.TextOf(editor, 2));
            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal(3, editor.Blocks.Count);

            MobileTestSupport.SetCaret(window, editor, new NodePath(1), 0);
            MobileTestSupport.TouchTapToolbarButton(window, view, "Delete");
            Assert.Equal(2, editor.Blocks.Count);
            Assert.Equal("third", InputTestSupport.TextOf(editor, 1));
            MobileTestSupport.TouchTapToolbarButton(window, view, "Undo");
            Assert.Equal(3, editor.Blocks.Count);

            MobileTestSupport.SetCaret(window, editor, new NodePath(0), 0);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Move up").IsEnabled);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Move down").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Indent").IsEnabled);
            MobileTestSupport.SetCaret(window, editor, new NodePath(2), 0);
            Assert.True(MobileTestSupport.ToolbarButton(view, "Move up").IsEnabled);
            Assert.False(MobileTestSupport.ToolbarButton(view, "Move down").IsEnabled);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HideKeyboardHidesToolbarUnfocusesAndTouchTapRestoresIt()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["hello world"]);
        try
        {
            var client = Assert.IsType<EditorImeClient>(view.Surface.ImeClient);
            int activationRequests = 0;
            int platformHideRequests = 0;
            client.InputPaneActivationRequested += (_, _) => activationRequests++;
            KeyboardDismissal.HidePlatformKeyboard = () => platformHideRequests++;

            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);
            Assert.True(view.IsMobileToolbarVisible);
            Assert.True(view.Surface.IsFocused);
            var selection = editor.Selection;
            Assert.NotNull(selection);
            int requestsBeforeHide = activationRequests;
            Assert.True(requestsBeforeHide > 0);

            var hideButton = view.MobileToolbarView.HideKeyboardButton;
            Assert.Equal("Hide keyboard", AutomationProperties.GetName(hideButton));
            MobileTestSupport.TouchTapControl(window, view, hideButton);

            Assert.False(view.IsMobileToolbarVisible);
            Assert.False(view.MobileToolbarView.IsVisible);
            Assert.False(view.Surface.IsFocused);
            Assert.Equal(selection, editor.Selection);
            Assert.Equal(1, platformHideRequests);

            int requestsBeforeRestore = activationRequests;
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.4);

            Assert.True(view.IsMobileToolbarVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.True(view.IsMobileToolbarActive);
            Assert.True(activationRequests > requestsBeforeRestore);
        }
        finally
        {
            KeyboardDismissal.HidePlatformKeyboard = null;
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ShowingToolbarScrollsCaretInsideShrunkViewport()
    {
        var lines = new string[14];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i} with some text";
        }

        var (window, view, editor) = MobileTestSupport.ShowPhone(
            lines,
            caretBlock: 4,
            caretOffset: 0,
            height: 320d);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 4, 0.25);
            Assert.True(view.IsMobileToolbarVisible);
            Assert.True(view.Surface.IsFocused);
            Assert.NotNull(editor.Selection);
            var path = editor.Selection!.Start.Path;
            var block = Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[path.Segments[^1]]);
            Assert.True(view.Surface.TryGetCaretRect(block, editor.Selection.Start.Offset, out var caretRect));
            Assert.True(caretRect.Top >= -0.5d, $"Caret top {caretRect.Top} is above the surface.");
            Assert.True(
                caretRect.Bottom <= view.Surface.Bounds.Height + 0.5d,
                $"Caret bottom {caretRect.Bottom} exceeds surface height {view.Surface.Bounds.Height}.");
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
