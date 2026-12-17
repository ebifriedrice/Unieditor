using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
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

public sealed class LinkCardBlockViewTests
{
    private static Node BookmarkNode(
        string url = "https://avaloniaui.net/docs",
        string? title = "Avalonia UI",
        string? description = "Cross-platform .NET UI framework",
        string? siteName = "Avalonia",
        string? thumbnailUrl = null)
    {
        var pairs = new List<(string Key, object? Value)>
        {
            (AttributeKeys.Url, url),
            (AttributeKeys.Title, title),
            (AttributeKeys.Description, description),
            (AttributeKeys.SiteName, siteName),
        };
        if (thumbnailUrl is not null)
        {
            pairs.Add((AttributeKeys.ThumbnailUrl, thumbnailUrl));
        }

        return BlockTestSupport.NonTextBlock(BlockTypes.Bookmark, BlockTestSupport.Attrs(pairs.ToArray()));
    }

    private static Node VideoNode()
    {
        return BlockTestSupport.NonTextBlock(
            BlockTypes.Video,
            BlockTestSupport.Attrs(
                (AttributeKeys.Url, "https://www.youtube.com/watch?v=example"),
                (AttributeKeys.Title, "Getting Started"),
                (AttributeKeys.Description, "Watch the tour"),
                (AttributeKeys.Provider, "YouTube"),
                (AttributeKeys.ThumbnailUrl, "https://i.ytimg.com/vi/example/hqdefault.jpg")));
    }

    private static Node PdfNode()
    {
        return BlockTestSupport.NonTextBlock(
            BlockTypes.Pdf,
            BlockTestSupport.Attrs(
                (AttributeKeys.Url, "https://example.com/files/guide.pdf"),
                (AttributeKeys.FileName, "guide.pdf")));
    }

    private static Button FindCardButton(LinkCardBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("link-card"));
    }

    private static TextBlock FindText(LinkCardBlockView view, string className)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Classes.Contains(className));
    }

    private static Image FindThumbnailImage(LinkCardBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Image>(),
            image => image.Classes.Contains("link-card-thumbnail-image"));
    }

    private static Border FindThumbnailFallback(LinkCardBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("link-card-thumbnail-fallback"));
    }

    private static Border FindThumbnail(LinkCardBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("link-card-thumbnail"));
    }

    private static Point CenterInWindow(Control control, Window window)
    {
        window.UpdateLayout();
        Assert.True(control.Bounds.Width > 0d);
        Assert.True(control.Bounds.Height > 0d);
        var point = control.TranslatePoint(
            new Point(control.Bounds.Width / 2d, control.Bounds.Height / 2d),
            window);
        Assert.True(point.HasValue);
        return point!.Value;
    }

    private static void CaptureFrame(Window window)
    {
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

    [AvaloniaFact]
    public void LinkCardsRenderMetadataFallbacksAndKindGlyphs()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "intro"),
            BookmarkNode(),
            VideoNode(),
            PdfNode(),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "tail"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 2);
        var window = TestThemeSupport.ShowEditor(editor, height: 800);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var bookmark = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
            var video = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[2]);
            var pdf = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[3]);

            var bookmarkView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(bookmark));
            var bookmarkButton = FindCardButton(bookmarkView);
            Assert.Contains("link-card", bookmarkButton.Classes);
            Assert.Equal(new CornerRadius(10), bookmarkButton.CornerRadius);
            Assert.NotNull(bookmarkButton.Transitions);
            Assert.Equal(2, bookmarkButton.Transitions!.Count);
            Assert.All(bookmarkButton.Transitions!, transition => Assert.IsType<BrushTransition>(transition));
            Assert.Equal("Avalonia UI", AutomationProperties.GetName(bookmarkButton));
            Assert.Equal("Avalonia UI", FindText(bookmarkView, "link-card-title").Text);
            var bookmarkDescription = FindText(bookmarkView, "link-card-description");
            Assert.Equal("Cross-platform .NET UI framework", bookmarkDescription.Text);
            Assert.True(bookmarkDescription.IsVisible);
            Assert.Equal("Avalonia", FindText(bookmarkView, "link-card-site").Text);
            Assert.Equal("avaloniaui.net", FindText(bookmarkView, "link-card-domain").Text);
            Assert.Equal("↗", FindText(bookmarkView, "link-card-kind-glyph").Text);
            Assert.Equal("Link", FindText(bookmarkView, "link-card-badge-text").Text);
            Assert.True(FindThumbnailFallback(bookmarkView).IsVisible);
            Assert.Null(FindThumbnailImage(bookmarkView).Source);
            var bookmarkThumbnail = FindThumbnail(bookmarkView);
            Assert.Equal(120d, bookmarkThumbnail.Bounds.Width);
            Assert.Equal(68d, bookmarkThumbnail.Bounds.Height);

            var videoView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(video));
            Assert.Equal("Getting Started", FindText(videoView, "link-card-title").Text);
            Assert.Equal("Watch the tour", FindText(videoView, "link-card-description").Text);
            Assert.Equal("youtube.com", FindText(videoView, "link-card-site").Text);
            Assert.Equal("youtube.com", FindText(videoView, "link-card-domain").Text);
            Assert.Equal("▶", FindText(videoView, "link-card-kind-glyph").Text);
            Assert.Equal("Video", FindText(videoView, "link-card-badge-text").Text);
            Assert.True(FindThumbnailFallback(videoView).IsVisible);
            Assert.Null(FindThumbnailImage(videoView).Source);

            var pdfView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(pdf));
            Assert.Equal("guide.pdf", FindText(pdfView, "link-card-title").Text);
            Assert.False(FindText(pdfView, "link-card-description").IsVisible);
            Assert.Equal("example.com", FindText(pdfView, "link-card-site").Text);
            Assert.Equal("example.com", FindText(pdfView, "link-card-domain").Text);
            Assert.Equal("PDF", FindText(pdfView, "link-card-kind-glyph").Text);
            Assert.Equal("PDF", FindText(pdfView, "link-card-badge-text").Text);
            Assert.True(FindThumbnailFallback(pdfView).IsVisible);
            Assert.Null(FindThumbnailImage(pdfView).Source);
            Assert.Equal("guide.pdf", AutomationProperties.GetName(FindCardButton(pdfView)));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }


    [AvaloniaFact]
    public void MalformedAndMissingUrlsRenderSafelyWithFallbackTitles()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "intro"),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Bookmark,
                BlockTestSupport.Attrs((AttributeKeys.Url, "not a url"))),
            BlockTestSupport.NonTextBlock(BlockTypes.Video),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Pdf,
                BlockTestSupport.Attrs(
                    (AttributeKeys.Url, "http://["),
                    (AttributeKeys.FileName, "broken.pdf"))));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var malformed = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
            var malformedView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(malformed));
            Assert.Equal("not a url", FindText(malformedView, "link-card-title").Text);
            Assert.Equal(string.Empty, FindText(malformedView, "link-card-site").Text);
            Assert.Equal(string.Empty, FindText(malformedView, "link-card-domain").Text);
            Assert.Equal("↗", FindText(malformedView, "link-card-kind-glyph").Text);
            Assert.True(FindThumbnailFallback(malformedView).IsVisible);
            Assert.Null(FindThumbnailImage(malformedView).Source);
            Assert.False(FindText(malformedView, "link-card-description").IsVisible);

            var missing = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[2]);
            var missingView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(missing));
            Assert.Equal(string.Empty, FindText(missingView, "link-card-title").Text);
            Assert.Equal(string.Empty, FindText(missingView, "link-card-site").Text);
            Assert.Equal(string.Empty, FindText(missingView, "link-card-domain").Text);
            Assert.Equal("▶", FindText(missingView, "link-card-kind-glyph").Text);
            Assert.True(FindThumbnailFallback(missingView).IsVisible);
            Assert.Null(FindThumbnailImage(missingView).Source);

            var pdf = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[3]);
            var pdfView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(pdf));
            Assert.Equal("broken.pdf", FindText(pdfView, "link-card-title").Text);
            Assert.Equal(string.Empty, FindText(pdfView, "link-card-domain").Text);
            Assert.Equal("PDF", FindText(pdfView, "link-card-kind-glyph").Text);
            Assert.True(FindThumbnailFallback(pdfView).IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }


    [AvaloniaFact]
    public void ClickingCardLaunchesUrlWithoutMovingCaretOrSelection()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "before"),
            BookmarkNode(url: "https://avaloniaui.net/docs"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "after"));
        var editor = new EditorViewModel(new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 1),
                new DocumentPosition(new NodePath(0), 4))));
        var selectionBefore = editor.Selection;
        var documentBefore = editor.State.Document;
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var surface = Assert.IsType<EditorSurface>(window.Content);
            InputTestSupport.FocusSurface(surface);
            var card = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
            var view = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(card));
            var button = FindCardButton(view);
            var launched = new List<Uri>();
            view.LaunchUriAsyncOverride = uri =>
            {
                launched.Add(uri);
                return Task.FromResult(true);
            };

            InputTestSupport.Click(window, CenterInWindow(button, window));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var uri = Assert.Single(launched);
            Assert.Equal("https://avaloniaui.net/docs", uri.AbsoluteUri);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.Same(documentBefore, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Same(card, editor.Blocks[1]);

            launched.Clear();
            button.Focus();
            Assert.True(button.IsFocused);
            InputTestSupport.PressKey(window, Key.Space);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("https://avaloniaui.net/docs", Assert.Single(launched).AbsoluteUri);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.Same(documentBefore, editor.State.Document);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }


    [AvaloniaFact]
    public void InvalidLaunchSchemesAreIgnoredAndValidationHelperRejectsThem()
    {
        string[] validUrls =
        [
            "https://avaloniaui.net",
            "http://example.com/path?x=1",
            "  https://example.com/trimmed  ",
        ];
        foreach (var url in validUrls)
        {
            Assert.True(LinkCardBlockView.TryCreateLaunchUri(url, out var uri));
            Assert.NotNull(uri);
            Assert.True(uri!.Scheme is "http" or "https");
        }

        string?[] invalidUrls =
        [
            null,
            "",
            "   ",
            "not a url",
            "ftp://example.com/file",
            "javascript:alert(1)",
            "file:///tmp/card",
            "mailto:someone@example.com",
            "data:text/plain,hi",
            "http://[",
        ];
        foreach (var url in invalidUrls)
        {
            Assert.False(LinkCardBlockView.TryCreateLaunchUri(url, out var uri));
            Assert.Null(uri);
        }

        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "before"),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Bookmark,
                BlockTestSupport.Attrs((AttributeKeys.Url, "javascript:alert(1)"))));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 2);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var card = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
            var view = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(card));
            var launchCount = 0;
            view.LaunchUriAsyncOverride = _ =>
            {
                launchCount++;
                return Task.FromResult(true);
            };
            var selectionBefore = editor.Selection;

            Assert.False(view.OpenUrlAsync().GetAwaiter().GetResult());
            InputTestSupport.Click(window, CenterInWindow(FindCardButton(view), window));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(0, launchCount);
            Assert.Equal(selectionBefore, editor.Selection);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }


    [AvaloniaFact]
    public void PhoneWidthLayoutStaysInsideSurfaceAndTrimsCardText()
    {
        var longTitle = "A very long bookmark title that should wrap and trim inside a narrow card without overflowing";
        var longDescription = "This description is intentionally long enough to need multiple lines and then be trimmed " +
            "so the phone width layout stays inside the editor surface and never pushes the card wider than the viewport.";
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "intro"),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Bookmark,
                BlockTestSupport.Attrs(
                    (AttributeKeys.Url, "https://www.example.com/a/very/long/path/that/keeps/going/and/going"),
                    (AttributeKeys.Title, longTitle),
                    (AttributeKeys.Description, longDescription))));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var window = TestThemeSupport.ShowEditor(editor, width: 360, height: 640);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var card = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
            var view = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(card));
            var button = FindCardButton(view);
            var title = FindText(view, "link-card-title");
            var description = FindText(view, "link-card-description");
            var site = FindText(view, "link-card-site");
            var domain = FindText(view, "link-card-domain");
            var thumbnail = FindThumbnail(view);

            Assert.True(surface.Bounds.Width <= window.Bounds.Width + 0.5d);
            var origin = button.TranslatePoint(default, window);
            var right = button.TranslatePoint(new Point(button.Bounds.Width, 0), window);
            Assert.True(origin.HasValue && right.HasValue);
            Assert.True(origin!.Value.X >= -0.5d);
            Assert.True(right!.Value.X <= window.Bounds.Width + 0.5d);
            Assert.True(button.Bounds.Width <= surface.Bounds.Width + 0.5d);
            Assert.True(thumbnail.Bounds.Width > 0d);
            Assert.True(thumbnail.Bounds.Width <= button.Bounds.Width);
            Assert.True(title.Bounds.Width > 0d);
            Assert.True(description.Bounds.Width > 0d);

            foreach (var text in new[] { title, description, site, domain })
            {
                var topLeft = text.TranslatePoint(default, button);
                var topRight = text.TranslatePoint(new Point(text.Bounds.Width, 0), button);
                Assert.True(topLeft.HasValue && topRight.HasValue);
                Assert.True(topLeft!.Value.X >= -0.5d);
                Assert.True(topRight!.Value.X <= button.Bounds.Width + 0.5d);
            }

            Assert.Equal(TextTrimming.CharacterEllipsis, title.TextTrimming);
            Assert.Equal(TextTrimming.CharacterEllipsis, description.TextTrimming);
            Assert.Equal(TextWrapping.Wrap, title.TextWrapping);
            Assert.Equal(TextWrapping.Wrap, description.TextWrapping);
            Assert.Equal(2, title.MaxLines);
            Assert.Equal(2, description.MaxLines);
            Assert.Equal(TextWrapping.NoWrap, site.TextWrapping);
            Assert.Equal(TextWrapping.NoWrap, domain.TextWrapping);
            CaptureFrame(window);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }


    [AvaloniaFact]
    public void ThemeOverridesChangeCardColorsAndTypography()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "intro"),
            BookmarkNode());
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var overrides = new ResourceDictionary
        {
            ["UnieditorLinkCardBackgroundBrush"] = new SolidColorBrush(Color.Parse("#FF112233")),
            ["UnieditorLinkCardBorderBrush"] = new SolidColorBrush(Color.Parse("#FF445566")),
            ["UnieditorLinkCardTitleBrush"] = new SolidColorBrush(Color.Parse("#FF00AA00")),
            ["UnieditorLinkCardDescriptionBrush"] = new SolidColorBrush(Color.Parse("#FF0000FF")),
            ["UnieditorLinkCardThumbnailBackgroundBrush"] = new SolidColorBrush(Color.Parse("#FF778899")),
            ["UnieditorLinkCardThumbnailForegroundBrush"] = new SolidColorBrush(Color.Parse("#FFAABBCC")),
            ["UnieditorLinkCardBadgeBackgroundBrush"] = new SolidColorBrush(Color.Parse("#FF223344")),
            ["UnieditorLinkCardBadgeForegroundBrush"] = new SolidColorBrush(Color.Parse("#FFDDEEFF")),
            ["UnieditorLinkCardTitleFontSize"] = 22d,
            ["UnieditorLinkCardTitleFontWeight"] = FontWeight.Bold,
            ["UnieditorLinkCardPadding"] = new Thickness(10, 9),
            ["UnieditorLinkCardThumbnailWidth"] = 96d,
        };
        var window = TestThemeSupport.ShowEditor(editor, overrides: overrides);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var card = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
            var view = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(card));
            var button = FindCardButton(view);
            Assert.Equal(
                Color.Parse("#FF112233"),
                Assert.IsAssignableFrom<ISolidColorBrush>(button.Background).Color);
            Assert.Equal(
                Color.Parse("#FF445566"),
                Assert.IsAssignableFrom<ISolidColorBrush>(button.BorderBrush).Color);
            Assert.Equal(new Thickness(10, 9), button.Padding);
            Assert.Equal(96d, FindThumbnail(view).Bounds.Width);

            var title = FindText(view, "link-card-title");
            Assert.Equal(22d, title.FontSize);
            Assert.Equal(FontWeight.Bold, title.FontWeight);
            Assert.Equal(
                Color.Parse("#FF00AA00"),
                Assert.IsAssignableFrom<ISolidColorBrush>(title.Foreground).Color);
            var description = FindText(view, "link-card-description");
            Assert.Equal(
                Color.Parse("#FF0000FF"),
                Assert.IsAssignableFrom<ISolidColorBrush>(description.Foreground).Color);
            Assert.Equal(
                Color.Parse("#FF778899"),
                Assert.IsAssignableFrom<ISolidColorBrush>(FindThumbnailFallback(view).Background).Color);
            Assert.Equal(
                Color.Parse("#FFAABBCC"),
                Assert.IsAssignableFrom<ISolidColorBrush>(FindText(view, "link-card-kind-glyph").Foreground).Color);
            var badge = Assert.Single(
                view.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("link-card-badge"));
            Assert.Equal(
                Color.Parse("#FF223344"),
                Assert.IsAssignableFrom<ISolidColorBrush>(badge.Background).Color);
            Assert.Equal(
                Color.Parse("#FFDDEEFF"),
                Assert.IsAssignableFrom<ISolidColorBrush>(FindText(view, "link-card-badge-text").Foreground).Color);

            window.Resources["UnieditorLinkCardTitleFontSize"] = 26d;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(26d, title.FontSize);
            CaptureFrame(window);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }


    [AvaloniaFact]
    public void EnterAndTypingAfterCardInsertParagraphWithoutTouchingCard()
    {
        var document = BlockTestSupport.Page(
            BookmarkNode(),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "after"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(1), 5);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var cardNode = editor.State.Document.Root.Children[0];
            InputTestSupport.PressKey(window, Key.Enter);

            Assert.Equal(3, editor.Blocks.Count);
            var card = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[0]);
            Assert.Equal("Avalonia UI", card.Title);
            Assert.Same(cardNode, editor.State.Document.Root.Children[0]);
            Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            var inserted = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            Assert.Equal(string.Empty, inserted.Content.Text);
            Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);

            InputTestSupport.TypeText(window, "typed");
            Assert.Equal("typed", inserted.Content.Text);
            Assert.Equal(5, inserted.CaretOffset);
            Assert.Equal("after", InputTestSupport.TextOf(editor, 1));
            Assert.Same(cardNode, editor.State.Document.Root.Children[0]);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
