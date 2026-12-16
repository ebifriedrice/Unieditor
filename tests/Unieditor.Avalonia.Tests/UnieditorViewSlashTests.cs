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

    [AvaloniaFact]
    public void EnterExecutesHeadingConversionAndHidesMenuWithFocusAndCaretHome()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(window, "/");
            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();
            Assert.True(editor.Slash.IsOpen);

            InputTestSupport.PressKey(window, Key.Enter);
            window.UpdateLayout();

            Assert.False(editor.Slash.IsOpen);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.True(view.BlockInsertMenuView.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);

            var node = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(1, node.Attributes.GetInt(AttributeKeys.Level));
            Assert.Equal(string.Empty, node.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                editor.State.Selection);
            var heading = Assert.IsType<HeadingBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(1, heading.Level);
            Assert.True(heading.HasCaret);
            Assert.Equal(0, heading.CaretOffset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EscapeDismissesLeavingTextAndFocusInEditor()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(window, "/");
            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.False(editor.Slash.IsOpen);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.Equal("/head", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
                editor.State.Selection);
            Assert.True(view.Surface.IsFocused);

            InputTestSupport.TypeText(window, "x");
            window.UpdateLayout();
            Assert.Equal("/headx", InputTestSupport.TextOf(editor, 0));
            Assert.False(view.IsBlockInsertMenuOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BackspaceEditsQueryThenClosesWhenSlashDeleted()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(window, "/");
            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();

            InputTestSupport.PressKey(window, Key.Back);
            window.UpdateLayout();

            Assert.Equal("/hea", InputTestSupport.TextOf(editor, 0));
            Assert.True(editor.Slash.IsOpen);
            Assert.Equal("hea", editor.Slash.Query);
            Assert.True(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Equal(
                ["Heading 1", "Heading 2", "Heading 3"],
                MenuItemRows(view).Select(row => AutomationProperties.GetName(row)));
            Assert.True(view.Surface.IsFocused);

            for (var i = 0; i < 4; i++)
            {
                InputTestSupport.PressKey(window, Key.Back);
            }

            window.UpdateLayout();

            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Slash.IsOpen);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                editor.State.Selection);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingRowExecutesSelectedItemAndRefocusesEditor()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(window, "/");
            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();

            var row = RowNamed(view, "Heading 2");
            ClickControl(window, row);

            Assert.False(editor.Slash.IsOpen);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.True(view.Surface.IsFocused);
            var node = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(2, node.Attributes.GetInt(AttributeKeys.Level));
            Assert.Equal(string.Empty, node.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                editor.State.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void OutsideClickDismissesWithoutMovingCaretAndRefocusesEditor()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(window, "/");
            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();
            var menu = MenuRectInView(view);
            var pointInView = new Point(view.Bounds.Width - 4d, view.Bounds.Height - 4d);
            Assert.False(menu.Contains(pointInView));
            var pointInWindow = view.TranslatePoint(pointInView, window);
            Assert.NotNull(pointInWindow);

            InputTestSupport.Click(window, pointInWindow.Value);
            window.UpdateLayout();

            Assert.False(editor.Slash.IsOpen);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Equal("/head", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
                editor.State.Selection);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SlashAfterWhitespaceConvertsNonEmptyBlockPreservingText()
    {
        var (window, view, editor) = ShowSlashEditor(["hello "], caretOffset: 6);
        try
        {
            InputTestSupport.TypeText(window, "/");
            window.UpdateLayout();
            Assert.True(editor.Slash.IsOpen);
            Assert.Equal("hello /", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(6, editor.Slash.StartOffset);

            InputTestSupport.TypeText(window, "h2");
            window.UpdateLayout();
            Assert.Equal("hello /h2", InputTestSupport.TextOf(editor, 0));
            Assert.Equal("h2", editor.Slash.Query);
            Assert.Equal(["Heading 2"], MenuItemRows(view).Select(row => AutomationProperties.GetName(row)));

            InputTestSupport.PressKey(window, Key.Enter);
            window.UpdateLayout();

            Assert.False(editor.Slash.IsOpen);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.True(view.Surface.IsFocused);
            var node = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(BlockTypes.Heading, node.Type);
            Assert.Equal(2, node.Attributes.GetInt(AttributeKeys.Level));
            Assert.Equal("hello ", node.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 6)),
                editor.State.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NonTextSlashCommandsExecuteCorrectlyThroughSession()
    {
        var cases = new (string Query, string BlockType, int? Columns)[]
        {
            ("math", BlockTypes.Math, null),
            ("divider", BlockTypes.Divider, null),
            ("columns", BlockTypes.ColumnList, 2),
        };

        foreach (var (query, blockType, columns) in cases)
        {
            var (window, view, editor) = ShowSlashEditor();
            try
            {
                InputTestSupport.TypeText(window, "/");
                InputTestSupport.TypeText(window, query);
                window.UpdateLayout();
                Assert.True(editor.Slash.IsOpen, query);
                Assert.True(view.BlockInsertMenuOverlay.IsVisible, query);

                InputTestSupport.PressKey(window, Key.Enter);
                window.UpdateLayout();

                Assert.False(editor.Slash.IsOpen, query);
                Assert.False(view.IsBlockInsertMenuOpen, query);
                Assert.False(view.BlockInsertMenuOverlay.IsVisible, query);
                Assert.True(view.Surface.IsFocused, query);
                var first = editor.State.Document.Root.Children[0];
                Assert.Equal(blockType, first.Type);
                if (columns.HasValue)
                {
                    Assert.Equal(columns.Value, first.Children.Count);
                    Assert.All(first.Children, column =>
                    {
                        Assert.Equal(BlockTypes.Column, column.Type);
                        var cell = Assert.Single(column.Children);
                        Assert.Equal(BlockTypes.Paragraph, cell.Type);
                        Assert.Equal(string.Empty, cell.Delta!.PlainText);
                    });
                    Assert.Equal(
                        DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
                        editor.State.Selection);
                }
                else
                {
                    Assert.Equal(2, editor.State.Document.Root.Children.Count);
                    Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[1].Type);
                    Assert.Equal(string.Empty, editor.State.Document.Root.Children[1].Delta!.PlainText);
                    Assert.Equal(
                        DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
                        editor.State.Selection);
                }
            }
            finally
            {
                window.Close();
                editor.Dispose();
            }
        }
    }

    [AvaloniaFact]
    public void MenuFlipsAboveCaretNearViewportBottom()
    {
        var lines = new string[16];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i} ";
        }

        var (window, view, editor) = ShowSlashEditor(lines, caretBlock: 11, caretOffset: 7, width: 900, height: 600);
        try
        {
            InputTestSupport.TypeText(window, "/");
            window.UpdateLayout();

            Assert.True(editor.Slash.IsOpen);
            var caret = CaretRectInView(view, 11);
            var menu = MenuRectInView(view);
            Assert.True(menu.Height > 300d);
            Assert.True(
                caret.Bottom + 6d + menu.Height > view.Bounds.Height - 8d,
                "fixture should not fit below the caret");
            Assert.True(caret.Top - 6d - menu.Height >= 8d - 0.5d);
            Assert.True(menu.Bottom <= caret.Top - 6d + 0.5d, $"menu.Bottom {menu.Bottom} caret.Top {caret.Top}");
            AssertMenuInsideView(view, menu);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MenuClampsHorizontallyNearRightEdge()
    {
        var text = new string('x', 50) + " ";
        var (window, view, editor) = ShowSlashEditor([text], caretOffset: text.Length, width: 600, height: 600);
        try
        {
            InputTestSupport.TypeText(window, "/");
            window.UpdateLayout();

            Assert.True(editor.Slash.IsOpen);
            var caret = CaretRectInView(view);
            var menu = MenuRectInView(view);
            var maxLeft = view.Bounds.Width - 8d - menu.Width;
            Assert.True(caret.Left > maxLeft + 20d, $"caret left {caret.Left}, max left {maxLeft}");
            Assert.Equal(maxLeft, menu.Left, precision: 1);
            AssertMenuInsideView(view, menu);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MenuRepositionsOnFilterScrollAndResize()
    {
        var lines = new string[80];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = $"row {i} ";
        }

        var (window, view, editor) = ShowSlashEditor(lines, caretBlock: 5, caretOffset: 6, width: 800, height: 600);
        try
        {
            InputTestSupport.TypeText(window, "/");
            window.UpdateLayout();
            var fullMenu = MenuRectInView(view);

            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();
            var filteredMenu = MenuRectInView(view);
            var filteredCaret = CaretRectInView(view, 5);
            Assert.True(filteredMenu.Height < fullMenu.Height - 100d);
            Assert.InRange(filteredMenu.Top, filteredCaret.Bottom + 5.5d, filteredCaret.Bottom + 6.5d);
            AssertMenuInsideView(view, filteredMenu);

            var scrollViewer = Assert.IsType<ScrollViewer>(view.Surface.ScrollViewer);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            var menuBeforeScroll = MenuRectInView(view);
            var caretBeforeScroll = CaretRectInView(view, 5);
            scrollViewer.Offset = new Vector(0, 40);
            window.UpdateLayout();

            var menuAfterScroll = MenuRectInView(view);
            var caretAfterScroll = CaretRectInView(view, 5);
            Assert.True(caretAfterScroll.Top < caretBeforeScroll.Top - 30d);
            Assert.True(menuAfterScroll.Top < menuBeforeScroll.Top - 30d);
            Assert.True(Math.Abs(menuAfterScroll.Height - menuBeforeScroll.Height) < 0.5d);
            Assert.InRange(menuAfterScroll.Top, caretAfterScroll.Bottom + 5.5d, caretAfterScroll.Bottom + 6.5d);
            AssertMenuInsideView(view, menuAfterScroll);

            view.Width = 360d;
            view.Height = 420d;
            window.UpdateLayout();

            var menuAfterResize = MenuRectInView(view);
            AssertMenuInsideView(view, menuAfterResize);
            Assert.True(
                Math.Abs(menuAfterResize.Left - menuAfterScroll.Left) > 0.5d ||
                Math.Abs(menuAfterResize.Top - menuAfterScroll.Top) > 0.5d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DocumentReplaceAndReadOnlyDismissOverlay()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(window, "/");
            InputTestSupport.TypeText(window, "head");
            window.UpdateLayout();
            Assert.True(view.BlockInsertMenuOverlay.IsVisible);

            editor.ReplaceDocument(BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "replaced")));
            window.UpdateLayout();

            Assert.False(editor.Slash.IsOpen);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Equal("replaced", editor.Blocks.Count == 1 ? InputTestSupport.TextOf(editor, 0) : string.Empty);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }

        var (readOnlyWindow, readOnlyView, readOnlyEditor) = ShowSlashEditor();
        try
        {
            InputTestSupport.TypeText(readOnlyWindow, "/");
            InputTestSupport.TypeText(readOnlyWindow, "head");
            readOnlyWindow.UpdateLayout();
            Assert.True(readOnlyView.BlockInsertMenuOverlay.IsVisible);

            readOnlyEditor.IsEditable = false;
            readOnlyWindow.UpdateLayout();

            Assert.False(readOnlyEditor.Slash.IsOpen);
            Assert.False(readOnlyView.IsBlockInsertMenuOpen);
            Assert.False(readOnlyView.BlockInsertMenuOverlay.IsVisible);
            Assert.Equal("/head", InputTestSupport.TextOf(readOnlyEditor, 0));
        }
        finally
        {
            readOnlyWindow.Close();
            readOnlyEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ThemeOverridesRestyleSlashMenuPanelRowsAndSelection()
    {
        var surfaceColor = Color.Parse("#FF102030");
        var selectedColor = Color.Parse("#FFEEAA00");
        var overrides = new ResourceDictionary
        {
            ["UnieditorOverlaySurfaceBrush"] = new SolidColorBrush(surfaceColor),
            ["UnieditorOverlaySelectedBrush"] = new SolidColorBrush(selectedColor),
            ["UnieditorOverlayRowHeight"] = 38d,
        };
        var (window, view, editor) = ShowSlashEditor(overrides: overrides);
        try
        {
            InputTestSupport.TypeText(window, "/");
            window.UpdateLayout();

            var surface = MenuSurface(view);
            var surfaceBrush = Assert.IsAssignableFrom<ISolidColorBrush>(surface.Background);
            Assert.Equal(surfaceColor, surfaceBrush.Color);
            var rows = MenuItemRows(view);
            Assert.Equal(38d, rows[0].Bounds.Height, precision: 1);
            var selectedBrush = Assert.IsAssignableFrom<ISolidColorBrush>(rows[0].Background);
            Assert.Equal(selectedColor, selectedBrush.Color);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SlashMenuOverlayDoesNotBlockEditorPointersWhenClosed()
    {
        var (window, view, editor) = ShowSlashEditor();
        try
        {
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var line = Assert.IsType<RichTextLine>(view.Surface.FindLine(block));
            var point = InputTestSupport.CharCenterSurfacePoint(view.Surface, line, 0);
            var windowPoint = view.Surface.TranslatePoint(point, window);
            Assert.NotNull(windowPoint);
            InputTestSupport.Click(window, windowPoint.Value);
            window.UpdateLayout();
            Assert.True(view.Surface.IsFocused);
            Assert.NotNull(editor.Selection);
            Assert.True(editor.Selection.IsCollapsed);
            Assert.False(view.ToolbarOverlay.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
    [AvaloniaFact]
    public void ShowBlockInsertMenuInvokesCallbackHidesAndRefocusesEditor()
    {
        var editor = new EditorViewModel(new EditorState(BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body"))));
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            window.UpdateLayout();
            var menu = new BlockInsertMenuViewModel();
            BlockMenuItem? chosen = null;
            var dismissCount = 0;
            var refocusCount = 0;
            var anchor = new Rect(120, 80, 12, 24);

            var shown = view.ShowBlockInsertMenu(
                menu,
                anchor,
                item => chosen = item,
                () => dismissCount++,
                () => refocusCount++);

            window.UpdateLayout();
            Assert.True(shown);
            Assert.True(view.IsBlockInsertMenuOpen);
            Assert.True(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Same(menu, view.BlockInsertMenuView.Menu);
            var menuRect = MenuRectInView(view);
            Assert.InRange(menuRect.Top, anchor.Bottom + 5.5d, anchor.Bottom + 6.5d);
            Assert.Equal(anchor.Left, menuRect.Left, precision: 1);
            AssertMenuInsideView(view, menuRect);

            ClickControl(window, RowNamed(view, "Heading 1"));

            Assert.NotNull(chosen);
            Assert.Equal("Heading 1", chosen!.Title);
            Assert.Equal(0, dismissCount);
            Assert.Equal(1, refocusCount);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.Equal("body", editor.State.Document.Root.Children[0].Delta!.PlainText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ShowBlockInsertMenuDismissCallbackHandlesOutsideClickAndFooterClose()
    {
        var editor = new EditorViewModel(new EditorState(BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body"))));
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            window.UpdateLayout();
            var menu = new BlockInsertMenuViewModel();
            var chosen = 0;
            var dismissed = 0;
            var anchor = new Rect(200, 150, 10, 20);
            Assert.True(view.ShowBlockInsertMenu(menu, anchor, _ => chosen++, () => dismissed++));
            window.UpdateLayout();

            var menuRect = MenuRectInView(view);
            var outsidePoint = new Point(view.Bounds.Width - 4d, view.Bounds.Height - 4d);
            Assert.False(menuRect.Contains(outsidePoint));
            var windowPoint = view.TranslatePoint(outsidePoint, window);
            Assert.NotNull(windowPoint);
            InputTestSupport.Click(window, windowPoint.Value);
            window.UpdateLayout();

            Assert.Equal(0, chosen);
            Assert.Equal(1, dismissed);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.True(view.Surface.IsFocused);

            Assert.True(view.ShowBlockInsertMenu(menu, anchor, _ => chosen++, () => dismissed++));
            window.UpdateLayout();
            var close = view.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.Classes.Contains("menu-footer-button"));
            ClickControl(window, close);

            Assert.Equal(0, chosen);
            Assert.Equal(2, dismissed);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.True(view.Surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ShowBlockInsertMenuEscapeDismissesThroughCallbackAndRefocusesEditor()
    {
        var editor = new EditorViewModel(new EditorState(BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body"))));
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            window.UpdateLayout();
            InputTestSupport.FocusSurface(view.Surface);
            var menu = new BlockInsertMenuViewModel();
            var chosen = 0;
            var dismissed = 0;
            var anchor = new Rect(200, 150, 10, 20);
            Assert.True(view.ShowBlockInsertMenu(menu, anchor, _ => chosen++, () => dismissed++));
            window.UpdateLayout();

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.Equal(0, chosen);
            Assert.Equal(1, dismissed);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal("body", InputTestSupport.TextOf(editor, 0));

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();
            Assert.Equal(1, dismissed);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ShowBlockInsertMenuEscapeDismissesOnReadOnlyEditorWithoutStaleOverlay()
    {
        var editor = new EditorViewModel(new EditorState(BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body"))));
        editor.IsEditable = false;
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            window.UpdateLayout();
            InputTestSupport.FocusSurface(view.Surface);
            var menu = new BlockInsertMenuViewModel();
            var chosen = 0;
            var dismissed = 0;
            Assert.True(view.ShowBlockInsertMenu(
                menu,
                new Rect(120, 80, 12, 24),
                _ => chosen++,
                () => dismissed++));
            window.UpdateLayout();
            Assert.True(view.IsBlockInsertMenuOpen);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.Equal(0, chosen);
            Assert.Equal(1, dismissed);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal("body", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ShowBlockInsertMenuEscapeDismissesAfterDocumentReplacement()
    {
        var editor = new EditorViewModel(new EditorState(BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body"))));
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            window.UpdateLayout();
            InputTestSupport.FocusSurface(view.Surface);
            var menu = new BlockInsertMenuViewModel();
            var chosen = 0;
            var dismissed = 0;
            Assert.True(view.ShowBlockInsertMenu(
                menu,
                new Rect(120, 80, 12, 24),
                _ => chosen++,
                () => dismissed++));
            window.UpdateLayout();
            Assert.True(view.IsBlockInsertMenuOpen);

            editor.ReplaceDocument(BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "replaced")));
            window.UpdateLayout();
            Assert.True(view.IsBlockInsertMenuOpen);

            InputTestSupport.PressKey(window, Key.Escape);
            window.UpdateLayout();

            Assert.Equal(0, chosen);
            Assert.Equal(1, dismissed);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
            Assert.True(view.Surface.IsFocused);
            Assert.Equal("replaced", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ShowBlockInsertMenuFlipsClampsAndHideClosesWithoutCallbacks()
    {
        var editor = new EditorViewModel(new EditorState(BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body"))));
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            window.UpdateLayout();
            var menu = new BlockInsertMenuViewModel();
            var chosen = 0;
            var dismissed = 0;
            var anchor = new Rect(view.Bounds.Width - 40d, view.Bounds.Height - 60d, 20, 20);

            Assert.True(view.ShowBlockInsertMenu(menu, anchor, _ => chosen++, () => dismissed++));
            window.UpdateLayout();

            var menuRect = MenuRectInView(view);
            Assert.True(menuRect.Height > 300d);
            Assert.True(menuRect.Bottom <= anchor.Top - 6d + 0.5d);
            Assert.True(menuRect.Right <= view.Bounds.Width - 8d + 0.5d);
            Assert.True(menuRect.Left < anchor.Left);
            AssertMenuInsideView(view, menuRect);

            view.HideBlockInsertMenu();
            window.UpdateLayout();

            Assert.Equal(0, chosen);
            Assert.Equal(0, dismissed);
            Assert.False(view.IsBlockInsertMenuOpen);
            Assert.False(view.BlockInsertMenuOverlay.IsVisible);
            Assert.Null(view.BlockInsertMenuView.Menu);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

}
