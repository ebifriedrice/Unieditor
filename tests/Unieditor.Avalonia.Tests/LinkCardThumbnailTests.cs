using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Services;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class LinkCardThumbnailTests
{
    private sealed class RecordingThumbnailLoader : IThumbnailLoader
    {
        private readonly Func<string, int, CancellationToken, Task<Bitmap?>> _load;

        public RecordingThumbnailLoader(
            Func<string, int, CancellationToken, Task<Bitmap?>> load)
        {
            _load = load;
        }

        public RecordingThumbnailLoader(Bitmap? bitmap)
            : this((_, _, _) => Task.FromResult(bitmap))
        {
        }

        public List<(string Url, int TargetWidth)> Calls { get; } = [];

        public Task<Bitmap?> LoadAsync(
            string url,
            int targetWidth = 480,
            CancellationToken ct = default)
        {
            Calls.Add((url, targetWidth));
            return _load(url, targetWidth, ct);
        }
    }

    private static Bitmap CreateBitmap()
    {
        return new Bitmap(new MemoryStream(TestImages.Png64x32));
    }

    private static EditorViewModel CreateEditor(string? thumbnailUrl)
    {
        var attributes = new List<(string Key, object? Value)>
        {
            (AttributeKeys.Url, "https://example.com/page"),
            (AttributeKeys.Title, "Example"),
        };
        if (thumbnailUrl is not null)
        {
            attributes.Add((AttributeKeys.ThumbnailUrl, thumbnailUrl));
        }

        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "intro"),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Bookmark,
                BlockTestSupport.Attrs(attributes.ToArray())),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "tail"));
        return BlockTestSupport.EditorAt(document, new NodePath(0), 0);
    }

    private static (Window Window, LinkCardBlockView View) ShowWithLoader(
        EditorViewModel editor,
        IThumbnailLoader loader)
    {
        var view = new LinkCardBlockView { ThumbnailLoaderOverride = loader };
        var registry = BlockViewRegistry.CreateDefault();
        registry.Register<LinkCardBlockViewModel>(_ => view);
        var window = TestThemeSupport.ShowEditor(editor, viewRegistry: registry);
        Pump(window);
        return (window, view);
    }

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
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

    private static Border FindThumbnailTile(LinkCardBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("link-card-thumbnail"));
    }

    [AvaloniaFact]
    public void LoadsThumbnailIntoExistingImageAndHidesFallback()
    {
        var bitmap = CreateBitmap();
        var loader = new RecordingThumbnailLoader(bitmap);
        var editor = CreateEditor("https://images.example/cover.png");
        Window? window = null;
        try
        {
            var shown = ShowWithLoader(editor, loader);
            window = shown.Window;
            var image = FindThumbnailImage(shown.View);
            var fallback = FindThumbnailFallback(shown.View);
            var tile = FindThumbnailTile(shown.View);

            var call = Assert.Single(loader.Calls);
            Assert.Equal("https://images.example/cover.png", call.Url);
            Assert.InRange(call.TargetWidth, 320, 480);
            Assert.Same(bitmap, image.Source);
            Assert.Equal(Stretch.UniformToFill, image.Stretch);
            Assert.True(tile.ClipToBounds);
            Assert.False(fallback.IsVisible);
            Assert.False(shown.View.IsThumbnailFallbackVisible);
        }
        finally
        {
            window?.Close();
            editor.Dispose();
            bitmap.Dispose();
        }
    }

    [AvaloniaFact]
    public void FailedOrThrowingLoadKeepsFallbackVisible()
    {
        IThumbnailLoader[] loaders =
        [
            new RecordingThumbnailLoader((Bitmap?)null),
            new RecordingThumbnailLoader((_, _, _) =>
                throw new InvalidOperationException("thumbnail decode failed")),
        ];
        foreach (var loader in loaders)
        {
            var editor = CreateEditor("https://images.example/missing.png");
            Window? window = null;
            try
            {
                var shown = ShowWithLoader(editor, loader);
                window = shown.Window;
                var image = FindThumbnailImage(shown.View);
                var fallback = FindThumbnailFallback(shown.View);

                Assert.Single(((RecordingThumbnailLoader)loader).Calls);
                Assert.Null(image.Source);
                Assert.True(fallback.IsVisible);
                Assert.True(shown.View.IsThumbnailFallbackVisible);
            }
            finally
            {
                window?.Close();
                editor.Dispose();
            }
        }
    }

    [AvaloniaFact]
    public void ThumbnailUrlChangeLoadsNewBitmapAndClearingRestoresFallback()
    {
        var bitmapOne = CreateBitmap();
        var bitmapTwo = CreateBitmap();
        var loader = new RecordingThumbnailLoader((url, _, _) =>
            Task.FromResult<Bitmap?>(url switch
            {
                "https://images.example/one.png" => bitmapOne,
                "https://images.example/two.png" => bitmapTwo,
                _ => null,
            }));
        var editor = CreateEditor("https://images.example/one.png");
        Window? window = null;
        try
        {
            var shown = ShowWithLoader(editor, loader);
            window = shown.Window;
            var image = FindThumbnailImage(shown.View);
            var fallback = FindThumbnailFallback(shown.View);
            Assert.Same(bitmapOne, image.Source);
            Assert.False(fallback.IsVisible);
            Assert.Single(loader.Calls);

            Assert.True(BlockCommands.SetBlockAttributes(
                editor.State,
                new NodePath(1),
                BlockTestSupport.Attrs(
                    (AttributeKeys.Url, "https://example.com/page"),
                    (AttributeKeys.Title, "Example"),
                    (AttributeKeys.ThumbnailUrl, "https://images.example/two.png")),
                replace: true));
            Pump(window);

            Assert.Equal(2, loader.Calls.Count);
            Assert.Equal("https://images.example/two.png", loader.Calls[1].Url);
            Assert.Same(bitmapTwo, image.Source);
            Assert.False(fallback.IsVisible);

            Assert.True(BlockCommands.SetBlockAttributes(
                editor.State,
                new NodePath(1),
                BlockTestSupport.Attrs(
                    (AttributeKeys.Url, "https://example.com/page"),
                    (AttributeKeys.Title, "Example")),
                replace: true));
            Pump(window);

            Assert.Equal(2, loader.Calls.Count);
            Assert.Null(image.Source);
            Assert.True(fallback.IsVisible);
        }
        finally
        {
            window?.Close();
            editor.Dispose();
            bitmapOne.Dispose();
            bitmapTwo.Dispose();
        }
    }

    [AvaloniaFact]
    public void DataContextChangeClearsImageAndIgnoresStaleCompletion()
    {
        var bitmap = CreateBitmap();
        var completion = new TaskCompletionSource<Bitmap?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var loader = new RecordingThumbnailLoader((_, _, _) => completion.Task);
        var editor = CreateEditor("https://images.example/one.png");
        var block = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
        var view = new LinkCardBlockView { ThumbnailLoaderOverride = loader };
        var window = new Window { Width = 360, Height = 240, Content = view };
        try
        {
            view.DataContext = block;
            window.Show();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Assert.Single(loader.Calls);

            view.DataContext = null;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            completion.SetResult(bitmap);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var image = FindThumbnailImage(view);
            var fallback = FindThumbnailFallback(view);
            Assert.Null(image.Source);
            Assert.True(fallback.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
            bitmap.Dispose();
        }
    }

    [AvaloniaFact]
    public void DetachCancelsAndIgnoresLaterCompletion()
    {
        var bitmap = CreateBitmap();
        var completion = new TaskCompletionSource<Bitmap?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var loader = new RecordingThumbnailLoader((_, _, _) => completion.Task);
        var editor = CreateEditor("https://images.example/detach.png");
        var block = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
        var view = new LinkCardBlockView { ThumbnailLoaderOverride = loader };
        var window = new Window { Width = 360, Height = 240, Content = view };
        try
        {
            view.DataContext = block;
            window.Show();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Assert.Single(loader.Calls);

            window.Content = null;
            Dispatcher.UIThread.RunJobs();
            completion.SetResult(bitmap);
            Dispatcher.UIThread.RunJobs();

            var image = FindThumbnailImage(view);
            var fallback = FindThumbnailFallback(view);
            Assert.Null(image.Source);
            Assert.True(fallback.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
            bitmap.Dispose();
        }
    }
}
