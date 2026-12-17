using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class TableBlockViewTests
{
    private static Node Cell(int row, int col, string text, string? id = null)
    {
        return new Node(
            BlockTypes.TableCell,
            Attributes.Empty
                .Set(AttributeKeys.RowPosition, AttributeValue.From(row))
                .Set(AttributeKeys.ColPosition, AttributeValue.From(col)),
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text))],
            id: id ?? $"cell-{row}-{col}");
    }

    private static Node BuildTable(
        int rows = 2,
        int cols = 2,
        string?[]? texts = null,
        bool headerRow = false,
        bool headerColumn = false,
        double[]? widths = null,
        string tableId = "table-id")
    {
        var cells = new Node[rows * cols];
        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < cols; col++)
            {
                var index = row * cols + col;
                var text = texts is not null && index < texts.Length ? texts[index] ?? string.Empty : string.Empty;
                cells[index] = Cell(row, col, text, $"cell-{row}-{col}");
            }
        }

        var attributes = Attributes.Empty
            .Set(AttributeKeys.ColsLen, AttributeValue.From(cols))
            .Set(AttributeKeys.RowsLen, AttributeValue.From(rows));
        if (headerRow)
        {
            attributes = attributes.Set(AttributeKeys.HeaderRow, AttributeValue.From(true));
        }

        if (headerColumn)
        {
            attributes = attributes.Set(AttributeKeys.HeaderColumn, AttributeValue.From(true));
        }

        if (widths is not null)
        {
            var items = new List<AttributeValue?>();
            foreach (var width in widths)
            {
                items.Add(AttributeValue.From(width));
            }

            attributes = attributes.Set(AttributeKeys.ColumnWidths, AttributeValue.List(items));
        }

        return new Node(BlockTypes.Table, attributes, children: cells, id: tableId);
    }

    private static void Pump(Window window)
    {
        for (var i = 0; i < 6; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static (Window Window, EditorSurface Surface, EditorViewModel Editor, TableBlockView TableView, TableBlockViewModel Table) ShowTable(
        Node table,
        double width = 900,
        double height = 800,
        int caretRow = 0,
        int caretCol = 0,
        int caretOffset = 0)
    {
        var cols = table.Attributes.GetInt(AttributeKeys.ColsLen, 1);
        var caretPath = new NodePath(0, caretRow * cols + caretCol, 0);
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(table),
            caretPath,
            caretOffset);
        var window = TestThemeSupport.ShowEditor(editor, width: width, height: height);
        var surface = Assert.IsType<EditorSurface>(window.Content);
        Pump(window);
        var tableViewModel = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
        var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(tableViewModel));
        return (window, surface, editor, tableView, tableViewModel);
    }

    private static (
        Window Window,
        EditorSurface Surface,
        EditorViewModel Editor,
        TableBlockView TableView,
        TableBlockViewModel Table) ShowScrolledTable(
            Node table,
            int leadingParagraphs,
            NodePath selectionPath,
            int selectionOffset = 0,
            double width = 900,
            double height = 500,
            int trailingParagraphs = 20)
    {
        var nodes = new List<Node>();
        for (var i = 0; i < leadingParagraphs; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"before {i}"));
        }

        nodes.Add(table);
        for (var i = 0; i < trailingParagraphs; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"after {i}"));
        }

        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(nodes.ToArray()),
            selectionPath,
            selectionOffset);
        var window = TestThemeSupport.ShowEditor(editor, width: width, height: height);
        var surface = Assert.IsType<EditorSurface>(window.Content);
        Pump(window);
        var tableViewModel = Assert.IsType<TableBlockViewModel>(editor.Blocks[leadingParagraphs]);
        var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(tableViewModel));
        return (window, surface, editor, tableView, tableViewModel);
    }

    private static Vector ScrollTableIntoView(
        Window window,
        EditorSurface surface,
        TableBlockView tableView,
        double topTarget = 120d)
    {
        var outer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
        var tableTop = tableView.TranslatePoint(default, window)!.Value.Y;
        var desired = outer.Offset.Y + tableTop - topTarget;
        outer.Offset = new Vector(
            0,
            Math.Clamp(desired, 0d, Math.Max(0d, outer.Extent.Height - outer.Viewport.Height)));
        Pump(window);
        var scrolledTop = tableView.TranslatePoint(default, window)!.Value.Y;
        Assert.True(outer.Offset.Y > 50d, $"Expected outer scroll down, got {outer.Offset.Y}.");
        Assert.InRange(scrolledTop, 0d, window.ClientSize.Height - 120d);
        return outer.Offset;
    }

    private static void AssertOuterOffsetPreserved(ScrollViewer outer, Vector expected, string stage)
    {
        Assert.True(
            Math.Abs(outer.Offset.X - expected.X) <= 0.5d &&
            Math.Abs(outer.Offset.Y - expected.Y) <= 0.5d,
            $"Outer scroll offset changed at {stage}: expected {expected}, got {outer.Offset}.");
    }

    private static TableCellView CellView(TableBlockView tableView, int row, int column)
    {
        return Assert.Single(
            tableView.GetVisualDescendants().OfType<TableCellView>(),
            view => view.DataContext is TableCellBlockViewModel cell &&
                cell.Row == row &&
                cell.Column == column);
    }

    private static ParagraphBlockViewModel CellParagraph(TableBlockViewModel table, int row, int column)
    {
        var cell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(row, column));
        return Assert.IsType<ParagraphBlockViewModel>(Assert.Single(cell.Blocks));
    }

    private static RichTextLine CellLine(EditorSurface surface, TableBlockViewModel table, int row, int column)
    {
        return Assert.IsType<RichTextLine>(surface.FindLine(CellParagraph(table, row, column)));
    }

    private static Point ToWindow(Visual visual, Point local, Window window)
    {
        var point = visual.TranslatePoint(local, window);
        Assert.NotNull(point);
        return point!.Value;
    }

    private static Point ControlCenterInWindow(Control control, Window window)
    {
        window.UpdateLayout();
        Assert.True(control.Bounds.Width > 0d, $"{control} has zero width.");
        Assert.True(control.Bounds.Height > 0d, $"{control} has zero height.");
        return ToWindow(
            control,
            new Point(control.Bounds.Width / 2d, control.Bounds.Height / 2d),
            window);
    }

    private static Point LinePointInWindow(RichTextLine line, Window window, double xFraction = 0.25d)
    {
        return ToWindow(
            line,
            new Point(
                Math.Max(1d, line.Bounds.Width * xFraction),
                Math.Max(1d, line.Bounds.Height * 0.5d)),
            window);
    }

    private static Color BrushColor(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    private static Point HandleCenterWindow(TableBlockView tableView, Window window, bool row, int index)
    {
        var rect = tableView.GetHandleRect(row, index);
        Assert.NotNull(rect);
        var local = new Point(rect.Value.X + rect.Value.Width / 2d, rect.Value.Y + rect.Value.Height / 2d);
        return ToWindow(tableView, local, window);
    }

    private static Point HoverColumnTopEdge(Window window, TableBlockView tableView, int column)
    {
        var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
        var table = tableView.TableBoundsInView;
        var bounds = Assert.IsType<Rect>(panel.GetColumnBounds(column));
        var local = new Point(table.X + bounds.X + bounds.Width / 2d, table.Y + 3d);
        var point = ToWindow(tableView, local, window);
        window.MouseMove(point, RawInputModifiers.None);
        Pump(window);
        return point;
    }

    private static Point HoverRowLeftEdge(Window window, TableBlockView tableView, int row)
    {
        var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
        var table = tableView.TableBoundsInView;
        var bounds = Assert.IsType<Rect>(panel.GetRowBounds(row));
        var local = new Point(Math.Max(0d, table.X - 4d), table.Y + bounds.Y + bounds.Height / 2d);
        var point = ToWindow(tableView, local, window);
        window.MouseMove(point, RawInputModifiers.None);
        Pump(window);
        return point;
    }

    private static void OpenRowMenu(Window window, TableBlockView tableView, int row)
    {
        HoverRowLeftEdge(window, tableView, row);
        Assert.True(tableView.GetRowHandle(row)!.IsVisible, $"Row handle {row} was not revealed.");
        var center = HandleCenterWindow(tableView, window, row: true, row);
        InputTestSupport.Click(window, center);
        Pump(window);
    }

    private static void OpenColumnMenu(Window window, TableBlockView tableView, int column)
    {
        HoverColumnTopEdge(window, tableView, column);
        Assert.True(tableView.GetColumnHandle(column)!.IsVisible, $"Column handle {column} was not revealed.");
        var center = HandleCenterWindow(tableView, window, row: false, column);
        InputTestSupport.Click(window, center);
        Pump(window);
    }

    private static void TouchTap(Window window, Point windowPoint)
    {
        using var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
        window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
        Pump(window);
    }

    private static Control MenuRow(TableBlockView tableView, string label)
    {
        return Assert.Single(
            tableView.ActionMenuView.RowsPanel.Children.OfType<Control>(),
            control => AutomationProperties.GetName(control) == label);
    }

    private static IReadOnlyList<string> MenuRowNames(TableBlockView tableView)
    {
        return tableView.ActionMenuView.RowsPanel.Children
            .OfType<Control>()
            .Select(control => AutomationProperties.GetName(control) ?? string.Empty)
            .ToList();
    }

    private static void ClickMenuRow(Window window, TableBlockView tableView, string label)
    {
        var row = Assert.IsAssignableFrom<Button>(MenuRow(tableView, label));
        Assert.True(row.IsEnabled, $"Menu row '{label}' was disabled.");
        row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(window);
    }

    private static ToggleButton MenuToggle(TableBlockView tableView, string label)
    {
        return Assert.IsType<ToggleButton>(MenuRow(tableView, label));
    }

    private static void ClickSheetRow(Window window, TableBlockView tableView, string label)
    {
        var row = Assert.Single(
            tableView.ActionSheetView.RowsPanel.Children.OfType<Control>(),
            control => control is Button && AutomationProperties.GetName(control) == label);
        var button = Assert.IsAssignableFrom<Button>(row);
        Assert.True(button.IsEnabled, $"Sheet row '{label}' was disabled.");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(window);
    }

    private static ToggleButton SheetToggle(TableBlockView tableView, string label)
    {
        return Assert.IsType<ToggleButton>(Assert.Single(
            tableView.ActionSheetView.RowsPanel.Children.OfType<ToggleButton>(),
            control => AutomationProperties.GetName(control) == label));
    }

    private static Point SplitterWindowPoint(TableBlockPanel panel, Window window, int index = 0)
    {
        Assert.True(panel.SplitterCenters.Count > index, "Splitter centers were not arranged.");
        var local = new Point(panel.SplitterCenters[index], panel.LayoutHeight / 2d);
        Assert.True(panel.TryHitSplitter(local, out var hit), $"Splitter hit test missed {local}.");
        Assert.Equal(index, hit);
        return ToWindow(panel, local, window);
    }

    [AvaloniaFact]
    public void TableRendersIntrinsicGridHeadersActiveCellAndFitsSampleContent()
    {
        var tableNode = BuildTable(
            2,
            2,
            ["Alpha", "Beta", "Gamma", "Delta"],
            headerRow: true,
            headerColumn: true,
            widths: [240d, 260d]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 1);
        try
        {
            Assert.Equal(new CornerRadius(6), tableView.Frame.CornerRadius);
            Assert.Equal(new Thickness(1), tableView.Frame.BorderThickness);
            Assert.Equal(Color.Parse("#FFE6E5E3"), BrushColor(tableView.Frame.BorderBrush));
            Assert.Equal(Color.Parse("#FFE6E5E3"), BrushColor(tableView.Frame.Background));
            Assert.Equal(new Thickness(8, 12, 8, 8), tableView.Frame.Margin);

            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            Assert.Equal(2, panel.Columns);
            Assert.Equal(2, panel.Rows);
            Assert.Equal(Color.Parse("#FFE6E5E3"), BrushColor(panel.Background));
            Assert.InRange(panel.Gap, 0.9d, 1.1d);
            Assert.InRange(panel.MinColumnWidth, 119d, 121d);
            Assert.InRange(panel.DefaultColumnWidth, 219d, 221d);
            Assert.InRange(panel.MinRowHeight, 35d, 37d);
            // Stored widths stay the intrinsic desired widths; display stretches them
            // proportionally across the 710 DIP grid viewport (712 frame minus borders).
            Assert.Equal([240d, 260d], table.ColumnWidths.ToArray());
            Assert.Equal([240d, 260d], panel.ColumnWidths!.ToArray());
            Assert.Equal(702d, panel.ViewportWidth, precision: 1);
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
            Assert.Equal(336.48d, panel.EffectiveWidths[0], precision: 2);
            Assert.Equal(364.52d, panel.EffectiveWidths[1], precision: 2);
            Assert.Equal(704d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal(panel.LayoutWidth + 2d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal(0d, tableView.ScrollViewer.Offset.X);
            Assert.True(
                tableView.ScrollViewer.Extent.Width <= tableView.ScrollViewer.Viewport.Width + 1d,
                $"Filled table extent {tableView.ScrollViewer.Extent.Width} exceeded viewport {tableView.ScrollViewer.Viewport.Width}.");
            Assert.Equal(ScrollBarVisibility.Disabled, tableView.ScrollViewer.VerticalScrollBarVisibility);

            Assert.Equal(4, tableView.GetVisualDescendants().OfType<TableCellView>().Count());
            var cell00 = CellView(tableView, 0, 0);
            var cell01 = CellView(tableView, 0, 1);
            var cell10 = CellView(tableView, 1, 0);
            var cell11 = CellView(tableView, 1, 1);
            Assert.InRange(cell00.Bounds.Width, 335.48d, 337.48d);
            Assert.InRange(cell01.Bounds.Width, 363.52d, 365.52d);
            Assert.Contains("header-row", cell00.Classes);
            Assert.Contains("header-column", cell00.Classes);
            Assert.Contains("header-row", cell01.Classes);
            Assert.DoesNotContain("header-column", cell01.Classes);
            Assert.Contains("header-column", cell10.Classes);
            Assert.DoesNotContain("header-row", cell10.Classes);
            Assert.DoesNotContain("header-row", cell11.Classes);
            Assert.DoesNotContain("header-column", cell11.Classes);
            Assert.Equal("Table cell row 1 column 1", AutomationProperties.GetName(cell00));
            Assert.Equal("Table cell row 2 column 2", AutomationProperties.GetName(cell11));
            Assert.Equal(Color.Parse("#FFF7F6F3"), BrushColor(cell00.CellSurface.Background));
            Assert.Equal(Color.Parse("#FFFFFFFF"), BrushColor(cell11.CellSurface.Background));
            Assert.Contains("active", cell00.Classes);
            Assert.DoesNotContain("active", cell11.Classes);

            var line00 = CellLine(surface, table, 0, 0);
            Assert.Equal(14d, line00.FontSize);
            Assert.Equal(FontWeight.Medium, line00.FontWeight);
            Assert.Equal("Alpha", line00.Content!.Text);
            var line11 = CellLine(surface, table, 1, 1);
            Assert.Equal(FontWeight.Normal, line11.FontWeight);
            Assert.Equal("Delta", line11.Content!.Text);

            var rowHandles = tableView.RowHandles;
            var columnHandles = tableView.ColumnHandles;
            Assert.Equal(2, rowHandles.Count);
            Assert.Equal(2, columnHandles.Count);
            Assert.All(rowHandles, handle => Assert.False(handle.IsVisible));
            Assert.All(columnHandles, handle => Assert.False(handle.IsVisible));
            Assert.Equal("Row 1 actions", AutomationProperties.GetName(rowHandles[0]));
            Assert.Equal("Column 2 actions", AutomationProperties.GetName(columnHandles[1]));
            var icon = Assert.IsType<Icon>(rowHandles[0].Content);
            Assert.Equal("grip-vertical", icon.ResolvedLucideIconName);
            Assert.NotNull(icon.ResolvedGeometry);

            // Three default 220 DIP columns fit the 720 DIP page column and stretch to fill its 710 DIP grid.
            var threeColumns = BuildTable(2, 3, ["A", "B", "C", "D", "E", "F"]);
            var threeEditor = BlockTestSupport.EditorAt(BlockTestSupport.Page(threeColumns), new NodePath(0, 0, 0), 0);
            var threeWindow = TestThemeSupport.ShowEditor(threeEditor, width: 900, height: 800);
            try
            {
                Pump(threeWindow);
                var threeSurface = Assert.IsType<EditorSurface>(threeWindow.Content);
                var threeModel = Assert.IsType<TableBlockViewModel>(Assert.Single(threeEditor.Blocks));
                var threeView = Assert.IsType<TableBlockView>(threeSurface.FindBlockView(threeModel));
                var threePanel = Assert.IsType<TableBlockPanel>(threeView.Panel);
                Assert.Equal([233.33333333333334d, 233.33333333333334d, 233.33333333333334d], threePanel.EffectiveWidths.ToArray());
                Assert.Equal([220d, 220d, 220d], threeModel.ColumnWidths.ToArray());
                Assert.Equal(702d, threePanel.LayoutWidth, precision: 1);
                Assert.Equal(704d, threeView.Frame.Bounds.Width, precision: 1);
                Assert.Equal(0d, threeView.ScrollViewer.Offset.X);
                Assert.True(
                    threeView.ScrollViewer.Extent.Width <= threeView.ScrollViewer.Viewport.Width + 1d,
                    $"Default 3x220 table extent {threeView.ScrollViewer.Extent.Width} exceeded viewport {threeView.ScrollViewer.Viewport.Width}.");
            }
            finally
            {
                threeWindow.Close();
                threeEditor.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingAndTypingInsideCellsUpdatesDocumentAndActiveHighlight()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 0);
        try
        {
            var lineB = CellLine(surface, table, 0, 1);
            InputTestSupport.Click(window, LinePointInWindow(lineB, window));
            Pump(window);

            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 0, 1).Path, 1)),
                editor.Selection);
            Assert.True(surface.IsFocused);
            Assert.Contains("active", CellView(tableView, 0, 1).Classes);
            Assert.DoesNotContain("active", CellView(tableView, 0, 0).Classes);

            InputTestSupport.TypeText(window, "!");
            Pump(window);

            Assert.Equal("B!", editor.State.Document.Root.Children[0].Children[1].Children[0].Delta!.PlainText);
            Assert.Equal("B!", CellParagraph(table, 0, 1).Content.Text);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 0, 1).Path, 2)),
                editor.Selection);
            Assert.True(editor.CanUndo);
            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("B", CellParagraph(table, 0, 1).Content.Text);
            Assert.Same(table, Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks)));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TableExtendsByRowsWithoutInnerVerticalScrollAndScalesHorizontallyWithPanning()
    {
        var texts = Enumerable.Range(0, 36).Select(i => $"v{i}").ToArray();
        var tableNode = BuildTable(12, 3, texts, widths: [240d, 240d, 240d]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 420, height: 800);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var scroll = tableView.ScrollViewer;
            Assert.Equal(ScrollBarVisibility.Auto, scroll.HorizontalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Disabled, scroll.VerticalScrollBarVisibility);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width + 250d);
            Assert.True(panel.LayoutWidth > 720d);
            var expectedHeight = 12 * panel.MinRowHeight + 11 * panel.Gap;
            Assert.True(panel.LayoutHeight >= expectedHeight - 2d);
            Assert.True(panel.LayoutHeight > 420d);
            Assert.Equal(240d, CellView(tableView, 0, 0).Bounds.Width, precision: 1);
            Assert.Equal(240d, CellView(tableView, 0, 1).Bounds.Width, precision: 1);
            Assert.Equal(240d, CellView(tableView, 0, 2).Bounds.Width, precision: 1);

            var selectionBefore = editor.Selection;
            var line = CellLine(surface, table, 0, 1);
            var start = LinePointInWindow(line, window, 0.3d);
            using (var touch = window.TouchBegin(start, RawInputModifiers.None))
            {
                window.TouchMove(touch, new Point(start.X - 120d, start.Y), RawInputModifiers.None);
                Pump(window);
                window.TouchEnd(touch, new Point(start.X - 120d, start.Y), RawInputModifiers.None);
                Pump(window);
            }

            Assert.True(scroll.Offset.X > 40d, $"Expected horizontal touch scroll, got {scroll.Offset.X}.");
            Assert.Equal(selectionBefore, editor.Selection);

            scroll.Offset = new Vector(300d, 0d);
            Pump(window);
            var thirdLine = CellLine(surface, table, 0, 2);
            var thirdPoint = ToWindow(
                thirdLine,
                new Point(Math.Max(1d, thirdLine.Bounds.Width * 0.1d), Math.Max(1d, thirdLine.Bounds.Height * 0.5d)),
                window);
            TouchTap(window, thirdPoint);
            Assert.Equal(2, tableView.ActiveCellColumn);
            var visibleColumnHandle = tableView.GetColumnHandle(2);
            Assert.NotNull(visibleColumnHandle);
            Assert.True(visibleColumnHandle!.IsVisible);
            var handleRect = Assert.IsType<Rect>(tableView.GetHandleRect(row: false, 2));
            Assert.InRange(handleRect.X, -0.5d, tableView.Bounds.Width);
            Assert.InRange(handleRect.X + handleRect.Width, 0d, tableView.Bounds.Width + 0.5d);
            if (tableView.IsMobileLayout)
            {
                Assert.True(tableView.MobileToolbar.IsVisible);
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TabAndShiftTabNavigateCellsAndLastCellTabAddsRow()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 0);
        try
        {
            InputTestSupport.FocusSurface(surface);
            InputTestSupport.PressKey(window, Key.Tab);
            Pump(window);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 0, 1).Path, 1)),
                editor.Selection);
            Assert.Contains("active", CellView(tableView, 0, 1).Classes);
            Assert.Equal(0, editor.State.History.UndoCount);

            InputTestSupport.PressKey(window, Key.Tab);
            Pump(window);
            InputTestSupport.PressKey(window, Key.Tab, RawInputModifiers.Shift);
            Pump(window);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 0, 1).Path, 1)),
                editor.Selection);

            editor.SetCaret(new DocumentPosition(CellParagraph(table, 1, 1).Path, 1));
            Pump(window);
            InputTestSupport.PressKey(window, Key.Tab);
            Pump(window);

            Assert.Equal(3, table.Rows);
            Assert.Equal(6, table.Cells.Count);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 4, 0), 0)),
                editor.Selection);
            Assert.Equal(6, tableView.GetVisualDescendants().OfType<TableCellView>().Count());
            Assert.Equal(3, tableView.RowHandleCount);
            Assert.Contains("active", CellView(tableView, 2, 0).Classes);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(2, table.Rows);
            Assert.Equal(2, tableView.RowHandleCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HoverRevealsHandlesSelectsAndOpensSearchableColumnActionMenu()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"], widths: [240d, 260d]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 1, caretCol: 1, caretOffset: 0);
        try
        {
            var selectionBefore = editor.Selection;
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            HoverColumnTopEdge(window, tableView, 1);

            var columnHandle = tableView.GetColumnHandle(1)!;
            Assert.True(columnHandle.IsVisible);
            Assert.False(tableView.GetColumnHandle(0)!.IsVisible);
            Assert.All(tableView.RowHandles, handle => Assert.False(handle.IsVisible));
            Assert.Equal(new CornerRadius(6), columnHandle.CornerRadius);
            Assert.Same(EditorCursors.Grab, columnHandle.Cursor);
            Assert.Equal(24d, columnHandle.Bounds.Width, precision: 1);
            Assert.Equal(18d, columnHandle.Bounds.Height, precision: 1);
            var handleRect = Assert.IsType<Rect>(tableView.GetHandleRect(row: false, 1));
            var tableBounds = tableView.TableBoundsInView;
            var columnBoundsForHandle = Assert.IsType<Rect>(panel.GetColumnBounds(1));
            var expectedCenterX = tableBounds.X + columnBoundsForHandle.X + columnBoundsForHandle.Width / 2d;
            Assert.InRange(handleRect.X + handleRect.Width / 2d, expectedCenterX - 1d, expectedCenterX + 1d);
            Assert.InRange(handleRect.Y + handleRect.Height / 2d, tableBounds.Y - 1d, tableBounds.Y + 1d);
            Assert.Equal(panel.LayoutWidth, tableBounds.Width, precision: 1);

            window.MouseMove(
                ToWindow(tableView, new Point(tableBounds.X + 100d, tableBounds.Y + 60d), window),
                RawInputModifiers.None);
            Pump(window);
            Assert.False(columnHandle.IsVisible);

            HoverColumnTopEdge(window, tableView, 1);
            Assert.True(columnHandle.IsVisible);
            InputTestSupport.Click(window, HandleCenterWindow(tableView, window, row: false, 1));
            Pump(window);

            Assert.Equal(1, table.SelectedColumn);
            Assert.Null(table.SelectedRow);
            var selectedCell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            Assert.True(selectedCell.IsColumnSelected);
            Assert.False(selectedCell.IsRowSelected);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.Contains("active", columnHandle.Classes);
            Assert.Equal(Color.Parse("#FF2383E2"), BrushColor(columnHandle.Background));
            Assert.Equal(Color.Parse("#FFFFFFFF"), BrushColor(
                Assert.Single(columnHandle.GetVisualDescendants().OfType<Icon>()).Foreground));

            var outline = tableView.SelectionOutline;
            Assert.True(outline.IsVisible);
            Assert.Equal(Color.Parse("#FF2383E2"), BrushColor(outline.BorderBrush));
            Assert.Equal(new Thickness(1.5), outline.BorderThickness);
            var columnBounds = Assert.IsType<Rect>(panel.GetColumnBounds(1));
            var tableOrigin = panel.TranslatePoint(default, tableView);
            Assert.NotNull(tableOrigin);
            Assert.Equal(columnBounds.Width, outline.Bounds.Width, precision: 0);
            Assert.Equal(tableBounds.Height, outline.Bounds.Height, precision: 1);
            Assert.Equal(tableOrigin!.Value.X + columnBounds.X, Canvas.GetLeft(outline), precision: 1);
            Assert.Equal(tableOrigin.Value.Y, Canvas.GetTop(outline), precision: 1);

            Assert.True(tableView.IsActionMenuOpen);
            Assert.False(tableView.IsActionSheetOpen);
            var menu = tableView.ActionMenuView;
            Assert.Equal(TableActionTarget.Column, menu.Target);
            Assert.Equal(1, menu.TargetIndex);
            Assert.Equal("Search actions…", menu.SearchBox.PlaceholderText);
            Assert.Equal("Search actions", AutomationProperties.GetName(menu.SearchBox));
            Assert.Equal(string.Empty, menu.SearchBox.Text);
            Assert.Equal(
                ["Header column", "Insert left", "Insert right", "Duplicate", "Clear contents", "Delete"],
                MenuRowNames(tableView));
            Assert.Equal("Column 2 · 2 cells · 2 words", menu.FooterText);
            Assert.Contains("menu-surface", menu.MenuSurface.Classes);
            Assert.Contains("table-action-menu", menu.MenuSurface.Classes);
            Assert.Equal(new CornerRadius(10), menu.MenuSurface.CornerRadius);
            Assert.Equal(264d, menu.MenuSurface.Bounds.Width, precision: 1);
            var toggle = MenuToggle(tableView, "Header column");
            Assert.False(toggle.IsChecked ?? false);
            Assert.True(toggle.IsEnabled);
            var duplicate = Assert.IsAssignableFrom<Button>(MenuRow(tableView, "Duplicate"));
            Assert.Equal(
                "Ctrl+D",
                Assert.Single(
                    duplicate.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.Classes.Contains("table-action-row-shortcut")).Text);
            var delete = Assert.IsAssignableFrom<Button>(MenuRow(tableView, "Delete"));
            Assert.Contains("destructive", delete.Classes);
            Assert.Equal(
                Color.Parse("#FFD44C47"),
                BrushColor(Assert.Single(
                    delete.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.Classes.Contains("table-action-row-label")).Foreground));
            Assert.All(
                menu.RowsPanel.Children.OfType<Control>(),
                row => Assert.NotNull(Assert.Single(
                    row.GetVisualDescendants().OfType<Icon>(),
                    icon => icon.Classes.Contains("table-action-row-icon")).ResolvedGeometry));

            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(tableView.IsActionMenuOpen);
            Assert.Null(table.SelectedColumn);
            Assert.False(outline.IsVisible);
            Assert.DoesNotContain("active", columnHandle.Classes);
            Assert.True(surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void RowHandleOpensMenuFiltersSearchesAndKeyboardExecutesInsertAbove()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 0);
        try
        {
            HoverRowLeftEdge(window, tableView, 0);
            var handle = tableView.GetRowHandle(0)!;
            Assert.True(handle.IsVisible);
            Assert.False(tableView.GetRowHandle(1)!.IsVisible);
            Assert.All(tableView.ColumnHandles, column => Assert.False(column.IsVisible));
            Assert.Equal(16d, handle.Bounds.Width, precision: 1);
            Assert.Equal(24d, handle.Bounds.Height, precision: 1);
            var rect = Assert.IsType<Rect>(tableView.GetHandleRect(row: true, 0));
            var tableBounds = tableView.TableBoundsInView;
            var rowBounds = Assert.IsType<Rect>(Assert.IsType<TableBlockPanel>(tableView.Panel).GetRowBounds(0));
            Assert.InRange(rect.Y + rect.Height / 2d, tableBounds.Y + rowBounds.Height / 2d - 1d, tableBounds.Y + rowBounds.Height / 2d + 1d);
            Assert.InRange(rect.X + rect.Width / 2d, tableBounds.X - 1d, tableBounds.X + 1d);

            InputTestSupport.Click(window, HandleCenterWindow(tableView, window, row: true, 0));
            Pump(window);
            Assert.True(tableView.IsActionMenuOpen);
            Assert.Equal(TableActionTarget.Row, tableView.ActionMenuTarget);
            Assert.Equal(0, tableView.ActionMenuIndex);
            Assert.Equal(0, table.SelectedRow);
            var outline = tableView.SelectionOutline;
            Assert.True(outline.IsVisible);
            Assert.Equal(tableBounds.Width, outline.Bounds.Width, precision: 1);
            Assert.Equal(rowBounds.Height, outline.Bounds.Height, precision: 1);
            Assert.Equal(
                ["Header row", "Insert above", "Insert below", "Duplicate", "Clear contents", "Delete"],
                MenuRowNames(tableView));
            Assert.Equal("Row 1 · 2 cells · 2 words", tableView.ActionMenuView.FooterText);
            var toggle = MenuToggle(tableView, "Header row");
            Assert.False(toggle.IsChecked ?? false);
            var track = Assert.Single(
                toggle.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("table-switch-track"));
            Assert.Equal(Color.Parse("#FFD4D3CF"), BrushColor(track.Background));
            var thumb = Assert.IsType<Border>(track.Child);
            Assert.Equal(Color.Parse("#FFFFFFFF"), BrushColor(thumb.Background));

            var search = tableView.ActionMenuView.SearchBox;
            search.Text = "insert";
            Pump(window);
            Assert.Equal(["Insert above", "Insert below"], MenuRowNames(tableView));
            search.Text = "dupl";
            Pump(window);
            Assert.Equal(["Duplicate"], MenuRowNames(tableView));
            search.Text = "zzzz";
            Pump(window);
            Assert.Equal(["No results"], MenuRowNames(tableView));
            Assert.False(Assert.IsAssignableFrom<Button>(MenuRow(tableView, "No results")).IsEnabled);
            search.Text = "header";
            Pump(window);
            Assert.Equal(["Header row"], MenuRowNames(tableView));
            search.Text = string.Empty;
            Pump(window);
            Assert.Equal(6, MenuRowNames(tableView).Count);

            var menu = tableView.ActionMenuView;
            menu.SearchBox.Focus();
            Pump(window);
            InputTestSupport.PressKey(window, Key.Down);
            Pump(window);
            Assert.Contains("selected", MenuRow(tableView, "Header row").Classes);
            InputTestSupport.PressKey(window, Key.Down);
            Pump(window);
            Assert.Contains("selected", MenuRow(tableView, "Insert above").Classes);
            InputTestSupport.PressKey(window, Key.Enter);
            Pump(window);

            Assert.False(tableView.IsActionMenuOpen);
            Assert.Equal(3, table.Rows);
            Assert.Equal(6, table.Cells.Count);
            Assert.Equal(string.Empty, CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("A", CellParagraph(table, 1, 0).Content.Text);
            Assert.Equal("cell-0-0", table.CellAt(1, 0)!.Id);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Null(table.SelectedRow);
            Assert.False(outline.IsVisible);
            Assert.True(surface.IsFocused);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(2, table.Rows);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal(2, tableView.RowHandleCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ActionMenuSwitchTogglesHeadersWithoutClosingAndKeepsSearchFocus()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 0);
        try
        {
            OpenColumnMenu(window, tableView, 0);
            Assert.True(tableView.IsActionMenuOpen);
            var toggle = MenuToggle(tableView, "Header column");
            toggle.IsChecked = true;
            Pump(window);

            Assert.True(tableView.IsActionMenuOpen);
            Assert.True(table.HeaderColumn);
            Assert.Contains("header-column", CellView(tableView, 0, 0).Classes);
            Assert.Contains("header-column", CellView(tableView, 1, 0).Classes);
            Assert.Equal(1, editor.State.History.UndoCount);
            var refreshedToggle = MenuToggle(tableView, "Header column");
            Assert.True(refreshedToggle.IsChecked ?? false);
            Assert.Equal(
                Color.Parse("#FF2383E2"),
                BrushColor(Assert.Single(
                    refreshedToggle.GetVisualDescendants().OfType<Border>(),
                    border => border.Classes.Contains("table-switch-track")).Background));

            var search = tableView.ActionMenuView.SearchBox;
            search.Focus();
            Pump(window);
            InputTestSupport.TypeText(window, "duplicate");
            Pump(window);
            Assert.Equal("duplicate", search.Text);
            Assert.Equal(["Duplicate"], MenuRowNames(tableView));
            Assert.True(tableView.IsActionMenuOpen);

            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(tableView.IsActionMenuOpen);
            Assert.True(table.HeaderColumn);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Null(table.SelectedColumn);
            Assert.True(surface.IsFocused);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.False(table.HeaderColumn);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void RowAndColumnMenuActionsInsertDuplicateClearDeleteUndoably()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 1, caretCol: 0, caretOffset: 0);
        try
        {
            OpenRowMenu(window, tableView, 1);
            ClickMenuRow(window, tableView, "Insert below");
            Assert.False(tableView.IsActionMenuOpen);
            Assert.Equal(3, table.Rows);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("C", CellParagraph(table, 1, 0).Content.Text);
            Assert.Equal(string.Empty, CellParagraph(table, 2, 0).Content.Text);
            Assert.Equal(1, editor.State.History.UndoCount);

            var idsBefore = table.Cells.Select(cell => cell.Id).ToArray();
            OpenRowMenu(window, tableView, 0);
            ClickMenuRow(window, tableView, "Duplicate");
            Assert.Equal(4, table.Rows);
            Assert.Equal("A", CellParagraph(table, 1, 0).Content.Text);
            Assert.Equal("B", CellParagraph(table, 1, 1).Content.Text);
            Assert.Equal("C", CellParagraph(table, 2, 0).Content.Text);
            var originalRow0 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 0));
            var duplicatedRow0 = Assert.IsType<TableCellBlockViewModel>(table.CellAt(1, 0));
            Assert.Contains(originalRow0.Id, idsBefore);
            Assert.DoesNotContain(duplicatedRow0.Id, idsBefore);
            Assert.NotEqual(originalRow0.Id, duplicatedRow0.Id);
            Assert.Equal(2, editor.State.History.UndoCount);

            editor.SetCaret(new DocumentPosition(CellParagraph(table, 1, 0).Path, 1));
            Pump(window);
            OpenRowMenu(window, tableView, 1);
            ClickMenuRow(window, tableView, "Clear contents");
            Assert.Equal(string.Empty, CellParagraph(table, 1, 0).Content.Text);
            Assert.Equal(string.Empty, CellParagraph(table, 1, 1).Content.Text);
            Assert.Equal(duplicatedRow0.Id, table.CellAt(1, 0)!.Id);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 1, 0).Path, 0)),
                editor.Selection);
            Assert.Equal(3, editor.State.History.UndoCount);

            OpenRowMenu(window, tableView, 1);
            ClickMenuRow(window, tableView, "Delete");
            Assert.Equal(3, table.Rows);
            Assert.Equal("C", CellParagraph(table, 1, 0).Content.Text);
            Assert.Equal(4, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(4, table.Rows);
            Assert.Equal(string.Empty, CellParagraph(table, 1, 0).Content.Text);
            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("A", CellParagraph(table, 1, 0).Content.Text);
            Assert.Equal("B", CellParagraph(table, 1, 1).Content.Text);
            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(3, table.Rows);
            Assert.Equal("C", CellParagraph(table, 1, 0).Content.Text);

            Assert.True(editor.ResizeTableColumns(table.Path, [200d, 300d]));
            Pump(window);
            OpenColumnMenu(window, tableView, 0);
            ClickMenuRow(window, tableView, "Insert left");
            Assert.Equal(3, table.Columns);
            Assert.Equal([220d, 200d, 300d], table.ColumnWidths.ToArray());
            Assert.Equal(string.Empty, CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("A", CellParagraph(table, 0, 1).Content.Text);

            OpenColumnMenu(window, tableView, 1);
            ClickMenuRow(window, tableView, "Duplicate");
            Assert.Equal(4, table.Columns);
            Assert.Equal([220d, 200d, 200d, 300d], table.ColumnWidths.ToArray());
            Assert.Equal("A", CellParagraph(table, 0, 1).Content.Text);
            Assert.Equal("A", CellParagraph(table, 0, 2).Content.Text);
            var originalCell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
            var clonedCell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 2));
            Assert.NotEqual(originalCell.Id, clonedCell.Id);

            editor.SetCaret(new DocumentPosition(CellParagraph(table, 0, 2).Path, 1));
            Pump(window);
            OpenColumnMenu(window, tableView, 2);
            ClickMenuRow(window, tableView, "Clear contents");
            Assert.Equal(string.Empty, CellParagraph(table, 0, 2).Content.Text);
            Assert.Equal(string.Empty, CellParagraph(table, 1, 2).Content.Text);
            Assert.Equal(clonedCell.Id, table.CellAt(0, 2)!.Id);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 0, 2).Path, 0)),
                editor.Selection);

            OpenColumnMenu(window, tableView, 0);
            ClickMenuRow(window, tableView, "Delete");
            Assert.Equal(3, table.Columns);
            Assert.Equal([200d, 200d, 300d], table.ColumnWidths.ToArray());
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(4, table.Columns);
            Assert.Equal([220d, 200d, 200d, 300d], table.ColumnWidths.ToArray());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void RowHandleDragReordersRowsWithGhostIndicatorAndSingleUndoStep()
    {
        var tableNode = BuildTable(3, 2, ["A", "B", "C", "D", "E", "F"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 0);
        try
        {
            var originalDocument = editor.State.Document;
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            HoverRowLeftEdge(window, tableView, 0);
            var start = HandleCenterWindow(tableView, window, row: true, 0);
            var tableBounds = tableView.TableBoundsInView;
            var row2Bounds = Assert.IsType<Rect>(panel.GetRowBounds(2));
            var targetView = new Point(
                tableBounds.X + 100d,
                tableBounds.Y + row2Bounds.Y + row2Bounds.Height * 0.8d);
            var target = ToWindow(tableView, targetView, window);
            var mid = new Point((start.X + target.X) / 2d, (start.Y + target.Y) / 2d);

            window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(0, table.SelectedRow);
            Assert.False(tableView.IsHandleDragging);
            window.MouseMove(mid, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.IsHandleDragging);
            Assert.True(tableView.DragGhost.IsVisible);
            Assert.Equal(
                "Row 1",
                Assert.Single(tableView.DragGhost.GetVisualDescendants().OfType<TextBlock>()).Text);
            window.MouseMove(target, RawInputModifiers.LeftMouseButton);
            Pump(window);

            Assert.True(tableView.IsHandleDragging);
            Assert.Equal(2, tableView.DragTargetIndex);
            Assert.True(tableView.InsertIndicator.IsVisible);
            Assert.Contains("row-insert", tableView.InsertIndicator.Classes);
            Assert.Equal(2d, tableView.InsertIndicator.Bounds.Height, precision: 1);
            Assert.True(tableView.InsertIndicator.Bounds.Width > 100d);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);

            window.MouseUp(target, MouseButton.Left, RawInputModifiers.None);
            Pump(window);

            Assert.False(tableView.IsHandleDragging);
            Assert.False(tableView.DragGhost.IsVisible);
            Assert.False(tableView.InsertIndicator.IsVisible);
            Assert.Equal("C", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("D", CellParagraph(table, 0, 1).Content.Text);
            Assert.Equal("E", CellParagraph(table, 1, 0).Content.Text);
            Assert.Equal("F", CellParagraph(table, 1, 1).Content.Text);
            Assert.Equal("A", CellParagraph(table, 2, 0).Content.Text);
            Assert.Equal("B", CellParagraph(table, 2, 1).Content.Text);
            Assert.Equal("cell-1-0", table.CellAt(0, 0)!.Id);
            Assert.Equal("cell-0-0", table.CellAt(2, 0)!.Id);
            Assert.Equal(2, table.CellAt(2, 0)!.Row);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(2, table.SelectedRow);
            Assert.True(tableView.SelectionOutline.IsVisible);
            var outerScroll = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.Equal(0d, outerScroll.Offset.Y);
            Assert.True(surface.IsFocused);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("E", CellParagraph(table, 2, 0).Content.Text);
            Assert.Equal("cell-0-0", table.CellAt(0, 0)!.Id);

            editor.RedoCommand.Execute(null);
            Pump(window);
            Assert.Equal("C", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("A", CellParagraph(table, 2, 0).Content.Text);
            Assert.Equal(0d, outerScroll.Offset.Y);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void RowHandleDragBelowFoldPreservesOuterScrollFocusAndSelection()
    {
        const int leading = 24;
        var tableNode = BuildTable(3, 2, ["A", "B", "C", "D", "E", "F"]);
        var selectionPath = new NodePath(0);
        var (window, surface, editor, tableView, table) = ShowScrolledTable(
            tableNode,
            leading,
            selectionPath,
            selectionOffset: 2);
        try
        {
            InputTestSupport.FocusSurface(surface);
            Pump(window);
            var outer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var before = ScrollTableIntoView(window, surface, tableView);
            var selectionBefore = editor.Selection;
            Assert.Equal(selectionBefore, DocumentSelection.Collapsed(
                new DocumentPosition(selectionPath, 2)));

            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            HoverRowLeftEdge(window, tableView, 0);
            var start = HandleCenterWindow(tableView, window, row: true, 0);
            var tableBounds = tableView.TableBoundsInView;
            var row2Bounds = Assert.IsType<Rect>(panel.GetRowBounds(2));
            var target = ToWindow(
                tableView,
                new Point(
                    tableBounds.X + 100d,
                    tableBounds.Y + row2Bounds.Y + row2Bounds.Height * 0.8d),
                window);
            var mid = new Point((start.X + target.X) / 2d, (start.Y + target.Y) / 2d);

            window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            AssertOuterOffsetPreserved(outer, before, "press");
            Assert.Equal(selectionBefore, editor.Selection);

            window.MouseMove(mid, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.IsHandleDragging);
            AssertOuterOffsetPreserved(outer, before, "drag start");
            Assert.Equal(selectionBefore, editor.Selection);

            window.MouseMove(target, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.IsHandleDragging);
            Assert.Equal(2, tableView.DragTargetIndex);
            AssertOuterOffsetPreserved(outer, before, "drag move");
            Assert.Equal(selectionBefore, editor.Selection);

            window.MouseUp(target, MouseButton.Left, RawInputModifiers.None);
            Pump(window);

            Assert.False(tableView.IsHandleDragging);
            Assert.Equal("C", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("A", CellParagraph(table, 2, 0).Content.Text);
            Assert.Equal(2, table.SelectedRow);
            Assert.True(tableView.SelectionOutline.IsVisible);
            AssertOuterOffsetPreserved(outer, before, "drop");
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(surface.IsFocused);
            Assert.Same(surface, TopLevel.GetTopLevel(surface)!.FocusManager!.GetFocusedElement());

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("E", CellParagraph(table, 2, 0).Content.Text);
            AssertOuterOffsetPreserved(outer, before, "undo");
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ColumnHandleDragBelowFoldPreservesOuterScrollFocusAndSelection()
    {
        const int leading = 24;
        var tableNode = BuildTable(2, 3, ["A", "B", "C", "D", "E", "F"], widths: [200d, 300d, 150d]);
        var selectionPath = new NodePath(0);
        var (window, surface, editor, tableView, table) = ShowScrolledTable(
            tableNode,
            leading,
            selectionPath,
            selectionOffset: 1);
        try
        {
            InputTestSupport.FocusSurface(surface);
            Pump(window);
            var outer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var before = ScrollTableIntoView(window, surface, tableView);
            var selectionBefore = editor.Selection;

            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            HoverColumnTopEdge(window, tableView, 0);
            var start = HandleCenterWindow(tableView, window, row: false, 0);
            var tableBounds = tableView.TableBoundsInView;
            var col2Bounds = Assert.IsType<Rect>(panel.GetColumnBounds(2));
            var target = ToWindow(
                tableView,
                new Point(
                    tableBounds.X + col2Bounds.X + col2Bounds.Width * 0.85d,
                    tableBounds.Y + 12d),
                window);
            var mid = new Point((start.X + target.X) / 2d, (start.Y + target.Y) / 2d);

            window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            AssertOuterOffsetPreserved(outer, before, "press");
            Assert.Equal(selectionBefore, editor.Selection);

            window.MouseMove(mid, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.IsHandleDragging);
            AssertOuterOffsetPreserved(outer, before, "drag start");
            Assert.Equal(selectionBefore, editor.Selection);

            window.MouseMove(target, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.IsHandleDragging);
            AssertOuterOffsetPreserved(outer, before, "drag move");

            window.MouseUp(target, MouseButton.Left, RawInputModifiers.None);
            Pump(window);

            Assert.False(tableView.IsHandleDragging);
            Assert.Equal("B", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("C", CellParagraph(table, 0, 1).Content.Text);
            Assert.Equal("A", CellParagraph(table, 0, 2).Content.Text);
            Assert.Equal([300d, 150d, 200d], table.ColumnWidths.ToArray());
            Assert.Equal(2, table.SelectedColumn);
            AssertOuterOffsetPreserved(outer, before, "drop");
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(surface.IsFocused);
            Assert.Same(surface, TopLevel.GetTopLevel(surface)!.FocusManager!.GetFocusedElement());

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal([200d, 300d, 150d], table.ColumnWidths.ToArray());
            AssertOuterOffsetPreserved(outer, before, "undo");
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.True(surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CellSelectionFollowsMovedRowAndColumnWithoutPageJump()
    {
        const int leading = 24;
        const int tableIndex = leading;
        var tableNode = BuildTable(
            3,
            3,
            ["A", "B", "C", "D", "E", "F", "G", "H", "I"],
            widths: [180d, 220d, 200d]);
        var selectionPath = new NodePath(tableIndex, 1 * 3 + 1, 0);
        var (window, surface, editor, tableView, table) = ShowScrolledTable(
            tableNode,
            leading,
            selectionPath,
            selectionOffset: 1);
        try
        {
            InputTestSupport.FocusSurface(surface);
            Pump(window);
            var outer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var before = ScrollTableIntoView(window, surface, tableView);
            var selectionBefore = editor.Selection;
            Assert.Equal(
                selectionBefore,
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 1, 1).Path, 1)));

            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            HoverRowLeftEdge(window, tableView, 0);
            var rowStart = HandleCenterWindow(tableView, window, row: true, 0);
            var tableBounds = tableView.TableBoundsInView;
            var row2Bounds = Assert.IsType<Rect>(panel.GetRowBounds(2));
            var rowTarget = ToWindow(
                tableView,
                new Point(
                    tableBounds.X + 100d,
                    tableBounds.Y + row2Bounds.Y + row2Bounds.Height * 0.8d),
                window);
            var rowMid = new Point((rowStart.X + rowTarget.X) / 2d, (rowStart.Y + rowTarget.Y) / 2d);

            window.MouseDown(rowStart, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            window.MouseMove(rowMid, RawInputModifiers.LeftMouseButton);
            Pump(window);
            window.MouseMove(rowTarget, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.IsHandleDragging);
            window.MouseUp(rowTarget, MouseButton.Left, RawInputModifiers.None);
            Pump(window);

            Assert.False(tableView.IsHandleDragging);
            Assert.Equal("D", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("E", CellParagraph(table, 0, 1).Content.Text);
            Assert.Equal("A", CellParagraph(table, 2, 0).Content.Text);
            Assert.Equal(2, table.SelectedRow);
            AssertOuterOffsetPreserved(outer, before, "row drop");
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 0, 1).Path, 1)),
                editor.Selection);
            Assert.Equal("cell-1-1", table.CellAt(0, 1)!.Id);
            Assert.True(surface.IsFocused);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal(selectionBefore, editor.Selection);
            AssertOuterOffsetPreserved(outer, before, "row undo");

            HoverColumnTopEdge(window, tableView, 1);
            var columnStart = HandleCenterWindow(tableView, window, row: false, 1);
            var tableBoundsAfterUndo = tableView.TableBoundsInView;
            var col2Bounds = Assert.IsType<Rect>(panel.GetColumnBounds(2));
            var columnTarget = ToWindow(
                tableView,
                new Point(
                    tableBoundsAfterUndo.X + col2Bounds.X + col2Bounds.Width * 0.85d,
                    tableBoundsAfterUndo.Y + 12d),
                window);
            var columnMid = new Point(
                (columnStart.X + columnTarget.X) / 2d,
                (columnStart.Y + columnTarget.Y) / 2d);

            window.MouseDown(columnStart, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            window.MouseMove(columnMid, RawInputModifiers.LeftMouseButton);
            Pump(window);
            window.MouseMove(columnTarget, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.IsHandleDragging);
            window.MouseUp(columnTarget, MouseButton.Left, RawInputModifiers.None);
            Pump(window);

            Assert.False(tableView.IsHandleDragging);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("C", CellParagraph(table, 0, 1).Content.Text);
            Assert.Equal("B", CellParagraph(table, 0, 2).Content.Text);
            Assert.Equal(2, table.SelectedColumn);
            AssertOuterOffsetPreserved(outer, before, "column drop");
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 1, 2).Path, 1)),
                editor.Selection);
            Assert.Equal("cell-1-1", table.CellAt(1, 2)!.Id);
            Assert.True(surface.IsFocused);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal(selectionBefore, editor.Selection);
            AssertOuterOffsetPreserved(outer, before, "column undo");
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ColumnHandleDragReordersContentWidthsCancelsOnEscapeAndRejectsLockedDrag()
    {
        var tableNode = BuildTable(2, 3, ["A", "B", "C", "D", "E", "F"], widths: [200d, 300d, 150d]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 0);
        try
        {
            var originalDocument = editor.State.Document;
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            HoverColumnTopEdge(window, tableView, 0);
            var start = HandleCenterWindow(tableView, window, row: false, 0);
            var tableBounds = tableView.TableBoundsInView;
            var col2Bounds = Assert.IsType<Rect>(panel.GetColumnBounds(2));
            var targetView = new Point(
                tableBounds.X + col2Bounds.X + col2Bounds.Width * 0.85d,
                tableBounds.Y + 12d);
            var target = ToWindow(tableView, targetView, window);
            var mid = new Point((start.X + target.X) / 2d, (start.Y + target.Y) / 2d);

            window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(0, table.SelectedColumn);
            window.MouseMove(mid, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.IsHandleDragging);
            window.MouseMove(target, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.InsertIndicator.IsVisible);
            Assert.Contains("column-insert", tableView.InsertIndicator.Classes);
            Assert.Equal(2d, tableView.InsertIndicator.Bounds.Width, precision: 1);
            Assert.True(tableView.InsertIndicator.Bounds.Height > 50d);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);

            window.MouseUp(target, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Assert.False(tableView.IsHandleDragging);
            Assert.Equal("B", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal("C", CellParagraph(table, 0, 1).Content.Text);
            Assert.Equal("A", CellParagraph(table, 0, 2).Content.Text);
            Assert.Equal([300d, 150d, 200d], table.ColumnWidths.ToArray());
            Assert.Equal("cell-0-1", table.CellAt(0, 0)!.Id);
            Assert.Equal("cell-0-0", table.CellAt(0, 2)!.Id);
            Assert.Equal(2, table.CellAt(0, 2)!.Column);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(2, table.SelectedColumn);
            var outerScroll = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.Equal(0d, outerScroll.Offset.Y);
            Assert.True(surface.IsFocused);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal([200d, 300d, 150d], table.ColumnWidths.ToArray());

            // Escape cancels an active drag without mutating the document.
            HoverColumnTopEdge(window, tableView, 0);
            var cancelStart = HandleCenterWindow(tableView, window, row: false, 0);
            var cancelTarget = ToWindow(tableView, new Point(tableBounds.X + 520d, tableBounds.Y + 12d), window);
            window.MouseDown(cancelStart, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            window.MouseMove(cancelTarget, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(tableView.IsHandleDragging);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(tableView.IsHandleDragging);
            Assert.False(tableView.InsertIndicator.IsVisible);
            Assert.Null(table.SelectedColumn);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal(0d, outerScroll.Offset.Y);
            Assert.True(surface.IsFocused);
            window.MouseUp(cancelTarget, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(0, editor.State.History.UndoCount);

            // Non-editable table rejects drag reorder while still allowing selection.
            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            Pump(window);
            var historyBeforeLocked = editor.State.History.UndoCount;
            var beforeLocked = editor.State.Document;
            HoverRowLeftEdge(window, tableView, 1);
            var lockedStart = HandleCenterWindow(tableView, window, row: true, 1);
            var lockedTarget = ToWindow(tableView, new Point(tableBounds.X + 100d, tableBounds.Y + 80d), window);
            window.MouseDown(lockedStart, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(1, table.SelectedRow);
            window.MouseMove(lockedTarget, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.False(tableView.IsHandleDragging);
            window.MouseUp(lockedTarget, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Assert.False(tableView.IsActionMenuOpen);
            Assert.Same(beforeLocked, editor.State.Document);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SelectionClearsOnOutsideClickEscapeAndStructureChanges()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "intro"),
            tableNode);
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 800);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var table = Assert.IsType<TableBlockViewModel>(editor.Blocks[1]);
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(table));
            var introLine = Assert.IsType<RichTextLine>(surface.FindLine(Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[0])));
            var introPoint = LinePointInWindow(introLine, window, 0.3d);

            OpenRowMenu(window, tableView, 1);
            Assert.True(tableView.IsActionMenuOpen);
            Assert.Equal(1, table.SelectedRow);
            InputTestSupport.Click(window, introPoint);
            Pump(window);
            Assert.False(tableView.IsActionMenuOpen);
            Assert.Null(table.SelectedRow);
            Assert.False(tableView.SelectionOutline.IsVisible);

            OpenColumnMenu(window, tableView, 0);
            Assert.True(tableView.IsActionMenuOpen);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(tableView.IsActionMenuOpen);
            Assert.Null(table.SelectedColumn);
            Assert.False(tableView.SelectionOutline.IsVisible);

            // VM selection clears when structure shrinks past the selected index and geometry follows.
            Assert.True(table.SelectRow(1));
            Pump(window);
            Assert.Equal(1, table.SelectedRow);
            Assert.True(tableView.SelectionOutline.IsVisible);
            Assert.True(editor.DeleteTableRow(table.Path, 1));
            Pump(window);
            Assert.Equal(1, table.Rows);
            Assert.Equal(1, tableView.RowHandleCount);
            Assert.Null(table.SelectedRow);
            Assert.False(tableView.SelectionOutline.IsVisible);

            // Leaving the table clears a directly selected row.
            Assert.True(table.SelectRow(0));
            Pump(window);
            Assert.True(tableView.SelectionOutline.IsVisible);
            window.MouseMove(introPoint, RawInputModifiers.None);
            Pump(window);
            Assert.Null(table.SelectedRow);
            Assert.False(tableView.SelectionOutline.IsVisible);

            // Externally removing the selected row clears stale selection and handles.
            var before = editor.State.Document;
            Assert.True(table.SelectColumn(1));
            Pump(window);
            Assert.True(editor.DeleteTableColumn(table.Path, 1));
            Pump(window);
            Assert.Equal(1, table.Columns);
            Assert.Equal(1, tableView.ColumnHandleCount);
            Assert.Null(table.SelectedColumn);
            Assert.NotSame(before, editor.State.Document);
            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(2, table.Columns);
            Assert.Equal(2, tableView.ColumnHandleCount);
            Assert.Null(table.SelectedColumn);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ContentEditableLocksAllowSelectionMenuButDisableMutationsAndDrag()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 0);
        try
        {
            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            Pump(window);
            var historyAfterLock = editor.State.History.UndoCount;
            var before = editor.State.Document;
            var selectionBefore = editor.Selection;

            HoverRowLeftEdge(window, tableView, 0);
            var handle = tableView.GetRowHandle(0)!;
            Assert.True(handle.IsVisible);
            Assert.True(handle.IsEnabled);
            InputTestSupport.Click(window, HandleCenterWindow(tableView, window, row: true, 0));
            Pump(window);

            Assert.True(tableView.IsActionMenuOpen);
            Assert.Equal(0, table.SelectedRow);
            Assert.True(tableView.SelectionOutline.IsVisible);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.All(
                MenuRowNames(tableView).Where(name => name != "No results"),
                name =>
                {
                    var row = Assert.IsAssignableFrom<Button>(MenuRow(tableView, name));
                    Assert.False(row.IsEnabled, $"Menu row '{name}' should be disabled for a locked table.");
                });
            ClickMenuRowIfEnabled(tableView, "Duplicatedoesnotexist");
            ClickMenuRowIfEnabled(tableView, "Delete");
            ClickMenuRowIfEnabled(tableView, "Clear contents");
            Assert.Same(before, editor.State.Document);
            Assert.Equal(historyAfterLock, editor.State.History.UndoCount);

            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(tableView.IsActionMenuOpen);
            Assert.Null(table.SelectedRow);

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), true));
            Pump(window);
            OpenRowMenu(window, tableView, 0);
            Assert.True(tableView.IsActionMenuOpen);
            Assert.True(Assert.IsAssignableFrom<Button>(MenuRow(tableView, "Insert below")).IsEnabled);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);

            var beforeReadOnly = editor.State.Document;
            editor.IsEditable = false;
            Pump(window);
            Assert.False(tableView.FitToWidthButton.IsEnabled);
            OpenColumnMenu(window, tableView, 0);
            Assert.True(tableView.IsActionMenuOpen);
            Assert.False(Assert.IsAssignableFrom<Button>(MenuRow(tableView, "Insert right")).IsEnabled);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.Same(beforeReadOnly, editor.State.Document);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static void ClickMenuRowIfEnabled(TableBlockView tableView, string label)
    {
        var row = tableView.ActionMenuView.RowsPanel.Children
            .OfType<Button>()
            .FirstOrDefault(button => AutomationProperties.GetName(button) == label);
        if (row is { IsEnabled: true })
        {
            row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }

    [AvaloniaFact]
    public void SplitterResizesSingleColumnGrowsTableClampsAndResets()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var first = CellView(tableView, 0, 0);
            var second = CellView(tableView, 0, 1);
            var initialFirst = panel.EffectiveWidths[0];
            var initialSecond = panel.EffectiveWidths[1];
            Assert.Equal(350.5d, initialFirst, precision: 2);
            Assert.Equal(350.5d, initialSecond, precision: 2);
            Assert.InRange(first.Bounds.Width, initialFirst - 1d, initialFirst + 1d);
            Assert.InRange(second.Bounds.Width, initialSecond - 1d, initialSecond + 1d);
            Assert.Equal([220d, 220d], table.ColumnWidths.ToArray());
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
            Assert.Equal(panel.LayoutWidth, panel.ViewportWidth, precision: 1);
            var initialFrameWidth = tableView.Frame.Bounds.Width;
            Assert.Equal(704d, initialFrameWidth, precision: 1);
            var scroll = tableView.ScrollViewer;
            var originalSelection = editor.Selection;

            var splitter = SplitterWindowPoint(panel, window);
            window.MouseMove(splitter, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(0, panel.HoveredSplitterIndex);
            Assert.Same(EditorCursors.ResizeHorizontal, panel.Cursor);
            window.MouseMove(LinePointInWindow(CellLine(surface, table, 0, 0), window, 0.4d), RawInputModifiers.None);
            Pump(window);
            Assert.Null(panel.HoveredSplitterIndex);
            Assert.NotSame(EditorCursors.ResizeHorizontal, panel.Cursor);

            window.MouseDown(splitter, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Assert.True(panel.IsDragging);
            var moved = new Point(splitter.X + 60d, splitter.Y);
            window.MouseMove(moved, RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.InRange(first.Bounds.Width, 410.5d - 1d, 410.5d + 1d);
            Assert.InRange(second.Bounds.Width, 350.5d - 1d, 350.5d + 1d);
            Assert.Equal(762d, panel.LayoutWidth, precision: 1);
            Assert.Equal(initialFrameWidth, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal(panel.LayoutWidth, tableView.TableBoundsInView.Width, precision: 1);
            Assert.Equal(410.5d, Assert.IsType<Rect>(panel.GetColumnBounds(0)).Width, precision: 2);
            Assert.Equal(350.5d, Assert.IsType<Rect>(panel.GetColumnBounds(1)).Width, precision: 2);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width + 50d);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(originalSelection, editor.Selection);

            window.MouseUp(moved, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Assert.False(panel.IsDragging);
            Assert.Equal(initialFirst + 60d, table.ColumnWidths[0], precision: 2);
            Assert.Equal(initialSecond, table.ColumnWidths[1], precision: 2);
            Assert.True(table.Node.Attributes.ContainsKey(AttributeKeys.ColumnWidths));
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(originalSelection, editor.Selection);
            Assert.Equal(762d, panel.LayoutWidth, precision: 1);
            Assert.Equal(panel.LayoutWidth, tableView.TableBoundsInView.Width, precision: 1);
            Assert.Equal(initialFrameWidth, tableView.Frame.Bounds.Width, precision: 1);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width + 50d);
            scroll.Offset = new Vector(60d, 0d);
            Pump(window);
            Assert.Equal(60d, scroll.Offset.X, precision: 1);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal([220d, 220d], table.ColumnWidths.ToArray());
            Assert.InRange(first.Bounds.Width, initialFirst - 1d, initialFirst + 1d);
            Assert.InRange(second.Bounds.Width, initialSecond - 1d, initialSecond + 1d);
            Assert.Equal(initialFrameWidth, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
            Assert.Equal(0d, scroll.Offset.X);
            editor.RedoCommand.Execute(null);
            Pump(window);
            Assert.Equal(
                new[] { Math.Round(initialFirst + 60d, 1), Math.Round(initialSecond, 1) },
                table.ColumnWidths.Select(width => Math.Round(width, 1)).ToArray());
            Assert.Equal(762d, panel.LayoutWidth, precision: 1);

            // Minimum clamp on single-column drag; the preview fills the still-larger
            // viewport and the raw candidate widths are committed as pixels.
            var splitterAfter = SplitterWindowPoint(panel, window);
            window.MouseDown(splitterAfter, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            var clamped = new Point(0d, splitterAfter.Y);
            window.MouseMove(clamped, RawInputModifiers.LeftMouseButton);
            Pump(window);
            var clampedFirst = panel.EffectiveWidths[0];
            var clampedSecond = panel.EffectiveWidths[1];
            Assert.InRange(clampedFirst, 120d, 200d);
            Assert.InRange(clampedSecond, 510d, 590d);
            Assert.Equal(701d, clampedFirst + clampedSecond, precision: 0);
            Assert.InRange(first.Bounds.Width, clampedFirst - 1d, clampedFirst + 1d);
            Assert.InRange(second.Bounds.Width, clampedSecond - 1d, clampedSecond + 1d);
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
            Assert.Equal(panel.LayoutWidth, panel.ViewportWidth, precision: 1);
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1d);
            window.MouseUp(clamped, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(120d, table.ColumnWidths[0], precision: 2);
            Assert.Equal(initialSecond, table.ColumnWidths[1], precision: 2);
            Assert.Equal(2, editor.State.History.UndoCount);
            Assert.Equal(clampedFirst, panel.EffectiveWidths[0], precision: 1);
            Assert.Equal(clampedSecond, panel.EffectiveWidths[1], precision: 1);
            Assert.InRange(first.Bounds.Width, clampedFirst - 1d, clampedFirst + 1d);
            Assert.InRange(second.Bounds.Width, clampedSecond - 1d, clampedSecond + 1d);
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);

            // Escape cancels an in-flight overflow drag without mutating the document.
            var splitterForCancel = SplitterWindowPoint(panel, window);
            window.MouseDown(splitterForCancel, MouseButton.Left, RawInputModifiers.None);
            Pump(window);
            window.MouseMove(new Point(splitterForCancel.X + 30d, splitterForCancel.Y), RawInputModifiers.LeftMouseButton);
            Pump(window);
            Assert.True(panel.IsDragging);
            Assert.True(panel.LayoutWidth > panel.ViewportWidth + 20d);
            InputTestSupport.FocusSurface(surface);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(panel.IsDragging);
            Assert.Equal(120d, table.ColumnWidths[0], precision: 2);
            Assert.Equal(initialSecond, table.ColumnWidths[1], precision: 2);
            Assert.Equal(2, editor.State.History.UndoCount);
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
            window.MouseUp(new Point(splitterForCancel.X + 30d, splitterForCancel.Y), MouseButton.Left, RawInputModifiers.None);

            // Double-click resets stored widths back to equal default 220 DIP columns.
            var resetPoint = SplitterWindowPoint(panel, window);
            InputTestSupport.Click(window, resetPoint);
            Pump(window);
            InputTestSupport.Click(window, resetPoint);
            Pump(window);
            Assert.Equal([220d, 220d], table.ColumnWidths.ToArray());
            Assert.False(table.Node.Attributes.ContainsKey(AttributeKeys.ColumnWidths));
            Assert.Equal(3, editor.State.History.UndoCount);
            Assert.InRange(first.Bounds.Width, 350.5d - 1d, 350.5d + 1d);
            Assert.InRange(second.Bounds.Width, 350.5d - 1d, 350.5d + 1d);
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MobileTouchShowsHandlesToolbarDotBottomSheetAndFitToWidth()
    {
        var tableNode = BuildTable(2, 3, ["A", "B", "C", "D", "E", "F"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 390, height: 844);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            Assert.True(tableView.IsMobileLayout);
            Assert.Contains("table-mobile", tableView.Classes);
            Assert.Equal(new Thickness(26, 46, 6, 12), tableView.Frame.Margin);
            Assert.Equal(322d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal(tableView.Bounds.Width - 32d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.True(tableView.HasActiveCell);
            Assert.Equal((0, 0), (tableView.ActiveCellRow, tableView.ActiveCellColumn));

            var rowHandle = tableView.GetRowHandle(0)!;
            var columnHandle = tableView.GetColumnHandle(0)!;
            Assert.True(rowHandle.IsVisible);
            Assert.True(columnHandle.IsVisible);
            Assert.False(tableView.GetColumnHandle(1)!.IsVisible);
            Assert.InRange(rowHandle.Bounds.Width, 32d, 40d);
            Assert.InRange(rowHandle.Bounds.Height, 32d, 40d);
            Assert.InRange(columnHandle.Bounds.Width, 32d, 40d);
            Assert.InRange(columnHandle.Bounds.Height, 32d, 40d);
            Assert.Contains("active-cell-handle", rowHandle.Classes);
            Assert.Contains("active-cell-handle", columnHandle.Classes);
            Assert.Equal(Color.Parse("#FF2383E2"), BrushColor(tableView.SelectionDot.Background));
            Assert.True(tableView.SelectionDot.IsVisible);
            var activeCellColumn = Assert.IsType<Rect>(panel.GetColumnBounds(0));
            var activeCellRow = Assert.IsType<Rect>(panel.GetRowBounds(0));
            var panelOrigin = panel.TranslatePoint(default, tableView);
            Assert.NotNull(panelOrigin);
            Assert.Equal(
                panelOrigin!.Value.X + activeCellColumn.Right - 5d,
                Canvas.GetLeft(tableView.SelectionDot),
                precision: 1);
            Assert.Equal(
                panelOrigin.Value.Y + activeCellRow.Bottom - 5d,
                Canvas.GetTop(tableView.SelectionDot),
                precision: 1);
            Assert.True(tableView.MobileToolbar.IsVisible);
            Assert.Equal("Fit to width", AutomationProperties.GetName(tableView.FitToWidthButton));
            Assert.Equal("Table options", AutomationProperties.GetName(tableView.MoreButton));
            Assert.Equal("move-horizontal", Assert.Single(
                tableView.FitToWidthButton.GetVisualDescendants().OfType<Icon>()).ResolvedLucideIconName);
            Assert.True(tableView.FitToWidthButton.IsEnabled);
            var toolbarLeft = Canvas.GetLeft(tableView.MobileToolbar);
            Assert.True(toolbarLeft + tableView.MobileToolbar.Bounds.Width <= tableView.Bounds.Width + 0.5d);
            Assert.InRange(Canvas.GetTop(tableView.MobileToolbar), 0d, tableView.TableBoundsInView.Top);

            // Three default columns overflow a phone content column and pan via touch.
            var scroll = tableView.ScrollViewer;
            Assert.Equal([220d, 220d, 220d], table.ColumnWidths.ToArray());
            Assert.Equal(662d, panel.LayoutWidth, precision: 1);
            Assert.Equal(320d, panel.ViewportWidth, precision: 1);
            Assert.Equal(320d, scroll.Viewport.Width, precision: 1);
            Assert.Equal(322d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width + 200d);
            Assert.Equal(ScrollBarVisibility.Auto, scroll.HorizontalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Disabled, scroll.VerticalScrollBarVisibility);
            Assert.Equal([220d, 220d, 220d], panel.EffectiveWidths.ToArray());
            var lineB = CellLine(surface, table, 0, 1);
            var tapPoint = LinePointInWindow(lineB, window, 0.25d);
            TouchTap(window, tapPoint);
            Assert.Equal(CellParagraph(table, 0, 1).Path, editor.Selection!.Start.Path);
            Assert.Equal(1, tableView.ActiveCellColumn);
            Assert.True(tableView.GetColumnHandle(1)!.IsVisible);
            Assert.False(tableView.GetColumnHandle(0)!.IsVisible);
            Assert.True(tableView.GetRowHandle(0)!.IsVisible);
            var newActiveColumn = Assert.IsType<Rect>(panel.GetColumnBounds(1));
            var newActiveRow = Assert.IsType<Rect>(panel.GetRowBounds(0));
            panelOrigin = panel.TranslatePoint(default, tableView);
            Assert.NotNull(panelOrigin);
            Assert.Equal(
                panelOrigin!.Value.X + newActiveColumn.Right - 5d,
                Canvas.GetLeft(tableView.SelectionDot),
                precision: 1);
            Assert.Equal(
                panelOrigin.Value.Y + newActiveRow.Bottom - 5d,
                Canvas.GetTop(tableView.SelectionDot),
                precision: 1);

            var panStart = LinePointInWindow(CellLine(surface, table, 0, 1), window, 0.12d);
            using (var touch = window.TouchBegin(panStart, RawInputModifiers.None))
            {
                for (var i = 1; i <= 4; i++)
                {
                    window.TouchMove(
                        touch,
                        new Point(panStart.X - i * 25d, panStart.Y),
                        RawInputModifiers.None);
                }

                window.TouchEnd(touch, new Point(panStart.X - 100d, panStart.Y), RawInputModifiers.None);
                Pump(window);
            }

            Assert.True(scroll.Offset.X > 20d, $"Expected phone horizontal pan, got {scroll.Offset.X}.");
            Assert.True(tableView.MobileToolbar.IsVisible);

            // Fit to width shrinks stored widths toward the available content width.
            scroll.Offset = new Vector(0d, 0d);
            Pump(window);
            var extentBefore = scroll.Extent.Width;
            TouchTap(window, ControlCenterInWindow(tableView.FitToWidthButton, window));
            Assert.Equal([120d, 120d, 120d], table.ColumnWidths.ToArray());
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(scroll.Extent.Width < extentBefore - 200d);
            Assert.True(surface.IsFocused);
            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal([220d, 220d, 220d], table.ColumnWidths.ToArray());
            Assert.Equal(extentBefore, scroll.Extent.Width, 1);

            // Tapping a column grip opens the bottom action sheet for that column.
            var selectionBefore = editor.Selection;
            var columnTap = HandleCenterWindow(tableView, window, row: false, 1);
            TouchTap(window, columnTap);
            Assert.False(tableView.IsActionMenuOpen);
            Assert.True(tableView.IsActionSheetOpen);
            Assert.Equal(TableActionTarget.Column, tableView.ActionSheetTarget);
            Assert.Equal(1, table.SelectedColumn);
            Assert.True(tableView.SelectionOutline.IsVisible);
            Assert.Equal(selectionBefore, editor.Selection);
            var sheet = tableView.ActionSheetView;
            Assert.Equal("Actions", sheet.Title);
            Assert.True(sheet.Backdrop.IsVisible);
            Assert.Equal(new CornerRadius(16, 16, 0, 0), sheet.Sheet.CornerRadius);
            Assert.Equal("Actions", AutomationProperties.GetName(sheet.Sheet));
            Assert.Empty(sheet.GetVisualDescendants().OfType<TextBox>());
            Assert.Equal(
                ["Header column", "Insert left", "Insert right", "Duplicate", "Clear contents", "Delete"],
                sheet.RowsPanel.Children.OfType<Control>()
                    .Where(control => control is Button)
                    .Select(control => AutomationProperties.GetName(control))
                    .ToList());
            var deleteRow = Assert.IsAssignableFrom<Button>(Assert.Single(
                sheet.RowsPanel.Children.OfType<Control>(),
                control => AutomationProperties.GetName(control) == "Delete"));
            Assert.Contains("destructive", deleteRow.Classes);
            Assert.True(deleteRow.Bounds.Height >= 51d);
            Assert.Equal(
                Color.Parse("#FFD44C47"),
                BrushColor(Assert.Single(
                    deleteRow.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.Classes.Contains("table-sheet-row-label")).Foreground));

            ClickSheetRow(window, tableView, "Insert right");
            Assert.False(tableView.IsActionSheetOpen);
            Assert.Equal(4, table.Columns);
            Assert.Equal([220d, 220d, 220d, 220d], table.ColumnWidths.ToArray());
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Null(table.SelectedColumn);
            Assert.False(tableView.SelectionOutline.IsVisible);
            Assert.True(surface.IsFocused);
            editor.UndoCommand.Execute(null);
            Pump(window);

            // Row grip opens the row action sheet and inserts above the first row.
            TouchTap(window, HandleCenterWindow(tableView, window, row: true, 0));
            Assert.True(tableView.IsActionSheetOpen);
            Assert.Equal(TableActionTarget.Row, tableView.ActionSheetTarget);
            Assert.Equal("Actions", tableView.ActionSheetView.Title);
            Assert.Equal(
                ["Header row", "Insert above", "Insert below", "Duplicate", "Clear contents", "Delete"],
                tableView.ActionSheetView.RowControls
                    .Where(control => control is Button)
                    .Select(control => AutomationProperties.GetName(control))
                    .ToList());
            ClickSheetRow(window, tableView, "Insert above");
            Assert.Equal(3, table.Rows);
            Assert.Equal("A", CellParagraph(table, 1, 0).Content.Text);
            Assert.Equal(1, editor.State.History.UndoCount);
            editor.UndoCommand.Execute(null);
            Pump(window);

            // More opens table actions with header switches and table duplicate/delete.
            TouchTap(window, ControlCenterInWindow(tableView.MoreButton, window));
            Assert.True(tableView.IsActionSheetOpen);
            Assert.Equal(TableActionTarget.Table, tableView.ActionSheetTarget);
            Assert.Equal("Table actions", tableView.ActionSheetView.Title);
            Assert.Equal(
                ["Header row", "Header column", "Duplicate table", "Delete table"],
                tableView.ActionSheetView.RowControls
                    .Select(control => AutomationProperties.GetName(control))
                    .ToList());
            var headerToggle = SheetToggle(tableView, "Header row");
            Assert.False(headerToggle.IsChecked ?? false);
            headerToggle.IsChecked = true;
            Pump(window);
            Assert.True(table.HeaderRow);
            Assert.True(tableView.IsActionSheetOpen);
            Assert.True(SheetToggle(tableView, "Header row").IsChecked ?? false);
            Assert.Equal(
                Color.Parse("#FF2383E2"),
                BrushColor(Assert.Single(
                    SheetToggle(tableView, "Header row").GetVisualDescendants().OfType<Border>(),
                    border => border.Classes.Contains("table-switch-track")).Background));
            ClickSheetRow(window, tableView, "Duplicate table");
            Assert.Equal(2, editor.Blocks.Count);
            Assert.False(tableView.IsActionSheetOpen);
            Assert.True(surface.IsFocused);
            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Single(editor.Blocks);

            TouchTap(window, ControlCenterInWindow(tableView.MoreButton, window));
            ClickSheetRow(window, tableView, "Delete table");
            Assert.False(tableView.IsActionSheetOpen);
            var fallback = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(string.Empty, fallback.Content.Text);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MobileTwoColumnFitToWidthFitsViewportAndBackdropDismissesSheet()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 390, height: 844);
        try
        {
            var scroll = tableView.ScrollViewer;
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            Assert.Equal([220d, 220d], table.ColumnWidths.ToArray());
            Assert.Equal(441d, panel.LayoutWidth, precision: 1);
            Assert.Equal(320d, panel.ViewportWidth, precision: 1);
            Assert.Equal(322d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width + 100d);
            TouchTap(window, ControlCenterInWindow(tableView.FitToWidthButton, window));
            Assert.Equal(2, table.ColumnWidths.Count);
            Assert.All(table.ColumnWidths, width => Assert.True(width >= 120d));
            Assert.Equal(159.5d, table.ColumnWidths[0], precision: 2);
            Assert.Equal(159.5d, table.ColumnWidths[1], precision: 2);
            Assert.Equal(320d, panel.LayoutWidth, precision: 1);
            Assert.Equal(panel.LayoutWidth, panel.ViewportWidth, precision: 1);
            Assert.InRange(CellView(tableView, 0, 0).Bounds.Width, 158.5d, 160.5d);
            Assert.InRange(CellView(tableView, 0, 1).Bounds.Width, 158.5d, 160.5d);
            Assert.Equal(322d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 2d);
            Assert.Equal(0d, scroll.Offset.X);
            Assert.Equal(1, editor.State.History.UndoCount);
            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal([220d, 220d], table.ColumnWidths.ToArray());
            Assert.Equal(441d, panel.LayoutWidth, precision: 1);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width + 100d);

            TouchTap(window, HandleCenterWindow(tableView, window, row: true, 0));
            Assert.True(tableView.IsActionSheetOpen);
            var backdropPoint = ToWindow(
                tableView.ActionSheetView.Backdrop,
                new Point(10d, 10d),
                window);
            TouchTap(window, backdropPoint);
            Assert.False(tableView.IsActionSheetOpen);
            Assert.Null(table.SelectedRow);
            Assert.True(surface.IsFocused);
            Assert.Equal(0, editor.State.History.UndoCount);

            TouchTap(window, HandleCenterWindow(tableView, window, row: true, 0));
            Assert.True(tableView.IsActionSheetOpen);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(tableView.IsActionSheetOpen);
            Assert.Null(table.SelectedRow);
            Assert.True(surface.IsFocused);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ResizedWideTableOverflowsHorizontallyAndScrollsWithoutVerticalOverflow()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"], widths: [200d, 300d]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 0);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var scroll = tableView.ScrollViewer;
            Assert.Equal([200d, 300d], table.ColumnWidths.ToArray());
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
            Assert.Equal(280.4d, panel.EffectiveWidths[0], precision: 1);
            Assert.Equal(420.6d, panel.EffectiveWidths[1], precision: 1);
            Assert.InRange(CellView(tableView, 0, 0).Bounds.Width, 279.4d, 281.4d);
            Assert.InRange(CellView(tableView, 0, 1).Bounds.Width, 419.6d, 421.6d);
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1d);

            Assert.True(editor.ResizeTableColumns(table.Path, [600d, 700d]));
            Pump(window);
            Assert.Equal([600d, 700d], table.ColumnWidths.ToArray());
            Assert.Equal([600d, 700d], panel.EffectiveWidths.ToArray());
            Assert.Equal(1301d, panel.LayoutWidth, precision: 1);
            Assert.Equal(702d, panel.ViewportWidth, precision: 1);
            Assert.Equal(704d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal(600d, CellView(tableView, 0, 0).Bounds.Width, precision: 1);
            Assert.Equal(700d, CellView(tableView, 0, 1).Bounds.Width, precision: 1);
            Assert.Equal(ScrollBarVisibility.Auto, scroll.HorizontalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Disabled, scroll.VerticalScrollBarVisibility);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width + 500d);
            Assert.Equal(0d, scroll.Offset.X);
            var maxOffsetX = scroll.Extent.Width - scroll.Viewport.Width;
            Assert.True(maxOffsetX > 590d, $"max offset {maxOffsetX}");
            scroll.Offset = new Vector(maxOffsetX, 0d);
            Pump(window);
            Assert.Equal(maxOffsetX, scroll.Offset.X, precision: 1);
            Assert.Equal(0d, scroll.Offset.Y);
            scroll.Offset = new Vector(240d, 120d);
            Pump(window);
            Assert.Equal(240d, scroll.Offset.X, precision: 1);
            Assert.Equal(0d, scroll.Offset.Y);
            Assert.True(table.Node.Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MobileTableFillsStretchedColumnsAndRecomputesInFullWidthWithoutMutatingStoredWidths()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"], widths: [120d, 120d]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 390, height: 844);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var scroll = tableView.ScrollViewer;
            Assert.True(tableView.IsMobileLayout);
            Assert.Equal([120d, 120d], table.ColumnWidths.ToArray());
            Assert.Equal(320d, panel.ViewportWidth, precision: 1);
            Assert.Equal(320d, panel.LayoutWidth, precision: 1);
            Assert.Equal(159.5d, panel.EffectiveWidths[0], precision: 1);
            Assert.Equal(159.5d, panel.EffectiveWidths[1], precision: 1);
            Assert.InRange(CellView(tableView, 0, 0).Bounds.Width, 158.5d, 160.5d);
            Assert.InRange(CellView(tableView, 0, 1).Bounds.Width, 158.5d, 160.5d);
            Assert.Equal(322d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1d);
            Assert.Equal(0d, scroll.Offset.X);
            Assert.True(TableColumnSizing.TryGetStoredWidths(table.Node.Attributes, 2, out var storedBefore));
            Assert.Equal([120d, 120d], storedBefore);

            var columnBounds = Assert.IsType<Rect>(panel.GetColumnBounds(0));
            var rowBounds = Assert.IsType<Rect>(panel.GetRowBounds(0));
            var origin = panel.TranslatePoint(default, tableView);
            Assert.NotNull(origin);
            Assert.Equal(origin!.Value.X + columnBounds.Right - 5d, Canvas.GetLeft(tableView.SelectionDot), precision: 1);
            Assert.Equal(origin.Value.Y + rowBounds.Bottom - 5d, Canvas.GetTop(tableView.SelectionDot), precision: 1);

            Assert.True(editor.SetFullWidth(true));
            Pump(window);
            Assert.Equal([120d, 120d], table.ColumnWidths.ToArray());
            Assert.Equal(272d, panel.ViewportWidth, precision: 1);
            Assert.Equal(272d, panel.LayoutWidth, precision: 1);
            Assert.Equal(135.5d, panel.EffectiveWidths[0], precision: 1);
            Assert.Equal(135.5d, panel.EffectiveWidths[1], precision: 1);
            Assert.InRange(CellView(tableView, 0, 0).Bounds.Width, 134.5d, 136.5d);
            Assert.InRange(CellView(tableView, 0, 1).Bounds.Width, 134.5d, 136.5d);
            Assert.Equal(274d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1d);
            Assert.True(TableColumnSizing.TryGetStoredWidths(table.Node.Attributes, 2, out var storedAfter));
            Assert.Equal([120d, 120d], storedAfter);
            var stretchedColumn = Assert.IsType<Rect>(panel.GetColumnBounds(0));
            Assert.Equal(panel.LayoutWidth, tableView.TableBoundsInView.Width, precision: 1);
            origin = panel.TranslatePoint(default, tableView);
            Assert.NotNull(origin);
            Assert.Equal(origin!.Value.X + stretchedColumn.Right - 5d, Canvas.GetLeft(tableView.SelectionDot), precision: 1);
            Assert.True(tableView.MobileToolbar.IsVisible);
            Assert.True(
                Canvas.GetLeft(tableView.MobileToolbar) + tableView.MobileToolbar.Bounds.Width
                <= tableView.Bounds.Width + 0.5d);

            Assert.True(editor.SetFullWidth(false));
            Pump(window);
            Assert.Equal([120d, 120d], table.ColumnWidths.ToArray());
            Assert.Equal(320d, panel.ViewportWidth, precision: 1);
            Assert.Equal(320d, panel.LayoutWidth, precision: 1);
            Assert.Equal(322d, tableView.Frame.Bounds.Width, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static readonly IDisposable _ = Noop();

    private static IDisposable Noop() => new EmptyDisposable();

    private sealed class EmptyDisposable : IDisposable
    {
        public void Dispose()
        {
        }
    }

    [AvaloniaFact]
    public void ActionMenuAnchorsNearHandleAndClampsInsideViewportEdges()
    {
        var tableNode = BuildTable(4, 2, ["A", "B", "C", "D", "E", "F", "G", "H"], widths: [250d, 250d]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 640, height: 320);
        try
        {
            Assert.False(tableView.IsMobileLayout);
            OpenColumnMenu(window, tableView, 1);
            Assert.True(tableView.IsActionMenuOpen);
            var menu = tableView.ActionMenuView;
            var menuOrigin = menu.TranslatePoint(default, window);
            Assert.NotNull(menuOrigin);
            var windowBounds = new Rect(window.ClientSize);
            Assert.InRange(menuOrigin!.Value.X, 0d, windowBounds.Width - menu.Bounds.Width + 0.5d);
            Assert.InRange(menuOrigin.Value.Y, 0d, windowBounds.Height - menu.Bounds.Height + 0.5d);
            Assert.True(menuOrigin.Value.X + menu.Bounds.Width <= windowBounds.Width + 0.5d);
            Assert.True(menuOrigin.Value.Y + menu.Bounds.Height <= windowBounds.Height + 0.5d);
            var columnHandle = tableView.GetColumnHandle(1)!;
            var handleOrigin = columnHandle.TranslatePoint(default, window);
            Assert.NotNull(handleOrigin);
            Assert.True(
                menuOrigin.Value.X <= handleOrigin!.Value.X + columnHandle.Bounds.Width,
                $"menu left {menuOrigin.Value.X} should overlap handle at {handleOrigin.Value.X}");
            Assert.True(
                menuOrigin.Value.X + menu.Bounds.Width >= handleOrigin.Value.X,
                $"menu right {menuOrigin.Value.X + menu.Bounds.Width} should overlap handle at {handleOrigin.Value.X}");
            Assert.True(menuOrigin.Value.Y <= handleOrigin.Value.Y);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);

            OpenRowMenu(window, tableView, 3);
            Assert.True(tableView.IsActionMenuOpen);
            menuOrigin = menu.TranslatePoint(default, window);
            Assert.NotNull(menuOrigin);
            Assert.InRange(menuOrigin!.Value.X, 0d, windowBounds.Width - menu.Bounds.Width + 0.5d);
            Assert.InRange(menuOrigin.Value.Y, 0d, windowBounds.Height - menu.Bounds.Height + 0.5d);
            Assert.True(menuOrigin.Value.X + menu.Bounds.Width <= windowBounds.Width + 0.5d);
            Assert.True(menuOrigin.Value.Y + menu.Bounds.Height <= windowBounds.Height + 0.5d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void VerticalTouchDragOnTableScrollsOuterPageWithoutInnerVerticalScroll()
    {
        var texts = Enumerable.Range(0, 32).Select(i => $"v{i}").ToArray();
        var tableNode = BuildTable(16, 2, texts);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 900, height: 420);
        try
        {
            var outerScroll = surface.ScrollViewer;
            var innerScroll = tableView.ScrollViewer;
            Assert.NotNull(outerScroll);
            Assert.True(outerScroll!.Extent.Height > outerScroll.Viewport.Height + 100d);
            Assert.Equal(0d, outerScroll.Offset.Y);
            Assert.Equal(ScrollBarVisibility.Disabled, innerScroll.VerticalScrollBarVisibility);
            var selectionBefore = editor.Selection;

            var line = CellLine(surface, table, 1, 0);
            var start = LinePointInWindow(line, window, 0.25d);
            using (var touch = window.TouchBegin(start, RawInputModifiers.None))
            {
                for (var i = 1; i <= 4; i++)
                {
                    window.TouchMove(touch, new Point(start.X, start.Y - i * 25d), RawInputModifiers.None);
                }

                window.TouchEnd(touch, new Point(start.X, start.Y - 100d), RawInputModifiers.None);
                Pump(window);
            }

            Assert.True(outerScroll.Offset.Y > 20d, $"Expected page vertical scroll, got {outerScroll.Offset.Y}.");
            Assert.Equal(0d, innerScroll.Offset.Y);
            Assert.Equal(0d, innerScroll.Offset.X);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(16, table.Rows);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LongCellTextWrapsAndGrowsItsRowHeight()
    {
        var tableNode = BuildTable(
            2,
            2,
            [
                "short",
                "B",
                "This is a long cell text that wraps across several lines and must grow its row height instead of clipping. "
                    + "It keeps wrapping when the table fills the available column width so the row still grows vertically.",
                "D",
            ]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 900, height: 800);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var shortCell = CellView(tableView, 0, 0);
            var wrappingCell = CellView(tableView, 1, 0);
            var wrappingLine = CellLine(surface, table, 1, 0);
            var wrappingRow = Assert.IsType<Rect>(panel.GetRowBounds(1));
            Assert.True(wrappingRow.Height > 70d, $"Expected wrapped row > 70 DIP, got {wrappingRow.Height}.");
            Assert.Equal(wrappingRow.Height, wrappingCell.Bounds.Height, precision: 1);
            Assert.True(wrappingCell.Bounds.Height > shortCell.Bounds.Height);
            Assert.True(wrappingLine.Bounds.Height > 60d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void RightClickTableCellOpensCellActionMenuAndToggleLocksOnlyThatCell()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 900, height: 800);
        try
        {
            var selectionBefore = editor.Selection;
            var line = CellLine(surface, table, 0, 1);
            var point = LinePointInWindow(line, window, 0.3d);
            window.MouseDown(point, MouseButton.Right, RawInputModifiers.None);
            window.MouseUp(point, MouseButton.Right, RawInputModifiers.None);
            Pump(window);

            Assert.True(tableView.IsActionMenuOpen);
            Assert.False(tableView.IsActionSheetOpen);
            Assert.Equal(TableActionTarget.Cell, tableView.ActionMenuTarget);
            Assert.Equal(1, tableView.ActionMenuIndex);
            var menu = tableView.ActionMenuView;
            Assert.Equal(table.CellAt(0, 1), menu.TargetCell);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.Equal(["Editable"], MenuRowNames(tableView));
            Assert.Equal("Row 1 · Column 2 · 1 word", menu.FooterText);

            var toggle = MenuToggle(tableView, "Editable");
            Assert.True(toggle.IsEnabled);
            Assert.True(toggle.IsChecked ?? false);
            Assert.Equal("pencil", Assert.Single(toggle.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Contains("Currently editable", AutomationProperties.GetHelpText(toggle));
            Assert.Equal(AutomationProperties.GetHelpText(toggle), ToolTip.GetTip(toggle));

            menu.SearchBox.Text = "zzzz";
            Pump(window);
            Assert.Equal(["No results"], MenuRowNames(tableView));
            menu.SearchBox.Text = "editable";
            Pump(window);
            Assert.Equal(["Editable"], MenuRowNames(tableView));

            toggle = MenuToggle(tableView, "Editable");
            toggle.IsChecked = false;
            Pump(window);

            Assert.True(tableView.IsActionMenuOpen);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.False(editor.IsContentEditable(new NodePath(0, 1, 0)));
            Assert.True(editor.IsContentEditable(new NodePath(0, 0, 0)));
            Assert.False(editor.State.Document.GetNode(new NodePath(0, 1)).Attributes.GetBool(
                AttributeKeys.ContentEditable,
                defaultValue: true));
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.Equal(TableActionTarget.Cell, tableView.ActionMenuTarget);
            var lockedToggle = MenuToggle(tableView, "Editable");
            Assert.False(lockedToggle.IsChecked ?? false);
            Assert.Equal("pencil-off", Assert.Single(lockedToggle.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Contains("Currently non-editable", AutomationProperties.GetHelpText(lockedToggle));

            lockedToggle.IsChecked = true;
            Pump(window);

            Assert.True(editor.IsContentEditable(new NodePath(0, 1, 0)));
            Assert.False(editor.State.Document.GetNode(new NodePath(0, 1)).Attributes.ContainsKey(AttributeKeys.ContentEditable));
            Assert.Equal(2, editor.State.History.UndoCount);
            var unlockedToggle = MenuToggle(tableView, "Editable");
            Assert.True(unlockedToggle.IsChecked ?? false);
            Assert.Equal("pencil", Assert.Single(unlockedToggle.GetVisualDescendants().OfType<Icon>()).IconKey);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ContextRequestedOnTableCellOpensCellActionMenu()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 900, height: 800);
        try
        {
            var cellView = CellView(tableView, 1, 0);
            var args = new ContextRequestedEventArgs
            {
                RoutedEvent = InputElement.ContextRequestedEvent,
            };
            cellView.RaiseEvent(args);
            Pump(window);

            Assert.True(args.Handled);
            Assert.True(tableView.IsActionMenuOpen);
            Assert.Equal(TableActionTarget.Cell, tableView.ActionMenuTarget);
            Assert.Equal(2, tableView.ActionMenuIndex);
            Assert.Equal(table.CellAt(1, 0), tableView.ActionMenuView.TargetCell);
            Assert.Equal("Row 2 · Column 1 · 1 word", tableView.ActionMenuView.FooterText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HostedEditorRightClickOnTableCellOpensCellMenuInsteadOfBlockMenu()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(tableNode),
            new NodePath(0, 0, 0),
            0);
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: 900, height: 800);
        try
        {
            Pump(window);
            var surface = view.Surface;
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(table));
            var line = CellLine(surface, table, 0, 1);
            var point = LinePointInWindow(line, window, 0.3d);

            window.MouseDown(point, MouseButton.Right, RawInputModifiers.None);
            window.MouseUp(point, MouseButton.Right, RawInputModifiers.None);
            Pump(window);

            Assert.False(view.IsBlockActionsMenuOpen);
            Assert.True(tableView.IsActionMenuOpen);
            Assert.Equal(TableActionTarget.Cell, tableView.ActionMenuTarget);
            Assert.Equal(table.CellAt(0, 1), tableView.ActionMenuView.TargetCell);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CellActionMenuToggleStaysEnabledForLockedTableAndDisablesForReadOnlyHost()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, width: 900, height: 800);
        try
        {
            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            Pump(window);

            var line = CellLine(surface, table, 0, 1);
            var point = LinePointInWindow(line, window, 0.3d);
            window.MouseDown(point, MouseButton.Right, RawInputModifiers.None);
            window.MouseUp(point, MouseButton.Right, RawInputModifiers.None);
            Pump(window);

            Assert.True(tableView.IsActionMenuOpen);
            Assert.Equal(TableActionTarget.Cell, tableView.ActionMenuTarget);
            var toggle = MenuToggle(tableView, "Editable");
            Assert.True(toggle.IsEnabled);
            Assert.False(toggle.IsChecked ?? false);
            Assert.Equal("pencil-off", Assert.Single(toggle.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Contains("Currently non-editable", AutomationProperties.GetHelpText(toggle));
            Assert.Equal(1, editor.State.History.UndoCount);

            toggle.IsChecked = true;
            Pump(window);

            Assert.True(tableView.IsActionMenuOpen);
            Assert.True(editor.IsContentEditable(new NodePath(0, 1, 0)));
            Assert.False(editor.IsContentEditable(new NodePath(0, 0, 0)));
            Assert.True(editor.State.Document.GetNode(new NodePath(0, 1)).Attributes.GetBool(AttributeKeys.ContentEditable));
            Assert.False(editor.State.Document.GetNode(new NodePath(0)).Attributes.GetBool(
                AttributeKeys.ContentEditable,
                defaultValue: true));
            Assert.Equal(2, editor.State.History.UndoCount);
            var unlockedToggle = MenuToggle(tableView, "Editable");
            Assert.True(unlockedToggle.IsEnabled);
            Assert.True(unlockedToggle.IsChecked ?? false);
            Assert.Equal("pencil", Assert.Single(unlockedToggle.GetVisualDescendants().OfType<Icon>()).IconKey);

            editor.IsEditable = false;
            Pump(window);

            Assert.True(tableView.IsActionMenuOpen);
            var readOnlyToggle = MenuToggle(tableView, "Editable");
            Assert.False(readOnlyToggle.IsEnabled);
            Assert.Equal(2, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LockedTableCellHidesCaretRejectsInputAndUnlockRestoresEditing()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(
            tableNode,
            width: 900,
            height: 800,
            caretRow: 0,
            caretCol: 0,
            caretOffset: 1);
        try
        {
            InputTestSupport.FocusSurface(surface);
            Pump(window);
            Assert.True(CellParagraph(table, 0, 0).HasCaret);
            Assert.True(surface.IsCaretVisible);

            Assert.True(editor.SetTableCellContentEditable(table.Path, 0, 0, false));
            Pump(window);

            var cell = table.CellAt(0, 0)!;
            var block = CellParagraph(table, 0, 0);
            var line = CellLine(surface, table, 0, 0);
            Assert.False(cell.IsContentEditable);
            Assert.False(cell.IsDocumentContentEditable);
            Assert.False(block.IsContentEditable);
            Assert.False(block.HasCaret);
            Assert.False(line.HasCaret);
            Assert.False(surface.IsCaretVisible);
            Assert.Contains("contenteditable-false", CellView(tableView, 0, 0).Classes);
            var blockView = Assert.IsAssignableFrom<Control>(surface.FindBlockView(block));
            Assert.Contains("contenteditable-false", blockView.Classes);
            Assert.Equal(
                Color.Parse("#FFF0EFED"),
                BrushColor(CellView(tableView, 0, 0).CellSurface.Background));
            Assert.Equal(1, editor.State.History.UndoCount);

            InputTestSupport.TypeText(window, "x");
            InputTestSupport.PressKey(window, Key.Back);
            InputTestSupport.PressKey(window, Key.Delete);
            InputTestSupport.PressKey(window, Key.Enter);
            Pump(window);
            Assert.Equal("A", CellParagraph(table, 0, 0).Content.Text);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.False(surface.IsCaretVisible);

            var request = new TextInputMethodClientRequestedEventArgs
            {
                RoutedEvent = InputElement.TextInputMethodClientRequestedEvent,
            };
            surface.RaiseEvent(request);
            Assert.Null(request.Client);

            editor.SetCaret(new DocumentPosition(CellParagraph(table, 0, 1).Path, 1));
            InputTestSupport.TypeText(window, "Y");
            Pump(window);
            Assert.Equal("BY", CellParagraph(table, 0, 1).Content.Text);
            Assert.True(CellParagraph(table, 0, 1).HasCaret);
            Assert.True(surface.IsCaretVisible);
            Assert.Contains("contenteditable-false", CellView(tableView, 0, 0).Classes);
            Assert.DoesNotContain("contenteditable-false", CellView(tableView, 0, 1).Classes);

            editor.SetCaret(new DocumentPosition(CellParagraph(table, 0, 0).Path, 1));
            Pump(window);
            Assert.False(surface.IsCaretVisible);
            Assert.True(editor.SetTableCellContentEditable(table.Path, 0, 0, true));
            Pump(window);

            block = CellParagraph(table, 0, 0);
            line = CellLine(surface, table, 0, 0);
            Assert.True(cell.IsContentEditable);
            Assert.True(block.IsContentEditable);
            Assert.True(block.HasCaret);
            Assert.True(line.HasCaret);
            Assert.True(surface.IsCaretVisible);
            Assert.DoesNotContain("contenteditable-false", CellView(tableView, 0, 0).Classes);
            Assert.False(editor.State.Document.GetNode(new NodePath(0, 0)).Attributes.ContainsKey(AttributeKeys.ContentEditable));
            InputTestSupport.TypeText(window, "Z");
            Pump(window);
            Assert.Equal("AZ", CellParagraph(table, 0, 0).Content.Text);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MobileToolbarCellEditableButtonTracksActiveCellAndTogglesOnlyIt()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, table) = ShowTable(
            tableNode,
            width: 390,
            height: 844,
            caretRow: 0,
            caretCol: 0,
            caretOffset: 0);
        try
        {
            Pump(window);
            Assert.True(tableView.IsMobileLayout);
            Assert.True(tableView.MobileToolbar.IsVisible);
            var button = tableView.CellEditableButton;
            Assert.True(button.IsVisible);
            Assert.True(button.IsEnabled);
            Assert.Equal("pencil", Assert.Single(button.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Equal("Cell editable: on", AutomationProperties.GetName(button));
            Assert.Equal("Cell editable: on", ToolTip.GetTip(button));
            Assert.Contains("cell-editable-on", button.Classes);
            var selectionBefore = editor.Selection;

            TouchTap(window, ControlCenterInWindow(button, window));
            Pump(window);

            Assert.False(table.CellAt(0, 0)!.IsContentEditable);
            Assert.True(table.CellAt(0, 1)!.IsContentEditable);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(surface.IsFocused);
            Assert.Equal("pencil-off", Assert.Single(tableView.CellEditableButton.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Equal("Cell editable: off", AutomationProperties.GetName(tableView.CellEditableButton));
            Assert.Equal("Cell editable: off", ToolTip.GetTip(tableView.CellEditableButton));
            Assert.Contains("cell-editable-off", tableView.CellEditableButton.Classes);

            var lineB = CellLine(surface, table, 0, 1);
            TouchTap(window, LinePointInWindow(lineB, window, 0.25d));
            Pump(window);
            Assert.Equal(1, tableView.ActiveCellColumn);
            Assert.True(tableView.CellEditableButton.IsVisible);
            Assert.True(tableView.CellEditableButton.IsEnabled);
            Assert.Equal("pencil", Assert.Single(tableView.CellEditableButton.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Equal("Cell editable: on", AutomationProperties.GetName(tableView.CellEditableButton));

            Assert.True(editor.SetBlockContentEditable(new NodePath(0), false));
            Pump(window);
            Assert.False(table.CellAt(0, 1)!.IsContentEditable);
            Assert.True(tableView.CellEditableButton.IsEnabled);
            Assert.Equal("pencil-off", Assert.Single(tableView.CellEditableButton.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Equal("Cell editable: off", AutomationProperties.GetName(tableView.CellEditableButton));

            TouchTap(window, ControlCenterInWindow(tableView.CellEditableButton, window));
            Pump(window);

            var island = table.CellAt(0, 1)!;
            Assert.True(island.IsContentEditable);
            Assert.False(table.CellAt(0, 0)!.IsContentEditable);
            Assert.True(editor.State.Document.GetNode(new NodePath(0, 1)).Attributes.GetBool(AttributeKeys.ContentEditable));
            Assert.False(editor.State.Document.GetNode(new NodePath(0)).Attributes.GetBool(
                AttributeKeys.ContentEditable,
                defaultValue: true));
            Assert.Equal("pencil", Assert.Single(tableView.CellEditableButton.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Equal("Cell editable: on", AutomationProperties.GetName(tableView.CellEditableButton));
            Assert.True(surface.IsFocused);

            editor.IsEditable = false;
            Pump(window);
            Assert.True(tableView.CellEditableButton.IsVisible);
            Assert.False(tableView.CellEditableButton.IsEnabled);
            Assert.Equal("pencil-off", Assert.Single(tableView.CellEditableButton.GetVisualDescendants().OfType<Icon>()).IconKey);
            editor.IsEditable = true;
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TableActionSheetCellTargetTogglesThatCellOnly()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(tableNode),
            new NodePath(0, 1, 0),
            0);
        var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
        var cell = Assert.IsType<TableCellBlockViewModel>(table.CellAt(0, 1));
        var sheet = new TableActionSheetView();
        var window = new Window
        {
            Width = 390,
            Height = 844,
            RequestedThemeVariant = ThemeVariant.Light,
            Content = sheet,
        };
        TestThemeSupport.ApplyTheme(window);
        window.Show();
        try
        {
            Pump(window);
            sheet.Open(editor, table, cell);
            Pump(window);

            Assert.Equal(TableActionTarget.Cell, sheet.Target);
            Assert.Equal(cell, sheet.TargetCell);
            Assert.Equal("Actions", sheet.Title);
            Assert.Equal(
                ["Editable"],
                sheet.RowControls.Select(control => AutomationProperties.GetName(control)).ToList());
            var toggle = Assert.IsType<ToggleButton>(Assert.Single(sheet.RowControls));
            Assert.True(toggle.IsEnabled);
            Assert.True(toggle.IsChecked ?? false);
            Assert.Equal("pencil", Assert.Single(toggle.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Contains("Currently editable", AutomationProperties.GetHelpText(toggle));

            toggle.IsChecked = false;
            Pump(window);

            Assert.False(cell.IsContentEditable);
            Assert.True(table.CellAt(0, 0)!.IsContentEditable);
            Assert.Equal(1, editor.State.History.UndoCount);
            toggle = Assert.IsType<ToggleButton>(Assert.Single(sheet.RowControls));
            Assert.False(toggle.IsChecked ?? false);
            Assert.Equal("pencil-off", Assert.Single(toggle.GetVisualDescendants().OfType<Icon>()).IconKey);
            Assert.Contains("Currently non-editable", AutomationProperties.GetHelpText(toggle));

            toggle.IsChecked = true;
            Pump(window);
            Assert.True(cell.IsContentEditable);
            Assert.False(editor.State.Document.GetNode(new NodePath(0, 1)).Attributes.ContainsKey(AttributeKeys.ContentEditable));
            Assert.Equal(2, editor.State.History.UndoCount);
            toggle = Assert.IsType<ToggleButton>(Assert.Single(sheet.RowControls));
            Assert.True(toggle.IsChecked ?? false);
            Assert.Equal("pencil", Assert.Single(toggle.GetVisualDescendants().OfType<Icon>()).IconKey);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LegacyTableRendersFallbackTextWithoutCrashing()
    {
        var legacy = new Node(
            BlockTypes.Table,
            BlockTestSupport.Attrs(
                ("col_count", 2),
                ("row_count", 1),
                ("column_widths", AttributeValue.List(AttributeValue.From(200), AttributeValue.From(300)))),
            children:
            [
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell A"), id: "cell-a"),
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell B"), id: "cell-b"),
            ],
            id: "legacy-table");
        var editor = new EditorViewModel(new EditorState(
            BlockTestSupport.Page(legacy),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0), 0))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 800);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var tableViewModel = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(tableViewModel));
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            Assert.Equal(1, panel.Rows);
            Assert.Equal(2, panel.Columns);
            Assert.Equal([200d, 300d], tableViewModel.ColumnWidths.ToArray());
            var cells = tableView.GetVisualDescendants().OfType<TableCellView>().ToList();
            Assert.Equal(2, cells.Count);
            var firstText = Assert.Single(
                cells[0].GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("table-legacy-text"));
            var secondText = Assert.Single(
                cells[1].GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("table-legacy-text"));
            Assert.Equal("Cell A", firstText.Text);
            Assert.Equal("Cell B", secondText.Text);
            Assert.Equal([200d, 300d], tableViewModel.ColumnWidths.ToArray());
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
            Assert.Equal(280.4d, panel.EffectiveWidths[0], precision: 1);
            Assert.Equal(420.6d, panel.EffectiveWidths[1], precision: 1);
            Assert.InRange(cells[0].Bounds.Width, 279.4d, 281.4d);
            Assert.InRange(cells[1].Bounds.Width, 419.6d, 421.6d);
            Assert.Equal(panel.LayoutWidth, panel.ViewportWidth, precision: 1);
            Assert.Equal(704d, tableView.Frame.Bounds.Width, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
