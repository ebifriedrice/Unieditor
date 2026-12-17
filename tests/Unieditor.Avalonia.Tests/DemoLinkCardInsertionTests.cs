using System.Net;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Services;
using Unieditor.Avalonia.Themes;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Demo;
using Unieditor.Demo.Themes;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class DemoLinkCardInsertionTests
{
    private static readonly Uri LibraryBaseUri = new("avares://Unieditor.Avalonia/");
    private static readonly Uri DemoBaseUri = new("avares://Unieditor.Demo/");
    private static readonly IPAddress PublicAddress = IPAddress.Parse("93.184.216.34");

    private sealed record LinkForm(
        FlexPanel Root,
        TextBox UrlBox,
        ComboBox KindBox,
        Button AddButton,
        Button CancelButton);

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

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static (Button Button, Flyout Flyout) FindAddLinkButton(MainView view)
    {
        var button = view.GetVisualDescendants().OfType<Button>()
            .Single(candidate => string.Equals(candidate.Content?.ToString(), "Add link", StringComparison.Ordinal));
        return (button, Assert.IsType<Flyout>(button.Flyout));
    }

    private static LinkForm FindForm(Flyout flyout)
    {
        var root = Assert.IsType<FlexPanel>(flyout.Content);
        var descendants = root.GetLogicalDescendants().ToList();
        var urlBox = Assert.Single(descendants.OfType<TextBox>());
        var kindBox = Assert.Single(descendants.OfType<ComboBox>());
        var buttons = descendants.OfType<Button>().ToList();
        var addButton = Assert.Single(
            buttons,
            button => string.Equals(button.Content?.ToString(), "Add", StringComparison.Ordinal));
        var cancelButton = Assert.Single(
            buttons,
            button => string.Equals(button.Content?.ToString(), "Cancel", StringComparison.Ordinal));
        return new LinkForm(root, urlBox, kindBox, addButton, cancelButton);
    }

    private static void OpenFlyout(Button button, Flyout flyout, Window window)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(window);
        Assert.True(flyout.IsOpen);
    }

    private static Color ColorOf(IBrush? brush)
    {
        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    private static Func<string, CancellationToken, Task<IPAddress[]>> PublicDns()
    {
        return (_, _) => Task.FromResult(new[] { PublicAddress });
    }

    [AvaloniaFact]
    public void AddLinkFlyoutOpensFromHostButtonValidatesInvalidUrlAndCancels()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Pump(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var (button, flyout) = FindAddLinkButton(view);
            var form = FindForm(flyout);
            Assert.False(flyout.IsOpen);
            Assert.Equal(3, form.KindBox.ItemCount);

            OpenFlyout(button, flyout, window);
            Assert.Equal(0, form.KindBox.SelectedIndex);
            Assert.True(form.UrlBox.IsFocused);
            Assert.True(form.AddButton.IsEnabled);
            Assert.Equal("https://example.com/...", form.UrlBox.PlaceholderText);

            form.UrlBox.Text = "not a valid url";
            form.AddButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.True(flyout.IsOpen);
            Assert.Contains("URL", model.Status);
            Assert.True(form.AddButton.IsEnabled);
            Assert.Equal(27, model.Editor.Blocks.Count);

            form.CancelButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);
            Assert.False(flyout.IsOpen);
            Assert.Equal(27, model.Editor.Blocks.Count);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddLinkFlyoutUsesOverlaySurfaceAndFormTokens()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Pump(window);
            var (button, flyout) = FindAddLinkButton(view);
            Assert.Equal(Colors.Transparent, ColorOf(button.Background));
            Assert.Equal(Color.Parse("#FF7D7A75"), ColorOf(button.Foreground));
            Assert.Equal(14d, button.FontSize);
            Assert.Equal(28d, button.Height);
            Assert.Equal(new CornerRadius(6), button.CornerRadius);
            Assert.Equal("Add link", AutomationProperties.GetName(button));

            OpenFlyout(button, flyout, window);
            var form = FindForm(flyout);
            Assert.Equal(FlexDirection.Column, form.Root.Direction);
            Assert.Equal(FlexWrap.NoWrap, form.Root.Wrap);
            Assert.Equal(8d, form.Root.RowSpacing);
            var presenter = Assert.Single(form.Root.GetVisualAncestors().OfType<FlyoutPresenter>());
            Assert.Equal(Color.Parse("#FFFFFFFF"), ColorOf(presenter.Background));
            Assert.Equal(Color.Parse("#FFE6E5E3"), ColorOf(presenter.BorderBrush));
            Assert.Equal(new Thickness(1), presenter.BorderThickness);
            Assert.Equal(new CornerRadius(10), presenter.CornerRadius);
            Assert.Equal(new Thickness(12), presenter.Padding);

            var labels = form.Root.GetLogicalDescendants().OfType<TextBlock>()
                .Where(label => label.Classes.Contains("link-form-label"))
                .ToList();
            Assert.Equal(2, labels.Count);
            Assert.All(labels, label =>
            {
                Assert.Equal(12d, label.FontSize);
                Assert.Equal(Color.Parse("#FF7D7A75"), ColorOf(label.Foreground));
            });
            Assert.Equal(Color.Parse("#FFF9F8F7"), ColorOf(form.UrlBox.Background));
            Assert.Equal(Color.Parse("#FF2C2C2B"), ColorOf(form.UrlBox.Foreground));
            Assert.Equal(Color.Parse("#FFE6E5E3"), ColorOf(form.UrlBox.BorderBrush));
            Assert.Equal(new CornerRadius(6), form.UrlBox.CornerRadius);
            Assert.Equal(12d, form.UrlBox.FontSize);
            Assert.Equal(Color.Parse("#FFF9F8F7"), ColorOf(form.KindBox.Background));
            Assert.Equal(Color.Parse("#FF2C2C2B"), ColorOf(form.KindBox.Foreground));
            Assert.Equal(new CornerRadius(6), form.KindBox.CornerRadius);
            Assert.Equal(12d, form.KindBox.FontSize);
            Assert.Equal(Colors.Transparent, ColorOf(form.AddButton.Background));
            Assert.Equal(14d, form.AddButton.FontSize);
            Assert.Equal(28d, form.AddButton.Height);
            Assert.Equal(new CornerRadius(6), form.AddButton.CornerRadius);
            Assert.Equal("Add link card", AutomationProperties.GetName(form.AddButton));
            Assert.Equal("Cancel add link", AutomationProperties.GetName(form.CancelButton));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddLinkFlyoutInsertsVideoCardAtSelectionAndRefocusesEditor()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Pump(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            model.Editor.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(26), 0)));
            Pump(window);

            var (button, flyout) = FindAddLinkButton(view);
            var form = FindForm(flyout);
            OpenFlyout(button, flyout, window);
            form.KindBox.SelectedIndex = 1;
            form.UrlBox.Text = "https://www.youtube.com/watch?v=6Z9pQ4y1k2M";
            form.AddButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.False(flyout.IsOpen);
            Assert.Equal(28, model.Editor.Blocks.Count);
            var inserted = Assert.IsType<LinkCardBlockViewModel>(model.Editor.Blocks[26]);
            Assert.True(inserted.IsVideo);
            Assert.Equal(new NodePath(26), inserted.Path);
            Assert.Equal("https://www.youtube.com/watch?v=6Z9pQ4y1k2M", inserted.Url);
            Assert.Equal("YouTube", inserted.SiteName);
            Assert.Equal("youtube", inserted.Provider);
            Assert.Equal("https://i.ytimg.com/vi/6Z9pQ4y1k2M/hqdefault.jpg", inserted.ThumbnailUrl);
            Assert.Equal(string.Empty, inserted.Title);
            Assert.Equal(string.Empty, inserted.Description);
            Assert.Equal(string.Empty, inserted.FileName);
            var following = Assert.IsType<ParagraphBlockViewModel>(model.Editor.Blocks[27]);
            Assert.Equal(new NodePath(27), following.Path);
            Assert.Equal(new NodePath(27), model.Editor.Selection!.Start.Path);
            Assert.IsType<LinkCardBlockView>(editorView.Surface.FindBlockView(inserted));
            Assert.Contains("video", model.Status);
            Assert.True(editorView.Surface.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddLinkFlyoutInsertsPdfCardAtSelectionAndRefocusesEditor()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Pump(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            model.Editor.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(26), 0)));
            Pump(window);

            var (button, flyout) = FindAddLinkButton(view);
            var form = FindForm(flyout);
            OpenFlyout(button, flyout, window);
            form.KindBox.SelectedIndex = 2;
            form.UrlBox.Text = "https://example.com/files/report.pdf";
            form.AddButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.False(flyout.IsOpen);
            Assert.Equal(28, model.Editor.Blocks.Count);
            var inserted = Assert.IsType<LinkCardBlockViewModel>(model.Editor.Blocks[26]);
            Assert.True(inserted.IsPdf);
            Assert.Equal(new NodePath(26), inserted.Path);
            Assert.Equal("https://example.com/files/report.pdf", inserted.Url);
            Assert.Equal("example.com", inserted.SiteName);
            Assert.Equal("report.pdf", inserted.FileName);
            Assert.Equal(string.Empty, inserted.Title);
            Assert.Equal(string.Empty, inserted.Description);
            Assert.Equal(string.Empty, inserted.Provider);
            Assert.Equal(string.Empty, inserted.ThumbnailUrl);
            var following = Assert.IsType<ParagraphBlockViewModel>(model.Editor.Blocks[27]);
            Assert.Equal(new NodePath(27), following.Path);
            Assert.Equal(new NodePath(27), model.Editor.Selection!.Start.Path);
            Assert.IsType<LinkCardBlockView>(editorView.Surface.FindBlockView(inserted));
            Assert.Contains("PDF", model.Status);
            Assert.True(editorView.Surface.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddLinkFlyoutInsertsBookmarkFromFakeMetadataService()
    {
        const string html = """
            <html><head>
              <title>Ignored title</title>
              <meta property="og:title" content="Fetched title" />
              <meta property="og:description" content="Fetched description" />
              <meta property="og:site_name" content="Example Site" />
              <meta property="og:image" content="/cover.png" />
            </head></html>
            """;
        var handler = new FakeHttpMessageHandler(_ => TestHttpResponses.Html(html));
        using var service = new LinkMetadataService(handler, PublicDns());
        var view = new MainView { LinkMetadataServiceOverride = service };
        var window = ShowMainView(view);
        try
        {
            Pump(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            model.Editor.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(26), 0)));
            Pump(window);

            var (button, flyout) = FindAddLinkButton(view);
            var form = FindForm(flyout);
            OpenFlyout(button, flyout, window);
            Assert.Equal(0, form.KindBox.SelectedIndex);
            form.UrlBox.Text = "https://example.com/article";
            form.AddButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.False(flyout.IsOpen);
            Assert.Equal(1, handler.RequestCount);
            Assert.Equal(28, model.Editor.Blocks.Count);
            var inserted = Assert.IsType<LinkCardBlockViewModel>(model.Editor.Blocks[26]);
            Assert.True(inserted.IsBookmark);
            Assert.Equal(new NodePath(26), inserted.Path);
            Assert.Equal("https://example.com/article", inserted.Url);
            Assert.Equal("Fetched title", inserted.Title);
            Assert.Equal("Fetched description", inserted.Description);
            Assert.Equal("Example Site", inserted.SiteName);
            Assert.Equal("https://example.com/cover.png", inserted.ThumbnailUrl);
            Assert.Equal(string.Empty, inserted.Provider);
            Assert.Equal(string.Empty, inserted.FileName);
            Assert.True(inserted.HasDescription);
            var following = Assert.IsType<ParagraphBlockViewModel>(model.Editor.Blocks[27]);
            Assert.Equal(new NodePath(27), following.Path);
            Assert.Equal(new NodePath(27), model.Editor.Selection!.Start.Path);
            Assert.IsType<LinkCardBlockView>(editorView.Surface.FindBlockView(inserted));
            Assert.Contains("bookmark", model.Status);
            Assert.True(editorView.Surface.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddLinkFlyoutInsertsFallbackBookmarkWhenFetchFails()
    {
        var handler = new FakeHttpMessageHandler(_ => TestHttpResponses.Status(HttpStatusCode.NotFound));
        using var service = new LinkMetadataService(handler, PublicDns());
        var view = new MainView { LinkMetadataServiceOverride = service };
        var window = ShowMainView(view);
        try
        {
            Pump(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            model.Editor.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(26), 0)));
            Pump(window);

            var (button, flyout) = FindAddLinkButton(view);
            var form = FindForm(flyout);
            OpenFlyout(button, flyout, window);
            form.UrlBox.Text = "https://www.example.com/missing";
            form.AddButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.False(flyout.IsOpen);
            Assert.Equal(1, handler.RequestCount);
            Assert.Equal(28, model.Editor.Blocks.Count);
            var inserted = Assert.IsType<LinkCardBlockViewModel>(model.Editor.Blocks[26]);
            Assert.True(inserted.IsBookmark);
            Assert.Equal(new NodePath(26), inserted.Path);
            Assert.Equal("https://www.example.com/missing", inserted.Url);
            Assert.Equal(string.Empty, inserted.Title);
            Assert.Equal(string.Empty, inserted.Description);
            Assert.Equal("example.com", inserted.SiteName);
            Assert.Equal("example.com", inserted.DisplayTitle);
            Assert.Equal(string.Empty, inserted.ThumbnailUrl);
            Assert.Equal(string.Empty, inserted.Provider);
            Assert.Equal(string.Empty, inserted.FileName);
            Assert.Contains("Could not fetch", model.Status);
            Assert.Contains("preview", model.Status);
            Assert.Equal(new NodePath(27), model.Editor.Selection!.Start.Path);
            Assert.IsType<LinkCardBlockView>(editorView.Surface.FindBlockView(inserted));
            Assert.True(editorView.Surface.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddLinkFlyoutDisablesAddWhileFetchingAndCancelCancelsRequest()
    {
        var responseSource = new TaskCompletionSource<HttpResponseMessage>();
        var cancellationObserved = new TaskCompletionSource<bool>();
        var handler = new FakeHttpMessageHandler((request, ct) =>
        {
            ct.Register(() =>
            {
                cancellationObserved.TrySetResult(true);
                responseSource.TrySetCanceled(ct);
            });
            return responseSource.Task;
        });
        using var service = new LinkMetadataService(handler, PublicDns());
        var view = new MainView { LinkMetadataServiceOverride = service };
        var window = ShowMainView(view);
        try
        {
            Pump(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var (button, flyout) = FindAddLinkButton(view);
            var form = FindForm(flyout);
            OpenFlyout(button, flyout, window);
            form.UrlBox.Text = "https://example.com/slow";
            form.AddButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.True(flyout.IsOpen);
            Assert.False(form.AddButton.IsEnabled);
            Assert.True(form.CancelButton.IsEnabled);
            Assert.Equal("Fetching link preview...", model.Status);
            Assert.Equal(1, handler.RequestCount);
            Assert.Equal(27, model.Editor.Blocks.Count);

            form.CancelButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);
            Assert.False(flyout.IsOpen);
            Assert.True(form.AddButton.IsEnabled);
            Assert.True(cancellationObserved.Task.IsCompleted);
            Assert.Equal(27, model.Editor.Blocks.Count);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddLinkFlyoutClosesOnEscapeAndSubmitsWithEnter()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Pump(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var (button, flyout) = FindAddLinkButton(view);
            var form = FindForm(flyout);
            OpenFlyout(button, flyout, window);

            form.UrlBox.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Escape,
            });
            Pump(window);
            Assert.False(flyout.IsOpen);
            Assert.Equal(27, model.Editor.Blocks.Count);

            model.Editor.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(26), 0)));
            Pump(window);
            OpenFlyout(button, flyout, window);
            Assert.Equal(0, form.KindBox.SelectedIndex);
            form.KindBox.SelectedIndex = 2;
            form.UrlBox.Text = "https://example.com/files/enter.pdf";
            form.UrlBox.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Enter,
            });
            Pump(window);

            Assert.False(flyout.IsOpen);
            Assert.Equal(28, model.Editor.Blocks.Count);
            var inserted = Assert.IsType<LinkCardBlockViewModel>(model.Editor.Blocks[26]);
            Assert.True(inserted.IsPdf);
            Assert.Equal("enter.pdf", inserted.FileName);
            Assert.Contains("PDF", model.Status);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddLinkFlyoutFitsInsidePhoneWidthWindow()
    {
        var view = new MainView();
        var window = ShowMainView(view, width: 360, height: 640);
        try
        {
            Pump(window);
            var (button, flyout) = FindAddLinkButton(view);
            var form = FindForm(flyout);
            OpenFlyout(button, flyout, window);

            Assert.True(flyout.IsOpen);
            Assert.True(form.UrlBox.IsFocused);
            Assert.InRange(form.Root.Bounds.Width, 1d, 360.5d);
            Assert.True(form.Root.Bounds.Height > 0d);
            Assert.True(form.UrlBox.Bounds.Width > 0d);
            Assert.True(form.AddButton.Bounds.Width > 0d);
            Assert.True(form.CancelButton.Bounds.Width > 0d);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AddLinkFlyoutReportsReadOnlyFailureAndStaysOpen()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Pump(window);
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            model.Editor.IsEditable = false;
            var (button, flyout) = FindAddLinkButton(view);
            var form = FindForm(flyout);
            OpenFlyout(button, flyout, window);
            form.KindBox.SelectedIndex = 2;
            form.UrlBox.Text = "https://example.com/files/readonly.pdf";
            form.AddButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(window);

            Assert.True(flyout.IsOpen);
            Assert.True(form.AddButton.IsEnabled);
            Assert.Contains("read-only", model.Status);
            Assert.Equal(27, model.Editor.Blocks.Count);
        }
        finally
        {
            window.Close();
        }
    }
}
