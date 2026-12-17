using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class FullWidthPageTests
{
    private const double DesktopWidth = 1440d;
    private const double PhoneWidth = 390d;
    private const double DesktopFullWidthPageWidth = DesktopWidth - 192d;
    private const double PhoneFullWidthPageWidth = PhoneWidth - 48d;

    private static Node Paragraph(string text, string? id = null)
    {
        return BlockTestSupport.TextBlock(BlockTypes.Paragraph, text, id: id);
    }

    private static Node Cell(int row, int column, string text)
    {
        return new Node(
            BlockTypes.TableCell,
            Attributes.Empty
                .Set(AttributeKeys.RowPosition, AttributeValue.From(row))
                .Set(AttributeKeys.ColPosition, AttributeValue.From(column)),
            children: [Paragraph(text)],
            id: $"cell-{row}-{column}");
    }

    private static Node Table(double[]? widths = null)
    {
        var attributes = Attributes.Empty
            .Set(AttributeKeys.ColsLen, AttributeValue.From(2))
            .Set(AttributeKeys.RowsLen, AttributeValue.From(2))
            .Set(AttributeKeys.HeaderRow, AttributeValue.From(true));
        if (widths is not null)
        {
            var items = new List<AttributeValue?>();
            foreach (var width in widths)
            {
                items.Add(AttributeValue.From(width));
            }

            attributes = attributes.Set(AttributeKeys.ColumnWidths, AttributeValue.List(items));
        }

        return new Node(
            BlockTypes.Table,
            attributes,
            children:
            [
                Cell(0, 0, "Feature"),
                Cell(0, 1, "Value"),
                Cell(1, 0, "Width"),
                Cell(1, 1, "Wide"),
            ],
            id: "table-id");
    }

    private static Document TableDocument(double[] widths)
    {
        return new Document(new Node(BlockTypes.Page, children: [Table(widths)]));
    }

    private static Node ColumnList()
    {
        return new Node(
            BlockTypes.ColumnList,
            children:
            [
                new Node(BlockTypes.Column, children: [Paragraph("left column text")]),
                new Node(BlockTypes.Column, children: [Paragraph("right column text")]),
            ],
            id: "columns-id");
    }

    private static Node Bookmark()
    {
        return BlockTestSupport.NonTextBlock(
            BlockTypes.Bookmark,
            BlockTestSupport.Attrs(
                (AttributeKeys.Url, "https://example.com/docs"),
                (AttributeKeys.Title, "Example documentation"),
                (AttributeKeys.Description, "A wide link card preview"),
                (AttributeKeys.SiteName, "Example")),
            id: "bookmark-id");
    }

    private static Document RichDocument(bool fullWidth, bool contentEditable = true)
    {
        var attributes = Attributes.Empty
            .Set(AttributeKeys.PageTitle, "Full width page")
            .Set(AttributeKeys.PageIcon, "📝")
            .Set(AttributeKeys.PageCover, "violet");
        if (fullWidth)
        {
            attributes = attributes.Set(AttributeKeys.FullWidth, AttributeValue.From(true));
        }

        if (!contentEditable)
        {
            attributes = attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(false));
        }

        return new Document(new Node(
            BlockTypes.Page,
            attributes,
            children:
            [
                Paragraph("intro paragraph"),
                BlockTestSupport.TextBlock(
                    BlockTypes.Heading,
                    "Section heading",
                    BlockTestSupport.Attrs((AttributeKeys.Level, 2))),
                BlockTestSupport.TextBlock(BlockTypes.Quote, "quoted line"),
                BlockTestSupport.TextBlock(
                    BlockTypes.Code,
                    "var answer = 42;",
                    BlockTestSupport.Attrs((AttributeKeys.Language, "csharp"))),
                BlockTestSupport.TextBlock(BlockTypes.Callout, "callout note"),
                Table(),
                ColumnList(),
                BlockTestSupport.NonTextBlock(BlockTypes.Image, id: "image-id"),
                BlockTestSupport.NonTextBlock(BlockTypes.File, id: "file-id"),
                Bookmark(),
            ]));
    }

    private static Document SimpleDocument(bool fullWidth, string text = "alpha beta gamma")
    {
        var attributes = Attributes.Empty;
        if (fullWidth)
        {
            attributes = attributes.Set(AttributeKeys.FullWidth, AttributeValue.From(true));
        }

        return new Document(new Node(BlockTypes.Page, attributes, children: [Paragraph(text)]));
    }

    private static void Pump(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static T FindClass<T>(Visual root, string className)
        where T : Control
    {
        return Assert.Single(
            root.GetVisualDescendants().OfType<T>(),
            control => control.Classes.Contains(className));
    }

    private static Button FindButton(Visual root, string className)
    {
        return FindClass<Button>(root, className);
    }

    private static Border PageColumn(EditorSurface surface)
    {
        return Assert.Single(
            surface.GetVisualDescendants().OfType<Border>(),
            border => border.Name == "PART_Page");
    }

    private static Border PageBlocks(EditorSurface surface)
    {
        return Assert.Single(
            surface.GetVisualDescendants().OfType<Border>(),
            border => border.Name == "PART_PageBlocks");
    }

    private static Icon IconOf(Control control)
    {
        return Assert.Single(control.GetVisualDescendants().OfType<Icon>());
    }

    private static TextBlock LabelOf(Control control)
    {
        return Assert.Single(
            control.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Classes.Contains("page-control-label"));
    }

    private static Rect RectIn(Control control, Visual relativeTo)
    {
        var topLeft = control.TranslatePoint(default, relativeTo);
        var bottomRight = control.TranslatePoint(
            new Point(control.Bounds.Width, control.Bounds.Height),
            relativeTo);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    private static void ClickControl(Window window, Control control)
    {
        window.UpdateLayout();
        Assert.True(control.Bounds.Width > 0d, $"{control} has zero width");
        Assert.True(control.Bounds.Height > 0d, $"{control} has zero height");
        var center = control.TranslatePoint(
            new Point(control.Bounds.Width / 2d, control.Bounds.Height / 2d),
            window);
        Assert.NotNull(center);
        InputTestSupport.Click(window, center.Value);
        Pump(window);
    }

    private static void HoverHeader(Window window, PageHeaderView header)
    {
        var point = header.TranslatePoint(new Point(80, 16), window);
        Assert.NotNull(point);
        window.MouseMove(point.Value, RawInputModifiers.None);
        Pump(window);
    }

    private static Control BlockView(EditorSurface surface, EditorViewModel editor, int index)
    {
        var view = surface.FindBlockView(editor.Blocks[index]);
        return Assert.IsAssignableFrom<Control>(view);
    }

    private static Rect SelectionRectInView(UnieditorView view)
    {
        Assert.True(view.Surface.TryGetSelectionBounds(out var bounds, ensureLayout: false));
        var topLeft = view.Surface.TranslatePoint(bounds.TopLeft, view);
        var bottomRight = view.Surface.TranslatePoint(bounds.BottomRight, view);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    [AvaloniaFact]
    public void DesktopDefaultKeepsCenteredColumnAndFullWidthStretchesAllBlocksAndCards()
    {
        var editor = new EditorViewModel(RichDocument(fullWidth: false));
        var window = TestThemeSupport.ShowEditor(editor, width: DesktopWidth, height: 1600);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var page = PageColumn(surface);
            var pageBlocks = PageBlocks(surface);

            Assert.Equal(720d, page.MaxWidth);
            Assert.Equal(new Thickness(0), page.Margin);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            var defaultPageOrigin = page.TranslatePoint(default, surface);
            Assert.NotNull(defaultPageOrigin);
            Assert.Equal((DesktopWidth - 720d) / 2d, defaultPageOrigin.Value.X, precision: 1);
            Assert.Equal(new Thickness(0, 16, 0, 80), pageBlocks.Padding);
            Assert.Equal(720d, pageBlocks.Bounds.Width, precision: 1);
            Assert.Equal(720d, surface.RootBlockList!.Bounds.Width, precision: 1);
            var defaultParagraphView = BlockView(surface, editor, 0);
            Assert.Equal(720d, defaultParagraphView.Bounds.Width, precision: 1);
            var defaultTitle = FindClass<TextBox>(header, "page-title");
            Assert.Equal(704d, defaultTitle.Bounds.Width, precision: 1);

            Assert.True(editor.SetFullWidth(true));
            Pump(window);

            Assert.True(double.IsPositiveInfinity(page.MaxWidth));
            Assert.Equal(new Thickness(96, 0, 96, 0), page.Margin);
            Assert.Equal(DesktopFullWidthPageWidth, page.Bounds.Width, precision: 1);
            var pageOrigin = page.TranslatePoint(default, surface);
            Assert.NotNull(pageOrigin);
            Assert.Equal(96d, pageOrigin.Value.X, precision: 1);
            Assert.Equal(DesktopWidth - 96d, pageOrigin.Value.X + page.Bounds.Width, precision: 1);
            Assert.Contains("full-width", page.Classes);
            Assert.DoesNotContain("full-width-compact", page.Classes);

            var cover = FindClass<Border>(header, "page-cover");
            Assert.True(cover.IsVisible);
            Assert.Equal(DesktopFullWidthPageWidth, cover.Bounds.Width, precision: 1);
            Assert.Equal(DesktopFullWidthPageWidth, pageBlocks.Bounds.Width, precision: 1);
            Assert.Equal(DesktopFullWidthPageWidth, surface.RootBlockList.Bounds.Width, precision: 1);

            var title = FindClass<TextBox>(header, "page-title");
            Assert.Equal(DesktopFullWidthPageWidth - 16d, title.Bounds.Width, precision: 1);
            var titleOrigin = title.TranslatePoint(default, surface);
            Assert.NotNull(titleOrigin);
            var firstBlock = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(firstBlock));
            var lineOrigin = line.TranslatePoint(default, surface);
            Assert.NotNull(lineOrigin);
            Assert.Equal(titleOrigin.Value.X - 2d, lineOrigin.Value.X, precision: 1);
            Assert.Equal(96d + 8d, titleOrigin.Value.X, precision: 1);
            Assert.Equal(DesktopFullWidthPageWidth - 12d, line.Bounds.Width, precision: 1);

            for (var i = 0; i < editor.Blocks.Count; i++)
            {
                var view = BlockView(surface, editor, i);
                var rect = RectIn(view, surface);
                Assert.Equal(DesktopFullWidthPageWidth, view.Bounds.Width, precision: 1);
                Assert.Equal(96d, rect.Left, precision: 1);
                Assert.Equal(DesktopWidth - 96d, rect.Right, precision: 1);
            }

            var codeView = Assert.IsType<CodeBlockView>(BlockView(surface, editor, 3));
            var codeCard = FindClass<Border>(codeView, "code-block");
            Assert.Equal(DesktopFullWidthPageWidth - 16d, codeCard.Bounds.Width, precision: 1);

            var calloutView = Assert.IsType<CalloutBlockView>(BlockView(surface, editor, 4));
            var callout = FindClass<Border>(calloutView, "callout");
            Assert.Equal(DesktopFullWidthPageWidth - 16d, callout.Bounds.Width, precision: 1);

            var tableView = Assert.IsType<TableBlockView>(BlockView(surface, editor, 5));
            var tableFrame = Assert.Single(
                tableView.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_Frame");
            var tablePanel = Assert.Single(tableView.GetVisualDescendants().OfType<TableBlockPanel>());
            // The table frame spans the full-width page content width; the default columns
            // stretch proportionally to fill the grid viewport.
            Assert.Equal(DesktopFullWidthPageWidth - 16d, tableFrame.Bounds.Width, precision: 1);
            Assert.Equal(tableView.Bounds.Width - 16d, tableFrame.Bounds.Width, precision: 1);
            Assert.True(tableFrame.Bounds.Width > 1000d, $"table frame width {tableFrame.Bounds.Width}");
            Assert.Equal(tableFrame.Bounds.Width - 2d, tablePanel.LayoutWidth, precision: 1);
            Assert.Equal(tablePanel.LayoutWidth, tablePanel.ViewportWidth, precision: 1);
            Assert.InRange(tablePanel.Bounds.Width, tableFrame.Bounds.Width - 4d, tableFrame.Bounds.Width);
            var tableModel = Assert.IsType<TableBlockViewModel>(editor.Blocks[5]);
            Assert.Equal([220d, 220d], tableModel.ColumnWidths.ToArray());
            Assert.False(tableModel.Node.Attributes.ContainsKey(AttributeKeys.ColumnWidths));
            Assert.True(
                tableView.ScrollViewer.Extent.Width <= tableView.ScrollViewer.Viewport.Width + 1d);

            var columnView = Assert.IsType<ColumnListBlockView>(BlockView(surface, editor, 6));
            var columnPanel = Assert.Single(columnView.GetVisualDescendants().OfType<ColumnListPanel>());
            Assert.Equal(DesktopFullWidthPageWidth - 12d, columnPanel.Bounds.Width, precision: 1);
            Assert.Equal(2, columnPanel.Children.Count);
            Assert.Equal(columnPanel.Children[0].Bounds.Top, columnPanel.Children[1].Bounds.Top, precision: 1);
            Assert.True(columnPanel.Children[0].Bounds.Width > 500d);
            Assert.True(columnPanel.Children[1].Bounds.Left > columnPanel.Children[0].Bounds.Right);

            var imageView = Assert.IsType<ImageBlockView>(BlockView(surface, editor, 7));
            var imageCard = FindClass<Border>(imageView, "file-upload-surface");
            Assert.Equal(DesktopFullWidthPageWidth - 12d, imageCard.Bounds.Width, precision: 1);

            var fileView = Assert.IsType<FileBlockView>(BlockView(surface, editor, 8));
            var fileCard = FindClass<Border>(fileView, "file-upload-surface");
            Assert.Equal(DesktopFullWidthPageWidth - 12d, fileCard.Bounds.Width, precision: 1);

            var linkView = Assert.IsType<LinkCardBlockView>(BlockView(surface, editor, 9));
            var linkCard = FindClass<Button>(linkView, "link-card");
            Assert.Equal(DesktopFullWidthPageWidth - 12d, linkCard.Bounds.Width, precision: 1);

            Assert.True(editor.SetFullWidth(false));
            Pump(window);
            Assert.Equal(720d, page.MaxWidth);
            Assert.Equal(new Thickness(0), page.Margin);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            Assert.DoesNotContain("full-width", page.Classes);
            Assert.Equal(720d, BlockView(surface, editor, 0).Bounds.Width, precision: 1);
            Assert.Equal(704d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal(702d, tablePanel.LayoutWidth, precision: 1);
            Assert.Equal(tablePanel.LayoutWidth, tablePanel.ViewportWidth, precision: 1);
            Assert.Equal([220d, 220d], tableModel.ColumnWidths.ToArray());
            Assert.False(tableModel.Node.Attributes.ContainsKey(AttributeKeys.ColumnWidths));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PageHeaderFullWidthButtonTogglesLivePreservesSelectionFocusUndoAndRedo()
    {
        var document = SimpleDocument(fullWidth: false, "alpha beta gamma");
        var selection = DocumentSelection.Create(new NodePath(0), 1, 4);
        var editor = new EditorViewModel(new EditorState(document, selection));
        var window = TestThemeSupport.ShowEditor(editor, width: DesktopWidth, height: 900);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var page = PageColumn(surface);
            var block = Assert.Single(editor.Blocks);
            var button = FindButton(header, "full-width-button");
            var icon = IconOf(button);
            var label = LabelOf(button);
            var controls = FindClass<FlexPanel>(header, "page-controls");

            Assert.False(editor.IsFullWidth);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            Assert.True(button.IsEnabled);
            Assert.DoesNotContain("active", button.Classes);
            Assert.Equal("Full width", label.Text);
            Assert.Equal(PageHeaderView.FullWidthActionLabel, AutomationProperties.GetName(button));
            Assert.Equal(PageHeaderView.FullWidthActionLabel, ToolTip.GetTip(button));
            Assert.Equal("maximize", icon.IconKey);
            Assert.Equal("Full width", Assert.IsType<PageControlContent>(button.Content).Label);
            Assert.Equal(0d, controls.Opacity, precision: 3);

            HoverHeader(window, header);
            Assert.Equal(1d, controls.Opacity, precision: 3);
            ClickControl(window, button);

            Assert.True(editor.IsFullWidth);
            Assert.Equal(DesktopFullWidthPageWidth, page.Bounds.Width, precision: 1);
            Assert.Equal(AttributeValue.From(true), editor.State.Document.Root.Attributes.Get(AttributeKeys.FullWidth));
            Assert.Equal(selection, editor.State.Selection);
            Assert.Same(block, Assert.Single(editor.Blocks));
            Assert.True(surface.IsFocused);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);
            Assert.Contains("active", button.Classes);
            Assert.Equal("minimize", icon.IconKey);
            Assert.Equal("Default width", label.Text);
            Assert.Equal(PageHeaderView.DefaultWidthActionLabel, AutomationProperties.GetName(button));
            Assert.Equal(PageHeaderView.DefaultWidthActionLabel, ToolTip.GetTip(button));
            Assert.Equal("Default width", Assert.IsType<PageControlContent>(button.Content).Label);
            Assert.Equal(Color.Parse("#FF2383E2"), Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground).Color);
            Assert.Equal(Color.Parse("#FF2383E2"), Assert.IsAssignableFrom<ISolidColorBrush>(label.Foreground).Color);

            editor.UndoCommand.Execute(null);
            Pump(window);

            Assert.False(editor.IsFullWidth);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            Assert.False(editor.State.Document.Root.Attributes.ContainsKey(AttributeKeys.FullWidth));
            Assert.DoesNotContain("active", button.Classes);
            Assert.Equal("maximize", icon.IconKey);
            Assert.Equal("Full width", label.Text);
            Assert.Equal(PageHeaderView.FullWidthActionLabel, AutomationProperties.GetName(button));
            Assert.Equal(selection, editor.State.Selection);

            editor.RedoCommand.Execute(null);
            Pump(window);

            Assert.True(editor.IsFullWidth);
            Assert.Equal(DesktopFullWidthPageWidth, page.Bounds.Width, precision: 1);
            Assert.Contains("active", button.Classes);
            Assert.Equal("minimize", icon.IconKey);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.False(editor.IsFullWidth);
            HoverHeader(window, header);
            ClickControl(window, button);
            Assert.True(editor.IsFullWidth);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(selection, editor.State.Selection);
            Assert.True(surface.IsFocused);

            HoverHeader(window, header);
            ClickControl(window, button);
            Assert.False(editor.IsFullWidth);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            Assert.False(editor.State.Document.Root.Attributes.ContainsKey(AttributeKeys.FullWidth));
            Assert.Equal(selection, editor.State.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void FullWidthHeaderControlDisablesWhenPageOrHostIsNonEditable()
    {
        var document = RichDocument(fullWidth: false);
        var editor = new EditorViewModel(document);
        var window = TestThemeSupport.ShowEditor(editor, width: DesktopWidth, height: 1000);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var page = PageColumn(surface);
            var button = FindButton(header, "full-width-button");

            Assert.True(button.IsEnabled);
            Assert.True(editor.SetPageContentEditable(false));
            Pump(window);
            Assert.False(button.IsEnabled);
            Assert.False(editor.SetFullWidth(true));
            Assert.False(editor.IsFullWidth);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);

            Assert.True(editor.SetPageContentEditable(true));
            Pump(window);
            Assert.True(button.IsEnabled);
            editor.IsEditable = false;
            Pump(window);
            Assert.False(button.IsEnabled);
            Assert.False(editor.SetFullWidth(true));
            Assert.False(editor.ToggleFullWidth());
            Assert.Equal(720d, page.Bounds.Width, precision: 1);

            editor.IsEditable = true;
            Pump(window);
            Assert.True(button.IsEnabled);
            editor.ReplaceDocument(RichDocument(fullWidth: true, contentEditable: false));
            Pump(window);
            Assert.True(editor.IsFullWidth);
            Assert.Equal(DesktopFullWidthPageWidth, page.Bounds.Width, precision: 1);
            Assert.False(button.IsEnabled);
            Assert.Contains("active", button.Classes);
            Assert.Equal("minimize", IconOf(button).IconKey);
            Assert.Equal("Default width", LabelOf(button).Text);
            Assert.False(editor.SetFullWidth(false));
            Assert.True(editor.IsFullWidth);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PhoneFullWidthUsesCompactMarginsWrapsTitleAndControlsAndAvoidsOverflow()
    {
        var editor = new EditorViewModel(RichDocument(fullWidth: false));
        var window = TestThemeSupport.ShowEditor(editor, width: PhoneWidth, height: 1400);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var page = PageColumn(surface);
            Assert.Equal(PhoneWidth, page.Bounds.Width, precision: 1);

            Assert.True(editor.SetFullWidth(true));
            Pump(window);

            Assert.Equal(new Thickness(24, 0, 24, 0), page.Margin);
            Assert.Equal(PhoneFullWidthPageWidth, page.Bounds.Width, precision: 1);
            var pageOrigin = page.TranslatePoint(default, surface);
            Assert.NotNull(pageOrigin);
            Assert.Equal(24d, pageOrigin.Value.X, precision: 1);
            Assert.Equal(PhoneWidth - 24d, pageOrigin.Value.X + page.Bounds.Width, precision: 1);
            Assert.Contains("full-width", page.Classes);
            Assert.Contains("full-width-compact", page.Classes);

            var cover = FindClass<Border>(header, "page-cover");
            Assert.Equal(PhoneFullWidthPageWidth, cover.Bounds.Width, precision: 1);
            var pageBlocks = PageBlocks(surface);
            Assert.Equal(PhoneFullWidthPageWidth, pageBlocks.Bounds.Width, precision: 1);
            Assert.Contains("compact", page.Classes);
            Assert.Equal(new Thickness(18, 16, 18, 80), pageBlocks.Padding);
            Assert.Equal(PhoneFullWidthPageWidth - 36d, surface.RootBlockList!.Bounds.Width, precision: 1);

            var title = FindClass<TextBox>(header, "page-title");
            Assert.True(title.Bounds.Height > 48d, $"expected wrapped title, height {title.Bounds.Height}");
            Assert.Equal(PhoneFullWidthPageWidth - 48d, title.Bounds.Width, precision: 1);
            var titleRect = RectIn(title, surface);
            Assert.True(titleRect.Left >= 24d);
            Assert.True(titleRect.Right <= PhoneWidth - 24d + 0.5d);

            for (var i = 0; i < editor.Blocks.Count; i++)
            {
                var view = BlockView(surface, editor, i);
                var rect = RectIn(view, surface);
                Assert.Equal(PhoneFullWidthPageWidth - 36d, view.Bounds.Width, precision: 1);
                Assert.Equal(24d + 18d, rect.Left, precision: 1);
                Assert.True(rect.Right <= PhoneWidth - 24d - 18d + 0.5d);
            }

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(paragraph));
            Assert.Equal(PhoneFullWidthPageWidth - 48d, line.Bounds.Width, precision: 1);
            Assert.True(line.Bounds.Right <= surface.RootBlockList.Bounds.Width - 6d + 0.5d);

            var columnView = Assert.IsType<ColumnListBlockView>(BlockView(surface, editor, 6));
            var columnPanel = Assert.Single(columnView.GetVisualDescendants().OfType<ColumnListPanel>());
            Assert.True(columnPanel.Children[0].Bounds.Top < columnPanel.Children[1].Bounds.Top);

            var phoneTableView = Assert.IsType<TableBlockView>(BlockView(surface, editor, 5));
            var phoneTableFrame = Assert.Single(
                phoneTableView.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_Frame");
            var phoneTablePanel = Assert.Single(phoneTableView.GetVisualDescendants().OfType<TableBlockPanel>());
            Assert.Equal(PhoneFullWidthPageWidth - 36d - 32d, phoneTableFrame.Bounds.Width, precision: 1);
            Assert.Equal(272d, phoneTablePanel.ViewportWidth, precision: 1);
            Assert.Equal(441d, phoneTablePanel.LayoutWidth, precision: 1);
            Assert.Equal([220d, 220d], Assert.IsType<TableBlockViewModel>(editor.Blocks[5]).ColumnWidths.ToArray());
            Assert.Equal(ScrollBarVisibility.Disabled, phoneTableView.ScrollViewer.VerticalScrollBarVisibility);
            Assert.True(
                phoneTableView.ScrollViewer.Extent.Width > phoneTableView.ScrollViewer.Viewport.Width + 100d);

            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.True(
                scrollViewer.Extent.Width <= PhoneWidth + 0.5d,
                $"scroll extent width {scrollViewer.Extent.Width}");

            HoverHeader(window, header);
            var controls = FindClass<FlexPanel>(header, "page-controls");
            Assert.Equal(1d, controls.Opacity, precision: 3);
            Assert.True(controls.Bounds.Height > 28d, $"expected wrapped controls, height {controls.Bounds.Height}");
            var controlsRect = RectIn(controls, surface);
            Assert.True(controlsRect.Left >= 0d, $"controls left {controlsRect.Left}");
            Assert.True(
                controlsRect.Right <= PhoneWidth + 0.5d,
                $"controls right {controlsRect.Right}");
            foreach (var controlButton in controls.GetVisualDescendants().OfType<Button>().Where(b => b.IsVisible))
            {
                var buttonRect = RectIn(controlButton, surface);
                Assert.True(buttonRect.Left >= 0d, $"{controlButton.Name} left {buttonRect.Left}");
                Assert.True(
                    buttonRect.Right <= PhoneWidth + 0.5d,
                    $"{controlButton.Name} right {buttonRect.Right}");
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static ResourceDictionary FullWidthTokenOverrides()
    {
        return new ResourceDictionary
        {
            ["UnieditorPageFullWidthMargin"] = new Thickness(80, 0, 80, 0),
            ["UnieditorPageFullWidthCompactMargin"] = new Thickness(16, 0, 16, 0),
            ["UnieditorPageFullWidthBreakpoint"] = 1000d,
        };
    }

    [AvaloniaFact]
    public void FullWidthLayoutReadsTokenOverridesAndSurvivesThemeSwitch()
    {
        var desktopEditor = new EditorViewModel(RichDocument(fullWidth: true));
        var desktopWindow = TestThemeSupport.ShowEditor(
            desktopEditor,
            width: 1200,
            height: 900,
            overrides: FullWidthTokenOverrides());
        try
        {
            Pump(desktopWindow);
            var desktopSurface = Assert.IsType<EditorSurface>(desktopWindow.Content);
            var desktopHeader = Assert.IsType<PageHeaderView>(desktopSurface.PageHeader);
            var desktopPage = PageColumn(desktopSurface);
            Assert.Equal(new Thickness(80, 0, 80, 0), desktopPage.Margin);
            Assert.Equal(1040d, desktopPage.Bounds.Width, precision: 1);
            Assert.Contains("full-width", desktopPage.Classes);
            Assert.DoesNotContain("full-width-compact", desktopPage.Classes);

            desktopWindow.RequestedThemeVariant = ThemeVariant.Dark;
            Pump(desktopWindow);
            Assert.Equal(1040d, desktopPage.Bounds.Width, precision: 1);
            var button = FindButton(desktopHeader, "full-width-button");
            Assert.Contains("active", button.Classes);
            Assert.Equal(
                Color.Parse("#FF2383E2"),
                Assert.IsAssignableFrom<ISolidColorBrush>(IconOf(button).Foreground).Color);

            desktopWindow.RequestedThemeVariant = ThemeVariant.Light;
            Pump(desktopWindow);
            Assert.Equal(1040d, desktopPage.Bounds.Width, precision: 1);
            Assert.Contains("active", button.Classes);
        }
        finally
        {
            desktopWindow.Close();
            desktopEditor.Dispose();
        }

        var compactEditor = new EditorViewModel(RichDocument(fullWidth: true));
        var compactWindow = TestThemeSupport.ShowEditor(
            compactEditor,
            width: 900,
            height: 900,
            overrides: FullWidthTokenOverrides());
        try
        {
            Pump(compactWindow);
            var compactSurface = Assert.IsType<EditorSurface>(compactWindow.Content);
            var compactPage = PageColumn(compactSurface);
            Assert.Equal(new Thickness(16, 0, 16, 0), compactPage.Margin);
            Assert.Equal(868d, compactPage.Bounds.Width, precision: 1);
            Assert.Contains("full-width-compact", compactPage.Classes);
        }
        finally
        {
            compactWindow.Close();
            compactEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SurfaceTracksFullWidthAcrossEditorSwapsAndDocumentReplacements()
    {
        var firstEditor = new EditorViewModel(RichDocument(fullWidth: false));
        var secondEditor = new EditorViewModel(RichDocument(fullWidth: true));
        var savedWideDocument = secondEditor.State.Document;
        Assert.True(savedWideDocument.Root.Attributes.GetBool(AttributeKeys.FullWidth));
        var surface = new EditorSurface { Editor = firstEditor };
        var window = TestThemeSupport.ShowSurface(surface, width: DesktopWidth, height: 1100);
        try
        {
            Pump(window);
            var page = PageColumn(surface);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            Assert.DoesNotContain("full-width", page.Classes);

            surface.Editor = secondEditor;
            Pump(window);
            Assert.Equal(DesktopFullWidthPageWidth, page.Bounds.Width, precision: 1);
            Assert.Contains("full-width", page.Classes);
            Assert.DoesNotContain("full-width-compact", page.Classes);

            Assert.True(secondEditor.SetFullWidth(false));
            Pump(window);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            Assert.DoesNotContain("full-width", page.Classes);

            secondEditor.ReplaceDocument(savedWideDocument);
            Pump(window);
            Assert.True(secondEditor.IsFullWidth);
            Assert.Equal(DesktopFullWidthPageWidth, page.Bounds.Width, precision: 1);
            Assert.Contains("full-width", page.Classes);

            secondEditor.ReplaceDocument(SimpleDocument(fullWidth: false, text: "Centered"));
            Pump(window);
            Assert.False(secondEditor.IsFullWidth);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);

            surface.Editor = null;
            Pump(window);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            Assert.DoesNotContain("full-width", page.Classes);
        }
        finally
        {
            window.Close();
            firstEditor.Dispose();
            secondEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TableFillsCurrentColumnAcrossDefaultFullWidthAndWindowResizeWithoutChangingStoredWidths()
    {
        var editor = new EditorViewModel(TableDocument([200d, 300d]));
        var window = TestThemeSupport.ShowEditor(editor, width: DesktopWidth, height: 900);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(table));
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var scroll = tableView.ScrollViewer;
            Assert.Equal([200d, 300d], table.ColumnWidths.ToArray());
            Assert.True(TableColumnSizing.TryGetStoredWidths(table.Node.Attributes, 2, out var stored));
            Assert.Equal([200d, 300d], stored);
            Assert.Equal(702d, panel.ViewportWidth, precision: 1);
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
            Assert.Equal(704d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal(280.4d, panel.EffectiveWidths[0], precision: 1);
            Assert.Equal(420.6d, panel.EffectiveWidths[1], precision: 1);
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1d);

            Assert.True(editor.SetFullWidth(true));
            Pump(window);
            Assert.True(editor.IsFullWidth);
            Assert.Equal([200d, 300d], table.ColumnWidths.ToArray());
            Assert.True(TableColumnSizing.TryGetStoredWidths(table.Node.Attributes, 2, out stored));
            Assert.Equal([200d, 300d], stored);
            Assert.Equal(1230d, panel.ViewportWidth, precision: 1);
            Assert.Equal(1230d, panel.LayoutWidth, precision: 1);
            Assert.Equal(1232d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal(
                tableView.Bounds.Width - tableView.Frame.Margin.Left - tableView.Frame.Margin.Right,
                tableView.Frame.Bounds.Width,
                precision: 1);
            Assert.Equal(491.6d, panel.EffectiveWidths[0], precision: 1);
            Assert.Equal(737.4d, panel.EffectiveWidths[1], precision: 1);
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1d);

            window.Width = DesktopWidth - 240d;
            Pump(window);
            Assert.Equal(990d, panel.ViewportWidth, precision: 1);
            Assert.Equal(990d, panel.LayoutWidth, precision: 1);
            Assert.Equal(992d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal([200d, 300d], table.ColumnWidths.ToArray());
            Assert.True(TableColumnSizing.TryGetStoredWidths(table.Node.Attributes, 2, out stored));
            Assert.Equal([200d, 300d], stored);
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1d);

            Assert.True(editor.SetFullWidth(false));
            Pump(window);
            Assert.Equal(702d, panel.ViewportWidth, precision: 1);
            Assert.Equal(702d, panel.LayoutWidth, precision: 1);
            Assert.Equal(704d, tableView.Frame.Bounds.Width, precision: 1);
            Assert.Equal([200d, 300d], table.ColumnWidths.ToArray());
            Assert.True(TableColumnSizing.TryGetStoredWidths(table.Node.Attributes, 2, out stored));
            Assert.Equal([200d, 300d], stored);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void OverflowingTablePreservesHorizontalScrollOffsetAcrossFullWidthToggle()
    {
        var editor = new EditorViewModel(TableDocument([800d, 800d]));
        var window = TestThemeSupport.ShowEditor(editor, width: DesktopWidth, height: 900);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var table = Assert.IsType<TableBlockViewModel>(Assert.Single(editor.Blocks));
            var tableView = Assert.IsType<TableBlockView>(surface.FindBlockView(table));
            var panel = Assert.IsType<TableBlockPanel>(tableView.Panel);
            var scroll = tableView.ScrollViewer;
            Assert.Equal(1601d, panel.LayoutWidth, precision: 1);
            Assert.Equal(702d, panel.ViewportWidth, precision: 1);
            Assert.Equal(ScrollBarVisibility.Auto, scroll.HorizontalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Disabled, scroll.VerticalScrollBarVisibility);
            scroll.Offset = new Vector(300d, 0d);
            Pump(window);
            Assert.Equal(300d, scroll.Offset.X, precision: 1);
            Assert.Equal(0d, scroll.Offset.Y);

            Assert.True(editor.SetFullWidth(true));
            Pump(window);
            Assert.Equal(1230d, panel.ViewportWidth, precision: 1);
            Assert.Equal(1601d, panel.LayoutWidth, precision: 1);
            Assert.Equal([800d, 800d], table.ColumnWidths.ToArray());
            Assert.Equal(300d, scroll.Offset.X, precision: 1);
            Assert.Equal(0d, scroll.Offset.Y);

            Assert.True(editor.SetFullWidth(false));
            Pump(window);
            Assert.Equal(702d, panel.ViewportWidth, precision: 1);
            Assert.Equal(300d, scroll.Offset.X, precision: 1);
            Assert.Equal([800d, 800d], table.ColumnWidths.ToArray());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void FullWidthOverlaysAlignGutterToolbarAndDropGuidesWithWideBlocks()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            Attributes.Empty.Set(AttributeKeys.FullWidth, AttributeValue.From(true)),
            children:
            [
                Paragraph("alpha bravo charlie delta"),
                Paragraph("second target paragraph"),
            ]));
        var selection = DocumentSelection.Create(new NodePath(0), 2, 11);
        var editor = new EditorViewModel(new EditorState(document, selection));
        var view = new UnieditorView { Editor = editor };
        var window = TestThemeSupport.ShowView(view, width: DesktopWidth, height: 900);
        try
        {
            Pump(window);
            InputTestSupport.FocusSurface(view.Surface);
            Pump(window);
            var page = PageColumn(view.Surface);
            Assert.Equal(DesktopFullWidthPageWidth, page.Bounds.Width, precision: 1);

            var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var firstRect = BlockOverlayTestSupport.BlockRectInView(view, first);
            var secondRect = BlockOverlayTestSupport.BlockRectInView(view, second);
            Assert.Equal(96d, firstRect.Left, precision: 1);
            Assert.Equal(DesktopWidth - 96d, firstRect.Right, precision: 1);
            Assert.Equal(firstRect.Width, secondRect.Width, precision: 1);

            Assert.True(editor.Toolbar.IsVisible);
            var selectionRect = SelectionRectInView(view);
            var toolbarRect = RectIn(view.ToolbarView, view);
            Assert.True(selectionRect.Left >= firstRect.Left);
            Assert.True(toolbarRect.Width > 0d && toolbarRect.Height > 0d);
            Assert.InRange(toolbarRect.Left, 0d, DesktopWidth);
            Assert.True(toolbarRect.Right <= DesktopWidth + 0.5d);
            var centeredLeft = selectionRect.Center.X - toolbarRect.Width / 2d;
            var expectedToolbarLeft = Math.Clamp(centeredLeft, 4d, DesktopWidth - 4d - toolbarRect.Width);
            Assert.Equal(expectedToolbarLeft, toolbarRect.Left, precision: 1);
            Assert.True(
                toolbarRect.Bottom <= selectionRect.Top + 0.01d ||
                toolbarRect.Top >= selectionRect.Bottom - 0.01d);

            BlockOverlayTestSupport.HoverBlock(window, view, first);
            Assert.True(view.IsGutterVisible);
            Assert.Same(first, view.GutterBlock);
            var plusRect = RectIn(view.GutterPlusButton, view);
            var dragRect = RectIn(view.GutterDragHandle, view);
            Assert.Equal(firstRect.Left - 52d, plusRect.Left, precision: 1);
            Assert.Equal(firstRect.Left - 28d, dragRect.Left, precision: 1);
            Assert.True(plusRect.Left >= 0d);
            Assert.InRange(plusRect.Right, 0d, DesktopWidth);

            var dropPoint = new Point(secondRect.Left + 4d, secondRect.Bottom - 4d);
            window.MouseDown(
                BlockOverlayTestSupport.WindowPoint(view, window, dragRect.Center),
                MouseButton.Left,
                RawInputModifiers.None);
            Pump(window);
            window.MouseMove(
                BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                RawInputModifiers.LeftMouseButton);
            Pump(window);

            Assert.True(view.IsDropIndicatorVisible);
            var indicatorRect = RectIn(view.DropTargetRow!.DropIndicator, view);
            Assert.Equal(secondRect.Left, indicatorRect.Left, precision: 1);
            Assert.Equal(secondRect.Width, indicatorRect.Width, precision: 1);
            Assert.Equal(secondRect.Bottom - 2d, indicatorRect.Top, precision: 1);
            Assert.Equal(2d, indicatorRect.Height, precision: 1);
            Assert.True(indicatorRect.Bottom <= secondRect.Bottom + 0.5d);
            Assert.True(indicatorRect.Right <= DesktopWidth + 0.5d);

            window.MouseUp(
                BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                MouseButton.Left,
                RawInputModifiers.None);
            Pump(window);
            Assert.False(view.IsDropIndicatorVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
