using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class UnieditorViewSlashTests
{
    private static (Window Window, UnieditorView View, EditorViewModel Editor) ShowSlashEditor(
        string[]? lines = null,
        int caretBlock = 0,
        int caretOffset = 0,
        double width = 800,
        double height = 600,
        ResourceDictionary? overrides = null)
    {
        lines ??= [string.Empty];
        var nodes = new Node[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            nodes[i] = BlockTestSupport.TextBlock(BlockTypes.Paragraph, lines[i]);
        }

        var document = BlockTestSupport.Page(nodes);
        var selection = DocumentSelection.Collapsed(
            new DocumentPosition(new NodePath(caretBlock), caretOffset));
        var editor = new EditorViewModel(new EditorState(document, selection));
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width, height, overrides);
        window.UpdateLayout();
        InputTestSupport.FocusSurface(view.Surface);
        return (window, view, editor);
    }

    private static Border MenuSurface(UnieditorView view)
    {
        return view.BlockInsertMenuView.GetVisualDescendants()
            .OfType<Border>()
            .Single(border => border.Classes.Contains("insert-menu"));
    }

    private static Rect MenuRectInView(UnieditorView view)
    {
        var surface = MenuSurface(view);
        var origin = surface.TranslatePoint(default, view);
        Assert.NotNull(origin);
        return new Rect(origin.Value, surface.Bounds.Size);
    }

    private static Rect CaretRectInView(UnieditorView view, int blockIndex = 0, int? offset = null)
    {
        var editor = Assert.IsType<EditorViewModel>(view.Editor);
        var block = Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[blockIndex]);
        var caretOffset = offset ?? editor.Selection?.Start.Offset ?? 0;
        Assert.True(view.Surface.TryGetCaretRect(block, caretOffset, out var inSurface));
        var topLeft = view.Surface.TranslatePoint(inSurface.TopLeft, view);
        var bottomRight = view.Surface.TranslatePoint(inSurface.BottomRight, view);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    private static List<Button> MenuItemRows(UnieditorView view)
    {
        return view.BlockInsertMenuView.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("menu-row") && !button.Classes.Contains("no-results"))
            .ToList();
    }

    private static List<string> SectionHeaders(UnieditorView view)
    {
        return view.BlockInsertMenuView.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => block.Classes.Contains("menu-section-header"))
            .Select(block => block.Text ?? string.Empty)
            .ToList();
    }

    private static Button RowNamed(UnieditorView view, string title)
    {
        return MenuItemRows(view).Single(row => AutomationProperties.GetName(row) == title);
    }

    private static void ClickControl(Window window, Control control)
    {
        var point = control.TranslatePoint(
            new Point(control.Bounds.Width / 2d, control.Bounds.Height / 2d),
            window);
        Assert.NotNull(point);
        InputTestSupport.Click(window, point.Value);
        window.UpdateLayout();
    }

    private static void AssertMenuInsideView(UnieditorView view, Rect menu)
    {
        Assert.True(menu.Left >= 8d - 0.5d, $"menu left {menu.Left}");
        Assert.True(menu.Top >= 8d - 0.5d, $"menu top {menu.Top}");
        Assert.True(menu.Right <= view.Bounds.Width - 8d + 0.5d, $"menu right {menu.Right} view {view.Bounds.Width}");
        Assert.True(menu.Bottom <= view.Bounds.Height - 8d + 0.5d, $"menu bottom {menu.Bottom} view {view.Bounds.Height}");
    }

    [AvaloniaFact]
    public void TypingSlashShowsGroupedMenuBelowCaretWithoutStealingFocus()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(window, "/");
            window.UpdateLayout();

            Assert.Equal("/", InputTestSupport.TextOf(editor, 0));
            Assert.True(editor.Slash.IsOpen);
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.True(view.BlockInsertMenuOverlay.IsVisible);
            Assert.True(view.BlockInsertMenuView.IsVisible);
            Assert.Same(editor.Slash.Menu, view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal(["Basic blocks", "Media & layout"], SectionHeaders(view));
            Assert.Equal(editor.Slash.Menu.AllItems.Count, MenuItemRows(view).Count);
            Assert.Equal("Text", AutomationProperties.GetName(MenuItemRows(view)[0]));
            Assert.Contains("selected", MenuItemRows(view)[0].Classes);

            var caret = CaretRectInView(view);
            var menu = MenuRectInView(view);
            Assert.InRange(menu.Top, caret.Bottom + 5.5d, caret.Bottom + 6.5d);
            AssertMenuInsideView(view, menu);

            InputTestSupport.TypeText(window, "h");
            Assert.True(view.Surface.IsFocused);
            Assert.Equal("/h", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(["Filtered results"], SectionHeaders(view));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TypingQueryFiltersToHeadingItemsAndSelectedRow()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(window, "/");
            window.UpdateLayout();
            var unfilteredHeight = MenuRectInView(view).Height;

            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();

            Assert.Equal("/head", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(5, editor.State.Selection!.Start.Offset);
            Assert.Equal("head", editor.Slash.Query);
            Assert.Equal("head", editor.Slash.Menu.Query);
            Assert.Equal(["Filtered results"], SectionHeaders(view));
            Assert.Equal(
                ["Heading 1", "Heading 2", "Heading 3"],
                MenuItemRows(view).Select(row => AutomationProperties.GetName(row)));
            Assert.Contains("selected", RowNamed(view, "Heading 1").Classes);
            Assert.DoesNotContain("selected", RowNamed(view, "Heading 2").Classes);
            Assert.True(view.Surface.IsFocused);

            var menu = MenuRectInView(view);
            var caret = CaretRectInView(view);
            Assert.True(menu.Height < unfilteredHeight - 50d);
            Assert.InRange(menu.Top, caret.Bottom + 5.5d, caret.Bottom + 6.5d);
            AssertMenuInsideView(view, menu);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ArrowKeysMoveSelectedRowWhileFocusStaysInSurface()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(window, "/");
            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();
            Assert.Contains("selected", RowNamed(view, "Heading 1").Classes);
            Assert.True(view.Surface.IsFocused);

            InputTestSupport.PressKey(window, Key.Down);
            window.UpdateLayout();
            Assert.Equal("/head", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(5, editor.State.Selection!.Start.Offset);
            Assert.True(editor.Slash.IsOpen);
            Assert.True(view.Surface.IsFocused);
            Assert.Contains("selected", RowNamed(view, "Heading 2").Classes);
            Assert.DoesNotContain("selected", RowNamed(view, "Heading 1").Classes);
            Assert.Equal(1, MenuItemRows(view).Count(row => row.Classes.Contains("selected")));

            InputTestSupport.PressKey(window, Key.Down);
            window.UpdateLayout();
            Assert.Contains("selected", RowNamed(view, "Heading 3").Classes);

            InputTestSupport.PressKey(window, Key.Down);
            window.UpdateLayout();
            Assert.Contains("selected", RowNamed(view, "Heading 1").Classes);

            InputTestSupport.PressKey(window, Key.Up);
            window.UpdateLayout();
            Assert.Contains("selected", RowNamed(view, "Heading 3").Classes);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

}
