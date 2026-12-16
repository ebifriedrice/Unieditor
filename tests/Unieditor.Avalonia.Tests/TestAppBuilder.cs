using Avalonia;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Unieditor.Avalonia.Services;
using Unieditor.Avalonia.Views;

[assembly: AvaloniaTestApplication(typeof(Unieditor.Avalonia.Tests.TestAppBuilder))]

namespace Unieditor.Avalonia.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        // Headless view tests must never touch the network when sample link cards carry
        // thumbnail URLs; individual thumbnail tests inject their own loader explicitly.
        LinkCardBlockView.DefaultThumbnailLoaderOverride = NoThumbnailLoader.Instance;
        var attachmentRoot = Path.Combine(
            Path.GetTempPath(),
            "unieditor-test-attachments",
            Guid.NewGuid().ToString("N"));
        FileAttachmentRuntime.Store = new FileAttachmentStore(attachmentRoot);
        return AppBuilder.Configure<Application>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .UseSkia();
    }

    private sealed class NoThumbnailLoader : IThumbnailLoader
    {
        public static readonly NoThumbnailLoader Instance = new();

        public Task<Bitmap?> LoadAsync(
            string url,
            int targetWidth = 480,
            CancellationToken ct = default)
        {
            return Task.FromResult<Bitmap?>(null);
        }
    }
}
