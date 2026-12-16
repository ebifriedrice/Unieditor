using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Renders a bookmark, video or pdf link card. The whole card is a Button so pointer and
/// keyboard activation both raise Click without the surrounding editor surface moving its
/// caret. Activation validates the card URL and asks the TopLevel launcher to open absolute
/// http or https URIs externally; invalid or missing URLs are a safe no-op. The thumbnail
/// image is intentionally left without a source in this task, so the fallback tile with a
/// semantic kind glyph stays visible until future loading code assigns an image.
/// </summary>
public partial class LinkCardBlockView : UserControl
{
    public LinkCardBlockView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => UpdateThumbnailFallback();
        AttachedToVisualTree += (_, _) => UpdateThumbnailFallback();
        UpdateThumbnailFallback();
    }

    /// <summary>
    /// Optional launcher override used by tests to observe activation without opening an
    /// external browser. Production code leaves this null and uses the TopLevel launcher.
    /// </summary>
    internal Func<Uri, Task<bool>>? LaunchUriAsyncOverride { get; set; }

    internal bool IsThumbnailFallbackVisible => ThumbnailFallback.IsVisible;

    public static bool TryCreateLaunchUri(string? url, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        var trimmed = url.Trim();
        try
        {
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed))
            {
                return false;
            }

            if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            uri = parsed;
            return true;
        }
        catch (UriFormatException)
        {
            return false;
        }
    }

    internal async Task<bool> OpenUrlAsync()
    {
        if (DataContext is not LinkCardBlockViewModel viewModel ||
            !TryCreateLaunchUri(viewModel.Url, out var uri))
        {
            return false;
        }

        try
        {
            if (LaunchUriAsyncOverride is not null)
            {
                return await LaunchUriAsyncOverride(uri);
            }

            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is null)
            {
                return false;
            }

            return await launcher.LaunchUriAsync(uri);
        }
        catch
        {
            return false;
        }
    }

    private async void OnCardClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            await OpenUrlAsync();
        }
        catch
        {
            // Launch failures must never crash the editor; activation is best effort.
        }
    }

    private void UpdateThumbnailFallback()
    {
        ThumbnailFallback.IsVisible = ThumbnailImage.Source is null;
    }
}
