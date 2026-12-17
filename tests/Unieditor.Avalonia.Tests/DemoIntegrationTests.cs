using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CSharpMath.Avalonia;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Themes;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Demo;
using Unieditor.Demo.Themes;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class DemoIntegrationTests
{
    private static readonly Uri LibraryBaseUri = new("avares://Unieditor.Avalonia/");
    private static readonly Uri DemoBaseUri = new("avares://Unieditor.Demo/");
    private const string SampleIntro =
        "Unieditor is a quiet, block-based editor. Everything on this page is editable, so click into any line and start typing.";
    private const string SampleHint =
        "Type '/' to insert blocks. Select text for formatting.";

    private static Window ShowMainView(MainView view, double width = 1100, double height = 820)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        window.Resources.MergedDictionaries.Add(new UnieditorTheme());
        window.Resources.MergedDictionaries.Add(new ResourceInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorIcons.axaml"),
        });
        window.Resources.MergedDictionaries.Add(new DemoBrand());
        window.Styles.Add(new FluentTheme());
        window.Styles.Add(new StyleInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorControls.axaml"),
        });
        window.Styles.Add(new StyleInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorBlockStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorFileStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorToolbarStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorOverlayStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorMobileStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(DemoBaseUri)
        {
            Source = new Uri("avares://Unieditor.Demo/Themes/DemoStyles.axaml"),
        });
        window.Content = view;
        window.Show();
        window.UpdateLayout();
        return window;
    }

    [AvaloniaFact]
    public void MainViewShowsSampleDocumentAndAcceptsTyping()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            Assert.Same(model.Editor, editorView.Editor);
            Assert.NotNull(model.Editor.Selection);
            Assert.True(model.Editor.Selection.IsCollapsed);
            Assert.Equal(new NodePath(0), model.Editor.Selection.Start.Path);
            Assert.Equal(0, model.Editor.Selection.Start.Offset);

            var blocks = model.Editor.Blocks;
            Assert.Equal(27, blocks.Count);
            Assert.Equal(52, model.Editor.EnumerateBlocks().Count());
            Assert.Equal(
                [
                    BlockTypes.Paragraph,
                    BlockTypes.Callout,
                    BlockTypes.Heading,
                    BlockTypes.Paragraph,
                    BlockTypes.Heading,
                    BlockTypes.BulletedList,
                    BlockTypes.NumberedList,
                    BlockTypes.NumberedList,
                    BlockTypes.TodoList,
                    BlockTypes.TodoList,
                    BlockTypes.Quote,
                    BlockTypes.Code,
                    BlockTypes.Heading,
                    BlockTypes.ColumnList,
                    BlockTypes.Heading,
                    BlockTypes.Paragraph,
                    BlockTypes.Math,
                    BlockTypes.Paragraph,
                    BlockTypes.Divider,
                    BlockTypes.Heading,
                    BlockTypes.Paragraph,
                    BlockTypes.Bookmark,
                    BlockTypes.Video,
                    BlockTypes.Pdf,
                    BlockTypes.Heading,
                    BlockTypes.Table,
                    BlockTypes.Paragraph,
                ],
                blocks.Select(block => block.Type));
            Assert.DoesNotContain(blocks.OfType<HeadingBlockViewModel>(), heading => heading.Level == 1);
            Assert.Equal(SampleIntro, Assert.IsType<ParagraphBlockViewModel>(blocks[0]).Content.Text);
            Assert.Equal(SampleHint, Assert.IsType<CalloutBlockViewModel>(blocks[1]).Content.Text);
            Assert.Single(blocks[5].Children);

            var surface = editorView.Surface;
            var codeBlock = Assert.IsType<CodeBlockViewModel>(blocks[11]);
            Assert.Equal("csharp", codeBlock.Language);
            var codeView = Assert.IsType<CodeBlockView>(surface.FindBlockView(codeBlock));
            Assert.Single(
                codeView.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("code-block"));
            var codeLine = Assert.IsType<RichTextLine>(surface.FindLine(codeBlock));
            Assert.Contains("code-line", codeLine.Classes);
            Assert.Contains("Console.WriteLine", codeLine.Content!.Text);
            Assert.Equal("csharp", codeLine.SyntaxLanguage);
            Assert.NotEmpty(codeLine.SyntaxTokens);
            Assert.Contains(codeLine.SyntaxTokens, token => token.Kind == Unieditor.Core.Code.SyntaxTokenKind.Keyword);
            Assert.Contains(codeLine.SyntaxTokens, token => token.Kind == Unieditor.Core.Code.SyntaxTokenKind.String);
            Assert.Contains(codeLine.SyntaxTokens, token => token.Kind == Unieditor.Core.Code.SyntaxTokenKind.Function);

            var calloutBlock = Assert.IsType<CalloutBlockViewModel>(blocks[1]);
            Assert.Equal("💡", calloutBlock.Icon);
            Assert.Null(calloutBlock.BackgroundColor);
            Assert.IsType<CalloutBlockView>(surface.FindBlockView(calloutBlock));
            var calloutIcon = Assert.Single(
                surface.FindBlockView(calloutBlock)!.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("callout-icon"));
            Assert.Equal("💡", calloutIcon.Text);

            var inlineMathParagraph = Assert.IsType<ParagraphBlockViewModel>(blocks[17]);
            Assert.Contains(
                inlineMathParagraph.Content.Runs,
                run => run.InlineMath == "E = mc^2");
            int atomIndex = 0;
            foreach (var run in inlineMathParagraph.Content.Runs)
            {
                if (run.InlineMath is not null)
                {
                    break;
                }

                atomIndex += run.Text.Length;
            }

            Assert.Equal('\uFFFC', inlineMathParagraph.Content.Text[atomIndex]);
            var inlineMathLine = Assert.IsType<RichTextLine>(surface.FindLine(inlineMathParagraph));
            Assert.True(inlineMathLine.HasLayout);
            Assert.True(inlineMathLine.DesiredSize.Width > 0);
            Assert.True(inlineMathLine.Bounds.Width > 0);
            Assert.True(inlineMathLine.Bounds.Height > 0);
            Assert.True(inlineMathLine.GetRangeBounds(atomIndex, 1).Width > 0);
            Assert.True(inlineMathLine.GetCaretRect(atomIndex + 1).X > inlineMathLine.GetCaretRect(atomIndex).X);

            var initialFrame = window.CaptureRenderedFrame();
            Assert.NotNull(initialFrame);
            initialFrame.Dispose();

            var mathBlock = Assert.IsType<MathBlockViewModel>(blocks[16]);
            Assert.Equal("\\int_{-\\infty}^{\\infty} e^{-x^2}\\,dx = \\sqrt{\\pi}", mathBlock.Latex);
            Assert.Equal(mathBlock.Latex, mathBlock.DraftLatex);
            Assert.Equal(mathBlock.Latex, mathBlock.PreviewLatex);
            var mathView = Assert.IsType<MathBlockView>(surface.FindBlockView(mathBlock));
            var mathSurface = Assert.Single(mathView.GetVisualDescendants().OfType<MathView>());
            Assert.False(string.IsNullOrEmpty(mathSurface.LaTeX));
            Assert.True(string.IsNullOrEmpty(mathSurface.ErrorMessage));
            Assert.False(mathSurface.EnablePanning);
            Assert.NotNull(mathSurface.Content);

            var columnList = Assert.IsType<ColumnListBlockViewModel>(blocks[13]);
            Assert.Equal(2, columnList.Columns.Count);
            Assert.IsType<ColumnListBlockView>(surface.FindBlockView(columnList));
            Assert.Equal(2, surface.GetVisualDescendants().OfType<ColumnBlockView>().Count());
            foreach (var column in columnList.Columns)
            {
                var columnBlock = Assert.IsType<ColumnBlockViewModel>(column);
                Assert.Equal(2, columnBlock.Blocks.Count);
                Assert.NotNull(surface.FindLine(Assert.IsType<ParagraphBlockViewModel>(columnBlock.Blocks[0])));
                Assert.NotNull(surface.FindLine(Assert.IsType<BulletedListBlockViewModel>(columnBlock.Blocks[1])));
            }

            var sampleTable = Assert.IsType<TableBlockViewModel>(blocks[25]);
            Assert.Equal(3, sampleTable.Rows);
            Assert.Equal(3, sampleTable.Columns);
            Assert.True(sampleTable.HeaderRow);
            var sampleTableView = Assert.IsType<TableBlockView>(surface.FindBlockView(sampleTable));
            var sampleCells = sampleTableView.GetVisualDescendants().OfType<TableCellView>().ToList();
            Assert.Equal(9, sampleCells.Count);
            Assert.Equal(
                "Feature",
                Assert.IsType<ParagraphBlockViewModel>(
                    Assert.Single(Assert.IsType<TableCellBlockViewModel>(sampleTable.CellAt(0, 0)).Blocks)).Content.Text);
            Assert.Contains("header-row", sampleCells[0].Classes);

            Assert.True(editorView.Surface.IsFocused);
            InputTestSupport.TypeText(window, "Hello ");
            window.UpdateLayout();

            Assert.Equal("Hello " + SampleIntro, InputTestSupport.TextOf(model.Editor, 0));

            model.Editor.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 5));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(model.Editor.Toolbar.IsVisible);
            Assert.True(editorView.ToolbarView.IsVisible);
            Assert.True(editorView.ToolbarOverlay.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainViewWrapsContentInResizeAwareInputPaneDecorator()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var decorator = Assert.Single(
                view.GetVisualDescendants().OfType<InputPaneAwareDecorator>());
            Assert.Equal(InputPaneAwareBehavior.Resize, decorator.Behavior);
            Assert.Equal(view.Bounds.Width, decorator.Bounds.Width, precision: 1);
            Assert.Equal(view.Bounds.Height, decorator.Bounds.Height, precision: 1);

            var mainRoot = Assert.IsType<Grid>(decorator.Child);
            Assert.Contains("main-view", mainRoot.Classes);
            Assert.Equal(decorator.Bounds.Width, mainRoot.Bounds.Width, precision: 1);
            Assert.Equal(decorator.Bounds.Height, mainRoot.Bounds.Height, precision: 1);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainViewHostStripUsesSlimGhostActions()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            Assert.Equal(string.Empty, model.Status);

            var hostBar = view.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("host-bar"));
            var hostBarRow = view.GetVisualDescendants().OfType<FlexPanel>()
                .Single(panel => panel.Classes.Contains("host-bar-row"));
            var title = view.GetVisualDescendants().OfType<TextBlock>()
                .Single(text => text.Classes.Contains("host-title"));
            var status = view.GetVisualDescendants().OfType<TextBlock>()
                .Single(text => text.Classes.Contains("host-status"));

            Assert.InRange(hostBar.Bounds.Height, 44d, 48d);
            Assert.Equal(Color.Parse("#FFFFFFFF"), ColorOf(hostBar.Background));
            Assert.Equal(Color.Parse("#FFF0EFED"), ColorOf(hostBar.BorderBrush));
            Assert.Equal(new Thickness(0, 0, 0, 1), hostBar.BorderThickness);

            Assert.Equal(FlexDirection.Row, hostBarRow.Direction);
            Assert.Equal(FlexWrap.Wrap, hostBarRow.Wrap);
            Assert.Equal(4d, hostBarRow.ColumnSpacing);
            Assert.Equal(4d, hostBarRow.RowSpacing);
            Assert.Equal("Unieditor", title.Text);
            Assert.Equal(14d, title.FontSize);
            Assert.Equal(FontWeight.SemiBold, title.FontWeight);
            Assert.Equal(Color.Parse("#FF2C2C2B"), ColorOf(title.Foreground));
            Assert.True(title.Bounds.Width > 0d);
            Assert.True(hostBarRow.Bounds.Height <= 30d);

            var hostButtons = hostBarRow.Children.OfType<Button>().ToList();
            Assert.Equal(
                ["New", "Insert", "Add link", "Full width", "Reset sample"],
                hostButtons.Select(button => button.Content?.ToString()));
            Assert.All(hostButtons, button =>
            {
                Assert.Contains("host-action", button.Classes);
                Assert.Equal(Colors.Transparent, ColorOf(button.Background));
                Assert.Equal(Color.Parse("#FF7D7A75"), ColorOf(button.Foreground));
                Assert.Equal(14d, button.FontSize);
                Assert.Equal(28d, button.Height);
                Assert.Equal(28d, button.MinHeight);
                Assert.Equal(new CornerRadius(6), button.CornerRadius);
                Assert.Equal(28d, button.Bounds.Height, precision: 1);
                Assert.True(button.Bounds.Width > 0d);
                Assert.True(button.Bounds.Right <= hostBarRow.Bounds.Width + 0.5d);
                Assert.True(button.Focusable);
                Assert.Equal(button.Content?.ToString(), AutomationProperties.GetName(button));
            });

            Assert.False(status.IsVisible);
            Assert.Equal(string.Empty, status.Text);

            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            Assert.True(editorView.Bounds.Width <= 1100.5d);
            Assert.True(editorView.Bounds.Height > 700d);
            var editorOrigin = editorView.TranslatePoint(default, view);
            Assert.NotNull(editorOrigin);
            Assert.True(editorOrigin.Value.Y >= hostBar.Bounds.Bottom - 0.5d);
            var mainRoot = view.GetVisualDescendants().OfType<Grid>()
                .Single(grid => grid.Classes.Contains("main-view"));
            Assert.Equal(Color.Parse("#FFFFFFFF"), ColorOf(mainRoot.Background));
            Assert.Equal(Color.Parse("#FF2C2C2B"), ColorOf(view.Foreground));
            Assert.Equal(Color.Parse("#FFFFFFFF"), ColorOf(editorView.Surface.Background));

            var newButton = hostButtons[0];
            var hoverPoint = newButton.TranslatePoint(
                new Point(newButton.Bounds.Width / 2d, newButton.Bounds.Height / 2d),
                window);
            Assert.NotNull(hoverPoint);
            window.MouseMove(hoverPoint.Value, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(Color.Parse("#0F37352F"), ColorOf(newButton.Background));

            window.MouseMove(new Point(1, 1), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(Colors.Transparent, ColorOf(newButton.Background));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainViewRevealsMutedStatusOnlyWhenStatusIsPresent()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var hostBar = view.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("host-bar"));
            var status = view.GetVisualDescendants().OfType<TextBlock>()
                .Single(text => text.Classes.Contains("host-status"));
            Assert.False(status.IsVisible);
            var restingHeight = hostBar.Bounds.Height;
            Assert.InRange(restingHeight, 44d, 48d);

            var newButton = view.GetVisualDescendants().OfType<Button>()
                .Single(button => string.Equals(button.Content?.ToString(), "New", StringComparison.Ordinal));
            newButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            Assert.Contains("New", model.Status);
            Assert.True(status.IsVisible);
            Assert.Equal(model.Status, status.Text);
            Assert.Equal(12d, status.FontSize);
            Assert.Equal(Color.Parse("#FF7D7A75"), ColorOf(status.Foreground));
            Assert.True(status.Bounds.Height > 0d);
            Assert.True(hostBar.Bounds.Height > restingHeight);

            model.Status = string.Empty;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.False(status.IsVisible);
            Assert.Equal(restingHeight, hostBar.Bounds.Height, precision: 1);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainViewHostStripWrapsInsideNarrowPhoneWidth()
    {
        var view = new MainView();
        var window = ShowMainView(view, width: 360, height: 640);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var hostBar = view.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("host-bar"));
            var hostBarRow = view.GetVisualDescendants().OfType<FlexPanel>()
                .Single(panel => panel.Classes.Contains("host-bar-row"));
            var title = view.GetVisualDescendants().OfType<TextBlock>()
                .Single(text => text.Classes.Contains("host-title"));
            Assert.Equal(FlexDirection.Row, hostBarRow.Direction);
            Assert.Equal(FlexWrap.Wrap, hostBarRow.Wrap);
            Assert.InRange(hostBar.Bounds.Width, 0d, 360.5d);
            Assert.True(hostBar.Bounds.Height > 48d);
            Assert.InRange(hostBarRow.Bounds.Width, 0d, 360.5d);
            Assert.True(hostBarRow.Bounds.Height > 40d);
            Assert.True(title.Bounds.Width > 0d);
            Assert.True(title.Bounds.Right <= hostBar.Bounds.Width + 0.5d);
            Assert.All(hostBarRow.Children, child => Assert.True(child.Bounds.Right <= hostBarRow.Bounds.Width + 0.5d));
            var hostButtons = hostBarRow.Children.OfType<Button>().ToList();
            Assert.Equal(
                ["New", "Insert", "Add link", "Full width", "Reset sample"],
                hostButtons.Select(button => button.Content?.ToString()));
            Assert.All(hostButtons, button =>
            {
                Assert.True(button.Bounds.Width > 0d);
                Assert.Equal(button.Content?.ToString(), AutomationProperties.GetName(button));
            });
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            Assert.True(editorView.Bounds.Width <= 360.5d);
            Assert.True(editorView.Bounds.Height > 0d);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainWindowSizesWidePageWorkspace()
    {
        var window = new MainWindow();
        try
        {
            Assert.Equal("Unieditor", window.Title);
            Assert.Equal(1100d, window.Width);
            Assert.Equal(820d, window.Height);
            Assert.Equal(360d, window.MinWidth);
            Assert.Equal(480d, window.MinHeight);
            Assert.IsType<MainView>(window.Content);
        }
        finally
        {
            (window.Content as MainView)?.Dispose();
            window.Content = null;
        }
    }

    [AvaloniaFact]
    public void MainViewInsertMenuInvokesEditorInsertCommands()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var insertButton = view.GetVisualDescendants().OfType<Button>()
                .Single(button => string.Equals(button.Content?.ToString(), "Insert", StringComparison.Ordinal));
            var flyout = Assert.IsType<MenuFlyout>(insertButton.Flyout);
            var items = flyout.Items.OfType<MenuItem>().ToList();
            Assert.Equal(
                ["Code block", "Callout", "Math block", "2 columns", "Table", "Image", "File"],
                items.Select(item => item.Header?.ToString()));

            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            model.Editor.SetSelection(DocumentSelection.Collapsed(
                new DocumentPosition(new NodePath(26), 0)));

            items[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(28, model.Editor.Blocks.Count);
            var insertedMath = Assert.IsType<MathBlockViewModel>(model.Editor.Blocks[26]);
            Assert.Equal(new NodePath(26), insertedMath.Path);
            Assert.Equal(string.Empty, insertedMath.Latex);
            var followingParagraph = Assert.IsType<ParagraphBlockViewModel>(model.Editor.Blocks[27]);
            Assert.Equal(new NodePath(27), followingParagraph.Path);
            Assert.Equal(new NodePath(27), model.Editor.Selection!.Start.Path);
            Assert.IsType<MathBlockView>(editorView.Surface.FindBlockView(insertedMath));
            Assert.True(editorView.Surface.IsFocused);

            items[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(28, model.Editor.Blocks.Count);
            var insertedCode = Assert.IsType<CodeBlockViewModel>(model.Editor.Blocks[27]);
            Assert.Equal(new NodePath(27), insertedCode.Path);
            Assert.True(editorView.Surface.IsFocused);

            items[4].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(29, model.Editor.Blocks.Count);
            var insertedTable = Assert.IsType<TableBlockViewModel>(model.Editor.Blocks[28]);
            Assert.Equal(new NodePath(28), insertedTable.Path);
            Assert.Equal(2, insertedTable.Rows);
            Assert.Equal(2, insertedTable.Columns);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(28, 0, 0), 0)),
                model.Editor.Selection);
            Assert.True(editorView.Surface.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SampleDocumentLinkCardsRenderMetadataAndFallbackTiles()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            var surface = editorView.Surface;
            var blocks = model.Editor.Blocks;

            var bookmark = Assert.IsType<LinkCardBlockViewModel>(blocks[21]);
            Assert.True(bookmark.IsBookmark);
            Assert.Equal("https://avaloniaui.net", bookmark.Url);
            Assert.Equal("Avalonia UI", bookmark.Title);
            Assert.Equal("Avalonia", bookmark.DisplaySiteName);
            Assert.Equal("avaloniaui.net", bookmark.DisplayDomain);
            var bookmarkView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(bookmark));
            Assert.Equal("↗", FindLinkCardText(bookmarkView, "link-card-kind-glyph").Text);
            Assert.Equal("Link", FindLinkCardText(bookmarkView, "link-card-badge-text").Text);
            Assert.True(FindLinkCardFallback(bookmarkView).IsVisible);
            Assert.Null(FindLinkCardImage(bookmarkView).Source);

            var video = Assert.IsType<LinkCardBlockViewModel>(blocks[22]);
            Assert.True(video.IsVideo);
            Assert.Equal("Getting Started with Avalonia", video.Title);
            Assert.Equal("YouTube", video.Provider);
            Assert.Equal("youtube.com", video.DisplaySiteName);
            Assert.Contains("youtube.com", video.Url);
            Assert.False(string.IsNullOrEmpty(video.ThumbnailUrl));
            var videoView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(video));
            Assert.Equal("▶", FindLinkCardText(videoView, "link-card-kind-glyph").Text);
            Assert.Equal("Video", FindLinkCardText(videoView, "link-card-badge-text").Text);
            Assert.True(FindLinkCardFallback(videoView).IsVisible);
            Assert.Null(FindLinkCardImage(videoView).Source);

            var pdf = Assert.IsType<LinkCardBlockViewModel>(blocks[23]);
            Assert.True(pdf.IsPdf);
            Assert.Equal("unieditor-guide.pdf", pdf.DisplayTitle);
            Assert.Equal("unieditor-guide.pdf", pdf.FileName);
            Assert.Equal("example.com", pdf.DisplayDomain);
            var pdfView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(pdf));
            Assert.Equal("PDF", FindLinkCardText(pdfView, "link-card-kind-glyph").Text);
            Assert.Equal("PDF", FindLinkCardText(pdfView, "link-card-badge-text").Text);
            Assert.True(FindLinkCardFallback(pdfView).IsVisible);
            Assert.Null(FindLinkCardImage(pdfView).Source);
        }
        finally
        {
            window.Close();
        }
    }

    private static Color ColorOf(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    private static TextBlock FindLinkCardText(LinkCardBlockView view, string className)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Classes.Contains(className));
    }

    private static Border FindLinkCardFallback(LinkCardBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("link-card-thumbnail-fallback"));
    }

    private static Image FindLinkCardImage(LinkCardBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Image>(),
            image => image.Classes.Contains("link-card-thumbnail-image"));
    }

    [AvaloniaFact]
    public void DemoViewModelResetsNewAndRestoresImmutableSampleDocuments()
    {
        var model = new DemoViewModel();
        try
        {
            Assert.Equal(27, model.Editor.Blocks.Count);
            var sampleDocument = model.Editor.State.Document;
            var root = sampleDocument.Root;
            Assert.Equal(BlockTypes.Page, root.Type);
            Assert.Equal("Welcome to Unieditor", root.Attributes.GetString(AttributeKeys.PageTitle));
            Assert.Equal("📔", root.Attributes.GetString(AttributeKeys.PageIcon));
            Assert.Equal("violet", root.Attributes.GetString(AttributeKeys.PageCover));
            Assert.Equal(SampleIntro, Assert.IsType<ParagraphBlockViewModel>(model.Editor.Blocks[0]).Content.Text);
            Assert.Equal(SampleHint, Assert.IsType<CalloutBlockViewModel>(model.Editor.Blocks[1]).Content.Text);

            var code = Assert.Single(root.Children, node => node.Type == BlockTypes.Code);
            Assert.Equal("csharp", code.Attributes.GetString(AttributeKeys.Language));
            Assert.Contains(root.Children, node => node.Type == BlockTypes.Callout);
            Assert.Contains(root.Children, node => node.Type == BlockTypes.ColumnList);
            var math = Assert.Single(root.Children, node => node.Type == BlockTypes.Math);
            Assert.False(string.IsNullOrWhiteSpace(math.Attributes.GetString(AttributeKeys.Latex)));
            var bookmark = Assert.Single(root.Children, node => node.Type == BlockTypes.Bookmark);
            Assert.Equal("Avalonia", bookmark.Attributes.GetString(AttributeKeys.SiteName));
            var video = Assert.Single(root.Children, node => node.Type == BlockTypes.Video);
            Assert.Equal("YouTube", video.Attributes.GetString(AttributeKeys.Provider));
            Assert.False(string.IsNullOrWhiteSpace(video.Attributes.GetString(AttributeKeys.ThumbnailUrl)));
            var pdf = Assert.Single(root.Children, node => node.Type == BlockTypes.Pdf);
            Assert.Equal("unieditor-guide.pdf", pdf.Attributes.GetString(AttributeKeys.FileName));
            var table = Assert.Single(root.Children, node => node.Type == BlockTypes.Table);
            Assert.True(table.Attributes.GetBool(AttributeKeys.HeaderRow));
            Assert.Equal(3, table.Attributes.GetInt(AttributeKeys.ColsLen));
            Assert.Equal(3, table.Attributes.GetInt(AttributeKeys.RowsLen));

            model.NewDocument();
            Assert.Single(model.Editor.Blocks);
            Assert.Contains("New", model.Status);
            Assert.Equal(27, sampleDocument.Root.Children.Count);
            Assert.Equal("Welcome to Unieditor", root.Attributes.GetString(AttributeKeys.PageTitle));

            model.ResetSample();
            Assert.Equal(27, model.Editor.Blocks.Count);
            Assert.Contains("restored", model.Status);
            Assert.Equal(SampleIntro, InputTestSupport.TextOf(model.Editor, 0));
        }
        finally
        {
            model.Dispose();
        }
    }

    private static void PumpMain(Window window)
    {
        for (var i = 0; i < 4; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static Button MainViewButton(MainView view, string content)
    {
        return view.GetVisualDescendants().OfType<Button>()
            .Single(button => string.Equals(button.Content?.ToString(), content, StringComparison.Ordinal));
    }

    private static void ClickMainButton(Window window, Button button)
    {
        var point = button.TranslatePoint(
            new Point(button.Bounds.Width / 2d, button.Bounds.Height / 2d),
            window);
        Assert.NotNull(point);
        InputTestSupport.Click(window, point.Value);
        PumpMain(window);
    }

    [AvaloniaFact]
    public void MainViewHostBarTogglesFullWidthOnDesktopAndPhone()
    {
        foreach (var (width, height, expectedPageWidth, expectedMargin, compact) in new[]
                 {
                     (1100d, 820d, 908d, 96d, false),
                     (411d, 900d, 363d, 24d, true),
                 })
        {
            var view = new MainView();
            var window = ShowMainView(view, width: width, height: height);
            try
            {
                PumpMain(window);
                var model = Assert.IsType<DemoViewModel>(view.DataContext);
                var editor = model.Editor;
                var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
                var surface = editorView.Surface;
                var page = Assert.Single(
                    surface.GetVisualDescendants().OfType<Border>(),
                    border => border.Name == "PART_Page");
                Assert.False(editor.IsFullWidth);
                Assert.Equal(720d, page.MaxWidth);
                Assert.Equal(0d, page.Margin.Left);

                var button = Assert.Single(
                    view.GetVisualDescendants().OfType<Button>(),
                    candidate => candidate.Name == "HostFullWidthButton");
                Assert.Equal("Full width", button.Content?.ToString());
                Assert.True(button.IsEffectivelyVisible);
                Assert.Equal("Full width", AutomationProperties.GetName(button));
                Assert.True(button.Bounds.Width > 0d && button.Bounds.Height > 0d);
                var buttonRect = button.TranslatePoint(default, window);
                Assert.NotNull(buttonRect);
                Assert.True(buttonRect.Value.X >= 0d);
                Assert.True(buttonRect.Value.X + button.Bounds.Width <= width + 0.5d);

                ClickMainButton(window, button);

                Assert.True(editor.IsFullWidth);
                Assert.Equal(expectedPageWidth, page.Bounds.Width, precision: 1);
                Assert.Equal(new Thickness(expectedMargin, 0, expectedMargin, 0), page.Margin);
                Assert.Contains("full-width", page.Classes);
                if (compact)
                {
                    Assert.Contains("full-width-compact", page.Classes);
                }
                else
                {
                    Assert.DoesNotContain("full-width-compact", page.Classes);
                }

                Assert.Equal("Default width", button.Content?.ToString());
                Assert.Equal("Default width", AutomationProperties.GetName(button));
                Assert.True(surface.IsFocused);

                ClickMainButton(window, button);

                Assert.False(editor.IsFullWidth);
                Assert.Equal(720d, page.MaxWidth);
                Assert.Equal(0d, page.Margin.Left);
                Assert.Equal("Full width", button.Content?.ToString());
                Assert.Equal("Full width", AutomationProperties.GetName(button));
            }
            finally
            {
                window.Close();
            }
        }
    }

    [AvaloniaFact]
    public void MainViewHostActionsFocusEditorAfterNewAndReset()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            PumpMain(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            var surface = editorView.Surface;

            ClickMainButton(window, MainViewButton(view, "New"));
            Assert.Single(model.Editor.Blocks);
            Assert.True(surface.IsFocused);
            Assert.NotNull(model.Editor.Selection);
            Assert.Equal(new NodePath(0), model.Editor.Selection!.Start.Path);

            ClickMainButton(window, MainViewButton(view, "Reset sample"));
            Assert.Equal(27, model.Editor.Blocks.Count);
            Assert.True(surface.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainViewAddLinkFlyoutEscapeAndCancelRestoreEditorFocus()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            PumpMain(window);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            var surface = editorView.Surface;
            var addLink = MainViewButton(view, "Add link");
            var flyout = Assert.IsType<Flyout>(addLink.Flyout);

            ClickMainButton(window, addLink);
            Assert.True(flyout.IsOpen);
            InputTestSupport.PressKey(window, Key.Escape);
            PumpMain(window);
            Assert.False(flyout.IsOpen);
            Assert.True(surface.IsFocused);

            ClickMainButton(window, addLink);
            Assert.True(flyout.IsOpen);
            var content = Assert.IsAssignableFrom<Control>(flyout.Content);
            var cancel = content.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Classes.Contains("link-form-button") &&
                    Equals(button.Content, "Cancel"));
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpMain(window);
            Assert.False(flyout.IsOpen);
            Assert.True(surface.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainViewPhoneTouchDragOverCardsMathAndTodoScrollsAndTapToggles()
    {
        var view = new MainView();
        var window = ShowMainView(view, width: 411, height: 900);
        try
        {
            PumpMain(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            var surface = editorView.Surface;
            var scroll = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height);

            // Touch drag over the page cover also scrolls the page.
            scroll.Offset = new Vector(0, 0);
            PumpMain(window);
            var cover = editorView.Surface.PageHeader!.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("page-cover"));
            var coverPoint = cover.TranslatePoint(new Point(120, 120), window);
            Assert.NotNull(coverPoint);
            var coverEnd = new Point(coverPoint.Value.X, coverPoint.Value.Y - 90d);
            using (var touch = window.TouchBegin(coverPoint.Value, RawInputModifiers.None))
            {
                window.TouchMove(touch, coverEnd, RawInputModifiers.None);
                window.TouchEnd(touch, coverEnd, RawInputModifiers.None);
            }
            PumpMain(window);
            Assert.True(scroll.Offset.Y > 40d, $"touch drag over cover did not scroll: {scroll.Offset.Y}");

            // Touch drag over the title scrolls the page too.
            scroll.Offset = new Vector(0, 0);
            PumpMain(window);
            var titleBox = editorView.Surface.PageHeader!.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.Classes.Contains("page-title"));
            var titlePoint = titleBox.TranslatePoint(new Point(80, titleBox.Bounds.Height / 2d), window);
            Assert.NotNull(titlePoint);
            var titleEnd = new Point(titlePoint.Value.X, titlePoint.Value.Y - 90d);
            using (var touch = window.TouchBegin(titlePoint.Value, RawInputModifiers.None))
            {
                window.TouchMove(touch, titleEnd, RawInputModifiers.None);
                window.TouchEnd(touch, titleEnd, RawInputModifiers.None);
            }
            PumpMain(window);
            Assert.True(scroll.Offset.Y > 40d, $"touch drag over title did not scroll: {scroll.Offset.Y}");

            scroll.Offset = new Vector(0, 0);
            PumpMain(window);
            var titleTapPoint = titleBox.TranslatePoint(new Point(80, titleBox.Bounds.Height / 2d), window);
            Assert.NotNull(titleTapPoint);
            using (var tap = window.TouchBegin(titleTapPoint.Value, RawInputModifiers.None))
            {
                window.TouchEnd(tap, titleTapPoint.Value, RawInputModifiers.None);
            }
            PumpMain(window);
            Assert.True(titleBox.IsFocused, "touch tap on title did not focus it");
            InputTestSupport.FocusSurface(surface);
            PumpMain(window);

            // Link card and math block are interactive children; dragging them must scroll the page.
            var bookmark = Assert.IsType<LinkCardBlockViewModel>(model.Editor.Blocks[21]);
            Assert.True(surface.TryGetBlockBounds(bookmark, out var bookmarkBounds));
            var bookmarkTop = bookmarkBounds.Top + scroll.Offset.Y;
            scroll.Offset = new Vector(0, Math.Clamp(bookmarkTop - 400d, 0d, scroll.Extent.Height - scroll.Viewport.Height));
            PumpMain(window);
            var bookmarkView = Assert.IsType<LinkCardBlockView>(surface.FindBlockView(bookmark));
            var bookmarkOrigin = bookmarkView.TranslatePoint(new Point(80, 40), window);
            Assert.NotNull(bookmarkOrigin);
            var beforeCard = scroll.Offset.Y;
            var cardEnd = new Point(bookmarkOrigin.Value.X, bookmarkOrigin.Value.Y - 120d);
            using (var touch = window.TouchBegin(bookmarkOrigin.Value, RawInputModifiers.None))
            {
                window.TouchMove(touch, cardEnd, RawInputModifiers.None);
                window.TouchEnd(touch, cardEnd, RawInputModifiers.None);
            }
            PumpMain(window);
            Assert.True(scroll.Offset.Y > beforeCard + 40d, $"touch drag over link card did not scroll: {beforeCard} -> {scroll.Offset.Y}");

            var math = Assert.IsType<MathBlockViewModel>(model.Editor.Blocks[16]);
            Assert.True(surface.TryGetBlockBounds(math, out var mathBounds));
            var mathTop = mathBounds.Top + scroll.Offset.Y;
            scroll.Offset = new Vector(0, Math.Clamp(mathTop - 400d, 0d, scroll.Extent.Height - scroll.Viewport.Height));
            PumpMain(window);
            var mathView = Assert.IsType<MathBlockView>(surface.FindBlockView(math));
            var mathOrigin = mathView.TranslatePoint(new Point(100, 40), window);
            Assert.NotNull(mathOrigin);
            var beforeMath = scroll.Offset.Y;
            var mathEnd = new Point(mathOrigin.Value.X, mathOrigin.Value.Y - 120d);
            using (var touch = window.TouchBegin(mathOrigin.Value, RawInputModifiers.None))
            {
                window.TouchMove(touch, mathEnd, RawInputModifiers.None);
                window.TouchEnd(touch, mathEnd, RawInputModifiers.None);
            }
            PumpMain(window);
            Assert.True(scroll.Offset.Y > beforeMath + 40d, $"touch drag over math did not scroll: {beforeMath} -> {scroll.Offset.Y}");

            // Touch drag starting on a todo checkbox scrolls without toggling.
            var todo = Assert.IsType<TodoBlockViewModel>(
                model.Editor.Blocks.OfType<TodoBlockViewModel>().First());
            Assert.True(surface.TryGetBlockBounds(todo, out var todoBounds));
            var todoTop = todoBounds.Top + scroll.Offset.Y;
            scroll.Offset = new Vector(0, Math.Clamp(todoTop - 350d, 0d, scroll.Extent.Height - scroll.Viewport.Height));
            PumpMain(window);
            var selectionBefore = model.Editor.Selection;
            var wasChecked = todo.IsChecked;
            var checkBox = Assert.IsType<TodoBlockView>(surface.FindBlockView(todo))
                .GetVisualDescendants().OfType<CheckBox>().Single();
            var boxOrigin = checkBox.TranslatePoint(new Point(checkBox.Bounds.Width / 2d, checkBox.Bounds.Height / 2d), window);
            Assert.NotNull(boxOrigin);
            var beforeCheckboxDrag = scroll.Offset.Y;
            var checkboxDragEnd = new Point(boxOrigin.Value.X, boxOrigin.Value.Y - 100d);
            using (var drag = window.TouchBegin(boxOrigin.Value, RawInputModifiers.None))
            {
                window.TouchMove(drag, checkboxDragEnd, RawInputModifiers.None);
                window.TouchEnd(drag, checkboxDragEnd, RawInputModifiers.None);
            }
            PumpMain(window);
            Assert.True(scroll.Offset.Y > beforeCheckboxDrag + 40d,
                $"touch drag over checkbox did not scroll: {beforeCheckboxDrag} -> {scroll.Offset.Y}");
            Assert.Equal(wasChecked, todo.IsChecked);
            Assert.Equal(selectionBefore, model.Editor.Selection);

            // Touch tap on a todo checkbox toggles it without clearing selection.
            scroll.Offset = new Vector(0, Math.Clamp(todoTop - 250d, 0d, scroll.Extent.Height - scroll.Viewport.Height));
            PumpMain(window);
            boxOrigin = checkBox.TranslatePoint(new Point(checkBox.Bounds.Width / 2d, checkBox.Bounds.Height / 2d), window);
            Assert.NotNull(boxOrigin);
            using (var tap = window.TouchBegin(boxOrigin.Value, RawInputModifiers.None))
            {
                window.TouchEnd(tap, boxOrigin.Value, RawInputModifiers.None);
            }
            PumpMain(window);
            Assert.Equal(!wasChecked, todo.IsChecked);
            Assert.Equal(selectionBefore, model.Editor.Selection);
            Assert.True(surface.IsFocused || surface.IsKeyboardFocusWithin);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainViewPhoneSlashQueryShowsColumnsAndConverts()
    {
        var view = new MainView();
        var window = ShowMainView(view, width: 411, height: 900);
        try
        {
            PumpMain(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            model.NewDocument();
            model.Status = string.Empty;
            PumpMain(window);
            InputTestSupport.FocusSurface(editorView.Surface);
            InputTestSupport.TypeText(window, "/");
            PumpMain(window);
            InputTestSupport.TypeText(window, "col");
            PumpMain(window);
            Assert.True(editorView.IsBlockInsertMenuOpen);
            var rows = editorView.BlockInsertMenuView.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("menu-row"))
                .ToList();
            Assert.Equal(
                ["2 columns", "3 columns"],
                rows.Select(row => AutomationProperties.GetName(row)));
            Assert.All(rows, row =>
            {
                var icon = Assert.Single(
                    row.GetVisualDescendants().OfType<Border>()
                        .Single(tile => tile.Classes.Contains("menu-icon-tile"))
                        .GetVisualChildren().OfType<Unieditor.Avalonia.Controls.Icon>());
                Assert.True(icon.ResolvedGeometry is not null);
            });
            var menu = editorView.BlockInsertMenuView.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("insert-menu"));
            var menuOrigin = menu.TranslatePoint(default, window);
            Assert.NotNull(menuOrigin);
            Assert.True(menuOrigin.Value.X >= 0d);
            Assert.True(menuOrigin.Value.X + menu.Bounds.Width <= window.Bounds.Width + 0.5d);
            Assert.True(menuOrigin.Value.Y + menu.Bounds.Height <= window.Bounds.Height + 0.5d);

            InputTestSupport.PressKey(window, Key.Enter);
            PumpMain(window);
            Assert.False(editorView.IsBlockInsertMenuOpen);
            Assert.Equal(BlockTypes.ColumnList, model.Editor.Blocks[0].Type);
            Assert.True(editorView.Surface.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }


    [AvaloniaFact]
    public void MainViewInsertMenuAddsImageAndFileUploadBlocks()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var insertButton = view.GetVisualDescendants().OfType<Button>()
                .Single(button => string.Equals(button.Content?.ToString(), "Insert", StringComparison.Ordinal));
            var flyout = Assert.IsType<MenuFlyout>(insertButton.Flyout);
            var items = flyout.Items.OfType<MenuItem>().ToList();
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            model.Editor.SetSelection(DocumentSelection.Collapsed(
                new DocumentPosition(new NodePath(0), 0)));

            var imageItem = items.Single(item => string.Equals(item.Header?.ToString(), "Image", StringComparison.Ordinal));
            imageItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var image = Assert.IsType<ImageBlockViewModel>(model.Editor.Blocks[1]);
            Assert.Equal(BlockTypes.Image, image.Type);
            Assert.True(image.IsEmpty);
            Assert.IsType<ImageBlockView>(editorView.Surface.FindBlockView(image));
            Assert.True(editorView.Surface.IsFocused);

            var fileItem = items.Single(item => string.Equals(item.Header?.ToString(), "File", StringComparison.Ordinal));
            fileItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var file = model.Editor.Blocks.OfType<FileBlockViewModel>().Single();
            Assert.True(file.IsEmpty);
            Assert.IsType<FileBlockView>(editorView.Surface.FindBlockView(file));
            Assert.True(editorView.Surface.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }
}
