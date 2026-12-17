using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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

public sealed class FocusScrollStabilityTests
{
    private static void Pump(Window window)
    {
        for (var i = 0; i < 8; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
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

        var attributes = Attributes.Empty
            .Set(AttributeKeys.ColsLen, AttributeValue.From(cols))
            .Set(AttributeKeys.RowsLen, AttributeValue.From(rows));
        return new Node(BlockTypes.Table, attributes, children: cells, id: "table");
    }

    private static Window ShowHostedEditor(UnieditorView view, double width, double height)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        TestThemeSupport.ApplyTheme(window);
        var root = new Grid { RowDefinitions = new RowDefinitions("44,*") };
        var hostBar = new Border { Height = 44, Background = Brushes.White };
        Grid.SetRow(view, 1);
        root.Children.Add(hostBar);
        root.Children.Add(view);
        window.Content = root;
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static Point ToWindow(Visual visual, Point local, Window window)
    {
        var point = visual.TranslatePoint(local, window);
        Assert.NotNull(point);
        return point!.Value;
    }

    [AvaloniaFact]
    public void TableMenuAndHandleFocusKeepOuterScrollOffsetStable()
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
        var view = new UnieditorView { Editor = editor };
        var window = ShowHostedEditor(view, width: 900, height: 600);
        try
        {
            Pump(window);
            view.FocusEditor();
            Pump(window);
            var surface = view.Surface;
            var outer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var table = Assert.IsType<TableBlockViewModel>(editor.Blocks[tableIndex]);
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(table));
            var inner = tableView.ScrollViewer;
            var tableTop = tableView.TranslatePoint(default, window)!.Value.Y;
            var desired = outer.Offset.Y + tableTop - 500d;
            outer.Offset = new Vector(
                0,
                Math.Clamp(desired, 0d, Math.Max(0d, outer.Extent.Height - outer.Viewport.Height)));
            Pump(window);
            Assert.True(outer.Offset.Y > outer.Viewport.Height);

            var before = outer.Offset;
            var innerBefore = inner.Offset;

            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var tableBounds = tableView.TableBoundsInView;
            var columnBounds = Assert.IsType<Rect>(panel.GetColumnBounds(1));
            var hoverLocal = new Point(
                tableBounds.X + columnBounds.X + columnBounds.Width / 2d,
                tableBounds.Y + 3d);
            window.MouseMove(ToWindow(tableView, hoverLocal, window), RawInputModifiers.None);
            Pump(window);
            var handle = tableView.GetColumnHandle(1)!;
            Assert.True(handle.IsVisible);
            Assert.Equal(before.X, outer.Offset.X, 3);
            Assert.Equal(before.Y, outer.Offset.Y, 3);

            var handleRect = Assert.IsType<Rect>(tableView.GetHandleRect(false, 1));
            InputTestSupport.Click(
                window,
                ToWindow(
                    tableView,
                    new Point(
                        handleRect.X + handleRect.Width / 2d,
                        handleRect.Y + handleRect.Height / 2d),
                    window));
            Pump(window);

            Assert.True(tableView.IsActionMenuOpen);
            Assert.True(tableView.ActionMenuView.SearchBox.IsFocused);
            Assert.Equal(before.X, outer.Offset.X, 3);
            Assert.Equal(before.Y, outer.Offset.Y, 3);
            Assert.Equal(innerBefore, inner.Offset);

            tableView.ActionMenuView.SearchBox.Text = "insert";
            Pump(window);
            Assert.Equal(before.X, outer.Offset.X, 3);
            Assert.Equal(before.Y, outer.Offset.Y, 3);

            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(tableView.IsActionMenuOpen);
            Assert.True(surface.IsFocused);
            Assert.Equal(before.X, outer.Offset.X, 3);
            Assert.Equal(before.Y, outer.Offset.Y, 3);
            Assert.Equal(innerBefore, inner.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static Border FindCard(MathBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("math-block"));
    }

    private static TextBox FindTextBox(MathBlockView view)
    {
        return Assert.Single(view.GetVisualDescendants().OfType<TextBox>());
    }

    private static Button FindButton(MathBlockView view, string className)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains(className));
    }

    [AvaloniaFact]
    public void MathEditingAtViewportEdgesKeepsOuterScrollOffsetStable()
    {
        foreach (var cardTopTarget in new[] { -40d, 460d })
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
            var window = TestThemeSupport.ShowEditor(editor, width: 800, height: 500);
            try
            {
                var surface = Assert.IsType<EditorSurface>(window.Content);
                InputTestSupport.FocusSurface(surface);
                var block = Assert.IsType<MathBlockViewModel>(editor.Blocks[12]);
                var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
                var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
                Pump(window);
                var card = FindCard(view);
                var cardTop = card.TranslatePoint(default, window)!.Value.Y;
                var desired = scrollViewer.Offset.Y + cardTop - cardTopTarget;
                scrollViewer.Offset = new Vector(
                    0,
                    Math.Clamp(desired, 0d, Math.Max(0d, scrollViewer.Extent.Height - scrollViewer.Viewport.Height)));
                Pump(window);
                var before = scrollViewer.Offset;

                var cardRect = new Rect(card.TranslatePoint(default, window)!.Value, card.Bounds.Size);
                var visible = cardRect.Intersect(new Rect(window.ClientSize));
                Assert.True(visible.Width > 10d && visible.Height > 10d);
                InputTestSupport.Click(window, visible.Center);
                Pump(window);

                Assert.True(block.IsEditing);
                Assert.True(FindTextBox(view).IsFocused);
                Assert.Equal(before.X, scrollViewer.Offset.X, 3);
                Assert.Equal(before.Y, scrollViewer.Offset.Y, 3);

                if (cardTopTarget < 0d)
                {
                    var cancel = FindButton(view, "math-cancel");
                    InputTestSupport.Click(
                        window,
                        ToWindow(cancel, new Point(cancel.Bounds.Width / 2d, cancel.Bounds.Height / 2d), window));
                }
                else
                {
                    block.CancelEditCommand.Execute(null);
                }

                Pump(window);
                Assert.False(block.IsEditing);
                Assert.True(surface.IsFocused);
                Assert.Equal(before.X, scrollViewer.Offset.X, 3);
                Assert.Equal(before.Y, scrollViewer.Offset.Y, 3);

                Pump(window);
                Assert.Equal(before.X, scrollViewer.Offset.X, 3);
                Assert.Equal(before.Y, scrollViewer.Offset.Y, 3);
            }
            finally
            {
                window.Close();
                editor.Dispose();
            }
        }
    }
}
