using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class FocusAwayTests
{
    private static void Pump(Window window)
    {
        for (var i = 0; i < 8; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static (Window Window, UnieditorView View, EditorSurface Surface, Button OutsideButton) ShowHosted(
        EditorViewModel editor,
        double width = 900,
        double height = 600)
    {
        var view = new UnieditorView { Editor = editor };
        var window = new Window
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        TestThemeSupport.ApplyTheme(window);
        var root = new Grid { RowDefinitions = new RowDefinitions("44,*") };
        var hostBar = new Border
        {
            Height = 44,
            Background = Brushes.White,
        };
        var hostPanel = new StackPanel
        {
            Orientation = global::Avalonia.Layout.Orientation.Horizontal,
        };
        var outsideButton = new Button
        {
            Content = "Outside",
            Focusable = false,
            Width = 80,
            Height = 28,
        };
        hostPanel.Children.Add(outsideButton);
        hostBar.Child = hostPanel;
        Grid.SetRow(view, 1);
        root.Children.Add(hostBar);
        root.Children.Add(view);
        window.Content = root;
        window.Show();
        window.UpdateLayout();
        Pump(window);
        return (window, view, view.Surface, outsideButton);
    }

    private static Point CenterInWindow(Control control, Window window)
    {
        window.UpdateLayout();
        var point = control.TranslatePoint(
            new Point(control.Bounds.Width / 2d, control.Bounds.Height / 2d),
            window);
        Assert.NotNull(point);
        return point!.Value;
    }

    private static Node Cell(int row, int col, string text)
    {
        return new Node(
            BlockTypes.TableCell,
            Attributes.Empty
                .Set(AttributeKeys.RowPosition, AttributeValue.From(row))
                .Set(AttributeKeys.ColPosition, AttributeValue.From(col)),
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text))],
            id: $"cell-{row}-{col}");
    }

    private static Node BuildTable(int rows, int cols)
    {
        var cells = new Node[rows * cols];
        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < cols; col++)
            {
                cells[row * cols + col] = Cell(row, col, $"{row},{col}");
            }
        }

        return new Node(
            BlockTypes.Table,
            Attributes.Empty
                .Set(AttributeKeys.ColsLen, AttributeValue.From(cols))
                .Set(AttributeKeys.RowsLen, AttributeValue.From(rows)),
            children: cells,
            id: "table");
    }

    [AvaloniaFact]
    public void ClickingOutsideEditableAreaClearsFocusCaretAndTyping()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta")),
            new NodePath(0),
            2);
        var (window, view, surface, outsideButton) = ShowHosted(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            InputTestSupport.TypeText(window, "X");
            Pump(window);
            Assert.Equal("alXpha", InputTestSupport.TextOf(editor, 0));
            Assert.True(surface.IsFocused);
            Assert.True(surface.IsCaretVisible);
            var offsetBefore = Assert.IsType<ScrollViewer>(surface.ScrollViewer).Offset;

            window.MouseDown(new Point(300, 20), MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(new Point(300, 20), MouseButton.Left, RawInputModifiers.None);
            Pump(window);

            Assert.False(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            Assert.Null(TopLevel.GetTopLevel(view)!.FocusManager!.GetFocusedElement());
            InputTestSupport.TypeText(window, "Y");
            Pump(window);
            Assert.Equal("alXpha", InputTestSupport.TextOf(editor, 0));
            Assert.Equal("beta", InputTestSupport.TextOf(editor, 1));
            Assert.Equal(offsetBefore, Assert.IsType<ScrollViewer>(surface.ScrollViewer).Offset);

            var clicked = 0;
            outsideButton.Click += (_, _) => clicked++;
            InputTestSupport.Click(window, CenterInWindow(outsideButton, window));
            Pump(window);
            Assert.Equal(1, clicked);
            Assert.False(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            InputTestSupport.TypeText(window, "Z");
            Pump(window);
            Assert.Equal("alXpha", InputTestSupport.TextOf(editor, 0));

            var line = Assert.IsType<RichTextLine>(surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var linePoint = InputTestSupport.CharCenterSurfacePoint(surface, line, 0);
            var windowPoint = surface.TranslatePoint(linePoint, window);
            Assert.NotNull(windowPoint);
            InputTestSupport.Click(window, windowPoint!.Value);
            Pump(window);
            Assert.True(surface.IsFocused);
            Assert.True(surface.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingToolbarButtonTakesFocusAway()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "hello world")),
            new NodePath(0),
            0);
        editor.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 5));
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            InputTestSupport.FocusSurface(view.Surface);
            var bold = view.ToolbarView.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.DataContext is Unieditor.ViewModels.Toolbar.ToolbarItemViewModel item &&
                    item.Key == "bold");
            InputTestSupport.Click(window, CenterInWindow(bold, window));
            Pump(window);

            Assert.True(editor.IsBoldActive);
            Assert.False(view.Surface.IsFocused);
            Assert.False(view.Surface.IsCaretVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingTitleAndTableSearchInputsKeepsTheirFocus()
    {
        var nodes = new List<Node>();
        for (var i = 0; i < 5; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"before {i}"));
        }

        const int tableIndex = 5;
        nodes.Add(BuildTable(2, 2));
        var document = new Document(new Node(
            BlockTypes.Page,
            attributes: Attributes.Empty.Set(AttributeKeys.PageTitle, "Page title"),
            children: nodes.ToArray()));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
        var (window, view, surface, _) = ShowHosted(editor, width: 900, height: 700);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var titleBox = Assert.Single(surface.PageHeader!.GetVisualDescendants().OfType<TextBox>());
            InputTestSupport.Click(window, CenterInWindow(titleBox, window));
            Pump(window);
            Assert.True(titleBox.IsFocused);
            Assert.False(surface.IsFocused);

            InputTestSupport.FocusSurface(surface);
            var table = Assert.IsType<TableBlockViewModel>(editor.Blocks[tableIndex]);
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(table));
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var tableBounds = tableView.TableBoundsInView;
            var columnBounds = Assert.IsType<Rect>(panel.GetColumnBounds(0));
            var hoverLocal = new Point(
                tableBounds.X + columnBounds.X + columnBounds.Width / 2d,
                tableBounds.Y + 3d);
            window.MouseMove(tableView.TranslatePoint(hoverLocal, window)!.Value, RawInputModifiers.None);
            Pump(window);
            var handleRect = Assert.IsType<Rect>(tableView.GetHandleRect(false, 0));
            InputTestSupport.Click(
                window,
                tableView.TranslatePoint(
                    new Point(
                        handleRect.X + handleRect.Width / 2d,
                        handleRect.Y + handleRect.Height / 2d),
                    window)!.Value);
            Pump(window);

            Assert.True(tableView.IsActionMenuOpen);
            Assert.True(tableView.ActionMenuView.SearchBox.IsFocused);
            Assert.False(surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TableMenuClickAwayDoesNotRestoreEditorFocusOrScroll()
    {
        var nodes = new List<Node>();
        for (var i = 0; i < 40; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"before {i}"));
        }

        const int tableIndex = 40;
        nodes.Add(BuildTable(4, 2));
        for (var i = 0; i < 30; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"after {i}"));
        }

        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(nodes.ToArray()),
            new NodePath(tableIndex, 0, 0),
            0);
        var (window, view, surface, _) = ShowHosted(editor, width: 900, height: 600);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var outer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var table = Assert.IsType<TableBlockViewModel>(editor.Blocks[tableIndex]);
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(table));
            var tableTop = tableView.TranslatePoint(default, window)!.Value.Y;
            outer.Offset = new Vector(
                0,
                Math.Clamp(
                    outer.Offset.Y + tableTop - 500d,
                    0d,
                    Math.Max(0d, outer.Extent.Height - outer.Viewport.Height)));
            Pump(window);
            var offsetBefore = outer.Offset;

            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var tableBounds = tableView.TableBoundsInView;
            var columnBounds = Assert.IsType<Rect>(panel.GetColumnBounds(1));
            var hoverLocal = new Point(
                tableBounds.X + columnBounds.X + columnBounds.Width / 2d,
                tableBounds.Y + 3d);
            window.MouseMove(tableView.TranslatePoint(hoverLocal, window)!.Value, RawInputModifiers.None);
            Pump(window);
            var handleRect = Assert.IsType<Rect>(tableView.GetHandleRect(false, 1));
            InputTestSupport.Click(
                window,
                tableView.TranslatePoint(
                    new Point(
                        handleRect.X + handleRect.Width / 2d,
                        handleRect.Y + handleRect.Height / 2d),
                    window)!.Value);
            Pump(window);
            Assert.True(tableView.IsActionMenuOpen);
            Assert.True(tableView.ActionMenuView.SearchBox.IsFocused);

            window.MouseDown(new Point(300, 20), MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(new Point(300, 20), MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Pump(window);

            Assert.False(surface.IsFocused);
            Assert.False(tableView.IsActionMenuOpen);
            Assert.False(tableView.ActionMenuView.SearchBox.IsFocused);
            Assert.Null(TopLevel.GetTopLevel(view)!.FocusManager!.GetFocusedElement());
            Assert.Equal(offsetBefore, outer.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MathClickAwayDoesNotStealFocusBackOrScroll()
    {
        var nodes = new List<Node>();
        for (var i = 0; i < 12; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"before {i}"));
        }

        nodes.Add(BlockTestSupport.NonTextBlock(
            BlockTypes.Math,
            BlockTestSupport.Attrs((AttributeKeys.Latex, "x^2 + y^2"))));
        for (var i = 0; i < 30; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"after {i}"));
        }

        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(nodes.ToArray()),
            new NodePath(0),
            0);
        var (window, view, surface, _) = ShowHosted(editor, width: 800, height: 500);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var block = Assert.IsType<MathBlockViewModel>(editor.Blocks[12]);
            var mathView = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var card = Assert.Single(
                mathView.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("math-block"));
            var cardTop = card.TranslatePoint(default, window)!.Value.Y;
            scrollViewer.Offset = new Vector(
                0,
                Math.Clamp(
                    scrollViewer.Offset.Y + cardTop - 460d,
                    0d,
                    Math.Max(0d, scrollViewer.Extent.Height - scrollViewer.Viewport.Height)));
            Pump(window);
            var offsetBefore = scrollViewer.Offset;

            var cardRect = new Rect(card.TranslatePoint(default, window)!.Value, card.Bounds.Size);
            var visible = cardRect.Intersect(new Rect(window.ClientSize));
            InputTestSupport.Click(window, visible.Center);
            Pump(window);
            var textBox = Assert.Single(mathView.GetVisualDescendants().OfType<TextBox>());
            Assert.True(block.IsEditing);
            Assert.True(textBox.IsFocused);
            Assert.Equal(offsetBefore, scrollViewer.Offset);

            window.MouseDown(new Point(300, 20), MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(new Point(300, 20), MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Pump(window);

            Assert.True(block.IsEditing);
            Assert.False(textBox.IsFocused);
            Assert.False(surface.IsFocused);
            Assert.Null(TopLevel.GetTopLevel(view)!.FocusManager!.GetFocusedElement());
            Assert.Equal(offsetBefore, scrollViewer.Offset);
            var draftBefore = block.DraftLatex;
            InputTestSupport.TypeText(window, "zz");
            Pump(window);
            Assert.Equal(draftBefore, block.DraftLatex);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SelectionToolbarPopoverOutsideClickClearsFocusWithoutLateRestore()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "hello world")),
            new NodePath(0),
            0);
        editor.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 5));
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view);
        try
        {
            Pump(window);
            InputTestSupport.FocusSurface(view.Surface);
            var colorButton = view.ToolbarView.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.Classes.Contains("color-button"));
            InputTestSupport.Click(window, CenterInWindow(colorButton, window));
            Pump(window);
            Assert.True(editor.Toolbar.IsColorMenuOpen);
            Assert.True(view.Surface.IsFocused);

            InputTestSupport.Click(window, new Point(6, 6));
            Pump(window);
            Pump(window);

            Assert.False(editor.Toolbar.IsColorMenuOpen);
            Assert.False(view.Surface.IsFocused);
            Assert.False(view.Surface.IsCaretVisible);
            Assert.Null(TopLevel.GetTopLevel(view)!.FocusManager!.GetFocusedElement());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingPageHeaderChromeClearsEditorFocus()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")),
            new NodePath(0),
            0);
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            InputTestSupport.FocusSurface(surface);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            window.UpdateLayout();
            var headerPoint = header.TranslatePoint(
                new Point(header.Bounds.Width / 2d, header.Bounds.Height - 4d),
                window);
            Assert.NotNull(headerPoint);
            InputTestSupport.Click(window, headerPoint!.Value);
            Pump(window);

            Assert.False(surface.IsFocused);
            Assert.False(surface.IsCaretVisible);
            InputTestSupport.TypeText(window, "x");
            Pump(window);
            Assert.Equal("body", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
