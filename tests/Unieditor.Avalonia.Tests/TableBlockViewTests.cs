using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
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

public sealed class TableBlockViewTests
{
    private static Node Cell(int row, int col, string text, string? id = null)
    {
        return new Node(
            BlockTypes.TableCell,
            Attributes.Empty
                .Set(AttributeKeys.RowPosition, JsonValue.Create(row))
                .Set(AttributeKeys.ColPosition, JsonValue.Create(col)),
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text))],
            id: id ?? $"cell-{row}-{col}");
    }

    private static Node BuildTable(
        int rows = 2,
        int cols = 2,
        string?[]? texts = null,
        bool headerRow = false,
        bool headerColumn = false,
        double[]? widths = null)
    {
        var cells = new Node[rows * cols];
        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < cols; col++)
            {
                var index = row * cols + col;
                var text = texts is not null && index < texts.Length ? texts[index] ?? string.Empty : string.Empty;
                cells[index] = Cell(row, col, text);
            }
        }

        var attributes = Attributes.Empty
            .Set(AttributeKeys.ColsLen, JsonValue.Create(cols))
            .Set(AttributeKeys.RowsLen, JsonValue.Create(rows));
        if (headerRow)
        {
            attributes = attributes.Set(AttributeKeys.HeaderRow, JsonValue.Create(true));
        }

        if (headerColumn)
        {
            attributes = attributes.Set(AttributeKeys.HeaderColumn, JsonValue.Create(true));
        }

        if (widths is not null)
        {
            var array = new JsonArray();
            foreach (var width in widths)
            {
                array.Add(JsonValue.Create(width));
            }

            attributes = attributes.Set(AttributeKeys.ColumnWidths, array);
        }

        return new Node(BlockTypes.Table, attributes, children: cells, id: "table-id");
    }

    private static void Pump(Window window)
    {
        for (var i = 0; i < 5; i++)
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

    private static void ClickControl(Window window, Control control)
    {
        InputTestSupport.Click(window, ControlCenterInWindow(control, window));
        Pump(window);
    }

    private static Color BrushColor(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    [AvaloniaFact]
    public void TableBlockViewRendersFramedGridHeadersTypographyAndActiveCell()
    {
        var tableNode = BuildTable(
            2,
            2,
            ["Alpha", "Beta", "Gamma", "Delta"],
            headerRow: true,
            headerColumn: true,
            widths: [0.4, 0.6]);
        var (window, surface, editor, tableView, table) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 1);
        try
        {
            Assert.Equal(new CornerRadius(6), tableView.Frame.CornerRadius);
            Assert.Equal(new Thickness(1), tableView.Frame.BorderThickness);
            Assert.Equal(Color.Parse("#FFE6E5E3"), BrushColor(tableView.Frame.BorderBrush));
            Assert.Equal(Color.Parse("#FFE6E5E3"), BrushColor(tableView.Frame.Background));

            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            Assert.Equal(2, panel.Columns);
            Assert.Equal(2, panel.Rows);
            Assert.Equal(Color.Parse("#FFE6E5E3"), BrushColor(panel.Background));
            Assert.InRange(panel.Gap, 0.9d, 1.1d);
            Assert.InRange(panel.MinColumnWidth, 119d, 121d);
            Assert.InRange(panel.MinRowHeight, 35d, 37d);
            Assert.True(panel.Bounds.Width > 200d);
            Assert.True(panel.Bounds.Height >= 70d);
            Assert.InRange(panel.ViewportWidth, panel.Bounds.Width - 2d, panel.Bounds.Width + 2d);
            Assert.Equal([0.4d, 0.6d], panel.EffectiveWidths.ToArray());

            Assert.Equal(4, tableView.GetVisualDescendants().OfType<TableCellView>().Count());
            var cell00 = CellView(tableView, 0, 0);
            var cell01 = CellView(tableView, 0, 1);
            var cell10 = CellView(tableView, 1, 0);
            var cell11 = CellView(tableView, 1, 1);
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

            Assert.True(cell00.Bounds.Width < cell01.Bounds.Width);
            var origin00 = cell00.TranslatePoint(default, panel);
            var origin01 = cell01.TranslatePoint(default, panel);
            var origin10 = cell10.TranslatePoint(default, panel);
            var origin11 = cell11.TranslatePoint(default, panel);
            Assert.NotNull(origin00);
            Assert.NotNull(origin01);
            Assert.NotNull(origin10);
            Assert.NotNull(origin11);
            Assert.InRange(Math.Abs(origin00.Value.Y - origin01.Value.Y), 0d, 0.5d);
            Assert.InRange(origin10.Value.Y - (origin00.Value.Y + cell00.Bounds.Height), 0.5d, 2d);
            Assert.InRange(Math.Abs(origin10.Value.Y - origin11.Value.Y), 0d, 0.5d);
            Assert.InRange(
                cell00.Bounds.Width + cell01.Bounds.Width + panel.Gap,
                panel.Bounds.Width - 2d,
                panel.Bounds.Width + 2d);
            Assert.True(cell00.Bounds.Height >= 35d);
            Assert.True(cell10.Bounds.Height >= 35d);

            Assert.Equal(Color.Parse("#FFF7F6F3"), BrushColor(cell00.CellSurface.Background));
            Assert.Equal(Color.Parse("#FFF7F6F3"), BrushColor(cell01.CellSurface.Background));
            Assert.Equal(Color.Parse("#FFF7F6F3"), BrushColor(cell10.CellSurface.Background));
            Assert.Equal(Color.Parse("#FFFFFFFF"), BrushColor(cell11.CellSurface.Background));
            Assert.Equal(new Thickness(2), cell00.CellSurface.BorderThickness);
            Assert.Equal(Color.Parse("#FF2383E2"), BrushColor(cell00.CellSurface.BorderBrush));
            Assert.Contains("active", cell00.Classes);
            Assert.DoesNotContain("active", cell11.Classes);

            var line00 = CellLine(surface, table, 0, 0);
            var line11 = CellLine(surface, table, 1, 1);
            Assert.Equal(14d, line00.FontSize);
            Assert.Equal(20d, line00.LineHeight);
            Assert.Equal(FontWeight.Medium, line00.FontWeight);
            Assert.Equal(14d, line11.FontSize);
            Assert.Equal(20d, line11.LineHeight);
            Assert.Equal(FontWeight.Normal, line11.FontWeight);
            Assert.Equal("Alpha", line00.Content!.Text);
            Assert.Equal("Delta", line11.Content!.Text);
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
            Assert.DoesNotContain("active", CellView(tableView, 0, 0).Classes);
            Assert.Equal(0, editor.State.History.UndoCount);

            InputTestSupport.PressKey(window, Key.Tab);
            Pump(window);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 1, 0).Path, 1)),
                editor.Selection);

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
            Assert.Contains("active", CellView(tableView, 2, 0).Classes);

            editor.SetCaret(new DocumentPosition(CellParagraph(table, 0, 0).Path, 0));
            Pump(window);
            InputTestSupport.PressKey(window, Key.Tab, RawInputModifiers.Shift);
            Pump(window);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 0, 0).Path, 0)),
                editor.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(2, table.Rows);
            Assert.Equal(4, table.Cells.Count);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(table, 1, 1).Path, 1)),
                editor.Selection);
            Assert.Equal(4, tableView.GetVisualDescendants().OfType<TableCellView>().Count());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void AddRowAndAddColumnButtonsAddCellsSelectNewCellAndUndo()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, tableViewModel) = ShowTable(tableNode, caretRow: 0, caretCol: 0, caretOffset: 0);
        try
        {
            Assert.Equal("Add row", AutomationProperties.GetName(tableView.AddRowButton));
            Assert.Equal("Add column", AutomationProperties.GetName(tableView.AddColumnButton));
            Assert.Equal("Table options", AutomationProperties.GetName(tableView.OptionsButton));
            Assert.True(tableView.AddRowButton.IsEnabled);
            Assert.True(tableView.AddColumnButton.IsEnabled);

            ClickControl(window, tableView.AddRowButton);

            Assert.Equal(3, tableViewModel.Rows);
            Assert.Equal(6, tableViewModel.Cells.Count);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 4, 0), 0)),
                editor.Selection);
            Assert.True(surface.IsFocused);
            Assert.Equal(6, tableView.GetVisualDescendants().OfType<TableCellView>().Count());
            Assert.True(CellParagraph(tableViewModel, 2, 0).HasCaret);
            Assert.Contains("active", CellView(tableView, 2, 0).Classes);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(2, tableViewModel.Rows);
            Assert.Equal(4, tableViewModel.Cells.Count);

            ClickControl(window, tableView.AddColumnButton);

            Assert.Equal(3, tableViewModel.Columns);
            Assert.Equal(6, tableViewModel.Cells.Count);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 2, 0), 0)),
                editor.Selection);
            Assert.True(surface.IsFocused);
            Assert.Equal(6, tableView.GetVisualDescendants().OfType<TableCellView>().Count());
            Assert.True(CellParagraph(tableViewModel, 0, 2).HasCaret);
            Assert.Contains("active", CellView(tableView, 0, 2).Classes);
            Assert.Equal([1d / 3d, 1d / 3d, 1d / 3d], tableViewModel.ColumnWidths.ToArray());

            editor.IsEditable = false;
            Pump(window);
            Assert.False(tableView.AddRowButton.IsEnabled);
            Assert.False(tableView.AddColumnButton.IsEnabled);
            Assert.False(tableView.OptionsButton.IsEnabled);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void OptionsMenuTogglesHeadersAndDeletesRowColumnAndTableUndoably()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, tableViewModel) = ShowTable(tableNode, caretRow: 1, caretCol: 0, caretOffset: 0);
        try
        {
            var initialSelection = editor.Selection;
            ClickControl(window, tableView.OptionsButton);
            Assert.True(tableView.IsOptionsMenuOpen);
            Assert.True(tableView.HeaderRowOption.IsEnabled);
            Assert.True(tableView.HeaderColumnOption.IsEnabled);
            Assert.True(tableView.DeleteRowOption.IsEnabled);
            Assert.True(tableView.DeleteColumnOption.IsEnabled);
            Assert.True(tableView.DeleteTableOption.IsEnabled);
            Assert.False(tableView.HeaderRowCheck.IsVisible);
            Assert.False(tableView.HeaderColumnCheck.IsVisible);

            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(tableView.IsOptionsMenuOpen);

            ClickControl(window, tableView.OptionsButton);
            Assert.True(tableView.IsOptionsMenuOpen);
            tableView.HeaderRowOption.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.False(tableView.IsOptionsMenuOpen);
            Assert.True(tableViewModel.HeaderRow);
            Assert.Contains("header-row", CellView(tableView, 0, 0).Classes);
            Assert.DoesNotContain("header-row", CellView(tableView, 1, 0).Classes);
            Assert.Equal(Color.Parse("#FFF7F6F3"), BrushColor(CellView(tableView, 0, 0).CellSurface.Background));
            Assert.Equal(initialSelection, editor.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            ClickControl(window, tableView.OptionsButton);
            Assert.True(tableView.IsOptionsMenuOpen);
            Assert.True(tableView.HeaderRowCheck.IsVisible);
            tableView.HeaderColumnOption.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);
            Assert.True(tableViewModel.HeaderColumn);
            Assert.Contains("header-column", CellView(tableView, 0, 0).Classes);
            Assert.Contains("header-column", CellView(tableView, 1, 0).Classes);
            Assert.Equal(Color.Parse("#FFF7F6F3"), BrushColor(CellView(tableView, 1, 0).CellSurface.Background));
            Assert.Equal(2, editor.State.History.UndoCount);

            ClickControl(window, tableView.OptionsButton);
            Assert.True(tableView.HeaderColumnCheck.IsVisible);
            tableView.DeleteColumnOption.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.False(tableView.IsOptionsMenuOpen);
            Assert.Equal(1, tableViewModel.Columns);
            Assert.Equal(2, tableViewModel.Cells.Count);
            Assert.Equal("cell-0-1", tableViewModel.CellAt(0, 0)!.Id);
            Assert.Equal("cell-1-1", tableViewModel.CellAt(1, 0)!.Id);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(tableViewModel, 1, 0).Path, 0)),
                editor.Selection);
            Assert.Equal(3, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(2, tableViewModel.Columns);
            Assert.Equal(2, tableViewModel.Rows);
            Assert.Equal(initialSelection, editor.Selection);
            Assert.True(tableViewModel.HeaderRow);
            Assert.True(tableViewModel.HeaderColumn);

            ClickControl(window, tableView.OptionsButton);
            tableView.DeleteRowOption.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.Equal(1, tableViewModel.Rows);
            Assert.Equal(2, tableViewModel.Cells.Count);
            Assert.Equal("cell-0-0", tableViewModel.CellAt(0, 0)!.Id);
            Assert.Equal("cell-0-1", tableViewModel.CellAt(0, 1)!.Id);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(CellParagraph(tableViewModel, 0, 0).Path, 0)),
                editor.Selection);
            Assert.Equal(3, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Pump(window);

            ClickControl(window, tableView.OptionsButton);
            tableView.DeleteTableOption.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.False(tableView.IsOptionsMenuOpen);
            var fallback = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(string.Empty, fallback.Content.Text);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                editor.Selection);
            Assert.True(surface.IsFocused);
            Assert.Equal(3, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void OptionsMenuUsesLastActiveCellAndDisablesRowColumnDeletionOutsideTable()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var editor = new EditorViewModel(new EditorState(
            BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "intro"),
                tableNode),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 800);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var tableViewModel = Assert.IsType<TableBlockViewModel>(editor.Blocks[1]);
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(tableViewModel));

            ClickControl(window, tableView.OptionsButton);
            Assert.True(tableView.IsOptionsMenuOpen);
            Assert.False(tableView.DeleteRowOption.IsEnabled);
            Assert.False(tableView.DeleteColumnOption.IsEnabled);
            Assert.True(tableView.DeleteTableOption.IsEnabled);
            Assert.True(tableView.HeaderRowOption.IsEnabled);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);

            var lineB = CellLine(surface, tableViewModel, 0, 1);
            InputTestSupport.Click(window, LinePointInWindow(lineB, window));
            Pump(window);
            editor.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)));
            Pump(window);

            ClickControl(window, tableView.OptionsButton);
            Assert.True(tableView.IsOptionsMenuOpen);
            Assert.True(tableView.DeleteRowOption.IsEnabled);
            Assert.True(tableView.DeleteColumnOption.IsEnabled);
            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);
            Assert.False(tableView.IsOptionsMenuOpen);

            editor.IsEditable = false;
            Pump(window);
            Assert.False(tableView.AddRowButton.IsEnabled);
            Assert.False(tableView.OptionsButton.IsEnabled);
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
                ("column_widths", new JsonArray(JsonValue.Create(200), JsonValue.Create(300)))),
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
            var cells = tableView.GetVisualDescendants().OfType<TableCellView>().ToList();
            Assert.Equal(2, cells.Count);
            var firstText = Assert.Single(
                cells[0].GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("table-legacy-text"));
            var secondText = Assert.Single(
                cells[1].GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("table-legacy-text"));
            Assert.True(firstText.IsVisible);
            Assert.True(secondText.IsVisible);
            Assert.Equal("Cell A", firstText.Text);
            Assert.Equal("Cell B", secondText.Text);
            Assert.True(cells[0].Bounds.Width > 0d);
            Assert.True(cells[1].Bounds.Width > cells[0].Bounds.Width);
            Assert.True(cells[0].Bounds.Width >= 119d);

            ClickControl(window, tableView.AddRowButton);
            Assert.Equal(2, tableViewModel.Rows);
            Assert.Equal(4, tableViewModel.Cells.Count);
            Assert.Equal(4, tableView.GetVisualDescendants().OfType<TableCellView>().Count());
            Assert.Equal("Cell A", editor.State.Document.Root.Children[0].Children[0].Delta!.PlainText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static Point SplitterWindowPoint(TableBlockPanel panel, Window window, int index = 0)
    {
        Assert.True(panel.SplitterCenters.Count > index, "Splitter centers were not arranged.");
        var local = new Point(panel.SplitterCenters[index], panel.LayoutHeight / 2d);
        Assert.True(panel.TryHitSplitter(local, out var hit), $"Splitter hit test missed {local}.");
        Assert.Equal(index, hit);
        return ToWindow(panel, local, window);
    }

    private static void MouseDown(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        Pump(window);
    }

    private static void MouseDrag(Window window, Point point)
    {
        window.MouseMove(point, RawInputModifiers.LeftMouseButton);
        Pump(window);
    }

    private static void MouseUp(Window window, Point point)
    {
        window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
        Pump(window);
    }

    [AvaloniaFact]
    public void SplitterHoverPreviewsDragCommitsOneUndoStepAndSupportsReset()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, tableViewModel) = ShowTable(tableNode);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var first = CellView(tableView, 0, 0);
            var second = CellView(tableView, 0, 1);
            var initialFirst = first.Bounds.Width;
            var initialSecond = second.Bounds.Width;
            Assert.InRange(Math.Abs(initialFirst - initialSecond), 0d, 2d);
            var originalDocument = editor.State.Document;
            var originalSelection = editor.Selection;

            var splitter = SplitterWindowPoint(panel, window);
            window.MouseMove(splitter, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(0, panel.HoveredSplitterIndex);
            Assert.Same(EditorCursors.ResizeHorizontal, panel.Cursor);

            var insideCell = LinePointInWindow(CellLine(surface, tableViewModel, 0, 0), window, 0.4d);
            window.MouseMove(insideCell, RawInputModifiers.None);
            Pump(window);
            Assert.Null(panel.HoveredSplitterIndex);
            Assert.NotSame(EditorCursors.ResizeHorizontal, panel.Cursor);

            MouseDown(window, splitter);
            Assert.True(panel.IsDragging);
            Assert.Equal(0, panel.ActiveSplitterIndex);

            var moved = new Point(splitter.X + 50d, splitter.Y);
            MouseDrag(window, moved);
            var previewFirst = first.Bounds.Width;
            var previewSecond = second.Bounds.Width;
            Assert.InRange(previewFirst - initialFirst, 48d, 52d);
            Assert.InRange(initialSecond - previewSecond, 48d, 52d);
            Assert.InRange(previewFirst + previewSecond, initialFirst + initialSecond - 2d, initialFirst + initialSecond + 2d);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(originalSelection, editor.Selection);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"columnWidths\"", editor.SaveDocumentJson());

            MouseUp(window, moved);
            Assert.False(panel.IsDragging);
            Assert.Null(panel.ActiveSplitterIndex);
            Assert.InRange(first.Bounds.Width, previewFirst - 2d, previewFirst + 2d);
            Assert.InRange(second.Bounds.Width, previewSecond - 2d, previewSecond + 2d);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(tableViewModel.ColumnWidths[0] > 0.52d);
            Assert.Equal(1d, tableViewModel.ColumnWidths.Sum(), 9);
            Assert.Contains("\"columnWidths\"", editor.SaveDocumentJson());
            Assert.Equal(originalSelection, editor.Selection);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal([0.5d, 0.5d], tableViewModel.ColumnWidths.ToArray());
            Assert.Equal(initialFirst, first.Bounds.Width, 1);
            Assert.Equal(initialSecond, second.Bounds.Width, 1);
            Assert.DoesNotContain("\"columnWidths\"", editor.SaveDocumentJson());
            Assert.Equal(originalSelection, editor.Selection);

            editor.RedoCommand.Execute(null);
            Pump(window);
            Assert.InRange(first.Bounds.Width, previewFirst - 2d, previewFirst + 2d);
            Assert.Contains("\"columnWidths\"", editor.SaveDocumentJson());

            var resizedFirst = first.Bounds.Width;
            Assert.True(editor.ResizeTableColumns(tableViewModel.Path, [4d, 1d]));
            Pump(window);
            Assert.True(first.Bounds.Width > resizedFirst);
            var resizePoint = SplitterWindowPoint(panel, window);
            InputTestSupport.Click(window, resizePoint);
            Pump(window);
            InputTestSupport.Click(window, resizePoint);
            Pump(window);
            Assert.Equal([0.5d, 0.5d], tableViewModel.ColumnWidths.ToArray());
            Assert.False(editor.State.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.ColumnWidths));
            Assert.Equal(first.Bounds.Width, second.Bounds.Width, 1);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.True(tableViewModel.ColumnWidths[0] > 0.75d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SplitterClampsToMinimumWidthAndEscapeCancelsDrag()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, tableViewModel) = ShowTable(tableNode);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var first = CellView(tableView, 0, 0);
            var second = CellView(tableView, 0, 1);
            var initialFirst = first.Bounds.Width;
            var initialSecond = second.Bounds.Width;
            var splitter = SplitterWindowPoint(panel, window);

            MouseDown(window, splitter);
            MouseDrag(window, new Point(0d, splitter.Y));
            Assert.True(panel.IsDragging);
            Assert.InRange(first.Bounds.Width, 119d, 121d);
            Assert.True(second.Bounds.Width > 119d);
            Assert.InRange(first.Bounds.Width + second.Bounds.Width, initialFirst + initialSecond - 2d, initialFirst + initialSecond + 2d);
            MouseUp(window, new Point(0d, splitter.Y));

            Assert.False(panel.IsDragging);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.InRange(first.Bounds.Width, 119d, 121d);
            Assert.Equal(1d, tableViewModel.ColumnWidths.Sum(), 9);
            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(initialFirst, first.Bounds.Width, 1);
            Assert.Equal(initialSecond, second.Bounds.Width, 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SplitterEscapeCancelsDragWithoutMutatingDocument()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, tableViewModel) = ShowTable(tableNode);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var first = CellView(tableView, 0, 0);
            var second = CellView(tableView, 0, 1);
            var initialFirst = first.Bounds.Width;
            var initialSecond = second.Bounds.Width;
            var originalDocument = editor.State.Document;
            var originalSelection = editor.Selection;
            var splitter = SplitterWindowPoint(panel, window);

            InputTestSupport.FocusSurface(surface);
            MouseDown(window, splitter);
            var moved = new Point(splitter.X + 40d, splitter.Y);
            MouseDrag(window, moved);
            Assert.True(panel.IsDragging);
            Assert.InRange(first.Bounds.Width - initialFirst, 38d, 42d);

            InputTestSupport.PressKey(window, Key.Escape);
            Pump(window);

            Assert.False(panel.IsDragging);
            Assert.Null(panel.ActiveSplitterIndex);
            Assert.InRange(first.Bounds.Width, initialFirst - 2d, initialFirst + 2d);
            Assert.InRange(second.Bounds.Width, initialSecond - 2d, initialSecond + 2d);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(originalSelection, editor.Selection);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"columnWidths\"", editor.SaveDocumentJson());

            MouseUp(window, moved);
            Assert.Same(originalDocument, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NarrowWidthTableScrollsHorizontallyAndTouchPansTapsAndEdits()
    {
        var tableNode = BuildTable(2, 3, ["A", "B", "C", "D", "E", "F"]);
        var (window, surface, editor, tableView, tableViewModel) = ShowTable(tableNode, width: 420, height: 800);
        try
        {
            var scroll = tableView.ScrollViewer;
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width + 10d);
            Assert.True(panel.Bounds.Width >= 361d);
            Assert.InRange(tableViewModel.Columns, 3, 3);
            var cellA = CellView(tableView, 0, 0);
            var cellB = CellView(tableView, 0, 1);
            var cellC = CellView(tableView, 0, 2);
            Assert.True(cellA.Bounds.Width >= 119d);
            Assert.True(cellB.Bounds.Width >= 119d);
            Assert.True(cellC.Bounds.Width >= 119d);
            var initialSelection = editor.Selection;
            Assert.Equal(0d, scroll.Offset.X);

            var lineB = CellLine(surface, tableViewModel, 0, 1);
            var start = LinePointInWindow(lineB, window, 0.3d);
            using (var touch = window.TouchBegin(start, RawInputModifiers.None))
            {
                window.TouchMove(touch, new Point(start.X - 60d, start.Y), RawInputModifiers.None);
                Pump(window);
                Assert.True(scroll.Offset.X > 10d, $"Expected horizontal touch scroll, got {scroll.Offset.X}.");
                window.TouchEnd(touch, new Point(start.X - 60d, start.Y), RawInputModifiers.None);
                Pump(window);
            }

            Assert.Equal(initialSelection, editor.Selection);

            var lineBAfterScroll = CellLine(surface, tableViewModel, 0, 1);
            var tapPoint = LinePointInWindow(lineBAfterScroll, window, 0.1d);
            using (var touch = window.TouchBegin(tapPoint, RawInputModifiers.None))
            {
                window.TouchEnd(touch, tapPoint, RawInputModifiers.None);
                Pump(window);
            }

            Assert.Equal(CellParagraph(tableViewModel, 0, 1).Path, editor.Selection!.Start.Path);
            Assert.True(surface.IsFocused);
            InputTestSupport.TypeText(window, "!");
            Pump(window);
            Assert.Contains("!", CellParagraph(tableViewModel, 0, 1).Content.Text);
            Assert.Equal(2, CellParagraph(tableViewModel, 0, 1).Content.Length);
            Assert.Contains("active", CellView(tableView, 0, 1).Classes);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchLongPressInsideCellSelectsWordAndDoesNotDragTable()
    {
        var tableNode = BuildTable(2, 2, ["Hello world", "B", "C", "D"]);
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(tableNode),
            new NodePath(0, 0, 0),
            0);
        var scheduler = new FakeLongPressScheduler();
        var (window, surface) = InputTestSupport.ShowEditor(
            editor,
            longPressScheduler: scheduler,
            width: 900,
            height: 800);
        try
        {
            Pump(window);
            var tableViewModel = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            var cellView = Assert.IsType<TableBlockView>(surface.FindBlockView(tableViewModel));
            var line = CellLine(surface, tableViewModel, 0, 0);
            var wordBounds = line.GetRangeBounds(0, 5);
            var wordLocal = new Point(wordBounds.Left + wordBounds.Width / 2d, wordBounds.Top + wordBounds.Height / 2d);
            var press = ToWindow(line, wordLocal, window);
            var requests = 0;
            surface.TouchBlockDragRequested += (_, _) => requests++;

            using (var touch = window.TouchBegin(press, RawInputModifiers.None))
            {
                Assert.True(scheduler.HasPending);
                scheduler.Fire();
                window.TouchEnd(touch, press, RawInputModifiers.None);
                Pump(window);
            }

            Assert.Equal(0, requests);
            Assert.NotNull(editor.Selection);
            Assert.False(editor.Selection!.IsCollapsed);
            Assert.Equal(0, editor.Selection.Start.Offset);
            Assert.Equal(5, editor.Selection.End.Offset);

            using (var touch = window.TouchBegin(press, RawInputModifiers.None))
            {
                Assert.True(scheduler.HasPending);
                scheduler.Fire();
                window.TouchMove(touch, new Point(press.X, press.Y - 80d), RawInputModifiers.None);
                Pump(window);
                window.TouchEnd(touch, new Point(press.X, press.Y - 80d), RawInputModifiers.None);
                Pump(window);
            }

            Assert.Equal(0, requests);
            Assert.DoesNotContain("drag-source", cellView.Classes);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDoesNotGrabSplitterAndCellBlocksAreNotHandleEligible()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, tableViewModel) = ShowTable(tableNode);
        try
        {
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var splitter = SplitterWindowPoint(panel, window);
            using (var touch = window.TouchBegin(splitter, RawInputModifiers.None))
            {
                Assert.False(panel.IsDragging);
                window.TouchMove(touch, new Point(splitter.X + 40d, splitter.Y), RawInputModifiers.None);
                Pump(window);
                Assert.False(panel.IsDragging);
                Assert.Null(panel.ActiveSplitterIndex);
                window.TouchEnd(touch, new Point(splitter.X + 40d, splitter.Y), RawInputModifiers.None);
                Pump(window);
            }

            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.DoesNotContain("\"columnWidths\"", editor.SaveDocumentJson());

            var cellA = Assert.IsType<TableCellBlockViewModel>(tableViewModel.CellAt(0, 0));
            var paragraphA = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(cellA.Blocks));
            Assert.False(EditorSurface.IsHandleEligible(cellA));
            Assert.False(EditorSurface.IsHandleEligible(paragraphA));
            Assert.True(EditorSurface.IsHandleEligible(tableViewModel));
            var line = CellLine(surface, tableViewModel, 0, 0);
            var pointInSurface = InputTestSupport.LinePointSurface(surface, line, 0.3d, 0.5d);
            Assert.Same(tableViewModel, surface.HitTestBlock(pointInSurface));
            Assert.Same(paragraphA, surface.HitTestTouchBlock(pointInSurface));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void OptionsMenuDismissesOnOutsideClickAndTouchTapOpensIt()
    {
        var tableNode = BuildTable(2, 2, ["A", "B", "C", "D"]);
        var (window, surface, editor, tableView, tableViewModel) = ShowTable(tableNode);
        try
        {
            var selection = editor.Selection;
            var point = ControlCenterInWindow(tableView.OptionsButton, window);
            using (var touch = window.TouchBegin(point, RawInputModifiers.None))
            {
                window.TouchEnd(touch, point, RawInputModifiers.None);
                Pump(window);
            }

            Assert.True(tableView.IsOptionsMenuOpen);
            Assert.True(tableView.DeleteRowOption.IsEnabled);
            Assert.True(tableView.DeleteColumnOption.IsEnabled);
            Assert.Equal(selection, editor.Selection);

            var outside = LinePointInWindow(CellLine(surface, tableViewModel, 1, 1), window, 0.3d);
            InputTestSupport.Click(window, outside);
            Pump(window);
            Assert.False(tableView.IsOptionsMenuOpen);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
