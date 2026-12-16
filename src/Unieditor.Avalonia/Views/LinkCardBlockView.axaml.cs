using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Unieditor.Avalonia.Services;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Renders a bookmark, video or pdf link card. The whole card is a Button so pointer and
/// keyboard activation both raise Click without the surrounding editor surface moving its
/// caret. Activation validates the card URL and asks the TopLevel launcher to open absolute
/// http or https URIs externally; invalid or missing URLs are a safe no-op. When the card has
/// a thumbnail URL and is attached to the visual tree, the view asks the thumbnail loader for
/// a bounded-size image, shows it with the existing UniformToFill and clipped tile, and hides
/// the semantic glyph fallback. Loads are cancelled on DataContext changes, URL changes and
/// detach, stale completions are ignored, and any failure keeps or restores the fallback.
/// </summary>
public partial class LinkCardBlockView : UserControl
{
    private const int ThumbnailTargetWidth = 360;

    private LinkCardBlockViewModel? _observedViewModel;
    private CancellationTokenSource? _thumbnailLoadCts;
    private long _thumbnailLoadVersion;
    private bool _isAttached;

    public LinkCardBlockView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => OnDataContextChanged();
        AttachedToVisualTree += (_, _) => OnAttachedToVisualTree();
        DetachedFromVisualTree += (_, _) => OnDetachedFromVisualTree();
        UpdateThumbnailFallback();
    }

    /// <summary>
    /// Optional launcher override used by tests to observe activation without opening an
    /// external browser. Production code leaves this null and uses the TopLevel launcher.
    /// </summary>
    internal Func<Uri, Task<bool>>? LaunchUriAsyncOverride { get; set; }

    /// <summary>
    /// Optional per-view thumbnail loader override used by tests to supply a deterministic
    /// bitmap without network access. Production code leaves this null and uses
    /// <see cref="ThumbnailLoader.Default"/>.
    /// </summary>
    internal IThumbnailLoader? ThumbnailLoaderOverride { get; set; }

    /// <summary>
    /// Optional process-wide fallback loader override for headless test environments. When
    /// set, views without an instance override use it instead of the shared network loader,
    /// keeping sample documents and rendering tests offline.
    /// </summary>
    internal static IThumbnailLoader? DefaultThumbnailLoaderOverride { get; set; }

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

    private void OnDataContextChanged()
    {
        CancelThumbnailLoad();
        if (_observedViewModel is not null)
        {
            _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _observedViewModel = DataContext as LinkCardBlockViewModel;
        if (_observedViewModel is not null)
        {
            _observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        ThumbnailImage.Source = null;
        UpdateThumbnailFallback();
        if (_isAttached)
        {
            StartThumbnailLoad();
        }
    }

    private void OnAttachedToVisualTree()
    {
        _isAttached = true;
        StartThumbnailLoad();
    }

    private void OnDetachedFromVisualTree()
    {
        _isAttached = false;
        CancelThumbnailLoad();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.PropertyName) &&
            !string.Equals(e.PropertyName, nameof(LinkCardBlockViewModel.ThumbnailUrl), StringComparison.Ordinal))
        {
            return;
        }

        if (_isAttached)
        {
            StartThumbnailLoad();
        }
        else
        {
            CancelThumbnailLoad();
            ThumbnailImage.Source = null;
            UpdateThumbnailFallback();
        }
    }

    private void StartThumbnailLoad()
    {
        CancelThumbnailLoad();
        ThumbnailImage.Source = null;
        UpdateThumbnailFallback();

        if (!_isAttached ||
            DataContext is not LinkCardBlockViewModel viewModel ||
            string.IsNullOrWhiteSpace(viewModel.ThumbnailUrl))
        {
            return;
        }

        var loader = ThumbnailLoaderOverride ??
            DefaultThumbnailLoaderOverride ??
            ThumbnailLoader.Default;
        var cts = new CancellationTokenSource();
        var version = _thumbnailLoadVersion;
        _thumbnailLoadCts = cts;
        _ = LoadThumbnailAsync(
            loader,
            viewModel.ThumbnailUrl.Trim(),
            ThumbnailTargetWidth,
            version,
            cts);
    }

    private void CancelThumbnailLoad()
    {
        _thumbnailLoadVersion++;
        var previous = Interlocked.Exchange(ref _thumbnailLoadCts, null);
        if (previous is null)
        {
            return;
        }

        try
        {
            previous.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task LoadThumbnailAsync(
        IThumbnailLoader loader,
        string url,
        int targetWidth,
        long version,
        CancellationTokenSource cts)
    {
        Bitmap? bitmap;
        try
        {
            bitmap = await loader.LoadAsync(url, targetWidth, cts.Token);
        }
        catch
        {
            bitmap = null;
        }

        try
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                ApplyThumbnailIfCurrent(version, bitmap);
            }
            else
            {
                Dispatcher.UIThread.Post(() => ApplyThumbnailIfCurrent(version, bitmap));
            }
        }
        catch
        {
            // Thumbnail updates are best effort and must never escape into the UI.
        }
        finally
        {
            if (ReferenceEquals(_thumbnailLoadCts, cts))
            {
                _thumbnailLoadCts = null;
            }

            cts.Dispose();
        }
    }

    private void ApplyThumbnailIfCurrent(long version, Bitmap? bitmap)
    {
        if (version != _thumbnailLoadVersion || !_isAttached)
        {
            return;
        }

        ThumbnailImage.Source = bitmap;
        UpdateThumbnailFallback();
    }

    private void UpdateThumbnailFallback()
    {
        ThumbnailFallback.IsVisible = ThumbnailImage.Source is null;
    }
}
