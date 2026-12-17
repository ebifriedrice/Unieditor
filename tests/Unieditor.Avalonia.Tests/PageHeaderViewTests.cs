using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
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
using Unieditor.Avalonia.Themes;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class PageHeaderViewTests
{
    private static Document HeaderDocument(
        string? title,
        string? icon,
        string? cover,
        params Node[] children)
    {
        var attributes = Attributes.Empty;
        if (!string.IsNullOrEmpty(title))
        {
            attributes = attributes.Set(AttributeKeys.PageTitle, title);
        }

        if (!string.IsNullOrEmpty(icon))
        {
            attributes = attributes.Set(AttributeKeys.PageIcon, icon);
        }

        if (!string.IsNullOrEmpty(cover))
        {
            attributes = attributes.Set(AttributeKeys.PageCover, cover);
        }

        if (children.Length == 0)
        {
            children = [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")];
        }

        return new Document(new Node(BlockTypes.Page, attributes, children: children));
    }

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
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

    private static void ClickButtonEvent(Window window, Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(window);
    }

    private static Color ColorOf(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    private static CoverPickerView CoverPickerOf(Button button)
    {
        var flyout = Assert.IsType<Flyout>(button.Flyout);
        return Assert.IsType<CoverPickerView>(flyout.Content);
    }

    private static Button CoverOption(CoverPickerView picker, string preset)
    {
        return Assert.Single(
            picker.PresetPanel.Children.OfType<Button>(),
            button => string.Equals(button.Tag as string, preset, StringComparison.Ordinal));
    }

    private static Border CoverOptionCheck(Button option)
    {
        var grid = Assert.IsType<Grid>(option.Content);
        return Assert.Single(
            grid.Children.OfType<Border>(),
            border => border.Classes.Contains("cover-option-check"));
    }

    private static Color[] CoverGradientColors(Border cover)
    {
        var gradient = Assert.IsType<LinearGradientBrush>(cover.Background);
        return gradient.GradientStops.Select(stop => stop.Color).ToArray();
    }

    private static Color[] CoverPresetColors(string preset, ThemeVariant variant)
    {
        var theme = new UnieditorTheme();
        var key = PageHeaderView.CoverBrushResourceKeyForPreset(preset);
        Assert.True(theme.TryGetResource(key, variant, out var value), $"Missing {key} for {variant}.");
        var gradient = Assert.IsType<LinearGradientBrush>(value);
        return gradient.GradientStops.Select(stop => stop.Color).ToArray();
    }

    [AvaloniaFact]
    public void HeaderRendersDocumentTitleIconAndCoverAboveBlocks()
    {
        var editor = new EditorViewModel(
            HeaderDocument("My page", "📝", "violet", BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Assert.Same(header, Assert.Single(surface.GetVisualDescendants().OfType<PageHeaderView>()));
            Pump(window);

            var cover = FindClass<Border>(header, "page-cover");
            Assert.True(cover.IsVisible);
            Assert.Equal(180d, cover.Height);
            Assert.Equal(180d, cover.Bounds.Height, precision: 1);
            Assert.IsAssignableFrom<LinearGradientBrush>(cover.Background);

            var page = Assert.Single(
                surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_Page");
            Assert.Equal(720d, page.MaxWidth);
            Assert.Equal(new Thickness(0), page.Padding);
            Assert.Equal(720d, page.Bounds.Width, precision: 1);
            Assert.Equal(page.Bounds.Width, cover.Bounds.Width, precision: 1);

            var blocksBorder = Assert.Single(
                surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_PageBlocks");
            Assert.Equal(new Thickness(0, 16, 0, 80), blocksBorder.Padding);
            Assert.True(header.Bounds.Bottom <= blocksBorder.Bounds.Top + 0.01d);
            Assert.Contains(header, surface.ScrollViewer!.GetVisualDescendants());

            var titleBox = FindClass<TextBox>(header, "page-title");
            Assert.Equal("My page", titleBox.Text);
            Assert.Equal("Untitled", titleBox.PlaceholderText);
            Assert.Equal(40d, titleBox.FontSize);
            Assert.Equal(48d, titleBox.LineHeight);
            Assert.Equal(FontWeight.Bold, titleBox.FontWeight);
            Assert.Equal(new Thickness(0), titleBox.BorderThickness);
            Assert.Equal(new Thickness(0), titleBox.Padding);
            var titleBorder = Assert.Single(
                titleBox.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_BorderElement");
            Assert.Equal(new Thickness(0), titleBorder.BorderThickness);
            Assert.Equal(0, ColorOf(titleBorder.Background).A);
            Assert.Equal(0, ColorOf(titleBox.Background).A);
            Assert.Equal("Inter", titleBox.FontFamily.Name);
            Assert.Equal(704d, titleBox.Bounds.Width, precision: 1);

            var iconButton = FindClass<Button>(header, "page-icon-button");
            Assert.True(iconButton.IsVisible);
            var iconText = FindClass<TextBlock>(header, "page-icon");
            Assert.Equal("📝", iconText.Text);
            Assert.Equal(48d, iconText.FontSize);
            Assert.Equal(64d, iconButton.Width);
            Assert.Equal(64d, iconButton.Height);

            var addCover = FindButton(header, "add-cover-button");
            var removeCover = FindButton(header, "remove-cover-button");
            var addIcon = FindButton(header, "add-icon-button");
            Assert.False(addCover.IsVisible);
            Assert.True(removeCover.IsVisible);
            Assert.False(addIcon.IsVisible);
            Assert.True(removeCover.IsEnabled);

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var paragraphView = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(paragraph));
            var paragraphLine = Assert.IsType<RichTextLine>(surface.FindLine(paragraph));
            var titleOrigin = titleBox.TranslatePoint(default, surface);
            var paragraphOrigin = paragraphView.TranslatePoint(default, surface);
            var lineOrigin = paragraphLine.TranslatePoint(default, surface);
            Assert.NotNull(titleOrigin);
            Assert.NotNull(paragraphOrigin);
            Assert.NotNull(lineOrigin);
            Assert.Equal(paragraphOrigin.Value.X + 8d, titleOrigin.Value.X, precision: 1);
            Assert.Equal(lineOrigin.Value.X + 2d, titleOrigin.Value.X, precision: 1);
            var paragraphBlockOrigin = paragraphView.TranslatePoint(default, surface);
            Assert.NotNull(paragraphBlockOrigin);
            Assert.Equal(titleBox.TranslatePoint(new Point(0, titleBox.Bounds.Height), surface)!.Value.Y + 16d,
                paragraphBlockOrigin.Value.Y, precision: 1);
            var headerRoot = FindClass<Grid>(header, "page-header");
            Assert.Equal(16d, headerRoot.RowSpacing);
            var headerBody = FindClass<Border>(header, "page-header-body");
            Assert.Equal(new Thickness(8, 0, 8, 0), headerBody.Margin);
            Assert.Equal(0, Grid.GetRow(cover));
            Assert.Equal(0, Grid.GetRow(iconButton));
            Assert.Equal(1, Grid.GetRow(headerBody));
            Assert.True(iconButton.Margin.Top >= 0d && iconButton.Margin.Bottom >= 0d,
                $"icon button uses non-negative margins: {iconButton.Margin}");
            Assert.Equal(new Thickness(8, 16, 8, 0), iconButton.Margin);

            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            try
            {
                Assert.True(frame.PixelSize.Width > 0);
                Assert.True(frame.PixelSize.Height > 0);
            }
            finally
            {
                frame.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EmptyHeaderShowsAddControlsWithHoverAndFocusReveal()
    {
        var editor = new EditorViewModel(HeaderDocument(null, null, null));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);

            var cover = FindClass<Border>(header, "page-cover");
            Assert.False(cover.IsVisible);

            var titleBox = FindClass<TextBox>(header, "page-title");
            Assert.Equal(string.Empty, titleBox.Text);
            Assert.Equal("Untitled", titleBox.PlaceholderText);
            var placeholderBrush = Assert.IsAssignableFrom<ISolidColorBrush>(titleBox.PlaceholderForeground);
            Assert.Equal(Color.Parse("#FFA19E99"), placeholderBrush.Color);

            var addCover = FindButton(header, "add-cover-button");
            var removeCover = FindButton(header, "remove-cover-button");
            var addIcon = FindButton(header, "add-icon-button");
            Assert.True(addCover.IsVisible);
            Assert.False(removeCover.IsVisible);
            Assert.True(addIcon.IsVisible);
            Assert.False(FindClass<Button>(header, "page-icon-button").IsVisible);

            var controls = FindClass<FlexPanel>(header, "page-controls");
            Assert.Equal(0d, controls.Opacity, precision: 3);

            var headerPoint = header.TranslatePoint(
                new Point(60, 24),
                window);
            Assert.NotNull(headerPoint);
            window.MouseMove(headerPoint.Value, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(1d, controls.Opacity, precision: 3);

            window.MouseMove(new Point(2, window.Bounds.Height - 2), RawInputModifiers.None);
            Pump(window);
            Assert.Equal(0d, controls.Opacity, precision: 3);

            Assert.True(titleBox.Focus());
            Pump(window);
            Assert.Equal(1d, controls.Opacity, precision: 3);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CoverControlsAddAndRemoveCoverAndUndoRefreshesHeader()
    {
        var editor = new EditorViewModel(HeaderDocument(null, null, null));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var cover = FindClass<Border>(header, "page-cover");
            var addCover = FindButton(header, "add-cover-button");
            var changeCover = FindButton(header, "change-cover-button");
            var removeCover = FindButton(header, "remove-cover-button");
            Assert.True(addCover.IsVisible);
            Assert.False(changeCover.IsVisible);
            Assert.False(removeCover.IsVisible);

            ClickControl(window, addCover);

            var addFlyout = Assert.IsType<Flyout>(addCover.Flyout);
            var picker = CoverPickerOf(addCover);
            Assert.True(addFlyout.IsOpen);
            Assert.Equal(PageHeaderView.CoverPresets.Count, picker.PresetPanel.Children.OfType<Button>().Count());
            Assert.Null(picker.SelectedPreset);
            Assert.Equal(string.Empty, editor.PageCover);
            Assert.False(editor.HasPageCover);
            Assert.False(cover.IsVisible);
            Assert.True(addCover.IsVisible);

            ClickButtonEvent(window, CoverOption(picker, "ocean"));

            Assert.Equal("ocean", editor.PageCover);
            Assert.True(editor.HasPageCover);
            Assert.Equal("ocean", editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageCover));
            Assert.Equal("ocean", picker.SelectedPreset);
            Assert.False(addFlyout.IsOpen);
            Assert.True(cover.IsVisible);
            Assert.Equal(180d, cover.Bounds.Height, precision: 1);
            Assert.Equal(CoverPresetColors("ocean", ThemeVariant.Light), CoverGradientColors(cover));
            Assert.False(addCover.IsVisible);
            Assert.True(changeCover.IsVisible);
            Assert.True(removeCover.IsVisible);
            Assert.Contains("has-cover", FindClass<Grid>(header, "page-header").Classes);
            Assert.Contains("cover-ocean", cover.Classes);
            Assert.DoesNotContain("cover-violet", cover.Classes);

            ClickControl(window, removeCover);

            Assert.Equal(string.Empty, editor.PageCover);
            Assert.False(editor.HasPageCover);
            Assert.False(cover.IsVisible);
            Assert.True(addCover.IsVisible);
            Assert.False(changeCover.IsVisible);
            Assert.False(removeCover.IsVisible);
            Assert.DoesNotContain("has-cover", FindClass<Grid>(header, "page-header").Classes);
            Assert.DoesNotContain("cover-ocean", cover.Classes);

            editor.UndoCommand.Execute(null);
            Pump(window);

            Assert.Equal("ocean", editor.PageCover);
            Assert.True(cover.IsVisible);
            Assert.False(addCover.IsVisible);
            Assert.True(changeCover.IsVisible);
            Assert.True(removeCover.IsVisible);
            Assert.Contains("cover-ocean", cover.Classes);

            editor.RedoCommand.Execute(null);
            Pump(window);

            Assert.Equal(string.Empty, editor.PageCover);
            Assert.False(cover.IsVisible);
            Assert.True(addCover.IsVisible);
            Assert.False(changeCover.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void IconPickerOpensListsEmojisSelectsAndRemovesIcon()
    {
        var editor = new EditorViewModel(HeaderDocument(null, null, null));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);

            var addIcon = FindButton(header, "add-icon-button");
            var iconButton = FindClass<Button>(header, "page-icon-button");
            var addFlyout = Assert.IsType<Flyout>(addIcon.Flyout);
            var addPicker = Assert.IsType<EmojiPickerView>(addFlyout.Content);
            var options = addPicker.EmojiPanel.Children.OfType<Button>()
                .Where(button => button.Classes.Contains("emoji-option"))
                .ToList();
            Assert.Equal(EmojiPickerView.AllOptions.Count, options.Count);
            Assert.True(options.Count >= 80, $"expected a rich palette, found {options.Count}");
            Assert.Contains(options, option => Equals(option.Content, "📝"));

            ClickButtonEvent(window, addIcon);

            Assert.True(addFlyout.IsOpen);
            var flyoutPresenter = addPicker.GetVisualAncestors().OfType<FlyoutPresenter>().FirstOrDefault();
            if (flyoutPresenter is not null)
            {
                Assert.Equal(Color.Parse("#FFFFFFFF"), ColorOf(flyoutPresenter.Background));
            }

            var chosen = options[0];
            var chosenEmoji = Assert.IsType<string>(chosen.Content);
            ClickButtonEvent(window, chosen);

            Assert.Equal(chosenEmoji, editor.PageIcon);
            Assert.True(editor.HasPageIcon);
            Assert.Equal(chosenEmoji, editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageIcon));
            Assert.False(addFlyout.IsOpen);
            Assert.True(iconButton.IsVisible);
            Assert.Equal(chosenEmoji, FindClass<TextBlock>(header, "page-icon").Text);
            Assert.False(addIcon.IsVisible);

            var iconFlyout = Assert.IsType<Flyout>(iconButton.Flyout);
            var iconPicker = Assert.IsType<EmojiPickerView>(iconFlyout.Content);
            ClickButtonEvent(window, iconButton);
            Assert.True(iconFlyout.IsOpen);

            var remove = iconPicker.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Classes.Contains("emoji-remove-button"));
            Assert.Equal("Remove", remove.Content);
            ClickButtonEvent(window, remove);

            Assert.Equal(string.Empty, editor.PageIcon);
            Assert.False(editor.HasPageIcon);
            Assert.False(editor.State.Document.Root.Attributes.ContainsKey(AttributeKeys.PageIcon));
            Assert.False(iconFlyout.IsOpen);
            Assert.False(iconButton.IsVisible);
            Assert.True(addIcon.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TitleTypingCoalescesUndoRedoAndExternalUpdatesSyncTextBox()
    {
        var editor = new EditorViewModel(HeaderDocument(null, null, null));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var titleBox = FindClass<TextBox>(header, "page-title");

            Assert.True(titleBox.Focus());
            titleBox.Text = "H";
            titleBox.Text = "He";
            titleBox.Text = "Hello";
            Pump(window);

            Assert.Equal("Hello", editor.PageTitle);
            Assert.Equal("Hello", editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageTitle));
            Assert.Equal(1, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Pump(window);
            Assert.Equal(string.Empty, editor.PageTitle);
            Assert.Equal(string.Empty, titleBox.Text);
            Assert.Equal(string.Empty, editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageTitle, string.Empty));

            editor.RedoCommand.Execute(null);
            Pump(window);
            Assert.Equal("Hello", editor.PageTitle);
            Assert.Equal("Hello", titleBox.Text);

            Assert.True(editor.SetPageTitle("External"));
            Pump(window);
            Assert.Equal("External", titleBox.Text);

            var other = new EditorViewModel(
                HeaderDocument("Loaded page", "🔥", "blue", BlockTestSupport.TextBlock(BlockTypes.Paragraph, "loaded")));
            var loadedDocument = other.State.Document;
            other.Dispose();
            editor.ReplaceDocument(loadedDocument);
            Pump(window);
            Assert.Equal("Loaded page", editor.PageTitle);
            Assert.Equal("Loaded page", titleBox.Text);
            Assert.Equal("🔥", editor.PageIcon);
            Assert.True(FindClass<Button>(header, "page-icon-button").IsVisible);
            Assert.True(FindClass<Border>(header, "page-cover").IsVisible);

            editor.IsEditable = false;
            Pump(window);
            Assert.True(titleBox.IsReadOnly);
            titleBox.Text = "Blocked";
            Pump(window);
            Assert.Equal("Loaded page", editor.PageTitle);
            Assert.Equal("Loaded page", titleBox.Text);
            Assert.Equal("Loaded page", editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageTitle));

            editor.IsEditable = true;
            Pump(window);
            Assert.False(titleBox.IsReadOnly);
            titleBox.Text = "Editable";
            Pump(window);
            Assert.Equal("Editable", editor.PageTitle);
            Assert.Equal("Editable", titleBox.Text);

            Assert.True(editor.SetPageTitle(string.Empty));
            Pump(window);
            Assert.Equal(string.Empty, titleBox.Text);
            Assert.True(titleBox.Focus());
            InputTestSupport.TypeText(window, "Typed");
            Pump(window);
            Assert.Equal("Typed", editor.PageTitle);
            Assert.Equal("Typed", titleBox.Text);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TitleEnterMovesFocusToFirstBlock()
    {
        var editor = new EditorViewModel(HeaderDocument("Title", null, null));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var titleBox = FindClass<TextBox>(header, "page-title");
            Assert.True(titleBox.Focus());
            Assert.True(titleBox.IsFocused);

            InputTestSupport.PressKey(window, Key.Enter);
            Pump(window);

            Assert.True(surface.IsFocused);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
                editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingHeaderChromeDoesNotDisturbTextSelection()
    {
        var document = HeaderDocument(
            "Title",
            "📝",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta"));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Create(new NodePath(0), 1, 4)));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var expected = editor.Selection;
            Assert.NotNull(expected);

            var titleBox = FindClass<TextBox>(header, "page-title");
            ClickControl(window, titleBox);
            Assert.Equal(expected, editor.Selection);
            Assert.True(titleBox.IsFocused);

            var cover = FindClass<Border>(header, "page-cover");
            var coverPoint = cover.TranslatePoint(new Point(120, 60), window);
            Assert.NotNull(coverPoint);
            InputTestSupport.Click(window, coverPoint.Value);
            Pump(window);
            Assert.Equal(expected, editor.Selection);
            var changeCover = FindButton(header, "change-cover-button");
            var coverFlyout = Assert.IsType<Flyout>(changeCover.Flyout);
            Assert.True(coverFlyout.IsOpen);
            coverFlyout.Hide();
            Pump(window);

            var iconButton = FindClass<Button>(header, "page-icon-button");
            ClickControl(window, iconButton);
            Assert.Equal(expected, editor.Selection);
            var flyout = Assert.IsType<Flyout>(iconButton.Flyout);
            Assert.True(flyout.IsOpen);
            flyout.Hide();
            Pump(window);

            var addCover = FindButton(header, "remove-cover-button");
            ClickControl(window, addCover);
            Assert.Equal(expected, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HeaderScrollsWithContentInsideTheSingleSurfaceScroller()
    {
        var nodes = new Node[30];
        for (var i = 0; i < nodes.Length; i++)
        {
            nodes[i] = BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"row {i}");
        }

        var editor = new EditorViewModel(HeaderDocument("Scrollable", "📝", "violet", nodes));
        var window = TestThemeSupport.ShowEditor(editor, width: 800, height: 320);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            Assert.Contains(header, scrollViewer.GetVisualDescendants());
            Assert.DoesNotContain(
                header.GetVisualDescendants().OfType<ScrollViewer>(),
                viewer => viewer.FindAncestorOfType<TextBox>() is null);

            var blocksBorder = Assert.Single(
                surface.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_PageBlocks");
            Assert.True(header.Bounds.Bottom <= blocksBorder.Bounds.Top + 0.01d);

            var headerTopBefore = header.TranslatePoint(default, surface)!.Value.Y;
            var blocksTopBefore = blocksBorder.TranslatePoint(default, surface)!.Value.Y;

            scrollViewer.Offset = new Vector(0, 100);
            Pump(window);

            var headerTopAfter = header.TranslatePoint(default, surface)!.Value.Y;
            var blocksTopAfter = blocksBorder.TranslatePoint(default, surface)!.Value.Y;
            Assert.True(headerTopAfter < headerTopBefore - 50d);
            Assert.True(blocksTopAfter < blocksTopBefore - 50d);
            Assert.Equal(headerTopBefore - blocksTopBefore, headerTopAfter - blocksTopAfter, precision: 1);
            Assert.True(header.Bounds.Bottom <= blocksBorder.Bounds.Top + 0.01d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ThemeTokenOverridesDriveHeaderCoverTitleAndPlaceholder()
    {
        var coverColor = Color.Parse("#FF112233");
        var placeholderColor = Color.Parse("#FF12AB34");
        var controlsColor = Color.Parse("#FF445566");
        var hoverColor = Color.Parse("#FFDDBB00");
        var overrides = new ResourceDictionary
        {
            ["UnieditorPageCoverHeight"] = 120d,
            ["UnieditorPageCoverBrush"] = new SolidColorBrush(coverColor),
            ["UnieditorPageTitleFontSize"] = 52d,
            ["UnieditorPageTitleLineHeight"] = 62d,
            ["UnieditorPageTitleFontWeight"] = FontWeight.SemiBold,
            ["UnieditorPageIconButtonSize"] = 80d,
            ["UnieditorPageIconFontSize"] = 60d,
            ["UnieditorPageControlHeight"] = 34d,
            ["UnieditorPageControlRadius"] = new CornerRadius(8),
            ["UnieditorPlaceholderBrush"] = new SolidColorBrush(placeholderColor),
            ["UnieditorPageControlsForegroundBrush"] = new SolidColorBrush(controlsColor),
            ["UnieditorPageControlHoverBackgroundBrush"] = new SolidColorBrush(hoverColor),
        };
        var document = HeaderDocument(
            null,
            "🔥",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, ""));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700, overrides: overrides);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);

            var cover = FindClass<Border>(header, "page-cover");
            Assert.Equal(120d, cover.Height);
            Assert.Equal(120d, cover.Bounds.Height, precision: 1);
            Assert.Equal(coverColor, ColorOf(cover.Background));

            var titleBox = FindClass<TextBox>(header, "page-title");
            Assert.Equal(52d, titleBox.FontSize);
            Assert.Equal(62d, titleBox.LineHeight);
            Assert.Equal(FontWeight.SemiBold, titleBox.FontWeight);
            Assert.Equal(placeholderColor, ColorOf(titleBox.PlaceholderForeground));

            var iconButton = FindClass<Button>(header, "page-icon-button");
            Assert.Equal(80d, iconButton.Width);
            Assert.Equal(80d, iconButton.Height);
            var iconText = FindClass<TextBlock>(header, "page-icon");
            Assert.Equal(60d, iconText.FontSize);
            Assert.True(iconText.Bounds.Width + 0.1d >= iconText.TextLayout.Width,
                $"icon layout width {iconText.TextLayout.Width} exceeds arranged width {iconText.Bounds.Width}");
            Assert.True(iconText.Bounds.Height + 0.1d >= iconText.TextLayout.Height,
                $"icon layout height {iconText.TextLayout.Height} exceeds arranged height {iconText.Bounds.Height}");

            var removeCover = FindButton(header, "remove-cover-button");
            Assert.Equal(34d, removeCover.Height);
            Assert.Equal(34d, removeCover.Bounds.Height, precision: 1);
            Assert.Equal(new CornerRadius(8), removeCover.CornerRadius);
            Assert.Equal(controlsColor, ColorOf(removeCover.Foreground));

            var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(paragraph));
            Assert.True(line.ShowPlaceholder);
            Assert.Equal(placeholderColor, ColorOf(line.PlaceholderBrush));

            var removeCoverPoint = removeCover.TranslatePoint(
                new Point(removeCover.Bounds.Width / 2d, removeCover.Bounds.Height / 2d),
                window);
            Assert.NotNull(removeCoverPoint);
            window.MouseMove(removeCoverPoint.Value, RawInputModifiers.None);
            Pump(window);
            Assert.Equal(hoverColor, ColorOf(removeCover.Background));

            var updated = new ResourceDictionary
            {
                ["UnieditorPageTitleFontSize"] = 44d,
                ["UnieditorPageCoverHeight"] = 100d,
            };
            window.Resources.MergedDictionaries.Add(updated);
            Pump(window);
            Assert.Equal(44d, titleBox.FontSize);
            Assert.Equal(100d, cover.Height);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReplacingOrClearingEditorRefreshesHeaderAndDataContextFallbackWorks()
    {
        var firstDocument = HeaderDocument("First", "📝", "violet", BlockTestSupport.TextBlock(BlockTypes.Paragraph, "a"));
        var first = new EditorViewModel(new EditorState(
            firstDocument,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
        var surface = new EditorSurface { Editor = first };
        var window = TestThemeSupport.ShowSurface(surface);
        try
        {
            Pump(window);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var titleBox = FindClass<TextBox>(header, "page-title");
            Assert.Equal("First", titleBox.Text);
            Assert.True(FindClass<Border>(header, "page-cover").IsVisible);
            Assert.True(FindClass<Button>(header, "page-icon-button").IsVisible);

            var secondDocument = HeaderDocument("Second", null, null, BlockTestSupport.TextBlock(BlockTypes.Paragraph, "b"));
            var second = new EditorViewModel(new EditorState(
                secondDocument,
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
            surface.Editor = second;
            Pump(window);

            Assert.Equal("Second", titleBox.Text);
            Assert.False(FindClass<Border>(header, "page-cover").IsVisible);
            Assert.False(FindClass<Button>(header, "page-icon-button").IsVisible);
            Assert.True(FindButton(header, "add-cover-button").IsVisible);
            Assert.True(FindButton(header, "add-icon-button").IsVisible);

            surface.Editor = null;
            Pump(window);
            Assert.Equal(string.Empty, titleBox.Text);
            Assert.False(FindClass<Grid>(header, "page-header").IsVisible);

            var fallbackEditor = new EditorViewModel(new EditorState(
                firstDocument,
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
            var fallbackHeader = new PageHeaderView { DataContext = fallbackEditor };
            var fallbackWindow = new Window
            {
                Width = 800,
                Height = 600,
                RequestedThemeVariant = ThemeVariant.Light,
            };
            TestThemeSupport.ApplyTheme(fallbackWindow);
            fallbackWindow.Content = fallbackHeader;
            fallbackWindow.Show();
            try
            {
                Pump(fallbackWindow);
                var fallbackTitle = FindClass<TextBox>(fallbackHeader, "page-title");
                Assert.Equal("First", fallbackTitle.Text);
                Assert.True(FindClass<Border>(fallbackHeader, "page-cover").IsVisible);
            }
            finally
            {
                fallbackWindow.Close();
                fallbackEditor.Dispose();
            }

            second.Dispose();
        }
        finally
        {
            window.Close();
            first.Dispose();
        }
    }

    [AvaloniaFact]
    public void TitleSitsSixteenPixelsAboveFirstBlockWithAndWithoutCover()
    {
        foreach (var cover in new[] { null, "violet" })
        {
            var editor = new EditorViewModel(HeaderDocument(
                "Spacing check",
                "📝",
                cover,
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "first block"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "second block")));
            var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
            try
            {
                Pump(window);
                var surface = Assert.IsType<EditorSurface>(window.Content);
                var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
                var title = FindClass<TextBox>(header, "page-title");
                var first = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(editor.Blocks[0]));
                var titleBottom = title.TranslatePoint(new Point(0, title.Bounds.Height), surface);
                var firstTop = first.TranslatePoint(default, surface);
                Assert.NotNull(titleBottom);
                Assert.NotNull(firstTop);
                Assert.Equal(16d, firstTop.Value.Y - titleBottom.Value.Y, precision: 1);

                var titleX = title.TranslatePoint(default, surface);
                var line = Assert.IsType<RichTextLine>(surface.FindLine(Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0])));
                var lineX = line.TranslatePoint(default, surface);
                Assert.NotNull(titleX);
                Assert.NotNull(lineX);
                // Notion pads the 720px title box by 8px and the block wrapper by 6px.
                Assert.Equal(lineX.Value.X + 2d, titleX.Value.X, precision: 1);
                Assert.Equal(704d, title.Bounds.Width, precision: 1);
                Assert.Equal(708d, line.Bounds.Width, precision: 1);
            }
            finally
            {
                window.Close();
                editor.Dispose();
            }
        }
    }

    [AvaloniaFact]
    public void PhoneWidthWrapsLongTitleWithoutHorizontalOverflow()
    {
        var editor = new EditorViewModel(HeaderDocument(
            "Welcome to Unieditor",
            "📝",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 411, height: 900);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var title = FindClass<TextBox>(header, "page-title");
            Assert.Equal(TextWrapping.Wrap, title.TextWrapping);
            Assert.True(title.Bounds.Height > 48d, $"title height {title.Bounds.Height}");
            var titleOrigin = title.TranslatePoint(default, surface);
            Assert.NotNull(titleOrigin);
            Assert.True(titleOrigin.Value.X >= 0d);
            Assert.True(titleOrigin.Value.X + title.Bounds.Width <= surface.Bounds.Width + 0.5d);
            Assert.True(title.Bounds.Right <= surface.Bounds.Width + 0.5d);
            var first = Assert.IsType<ParagraphBlockView>(surface.FindBlockView(editor.Blocks[0]));
            var titleBottom = title.TranslatePoint(new Point(0, title.Bounds.Height), surface);
            var firstTop = first.TranslatePoint(default, surface);
            Assert.NotNull(titleBottom);
            Assert.NotNull(firstTop);
            Assert.Equal(16d, firstTop.Value.Y - titleBottom.Value.Y, precision: 1);
            var headerRight = header.TranslatePoint(new Point(header.Bounds.Width, 0), surface);
            Assert.NotNull(headerRight);
            Assert.True(headerRight.Value.X <= surface.Bounds.Width + 0.5d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HeaderActionsRestoreEditorFocus()
    {
        var editor = new EditorViewModel(HeaderDocument(
            "Focus",
            "📝",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            InputTestSupport.FocusSurface(surface);

            ClickControl(window, FindButton(header, "remove-cover-button"));
            Assert.False(editor.HasPageCover);
            Assert.True(surface.IsFocused);

            var headerPoint = header.TranslatePoint(new Point(80, 16), window);
            Assert.NotNull(headerPoint);
            window.MouseMove(headerPoint.Value, RawInputModifiers.None);
            Pump(window);
            var addCover = FindButton(header, "add-cover-button");
            ClickControl(window, addCover);
            Assert.False(editor.HasPageCover);
            var addPicker = CoverPickerOf(addCover);
            Assert.True(Assert.IsType<Flyout>(addCover.Flyout).IsOpen);
            ClickButtonEvent(window, CoverOption(addPicker, "rose"));
            Assert.True(editor.HasPageCover);
            Assert.Equal("rose", editor.PageCover);
            Assert.True(surface.IsFocused);

            ClickControl(window, FindClass<Button>(header, "page-icon-button"));
            var iconFlyout = Assert.IsType<Flyout>(FindClass<Button>(header, "page-icon-button").Flyout);
            var picker = Assert.IsType<EmojiPickerView>(iconFlyout.Content);
            var option = picker.GetVisualDescendants().OfType<Button>()
                .First(button => button.Classes.Contains("emoji-option"));
            option.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);
            Assert.False(iconFlyout.IsOpen);
            Assert.True(surface.IsFocused);

            ClickControl(window, FindClass<Button>(header, "page-icon-button"));
            var remove = picker.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Classes.Contains("emoji-remove-button"));
            remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);
            Assert.False(editor.HasPageIcon);
            Assert.True(surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HiddenHeaderControlsIgnoreTouchUntilRevealed()
    {
        var editor = new EditorViewModel(HeaderDocument(
            "Touch",
            "📝",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var controls = FindClass<FlexPanel>(header, "page-controls");
            Assert.Equal(0d, controls.Opacity, precision: 3);
            var removeCover = FindButton(header, "remove-cover-button");
            var origin = removeCover.TranslatePoint(default, window);
            Assert.NotNull(origin);
            var point = new Point(
                origin.Value.X + removeCover.Bounds.Width / 2d,
                origin.Value.Y + removeCover.Bounds.Height / 2d);
            using (var touch = window.TouchBegin(point, RawInputModifiers.None))
            {
                window.TouchEnd(touch, point, RawInputModifiers.None);
            }
            Pump(window);
            Assert.True(editor.HasPageCover);
            var changeCover = FindButton(header, "change-cover-button");
            var changeFlyout = Assert.IsType<Flyout>(changeCover.Flyout);
            Assert.True(changeFlyout.IsOpen);
            Assert.Equal(
                "violet",
                Assert.IsType<CoverPickerView>(changeFlyout.Content).SelectedPreset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PageControlIconsHaveSpacingAndReadableSize()
    {
        var editor = new EditorViewModel(HeaderDocument(null, null, null));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            foreach (var className in new[] { "add-cover-button", "add-icon-button" })
            {
                var button = FindButton(header, className);
                var icon = Assert.Single(button.GetVisualDescendants().OfType<Icon>());
                var label = Assert.Single(
                    button.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.Classes.Contains("page-control-label"));
                Assert.Equal(16d, icon.Size);
                var iconOrigin = icon.TranslatePoint(default, button);
                var labelOrigin = label.TranslatePoint(default, button);
                Assert.NotNull(iconOrigin);
                Assert.NotNull(labelOrigin);
                Assert.True(iconOrigin.Value.X + icon.Bounds.Width < labelOrigin.Value.X);
                Assert.Equal(6d, labelOrigin.Value.X - (iconOrigin.Value.X + icon.Bounds.Width), precision: 1);
            }

            var controls = FindClass<FlexPanel>(header, "page-controls");
            Assert.Equal(FlexDirection.Row, controls.Direction);
            Assert.Equal(FlexWrap.Wrap, controls.Wrap);
            Assert.Equal(FlexJustifyContent.FlexEnd, controls.JustifyContent);
            Assert.Equal(6d, controls.ColumnSpacing);
            Assert.Equal(6d, controls.RowSpacing);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ChangeCoverPickerChecksSelectionAndAppliesPresetUndoably()
    {
        var editor = new EditorViewModel(HeaderDocument(
            "Picker",
            "📝",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var cover = FindClass<Border>(header, "page-cover");
            var changeCover = FindButton(header, "change-cover-button");
            var changeFlyout = Assert.IsType<Flyout>(changeCover.Flyout);
            var picker = Assert.IsType<CoverPickerView>(changeFlyout.Content);
            Assert.True(changeCover.IsVisible);

            ClickButtonEvent(window, changeCover);

            Assert.True(changeFlyout.IsOpen);
            Assert.Equal("violet", picker.SelectedPreset);
            var violetOption = CoverOption(picker, "violet");
            var oceanOption = CoverOption(picker, "ocean");
            Assert.Contains("selected", violetOption.Classes);
            Assert.DoesNotContain("selected", oceanOption.Classes);
            Assert.True(CoverOptionCheck(violetOption).IsVisible);
            Assert.False(CoverOptionCheck(oceanOption).IsVisible);
            Assert.Equal("Violet cover", AutomationProperties.GetName(violetOption));
            Assert.Equal("Ocean cover", AutomationProperties.GetName(oceanOption));

            ClickButtonEvent(window, oceanOption);

            Assert.False(changeFlyout.IsOpen);
            Assert.Equal("ocean", picker.SelectedPreset);
            Assert.Equal("ocean", editor.PageCover);
            Assert.Equal("ocean", editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageCover));
            Assert.Contains("selected", oceanOption.Classes);
            Assert.DoesNotContain("selected", violetOption.Classes);
            Assert.True(CoverOptionCheck(oceanOption).IsVisible);
            Assert.False(CoverOptionCheck(violetOption).IsVisible);
            Assert.Equal(CoverPresetColors("ocean", ThemeVariant.Light), CoverGradientColors(cover));
            Assert.Contains("cover-ocean", cover.Classes);
            Assert.DoesNotContain("cover-violet", cover.Classes);

            editor.UndoCommand.Execute(null);
            Pump(window);

            Assert.Equal("violet", editor.PageCover);
            Assert.Equal(CoverPresetColors("violet", ThemeVariant.Light), CoverGradientColors(cover));
            Assert.Contains("cover-violet", cover.Classes);
            Assert.DoesNotContain("cover-ocean", cover.Classes);

            editor.RedoCommand.Execute(null);
            Pump(window);

            Assert.Equal("ocean", editor.PageCover);
            Assert.Equal(CoverPresetColors("ocean", ThemeVariant.Light), CoverGradientColors(cover));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingCoverOpensPickerAndChoosingPresetKeepsSelection()
    {
        var document = HeaderDocument(
            "Cover click",
            "📝",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta"));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Create(new NodePath(0), 1, 4)));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var expectedSelection = editor.Selection;
            var cover = FindClass<Border>(header, "page-cover");
            var coverPoint = cover.TranslatePoint(new Point(140, 60), window);
            Assert.NotNull(coverPoint);

            InputTestSupport.Click(window, coverPoint.Value);
            Pump(window);

            var changeCover = FindButton(header, "change-cover-button");
            var changeFlyout = Assert.IsType<Flyout>(changeCover.Flyout);
            var picker = Assert.IsType<CoverPickerView>(changeFlyout.Content);
            Assert.True(changeFlyout.IsOpen);
            Assert.Equal("violet", picker.SelectedPreset);
            Assert.Equal(expectedSelection, editor.Selection);

            ClickButtonEvent(window, CoverOption(picker, "sunset"));

            Assert.False(changeFlyout.IsOpen);
            Assert.Equal("sunset", editor.PageCover);
            Assert.Equal("sunset", editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageCover));
            Assert.Equal(CoverPresetColors("sunset", ThemeVariant.Light), CoverGradientColors(cover));
            Assert.Contains("cover-sunset", cover.Classes);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(surface.IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchTapOnCoverOpensPickerChoosesPresetUndoablyAndKeepsSelection()
    {
        var document = HeaderDocument(
            "Cover touch",
            "📝",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "beta"));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Create(new NodePath(0), 1, 4)));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            InputTestSupport.FocusSurface(surface);
            Pump(window);
            var expectedSelection = editor.Selection;
            Assert.NotNull(expectedSelection);
            var cover = FindClass<Border>(header, "page-cover");
            var coverPoint = cover.TranslatePoint(new Point(140, 60), window);
            Assert.NotNull(coverPoint);

            using (var touch = window.TouchBegin(coverPoint.Value, RawInputModifiers.None))
            {
                window.TouchEnd(touch, coverPoint.Value, RawInputModifiers.None);
            }
            Pump(window);

            var changeCover = FindButton(header, "change-cover-button");
            var changeFlyout = Assert.IsType<Flyout>(changeCover.Flyout);
            var picker = Assert.IsType<CoverPickerView>(changeFlyout.Content);
            Assert.True(changeFlyout.IsOpen);
            Assert.Equal("violet", picker.SelectedPreset);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.False(surface.IsTouchSelectionActive);
            Assert.False(surface.IsFocused);
            Assert.Equal("alpha", InputTestSupport.TextOf(editor, 0));
            Assert.Equal("beta", InputTestSupport.TextOf(editor, 1));

            ClickButtonEvent(window, CoverOption(picker, "sunset"));

            Assert.False(changeFlyout.IsOpen);
            Assert.Equal("sunset", editor.PageCover);
            Assert.Equal("sunset", editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageCover));
            Assert.Equal(CoverPresetColors("sunset", ThemeVariant.Light), CoverGradientColors(cover));
            Assert.Contains("cover-sunset", cover.Classes);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.False(surface.IsTouchSelectionActive);
            Assert.True(surface.IsFocused);
            Assert.True(editor.CanUndo);

            editor.UndoCommand.Execute(null);
            Pump(window);

            Assert.Equal("violet", editor.PageCover);
            Assert.Equal(CoverPresetColors("violet", ThemeVariant.Light), CoverGradientColors(cover));
            Assert.Contains("cover-violet", cover.Classes);
            Assert.Equal(expectedSelection, editor.Selection);
            Assert.True(surface.IsFocused);

            editor.RedoCommand.Execute(null);
            Pump(window);

            Assert.Equal("sunset", editor.PageCover);
            Assert.Contains("cover-sunset", cover.Classes);
            Assert.Equal(expectedSelection, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ThemeVariantSwitchUpdatesSelectedCoverPresetBrush()
    {
        var editor = new EditorViewModel(HeaderDocument(
            "Theme cover",
            null,
            "ocean",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var cover = FindClass<Border>(header, "page-cover");
            Assert.Equal(CoverPresetColors("ocean", ThemeVariant.Light), CoverGradientColors(cover));

            window.RequestedThemeVariant = ThemeVariant.Dark;
            Pump(window);

            Assert.Equal(CoverPresetColors("ocean", ThemeVariant.Dark), CoverGradientColors(cover));
            Assert.NotEqual(
                CoverPresetColors("ocean", ThemeVariant.Light),
                CoverGradientColors(cover));

            window.RequestedThemeVariant = ThemeVariant.Light;
            Pump(window);

            Assert.Equal(CoverPresetColors("ocean", ThemeVariant.Light), CoverGradientColors(cover));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void UnknownLegacyCoverValueFallsBackToVioletPreset()
    {
        Assert.Equal("violet", PageHeaderView.NormalizeCoverPreset("legacy-blue"));
        Assert.Equal("violet", PageHeaderView.NormalizeCoverPreset("  "));
        Assert.Equal("ocean", PageHeaderView.NormalizeCoverPreset(" Ocean "));
        Assert.Equal(
            "UnieditorPageCoverBrush",
            PageHeaderView.CoverBrushResourceKeyForPreset("legacy-blue"));

        var editor = new EditorViewModel(HeaderDocument(
            "Legacy",
            null,
            "legacy-blue",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var cover = FindClass<Border>(header, "page-cover");
            Assert.True(cover.IsVisible);
            Assert.Contains("cover-violet", cover.Classes);
            Assert.Equal(CoverPresetColors("violet", ThemeVariant.Light), CoverGradientColors(cover));
            Assert.Equal("legacy-blue", editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageCover));

            var changeCover = FindButton(header, "change-cover-button");
            var picker = CoverPickerOf(changeCover);
            ClickButtonEvent(window, changeCover);
            Assert.Equal("violet", picker.SelectedPreset);
            var violetOption = CoverOption(picker, "violet");
            Assert.Contains("selected", violetOption.Classes);
            Assert.True(CoverOptionCheck(violetOption).IsVisible);

            ClickButtonEvent(window, CoverOption(picker, "slate"));
            Assert.Equal("slate", editor.PageCover);
            Assert.Equal("slate", editor.State.Document.Root.Attributes.GetString(AttributeKeys.PageCover));
            Assert.Equal(CoverPresetColors("slate", ThemeVariant.Light), CoverGradientColors(cover));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PhoneWidthKeepsCoverControlsAndPresetPickerInsideViewport()
    {
        var editor = new EditorViewModel(HeaderDocument(
            "Welcome to Unieditor",
            "📝",
            "ocean",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 411, height: 900);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var headerPoint = header.TranslatePoint(new Point(80, 16), window);
            Assert.NotNull(headerPoint);
            window.MouseMove(headerPoint.Value, RawInputModifiers.None);
            Pump(window);

            var changeCover = FindButton(header, "change-cover-button");
            var removeCover = FindButton(header, "remove-cover-button");
            Assert.True(changeCover.IsVisible);
            Assert.True(removeCover.IsVisible);
            var controls = FindClass<FlexPanel>(header, "page-controls");
            Assert.Equal(1d, controls.Opacity, precision: 3);
            Assert.Equal(new Thickness(0, 8, 8, 4), controls.Margin);
            var changeRight = changeCover.TranslatePoint(
                new Point(changeCover.Bounds.Width, 0),
                surface);
            var removeRight = removeCover.TranslatePoint(
                new Point(removeCover.Bounds.Width, 0),
                surface);
            var changeOrigin = changeCover.TranslatePoint(default, surface);
            var removeOrigin = removeCover.TranslatePoint(default, surface);
            Assert.NotNull(changeRight);
            Assert.NotNull(removeRight);
            Assert.NotNull(changeOrigin);
            Assert.NotNull(removeOrigin);
            Assert.True(changeOrigin.Value.X >= 0d);
            Assert.True(changeRight.Value.X <= surface.Bounds.Width + 0.5d);
            Assert.True(removeRight.Value.X <= surface.Bounds.Width + 0.5d);
            Assert.True(changeRight.Value.X <= removeOrigin.Value.X + 0.5d);

            ClickButtonEvent(window, changeCover);
            var picker = CoverPickerOf(changeCover);
            Assert.True(Assert.IsType<Flyout>(changeCover.Flyout).IsOpen);
            Assert.Equal(7, picker.PresetPanel.Children.OfType<Button>().Count());
            Assert.True(picker.Bounds.Width <= 411d + 0.5d);
            var presenter = picker.GetVisualAncestors().OfType<FlyoutPresenter>().FirstOrDefault();
            if (presenter is not null)
            {
                Assert.True(presenter.Bounds.Width <= 411d + 0.5d,
                    $"presenter width {presenter.Bounds.Width}");
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PageControlsShowFocusRingOnKeyboardFocus()
    {
        var editor = new EditorViewModel(HeaderDocument(
            "Focus",
            "📝",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var removeCover = FindButton(header, "remove-cover-button");
            Assert.True(removeCover.Focus(NavigationMethod.Tab, KeyModifiers.None));
            Pump(window);
            var border = Assert.Single(
                removeCover.GetVisualDescendants().OfType<Border>(),
                candidate => candidate.Name == "PART_Border");
            Assert.NotEqual(default, border.BoxShadow);
            Assert.Equal(
                Color.Parse("#FF2383E2"),
                ColorOf(border.BorderBrush));
            Assert.Equal(1d, FindClass<FlexPanel>(header, "page-controls").Opacity, precision: 3);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PageControlsUseBackdropAndHoverForegroundTokens()
    {
        var backdropColor = Color.Parse("#CCFFFFFF");
        var hoverColor = Color.Parse("#FF102030");
        var foregroundColor = Color.Parse("#FF445566");
        var hoverForegroundColor = Color.Parse("#FF778899");
        var overrides = new ResourceDictionary
        {
            ["UnieditorPageControlBackdropBrush"] = new SolidColorBrush(backdropColor),
            ["UnieditorPageControlHoverBackgroundBrush"] = new SolidColorBrush(hoverColor),
            ["UnieditorPageControlsForegroundBrush"] = new SolidColorBrush(foregroundColor),
            ["UnieditorPageControlHoverForegroundBrush"] = new SolidColorBrush(hoverForegroundColor),
        };
        var editor = new EditorViewModel(HeaderDocument(
            "Controls",
            "📝",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700, overrides: overrides);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            var removeCover = FindButton(header, "remove-cover-button");
            var icon = Assert.Single(removeCover.GetVisualDescendants().OfType<Icon>());
            var label = Assert.Single(
                removeCover.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("page-control-label"));
            Assert.Equal(backdropColor, ColorOf(removeCover.Background));
            Assert.Equal(foregroundColor, ColorOf(icon.Foreground));
            Assert.Equal(foregroundColor, ColorOf(label.Foreground));

            var headerPoint = header.TranslatePoint(new Point(60, 22), window);
            Assert.NotNull(headerPoint);
            window.MouseMove(headerPoint.Value, RawInputModifiers.None);
            Pump(window);
            var buttonPoint = removeCover.TranslatePoint(
                new Point(removeCover.Bounds.Width / 2d, removeCover.Bounds.Height / 2d),
                window);
            Assert.NotNull(buttonPoint);
            window.MouseMove(buttonPoint.Value, RawInputModifiers.None);
            Pump(window);

            Assert.Equal(hoverColor, ColorOf(removeCover.Background));
            Assert.Equal(hoverForegroundColor, ColorOf(icon.Foreground));
            Assert.Equal(hoverForegroundColor, ColorOf(label.Foreground));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    private static void AssertPageIconUnclipped(Window window, string context)
    {
        Pump(window);
        var surface = Assert.IsType<EditorSurface>(window.Content);
        var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
        var iconButton = FindClass<Button>(header, "page-icon-button");
        var iconText = FindClass<TextBlock>(header, "page-icon");
        Assert.True(iconButton.IsVisible, $"{context}: page icon button is hidden");
        Assert.True(iconText.IsVisible, $"{context}: page icon text is hidden");
        Assert.True(iconButton.Bounds.Width >= 44d, $"{context}: icon button width {iconButton.Bounds.Width} is too small");
        Assert.True(iconButton.Bounds.Height >= 44d, $"{context}: icon button height {iconButton.Bounds.Height} is too small");

        var textOrigin = iconText.TranslatePoint(default, iconButton);
        Assert.NotNull(textOrigin);
        var textBounds = new Rect(textOrigin.Value, iconText.Bounds.Size);
        Assert.True(
            new Rect(iconButton.Bounds.Size).Contains(textBounds),
            $"{context}: icon layout {textBounds} overflows the icon button {iconButton.Bounds.Size}");
        Assert.True(
            iconText.Bounds.Width + 0.1d >= iconText.TextLayout.Width,
            $"{context}: icon layout width {iconText.TextLayout.Width} exceeds arranged width {iconText.Bounds.Width}");
        Assert.True(
            iconText.Bounds.Height + 0.1d >= iconText.TextLayout.Height,
            $"{context}: icon layout height {iconText.TextLayout.Height} exceeds arranged height {iconText.Bounds.Height}");

        var buttonCenter = new Point(iconButton.Bounds.Width / 2d, iconButton.Bounds.Height / 2d);
        var textCenter = textOrigin.Value + new Point(iconText.Bounds.Width / 2d, iconText.Bounds.Height / 2d);
        Assert.True(
            Math.Abs(textCenter.X - buttonCenter.X) <= 1.5d,
            $"{context}: icon layout center X {textCenter.X} is not centered in button width {iconButton.Bounds.Width}");
        Assert.True(
            Math.Abs(textCenter.Y - buttonCenter.Y) <= 1.5d,
            $"{context}: icon layout center Y {textCenter.Y} is not centered in button height {iconButton.Bounds.Height}");

        var withIcon = CaretTestSupport.CapturePixels(window, out var frameWidth, out var frameHeight);
        iconText.IsVisible = false;
        Pump(window);
        var withoutIcon = CaretTestSupport.CapturePixels(window, out var baselineWidth, out var baselineHeight);
        iconText.IsVisible = true;
        Pump(window);
        Assert.Equal(frameWidth, baselineWidth);
        Assert.Equal(frameHeight, baselineHeight);

        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = -1;
        var maxY = -1;
        for (var y = 0; y < frameHeight; y++)
        {
            for (var x = 0; x < frameWidth; x++)
            {
                var offset = (y * frameWidth + x) * 4;
                if (Math.Abs(withIcon[offset] - withoutIcon[offset]) > 8 ||
                    Math.Abs(withIcon[offset + 1] - withoutIcon[offset + 1]) > 8 ||
                    Math.Abs(withIcon[offset + 2] - withoutIcon[offset + 2]) > 8 ||
                    Math.Abs(withIcon[offset + 3] - withoutIcon[offset + 3]) > 8)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        Assert.True(maxX >= 0, $"{context}: emoji rendered no visible pixels");
        var iconOrigin = iconButton.TranslatePoint(default, window);
        Assert.NotNull(iconOrigin);
        Assert.True(
            iconOrigin.Value.X >= 0d &&
            iconOrigin.Value.Y >= 0d &&
            iconOrigin.Value.X + iconButton.Bounds.Width <= window.Bounds.Width + 0.5d &&
            iconOrigin.Value.Y + iconButton.Bounds.Height <= window.Bounds.Height + 0.5d,
            $"{context}: icon button {iconOrigin.Value} {iconButton.Bounds.Size} escaped the window {window.Bounds.Size}");

        var scaleX = frameWidth / window.Bounds.Width;
        var scaleY = frameHeight / window.Bounds.Height;
        var buttonLeft = iconOrigin.Value.X * scaleX;
        var buttonTop = iconOrigin.Value.Y * scaleY;
        var buttonRight = (iconOrigin.Value.X + iconButton.Bounds.Width) * scaleX;
        var buttonBottom = (iconOrigin.Value.Y + iconButton.Bounds.Height) * scaleY;
        var leftMargin = (minX - buttonLeft) / scaleX;
        var rightMargin = ((buttonRight - 1d) - maxX) / scaleX;
        var topMargin = (minY - buttonTop) / scaleY;
        var bottomMargin = ((buttonBottom - 1d) - maxY) / scaleY;
        Assert.True(leftMargin >= 2d, $"{context}: emoji is clipped on the left, margin {leftMargin:F2}px");
        Assert.True(rightMargin >= 2d, $"{context}: emoji is clipped on the right, margin {rightMargin:F2}px");
        Assert.True(topMargin >= 2d, $"{context}: emoji is clipped on the top, margin {topMargin:F2}px");
        Assert.True(bottomMargin >= 2d, $"{context}: emoji is clipped on the bottom, margin {bottomMargin:F2}px");

        var pixelCenter = new Point((minX + maxX + 1d) / 2d, (minY + maxY + 1d) / 2d);
        var buttonPixelCenter = new Point((buttonLeft + buttonRight) / 2d, (buttonTop + buttonBottom) / 2d);
        Assert.True(
            Math.Abs(pixelCenter.X - buttonPixelCenter.X) <= 3d * scaleX,
            $"{context}: emoji visual center X {pixelCenter.X} drifts from button center {buttonPixelCenter.X}");
        Assert.True(
            Math.Abs(pixelCenter.Y - buttonPixelCenter.Y) <= 3d * scaleY,
            $"{context}: emoji visual center Y {pixelCenter.Y} drifts from button center {buttonPixelCenter.Y}");

        var cover = FindClass<Border>(header, "page-cover");
        if (cover.IsVisible)
        {
            var coverOrigin = cover.TranslatePoint(default, window);
            Assert.NotNull(coverOrigin);
            var coverBottom = coverOrigin.Value.Y + cover.Bounds.Height;
            var buttonCenterY = iconOrigin.Value.Y + iconButton.Bounds.Height / 2d;
            Assert.True(
                Math.Abs(buttonCenterY - coverBottom) <= 1d,
                $"{context}: icon button center {buttonCenterY} should sit on the cover bottom {coverBottom}");
        }

        var titleBox = FindClass<TextBox>(header, "page-title");
        var titleOrigin = titleBox.TranslatePoint(default, window);
        Assert.NotNull(titleOrigin);
        Assert.Equal(
            16d,
            titleOrigin.Value.Y - (iconOrigin.Value.Y + iconButton.Bounds.Height),
            precision: 1);
    }

    [AvaloniaFact]
    public void PageIconRendersUnclippedAcrossLayoutsThemesAndEmojiShapes()
    {
        (string Name, string Emoji, string? Cover, double Width, double Height, ThemeVariant Variant, bool FullWidth, string? PageClass)[] scenarios =
        [
            ("desktop cover", "😄", "violet", 900, 700, ThemeVariant.Light, false, null),
            ("desktop no cover", "📝", null, 900, 700, ThemeVariant.Light, false, null),
            ("phone compact", "😄", "violet", 411, 900, ThemeVariant.Light, false, "compact"),
            ("full width desktop", "😄", "violet", 1440, 900, ThemeVariant.Light, true, "full-width"),
            ("dark cover", "😄", "violet", 900, 700, ThemeVariant.Dark, false, null),
            ("memo emoji", "📝", "violet", 900, 700, ThemeVariant.Light, false, null),
            ("heart emoji", "❤️", "violet", 900, 700, ThemeVariant.Light, false, null),
            ("sun emoji", "☀️", "violet", 900, 700, ThemeVariant.Light, false, null),
            ("family sequence emoji", "👨‍👩‍👧‍👦", "violet", 900, 700, ThemeVariant.Light, false, null),
            ("rainbow flag sequence emoji", "🏳️‍🌈", "violet", 900, 700, ThemeVariant.Light, false, null),
        ];

        foreach (var scenario in scenarios)
        {
            var attributes = Attributes.Empty
                .Set(AttributeKeys.PageTitle, "My page")
                .Set(AttributeKeys.PageIcon, scenario.Emoji);
            if (!string.IsNullOrEmpty(scenario.Cover))
            {
                attributes = attributes.Set(AttributeKeys.PageCover, scenario.Cover);
            }

            if (scenario.FullWidth)
            {
                attributes = attributes.Set(AttributeKeys.FullWidth, AttributeValue.From(true));
            }

            var document = new Document(new Node(
                BlockTypes.Page,
                attributes,
                children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")]));
            var editor = new EditorViewModel(new EditorState(
                document,
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
            var window = TestThemeSupport.ShowEditor(editor, width: scenario.Width, height: scenario.Height);
            try
            {
                if (scenario.Variant != ThemeVariant.Light)
                {
                    window.RequestedThemeVariant = scenario.Variant;
                }

                Pump(window);
                Assert.Equal(scenario.Variant, window.ActualThemeVariant);
                var surface = Assert.IsType<EditorSurface>(window.Content);
                var page = Assert.Single(
                    surface.GetVisualDescendants().OfType<Border>(),
                    border => border.Name == "PART_Page");
                if (scenario.PageClass is not null)
                {
                    Assert.Contains(scenario.PageClass, page.Classes);
                }

                AssertPageIconUnclipped(window, scenario.Name);
            }
            finally
            {
                window.Close();
                editor.Dispose();
            }
        }
    }

    [AvaloniaFact]
    public void PageIconRemainsUnclippedWhileHoveredAndFocused()
    {
        var editor = new EditorViewModel(HeaderDocument(
            "Hover icon",
            "😄",
            "violet",
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            Pump(window);
            AssertPageIconUnclipped(window, "icon default");

            var iconButton = FindClass<Button>(header, "page-icon-button");
            var idleBackground = ColorOf(iconButton.Background);
            var center = iconButton.TranslatePoint(
                new Point(iconButton.Bounds.Width / 2d, iconButton.Bounds.Height / 2d),
                window);
            Assert.NotNull(center);
            window.MouseMove(center.Value, RawInputModifiers.None);
            Pump(window);
            Assert.NotEqual(idleBackground, ColorOf(iconButton.Background));
            AssertPageIconUnclipped(window, "icon hover");

            window.MouseMove(new Point(2, window.Bounds.Height - 2), RawInputModifiers.None);
            Pump(window);
            Assert.True(iconButton.Focus(NavigationMethod.Tab, KeyModifiers.None));
            Pump(window);
            Assert.True(iconButton.IsFocused);
            var border = Assert.Single(
                iconButton.GetVisualDescendants().OfType<Border>(),
                candidate => candidate.Name == "PART_Border");
            Assert.NotEqual(default, border.BoxShadow);
            AssertPageIconUnclipped(window, "icon focus");
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HeaderGridKeepsEmptyIconAndCoverCompositionMetrics()
    {
        var editor = new EditorViewModel(HeaderDocument(null, null, null, BlockTestSupport.TextBlock(BlockTypes.Paragraph, "body")));
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 700);
        try
        {
            Pump(window);
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var header = Assert.IsType<PageHeaderView>(surface.PageHeader);
            var headerRoot = FindClass<Grid>(header, "page-header");
            var title = FindClass<TextBox>(header, "page-title");
            double YOf(Visual visual)
            {
                var point = visual.TranslatePoint(default, surface);
                Assert.NotNull(point);
                return point.Value.Y;
            }
            Assert.Contains("no-icon", headerRoot.Classes);
            Assert.DoesNotContain("has-icon", headerRoot.Classes);
            Assert.Equal(80d, header.Bounds.Height, precision: 1);
            Assert.Equal(32d, YOf(title), precision: 1);
            Assert.Equal(704d, title.Bounds.Width, precision: 1);

            Assert.True(editor.SetPageCover("violet"));
            Pump(window);
            Assert.Contains("has-cover", headerRoot.Classes);
            Assert.DoesNotContain("has-icon", headerRoot.Classes);
            var cover = FindClass<Border>(header, "page-cover");
            Assert.Equal(180d, cover.Bounds.Height, precision: 1);
            Assert.Equal(180d + 16d, YOf(title), precision: 1);
            Assert.Equal(180d + 16d + 48d, header.Bounds.Height, precision: 1);

            Assert.True(editor.SetPageIcon("📝"));
            Pump(window);
            Assert.Contains("has-icon", headerRoot.Classes);
            Assert.DoesNotContain("no-icon", headerRoot.Classes);
            var icon = FindClass<Button>(header, "page-icon-button");
            Assert.Equal(180d - 32d, YOf(icon), precision: 1);
            Assert.Equal(180d + 48d, YOf(title), precision: 1);
            Assert.Equal(180d + 96d, header.Bounds.Height, precision: 1);

            Assert.True(editor.SetPageIcon(null));
            Pump(window);
            Assert.Contains("no-icon", headerRoot.Classes);
            Assert.DoesNotContain("has-icon", headerRoot.Classes);
            Assert.Equal(180d + 16d, YOf(title), precision: 1);

            editor.SetPageCover(null);
            Pump(window);
            Assert.Equal(80d, header.Bounds.Height, precision: 1);
            Assert.Equal(32d, YOf(title), precision: 1);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

}
