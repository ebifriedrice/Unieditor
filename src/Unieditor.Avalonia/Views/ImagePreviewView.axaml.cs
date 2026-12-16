using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Services;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Reusable image preview surface shared by image blocks and file blocks whose attachment is
/// an image. It opens the attachment through the file reader, decodes static and animated
/// images off the UI thread with SkiaSharp, hands the decoded frames to an
/// <see cref="AnimatedImageControl"/> and presents loading and error states. Loads are
/// cancelled and stale completions ignored on URL changes, detach and data changes; detached
/// previews dispose their decoded frames and reload from the URL when reattached.
/// </summary>
public partial class ImagePreviewView : UserControl
{
    public static readonly StyledProperty<string?> UrlProperty =
        AvaloniaProperty.Register<ImagePreviewView, string?>(nameof(Url));

    private DecodedImage? _decoded;
    private CancellationTokenSource? _loadCts;
    private IFileAttachmentReader? _storeReader;
    private long _loadVersion;
    private bool _isAttached;
    private bool _isLoading;
    private string? _errorMessage;

    public ImagePreviewView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => OnAttached();
        DetachedFromVisualTree += (_, _) => OnDetached();
    }

    public string? Url
    {
        get => GetValue(UrlProperty);
        set => SetValue(UrlProperty, value);
    }

    internal IFileAttachmentStore? StoreOverride { get; set; }

    internal IFileAttachmentReader? ReaderOverride { get; set; }

    internal IImageAnimationScheduler? SchedulerOverride
    {
        get => PART_Image.SchedulerOverride;
        set => PART_Image.SchedulerOverride = value;
    }

    internal AnimatedImageControl PreviewImage => PART_Image;

    internal bool IsLoading => _isLoading;

    internal bool HasError => PART_Error.IsVisible;

    internal string? ErrorMessage => _errorMessage;

    internal DecodedImage? CurrentImage => _decoded;

    public static string? FormatError(bool fileNotFound)
    {
        return fileNotFound ? "File not found." : "Couldn't load this image.";
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == UrlProperty && _isAttached)
        {
            StartLoad();
        }
    }

    private void OnAttached()
    {
        _isAttached = true;
        StartLoad();
    }

    private void OnDetached()
    {
        _isAttached = false;
        CancelLoad();
        DisposeDecoded();
        PART_Image.IsVisible = false;
        SetLoading(false);
        SetError(null);
    }

    private void StartLoad()
    {
        CancelLoad();
        DisposeDecoded();
        PartClearVisuals();

        var url = Url;
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        var trimmed = url.Trim();
        var store = StoreOverride ?? FileAttachmentRuntime.Store;
        var localPath = store.TryResolveLocalPath(trimmed);
        if (localPath is not null && !File.Exists(localPath))
        {
            SetError("File not found.");
            return;
        }

        var reader = ResolveReader(store);
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        var version = ++_loadVersion;
        SetLoading(true);
        _ = LoadAsync(reader, trimmed, version, cts);
    }

    private async Task LoadAsync(
        IFileAttachmentReader reader,
        string url,
        long version,
        CancellationTokenSource cts)
    {
        DecodedImage? decoded = null;
        Exception? error = null;
        try
        {
            await using var stream = await reader.OpenAsync(url, cts.Token);
            decoded = await Task.Run(() => ImageDecoding.Decode(stream, cts.Token), cts.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            error = ex;
        }

        RunOnUi(() => ApplyLoad(version, cts, decoded, error));
    }

    private void ApplyLoad(
        long version,
        CancellationTokenSource cts,
        DecodedImage? decoded,
        Exception? error)
    {
        if (version != _loadVersion || !_isAttached || !ReferenceEquals(_loadCts, cts))
        {
            decoded?.Dispose();
            return;
        }

        _loadCts = null;
        cts.Dispose();

        if (error is not null)
        {
            decoded?.Dispose();
            SetLoading(false);
            SetError(error is FileNotFoundException ? "File not found." : "Couldn't load this image.");
            return;
        }

        if (decoded is null)
        {
            SetLoading(false);
            return;
        }

        _decoded = decoded;
        PART_Image.Source = decoded;
        SetLoading(false);
        SetError(null);
        PART_Image.IsVisible = true;
    }

    private IFileAttachmentReader ResolveReader(IFileAttachmentStore store)
    {
        if (ReaderOverride is not null)
        {
            return ReaderOverride;
        }

        if (StoreOverride is not null)
        {
            _storeReader ??= new FileAttachmentReader(StoreOverride);
            return _storeReader;
        }

        return FileAttachmentRuntime.Reader;
    }

    private void CancelLoad()
    {
        _loadVersion++;
        var cts = _loadCts;
        _loadCts = null;
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        cts.Dispose();
    }

    private void DisposeDecoded()
    {
        var decoded = _decoded;
        _decoded = null;
        PART_Image.Source = null;
        decoded?.Dispose();
    }

    private void PartClearVisuals()
    {
        PART_Image.IsVisible = false;
        PART_Error.IsVisible = false;
        _errorMessage = null;
        PART_Loading.IsVisible = false;
        _isLoading = false;
        PART_Image.Source = null;
    }

    private void SetLoading(bool value)
    {
        _isLoading = value;
        PART_Loading.IsVisible = value;
        UpdateImageVisibility();
    }

    private void SetError(string? message)
    {
        _errorMessage = message;
        PART_Error.IsVisible = message is not null;
        PART_ErrorText.Text = message ?? string.Empty;
        UpdateImageVisibility();
    }

    private void UpdateImageVisibility()
    {
        PART_Image.IsVisible = _decoded is not null && !_isLoading && _errorMessage is null;
    }

    private static void RunOnUi(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.UIThread.Post(action);
        }
    }
}
