using Avalonia.Media.Imaging;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// Loads a thumbnail bitmap for a URL, bounded to the requested decode width. Implementations
/// validate the URL and must return null instead of throwing on unsafe or failed loads.
/// </summary>
public interface IThumbnailLoader
{
    Task<Bitmap?> LoadAsync(
        string url,
        int targetWidth = 480,
        CancellationToken ct = default);
}
