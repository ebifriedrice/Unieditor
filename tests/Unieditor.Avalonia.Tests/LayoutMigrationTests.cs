using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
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
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class LayoutMigrationTests
{
    private static void Pump(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static Document HeaderDocument(params Node[] blocks)
    {
        var attributes = Attributes.Empty
            .Set(AttributeKeys.PageTitle, "Layout matrix")
            .Set(AttributeKeys.PageIcon, "📝")
            .Set(AttributeKeys.PageCover, "violet");
        return new Document(new Node(
            BlockTypes.Page,
            attributes,
            children: blocks.Length == 0
                ? [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")]
                : blocks));
    }

    private static EditorViewModel EditorFor(Document document)
    {
        return new EditorViewModel(
            new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
    }

    private static Window ShowControl(
        Control content,
        double width = 800,
        double height = 600,
        ResourceDictionary? overrides = null)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = ThemeVariant.Light,
            Content = content,
        };
        TestThemeSupport.ApplyTheme(window, overrides);
        window.Show();
        Pump(window);
        return window;
    }

    private static T FindClass<T>(Visual root, string className)
        where T : Control
    {
        return Assert.Single(
            root.GetVisualDescendants().OfType<T>(),
            control => control.Classes.Contains(className));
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

    [AvaloniaTheory]
    [InlineData(320d)]
    [InlineData(360d)]
    [InlineData(390d)]
    [InlineData(411d)]
    [InlineData(640d)]
    [InlineData(641d)]
    [InlineData(900d)]
    [InlineData(960d)]
    [InlineData(961d)]
    [InlineData(1100d)]
    [InlineData(1440d)]
    public void PageShellAndHeaderHoldAcrossBreakpointMatrix(double width)
    {
        var editor = EditorFor(HeaderDocument());
        var window = TestThemeSupport.ShowEditor(editor, width: width, height: 900);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var page = FindClass<Border>(surface, "page-column");
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var cover = FindClass<Border>(header, "page-cover");
            var icon = FindClass<Button>(header, "page-icon-button");
            var title = FindClass<TextBox>(header, "page-title");
            var controls = FindClass<FlexPanel>(header, "page-controls");
            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var paragraphView = Assert.IsAssignableFrom<Control>(surface.FindBlockView(paragraph));
            var pageLayout = FindClass<TwelveColumnGrid>(surface, "page-layout");
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);

            bool compact = width < 640d;
            double pageWidth = Math.Min(720d, width);
            var pageOrigin = page.TranslatePoint(default, surface);
            Assert.NotNull(pageOrigin);
            double pageLeft = pageOrigin.Value.X;
            double headerInset = compact ? 24d : 8d;
            bool lanesCollapsed = compact || pageLeft + 0.5d < 52d;

            Assert.Equal(720d, page.MaxWidth);
            Assert.Equal(pageWidth, page.Bounds.Width, precision: 1);
            Assert.InRange(Math.Abs(pageLeft - (width - pageWidth) / 2d), 0d, 1d);
            Assert.Equal(compact, page.Classes.Contains("compact"));
            Assert.Equal(lanesCollapsed, page.Classes.Contains("block-controls-collapsed"));
            Assert.Equal(new Thickness(compact ? 18d : 0d, 16d, compact ? 18d : 0d, 80d),
                FindClass<Border>(surface, "page-blocks").Padding);

            Assert.Equal(pageWidth, cover.Bounds.Width, precision: 1);
            Assert.Equal(180d, cover.Bounds.Height, precision: 1);
            Assert.Equal(pageWidth, header.Bounds.Width, precision: 1);

            var iconOrigin = icon.TranslatePoint(default, surface);
            Assert.NotNull(iconOrigin);
            Assert.Equal(pageLeft + headerInset, iconOrigin.Value.X, precision: 1);
            Assert.Equal(180d - 32d, iconOrigin.Value.Y, precision: 1);
            Assert.Equal(180d, iconOrigin.Value.Y + icon.Bounds.Height / 2d, precision: 1);
            Assert.True(icon.Margin.Top >= 0d && icon.Margin.Bottom >= 0d);

            var titleOrigin = title.TranslatePoint(default, surface);
            Assert.NotNull(titleOrigin);
            Assert.Equal(pageLeft + headerInset, titleOrigin.Value.X, precision: 1);
            Assert.Equal(180d + 48d, titleOrigin.Value.Y, precision: 1);
            Assert.Equal(pageWidth - headerInset * 2d, title.Bounds.Width, precision: 1);
            Assert.Equal(180d + 96d, header.Bounds.Height, precision: 1);

            Assert.Equal(FlexDirection.Row, controls.Direction);
            Assert.Equal(FlexWrap.Wrap, controls.Wrap);
            Assert.Equal(compact ? new Thickness(0, 8, 8, 4) : new Thickness(0, 10, 12, 0), controls.Margin);
            Assert.Equal(0d, controls.Opacity, precision: 3);
            var controlsRect = RectIn(controls, surface);
            Assert.True(controlsRect.Left >= -0.5d, $"{width}: controls left {controlsRect.Left}");
            Assert.True(controlsRect.Right <= width + 0.5d, $"{width}: controls right {controlsRect.Right}");
            foreach (var button in controls.Children.OfType<Button>().Where(button => button.IsVisible))
            {
                var rect = RectIn(button, surface);
                Assert.True(rect.Left >= -0.5d, $"{width}: {button.Name} left {rect.Left}");
                Assert.True(rect.Right <= width + 0.5d, $"{width}: {button.Name} right {rect.Right}");
            }

            Assert.Equal(12, pageLayout.ColumnDefinitions.Count);
            Assert.Equal(pageWidth, pageLayout.Bounds.Width, precision: 1);
            var expectedBreakpoint = pageWidth < 640d
                ? "layout-narrow"
                : pageWidth < 960d
                    ? "layout-compact"
                    : "layout-wide";
            Assert.Contains(expectedBreakpoint, pageLayout.Classes);

            Assert.Equal(pageWidth - (compact ? 36d : 0d), paragraphView.Bounds.Width, precision: 1);
            var blockRect = RectIn(paragraphView, surface);
            Assert.Equal(pageLeft + (compact ? 18d : 0d), blockRect.Left, precision: 1);
            Assert.True(scrollViewer.Extent.Width <= width + 0.5d,
                $"{width}: scroll extent width {scrollViewer.Extent.Width}");
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PageHeaderTokenOverridesUpdateRowsMarginsAndSpacingAtRuntime()
    {
        var editor = EditorFor(HeaderDocument());
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var headerRoot = FindClass<Grid>(header, "page-header");
            var body = FindClass<Border>(header, "page-header-body");
            var title = FindClass<TextBox>(header, "page-title");
            Assert.Equal(16d, headerRoot.RowSpacing);
            Assert.Equal(new Thickness(8, 0, 8, 0), body.Margin);
            Assert.Equal(704d, title.Bounds.Width, precision: 1);
            Assert.Equal(228d, title.TranslatePoint(default, surface)!.Value.Y, precision: 1);

            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                ["UnieditorPageHeaderContentSpacing"] = 24d,
                ["UnieditorPageHeaderBodyMargin"] = new Thickness(12, 0, 12, 0),
                ["UnieditorPageMaxWidth"] = 600d,
            });
            Pump(window);

            var page = FindClass<Border>(surface, "page-column");
            Assert.Equal(600d, page.Bounds.Width, precision: 1);
            Assert.Equal(24d, headerRoot.RowSpacing);
            Assert.Equal(new Thickness(12, 0, 12, 0), body.Margin);
            Assert.Equal(576d, title.Bounds.Width, precision: 1);
            Assert.Equal(236d, title.TranslatePoint(default, surface)!.Value.Y, precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BlockLayoutsUseGridAndFlexContainersAndHonorSpacingTokens()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "leaf"),
            BlockTestSupport.TextBlock(
                BlockTypes.Paragraph,
                "parent",
                children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "child")]),
            BlockTestSupport.TextBlock(
                BlockTypes.Math,
                string.Empty,
                BlockTestSupport.Attrs((AttributeKeys.Latex, "x^2"))),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Bookmark,
                BlockTestSupport.Attrs(
                    (AttributeKeys.Url, "https://example.com"),
                    (AttributeKeys.Title, "Example"))),
            BlockTestSupport.TextBlock(
                BlockTypes.Code,
                "var x = 1;",
                BlockTestSupport.Attrs((AttributeKeys.Language, "csharp"))),
            BlockTestSupport.NonTextBlock(BlockTypes.Image, id: "image-id"));
        var editor = EditorFor(document);
        var overrides = new ResourceDictionary
        {
            ["UnieditorBlockSpacing"] = 6d,
            ["UnieditorLinkCardTextSpacing"] = 9d,
        };
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 900, overrides: overrides);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            var leaf = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var parent = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var leafView = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(leaf));
            var parentView = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(parent));
            var leafLayout = Assert.IsType<Grid>(leafView.Content);
            var parentLayout = Assert.IsType<Grid>(parentView.Content);
            Assert.Equal(0d, leafLayout.RowSpacing);
            Assert.Equal(6d, parentLayout.RowSpacing);
            Assert.Contains("has-children", parentView.Classes);
            Assert.DoesNotContain("has-children", leafView.Classes);
            var leafLine = Assert.IsType<RichTextLine>(surface.FindLine(leaf));
            Assert.Equal(leafView.Bounds.Width - 12d, leafLine.Bounds.Width, precision: 1);

            var mathView = Assert.IsType<MathBlockView>(surface.FindBlockView(editor.Blocks[2]));
            var mathLayout = FindClass<FlexPanel>(mathView, "math-layout");
            Assert.Equal(FlexDirection.Column, mathLayout.Direction);
            Assert.Equal(6d, mathLayout.RowSpacing);
            var mathActions = FindClass<FlexPanel>(mathView, "math-editor-actions");
            Assert.Equal(FlexDirection.Row, mathActions.Direction);
            Assert.Equal(FlexWrap.Wrap, mathActions.Wrap);

            var linkView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(editor.Blocks[3]));
            var linkText = FindClass<FlexPanel>(linkView, "link-card-text");
            Assert.Equal(FlexDirection.Column, linkText.Direction);
            Assert.Equal(9d, linkText.RowSpacing);

            var codeView = Assert.IsType<CodeBlockView>(surface.FindBlockView(editor.Blocks[4]));
            var codeLanguage = FindClass<FlexPanel>(codeView, "code-language-button-content");
            Assert.Equal(FlexDirection.Row, codeLanguage.Direction);
            Assert.Equal(4d, codeLanguage.ColumnSpacing);

            var imageView = Assert.IsType<ImageBlockView>(surface.FindBlockView(editor.Blocks[5]));
            var fileLayout = FindClass<FlexPanel>(imageView, "file-block-layout");
            Assert.Equal(FlexDirection.Column, fileLayout.Direction);
            Assert.Equal(0d, fileLayout.RowSpacing);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MobileSheetsMenusAndDemoBarExpressFlexLayoutWithoutConcreteTypeAssumptions()
    {
        var (window, view, editor) = MobileTestSupport.ShowPhone(["alpha", "bravo"]);
        try
        {
            MobileTestSupport.TouchTapSurface(window, view, 0, 0.3);
            MobileTestSupport.Pump(window);
            var toolbar = view.MobileToolbarView;
            var actions = FindClass<FlexPanel>(toolbar, "mobile-toolbar-actions");
            Assert.Equal(FlexDirection.Row, actions.Direction);
            Assert.Equal(FlexWrap.NoWrap, actions.Wrap);
            Assert.Equal(2d, actions.ColumnSpacing);
            var formatPanel = FindClass<FlexPanel>(toolbar, "mobile-toolbar-format-panel");
            Assert.Equal(FlexDirection.Row, formatPanel.Direction);

            MobileTestSupport.TouchTapToolbarButton(window, view, "Insert block");
            Assert.True(view.IsMobileSheetOpen);
            var rows = Assert.IsType<FlexPanel>(view.MobileSheetView.RowsPanel);
            Assert.Equal(FlexDirection.Column, rows.Direction);
            Assert.Equal(0d, rows.RowSpacing);
            var row = MobileTestSupport.SheetRow(view, "Heading 2");
            Assert.NotEmpty(row.GetVisualDescendants().OfType<Grid>());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }

        var menuWindow = ShowControl(new BlockInsertMenuView
        {
            Menu = new BlockInsertMenuViewModel(),
        });
        try
        {
            var menuView = Assert.IsType<BlockInsertMenuView>(menuWindow.Content);
            Assert.IsType<FlexPanel>(menuView.RowsPanel);
            Assert.Equal(FlexDirection.Column, menuView.RowsPanel.Direction);
            Assert.Equal(1d, menuView.RowsPanel.RowSpacing);
            var rowTexts = menuView.GetVisualDescendants()
                .OfType<FlexPanel>()
                .Where(panel => panel.Classes.Contains("menu-row-text"))
                .ToList();
            Assert.NotEmpty(rowTexts);
            Assert.All(rowTexts, rowText => Assert.Equal(FlexDirection.Column, rowText.Direction));

            menuWindow.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                ["UnieditorOverlayRowSpacing"] = 5d,
            });
            Pump(menuWindow);
            Assert.Equal(5d, menuView.RowsPanel.RowSpacing);
        }
        finally
        {
            menuWindow.Close();
        }

        var actionMenuWindow = ShowControl(new TableActionMenuView());
        try
        {
            var actionMenuView = Assert.IsType<TableActionMenuView>(actionMenuWindow.Content);
            Assert.IsType<FlexPanel>(actionMenuView.RowsPanel);
            Assert.Equal(FlexDirection.Column, actionMenuView.RowsPanel.Direction);
        }
        finally
        {
            actionMenuWindow.Close();
        }

        var actionSheetWindow = ShowControl(new TableActionSheetView());
        try
        {
            var actionSheetView = Assert.IsType<TableActionSheetView>(actionSheetWindow.Content);
            Assert.IsType<FlexPanel>(actionSheetView.RowsPanel);
            Assert.Equal(FlexDirection.Column, actionSheetView.RowsPanel.Direction);
        }
        finally
        {
            actionSheetWindow.Close();
        }

        var selectionEditor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "hello world")),
            new NodePath(0),
            0);
        selectionEditor.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 5));
        var selectionView = new UnieditorView { Editor = selectionEditor };
        var selectionWindow = TestThemeSupport.ShowView(selectionView, 900, 600);
        try
        {
            Pump(selectionWindow);
            var toolbar = selectionView.ToolbarView;
            var groups = FindClass<FlexPanel>(toolbar, "toolbar-groups");
            Assert.Equal(FlexDirection.Row, groups.Direction);
            Assert.Equal(4d, groups.ColumnSpacing);
        }
        finally
        {
            selectionWindow.Close();
            selectionEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SimpleDocumentUsesOnlyDeclarativeLayoutPanelsOutsideAllowedCustomPanels()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.BulletedList, "bullet"),
            BlockTestSupport.TextBlock(BlockTypes.Quote, "quote"),
            BlockTestSupport.TextBlock(BlockTypes.Callout, "callout"));
        var editor = EditorFor(document);
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Pump(window);
            Assert.Empty(surface.GetVisualDescendants().OfType<ColumnListPanel>());
            Assert.Empty(surface.GetVisualDescendants().OfType<TableBlockPanel>());
            Assert.Equal(4, surface.EnumerateBlockRows().Count());
            Assert.All(surface.EnumerateBlockRows(), row =>
            {
                Assert.IsType<FlexPanel>(row.LaneControls);
                Assert.Equal(FlexDirection.Row, row.LaneControls.Direction);
            });
            var layouts = surface.GetVisualDescendants()
                .Where(control => control.Classes.Contains("block-layout"))
                .ToList();
            Assert.NotEmpty(layouts);
            Assert.All(layouts, control => Assert.IsType<Grid>(control));
            Assert.DoesNotContain(
                surface.GetVisualDescendants().OfType<StackPanel>(),
                panel => panel.Classes.Contains("block-layout"));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
