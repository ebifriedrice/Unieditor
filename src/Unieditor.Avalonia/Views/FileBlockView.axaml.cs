using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Services;
using Unieditor.Core.Files;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Block view for uploaded files. Empty and uploading states use the shared upload card;
/// loaded files dispatch by resolved media kind: videos get an inline player backed by
/// <see cref="IVideoPlaybackBackend"/> with a graceful external-open fallback, PDFs show a
/// first-page preview rendered by PDFtoImage with metadata and external open, images reuse
/// <see cref="ImagePreviewView"/>, and everything else renders as a clickable attachment card.
/// Picker, retry, cancel and drag-drop imports funnel through
/// <see cref="FileImportService.ImportIntoBlockAsync"/> so progress, errors and persistence
/// stay consistent with image blocks. Playback backends, cached PDF previews and image
/// previews are released on detach and when the attachment changes.
/// </summary>
public partial class FileBlockView : UserControl
{
    private const string FileRejectionMessage = "This file cannot be added here.";

    private FileBlockViewModel? _observedViewModel;
    private CancellationTokenSource? _pickerCts;
    private CancellationTokenSource? _uploadCts;
    private CancellationTokenSource? _pdfCts;
    private IReadOnlyList<FileImportSource> _lastFailedSources = Array.Empty<FileImportSource>();
    private IFileAttachmentStore? _storeOverride;
    private IFileAttachmentReader? _readerOverride;
    private PdfPreviewService? _pdfServiceOverride;
    private PdfPreviewService? _localPdfService;
    private IVideoPlaybackBackend? _videoBackend;
    private WriteableBitmap? _videoBitmap;
    private long _videoVersion;
    private bool _videoLoading;
    private bool _videoMissing;
    private string? _videoError;
    private bool _videoSyncingSlider;
    private long _pdfVersion;
    private bool _pdfLoading;
    private string? _pdfError;
    private bool _pdfMissing;
    private int _pdfPageCount;
    private PdfPreviewResult? _pdfResult;
    private string? _loadedUrl;
    private FileMediaKind _loadedKind = FileMediaKind.Generic;
    private bool _isAttached;
    private bool _isDragOver;

    public FileBlockView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) =>
        {
            _isAttached = true;
            RefreshContent();
        };
        DetachedFromVisualTree += (_, _) => OnDetached();
        DataContextChanged += (_, _) => OnDataContextChanged();
    }

    internal IFileAttachmentStore? StoreOverride
    {
        get => _storeOverride;
        set
        {
            _storeOverride = value;
            _localPdfService = null;
            PART_FileImagePreview.StoreOverride = value;
        }
    }

    internal IFileAttachmentReader? ReaderOverride
    {
        get => _readerOverride;
        set
        {
            _readerOverride = value;
            _localPdfService = null;
            PART_FileImagePreview.ReaderOverride = value;
        }
    }

    internal PdfPreviewService? PdfPreviewOverride
    {
        get => _pdfServiceOverride;
        set => _pdfServiceOverride = value;
    }

    internal Func<FilePickerMode, CancellationToken, Task<IReadOnlyList<FileImportSource>>>? FilePickerOverride { get; set; }

    internal Func<string, Task<bool>>? FileOpenOverride { get; set; }

    internal Func<IVideoPlaybackBackend>? BackendFactoryOverride { get; set; }

    internal IImageAnimationScheduler? ImageSchedulerOverride
    {
        get => PART_FileImagePreview.SchedulerOverride;
        set => PART_FileImagePreview.SchedulerOverride = value;
    }

    internal FileUploadCard UploadCard => PART_UploadCard;

    internal Button RetryButton => PART_RetryButton;

    internal ImagePreviewView FileImagePreview => PART_FileImagePreview;

    internal AnimatedImageControl PdfPreviewImage => PdfImage;

    internal Image VideoFrameView => VideoFrameImage;

    internal Button VideoBigPlayButtonControl => VideoBigPlayButton;

    internal Button VideoPlayPauseButtonControl => VideoPlayPauseButton;

    internal Icon VideoPlayPauseIconControl => VideoPlayPauseIcon;

    internal Slider VideoSeekSliderControl => VideoSeekSlider;

    internal TextBlock VideoTimeTextBlock => VideoTimeText;

    internal Button VideoMuteButtonControl => VideoMuteButton;

    internal StackPanel VideoUnavailablePanel => VideoUnavailable;

    internal TextBlock VideoUnavailableTextBlock => VideoUnavailableText;

    internal Border VideoLoadingPanel => VideoLoading;

    internal Border VideoControlsPanel => VideoControls;

    internal Button PdfOpenAreaButtonControl => PdfOpenAreaButton;

    internal Border PdfLoadingPanel => PdfLoading;

    internal StackPanel PdfErrorPanel => PdfErrorState;

    internal TextBlock PdfErrorTextBlock => PdfErrorText;

    internal TextBlock PdfMetaTextBlock => PdfMetaText;

    internal TextBlock GenericMetaTextBlock => GenericMetaText;

    internal TextBlock FileExtTextBlock => FileExtText;

    internal TextBlock VideoMetaTextBlock => VideoMetaText;

    internal TextBlock FileImageMetaTextBlock => FileImageMetaText;

    internal bool IsDragOver => _isDragOver;

    internal bool IsPdfLoadingState => _pdfLoading;

    internal string? CurrentPdfError => _pdfError;

    internal bool IsVideoMissingState => _videoMissing;

    internal string? CurrentVideoError => _videoError;

    internal int PdfPageCount => _pdfPageCount;

    private IFileAttachmentStore EffectiveStore => _storeOverride ?? FileAttachmentRuntime.Store;

    private FileBlockViewModel? ViewModel => DataContext as FileBlockViewModel;

    public void SetFileDragOver(bool isDragOver)
    {
        if (_isDragOver == isDragOver)
        {
            return;
        }

        _isDragOver = isDragOver;
        if (isDragOver)
        {
            if (!Classes.Contains("drag-over"))
            {
                Classes.Add("drag-over");
            }
        }
        else
        {
            Classes.Remove("drag-over");
        }

        PART_UploadCard.SetDragOver(isDragOver);
    }

    internal static string FormatPlaybackTime(TimeSpan time)
    {
        if (time < TimeSpan.Zero || double.IsNaN(time.TotalSeconds))
        {
            time = TimeSpan.Zero;
        }

        var totalHours = (int)time.TotalHours;
        return totalHours > 0
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", totalHours, time.Minutes, time.Seconds)
            : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", time.Minutes, time.Seconds);
    }

    internal async Task BrowseAsync()
    {
        var viewModel = ViewModel;
        if (viewModel is null || !viewModel.Editor.IsEditable || !viewModel.IsContentEditable || viewModel.IsUploading)
        {
            return;
        }

        _pickerCts?.Dispose();
        var cts = new CancellationTokenSource();
        _pickerCts = cts;
        IReadOnlyList<FileImportSource> sources;
        try
        {
            sources = FilePickerOverride is not null
                ? await FilePickerOverride(FilePickerMode.AnyFile, cts.Token)
                : await FileAttachmentRuntime.Picker.PickAsync(
                    TopLevel.GetTopLevel(this),
                    FilePickerMode.AnyFile,
                    allowMultiple: true,
                    cts.Token);
        }
        catch (OperationCanceledException)
        {
            ClearPickerCts(cts);
            return;
        }
        catch
        {
            ClearPickerCts(cts);
            viewModel.SetUploadError("Could not open the file picker.");
            UpdateRetryAffordance(viewModel);
            return;
        }

        ClearPickerCts(cts);
        if (sources.Count == 0)
        {
            return;
        }

        await ImportSourcesAsync(sources);
    }

    internal async Task<FileImportResult> ImportSourcesAsync(IReadOnlyList<FileImportSource> sources)
    {
        var viewModel = ViewModel;
        if (viewModel is null)
        {
            return FileImportResult.Empty;
        }

        if (!viewModel.Editor.IsEditable)
        {
            return RejectSources(sources, "The editor is read-only.");
        }

        if (!viewModel.IsContentEditable)
        {
            return RejectSources(sources, "The block is not editable.");
        }

        _lastFailedSources = Array.Empty<FileImportSource>();
        UpdateRetryAffordance(viewModel);

        _uploadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _uploadCts = cts;
        FileImportResult result;
        try
        {
            var service = new FileImportService(EffectiveStore);
            result = await service.ImportIntoBlockAsync(
                viewModel.Editor,
                viewModel.Path,
                sources,
                cancellationToken: cts.Token);
        }
        catch (OperationCanceledException)
        {
            result = new FileImportResult(
                sources.Select(source => new FileImportItemResult(source.FileName, false, true, null, null, null)).ToList());
        }
        finally
        {
            if (ReferenceEquals(_uploadCts, cts))
            {
                _uploadCts = null;
            }

            cts.Dispose();
        }

        _lastFailedSources = CollectRetryableFailures(sources, result);
        UpdateRetryAffordance(viewModel);
        if (result.SucceededCount > 0)
        {
            FocusEditorSurface();
        }

        return result;
    }

    internal async Task<bool> OpenFileAsync()
    {
        var viewModel = ViewModel;
        if (viewModel is null)
        {
            return false;
        }

        return await FileAttachmentOpenHelper.OpenAsync(
            TopLevel.GetTopLevel(this),
            viewModel.Url,
            EffectiveStore,
            FileOpenOverride);
    }

    internal bool RemoveAttachment()
    {
        var viewModel = ViewModel;
        if (viewModel is null || !viewModel.ClearAttachment())
        {
            return false;
        }

        _lastFailedSources = Array.Empty<FileImportSource>();
        UpdateRetryAffordance(viewModel);
        FocusEditorSurface();
        return true;
    }

    internal void PlayFromBigButton()
    {
        var backend = _videoBackend;
        if (backend is null || !backend.IsAvailable)
        {
            return;
        }

        backend.Play();
        UpdateVideoUi(ViewModel);
    }

    internal void TogglePlayPause()
    {
        var backend = _videoBackend;
        if (backend is null || !backend.IsAvailable)
        {
            return;
        }

        backend.TogglePlayPause();
        UpdateVideoUi(ViewModel);
    }

    internal void ToggleMute()
    {
        var backend = _videoBackend;
        if (backend is null || !backend.IsAvailable)
        {
            return;
        }

        backend.SetMuted(!backend.IsMuted);
        UpdateVideoUi(ViewModel);
    }

    private void OnDataContextChanged()
    {
        if (_observedViewModel is not null)
        {
            _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _observedViewModel = ViewModel;
        _lastFailedSources = Array.Empty<FileImportSource>();
        CancelTokenSource(ref _pickerCts);
        CancelUpload();
        ResetLoadedContent();
        if (_observedViewModel is not null)
        {
            _observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        RefreshMetadata(_observedViewModel);
        UpdateRetryAffordance(_observedViewModel);
        if (_isAttached)
        {
            RefreshContent();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        var viewModel = ViewModel;
        if (viewModel is null)
        {
            return;
        }

        if (string.IsNullOrEmpty(e.PropertyName))
        {
            RefreshMetadata(viewModel);
            UpdateRetryAffordance(viewModel);
            RefreshContent();
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(FileAttachmentBlockViewModel.HasUploadError):
            case nameof(FileAttachmentBlockViewModel.UploadError):
            case nameof(FileAttachmentBlockViewModel.UploadFileName):
                UpdateRetryAffordance(viewModel);
                break;
            case nameof(FileAttachmentBlockViewModel.Url):
            case nameof(FileAttachmentBlockViewModel.MediaKind):
            case nameof(FileAttachmentBlockViewModel.FileName):
            case nameof(FileAttachmentBlockViewModel.FileSize):
            case nameof(FileAttachmentBlockViewModel.MimeType):
            case nameof(FileAttachmentBlockViewModel.IsUploading):
            case nameof(FileAttachmentBlockViewModel.HasFile):
            case nameof(FileAttachmentBlockViewModel.ShowLoadedContent):
                RefreshMetadata(viewModel);
                RefreshContent();
                break;
        }
    }

    private void OnDetached()
    {
        _isAttached = false;
        CancelTokenSource(ref _pickerCts);
        CancelUpload();
        ResetLoadedContent();
    }

    private void ResetLoadedContent()
    {
        _loadedUrl = null;
        _loadedKind = FileMediaKind.Generic;
        ClearVideo();
        ClearPdf();
        PART_FileImagePreview.Url = null;
    }

    private void RefreshMetadata(FileBlockViewModel? viewModel)
    {
        if (viewModel is null)
        {
            return;
        }

        var missing = IsMissingLocal(viewModel.Url, EffectiveStore);
        FileExtText.Text = BuildExtensionLabel(viewModel);
        GenericMetaText.Text = BuildMetaText(viewModel.FormattedFileSize, missing);
        VideoMetaText.Text = BuildMetaText(viewModel.FormattedFileSize, missing);
        FileImageMetaText.Text = BuildMetaText(viewModel.FormattedFileSize, missing);
        UpdatePdfUi(viewModel);
    }

    private static string BuildMetaText(string sizeText, bool missing)
    {
        return missing ? sizeText + " · File not found" : sizeText;
    }

    private static string BuildExtensionLabel(FileBlockViewModel viewModel)
    {
        var extension = FileAttachmentClassifier.GetExtension(viewModel.FileName);
        if (extension.Length == 0)
        {
            extension = FileAttachmentClassifier.GetExtensionFromUrl(viewModel.Url);
        }

        if (extension.Length == 0)
        {
            return "FILE";
        }

        var upper = extension.ToUpperInvariant();
        return upper.Length > 5 ? upper[..5] : upper;
    }

    private void RefreshContent()
    {
        var viewModel = ViewModel;
        if (viewModel is null || !_isAttached)
        {
            return;
        }

        if (!viewModel.ShowLoadedContent || !viewModel.HasFile)
        {
            if (_loadedUrl is not null)
            {
                _loadedUrl = null;
                _loadedKind = FileMediaKind.Generic;
                ClearVideo();
                ClearPdf();
                PART_FileImagePreview.Url = null;
            }

            return;
        }

        var url = viewModel.Url.Trim();
        var kind = viewModel.MediaKind;
        if (string.Equals(url, _loadedUrl, StringComparison.Ordinal) && kind == _loadedKind)
        {
            UpdateVideoUi(viewModel);
            UpdatePdfUi(viewModel);
            return;
        }

        var previousUrl = _loadedUrl;
        _loadedUrl = url;
        _loadedKind = kind;
        ClearVideo();
        ClearPdf();
        PART_FileImagePreview.Url = null;
        if (!string.IsNullOrEmpty(previousUrl) &&
            !string.Equals(previousUrl, url, StringComparison.Ordinal))
        {
            ResolvePdfService().Invalidate(previousUrl);
        }

        switch (kind)
        {
            case FileMediaKind.Video:
                StartVideo(viewModel);
                break;
            case FileMediaKind.Pdf:
                StartPdf(viewModel);
                break;
            case FileMediaKind.Image:
                PART_FileImagePreview.Url = url;
                break;
        }
    }

    private PdfPreviewService ResolvePdfService()
    {
        if (_pdfServiceOverride is not null)
        {
            return _pdfServiceOverride;
        }

        if (_storeOverride is not null || _readerOverride is not null)
        {
            _localPdfService ??= new PdfPreviewService(_readerOverride ?? new FileAttachmentReader(_storeOverride));
            return _localPdfService;
        }

        return FileAttachmentRuntime.PdfPreview;
    }

    private bool IsMissingLocal(string? url, IFileAttachmentStore store)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return true;
        }

        var trimmed = url.Trim();
        var localPath = store.TryResolveLocalPath(trimmed);
        if (localPath is not null)
        {
            return !File.Exists(localPath);
        }

        return !IsHttpUrl(trimmed);
    }

    private static bool IsHttpUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase));
    }

    private (VideoSource? Source, bool Missing) ResolveVideoSource(string url, IFileAttachmentStore store)
    {
        var trimmed = url.Trim();
        var localPath = store.TryResolveLocalPath(trimmed);
        if (localPath is not null)
        {
            return File.Exists(localPath)
                ? (new VideoSource(trimmed, localPath), false)
                : (null, true);
        }

        if (IsHttpUrl(trimmed))
        {
            return (new VideoSource(trimmed, null), false);
        }

        return (null, true);
    }

    private void StartVideo(FileBlockViewModel viewModel)
    {
        var (source, missing) = ResolveVideoSource(viewModel.Url, EffectiveStore);
        _videoMissing = missing;
        _videoError = null;
        _videoLoading = false;

        IVideoPlaybackBackend backend;
        try
        {
            backend = BackendFactoryOverride is not null
                ? BackendFactoryOverride()
                : VideoPlaybackBackendFactory.Create();
            backend ??= new UnavailableVideoPlaybackBackend();
        }
        catch
        {
            backend = new UnavailableVideoPlaybackBackend();
        }

        _videoBackend = backend;
        var version = ++_videoVersion;
        backend.StateChanged += OnVideoStateChanged;
        backend.TimeChanged += OnVideoTimeChanged;
        backend.FrameAvailable += OnVideoFrameAvailable;

        if (!backend.IsAvailable)
        {
            UpdateVideoUi(viewModel);
            return;
        }

        if (missing || source is null)
        {
            UpdateVideoUi(viewModel);
            return;
        }

        _videoLoading = true;
        UpdateVideoUi(viewModel);
        _ = LoadVideoAsync(backend, source, version);
    }

    private async Task LoadVideoAsync(
        IVideoPlaybackBackend backend,
        VideoSource source,
        long version)
    {
        try
        {
            await backend.LoadAsync(source, CancellationToken.None);
        }
        catch
        {
            RunOnUi(() =>
            {
                if (!IsCurrentVideo(backend, version))
                {
                    return;
                }

                _videoLoading = false;
                _videoError = "Video could not be loaded.";
                UpdateVideoUi(ViewModel);
            });
            return;
        }

        RunOnUi(() =>
        {
            if (!IsCurrentVideo(backend, version))
            {
                return;
            }

            _videoLoading = false;
            if (backend.IsAvailable && !string.IsNullOrWhiteSpace(backend.ErrorMessage))
            {
                _videoError = backend.ErrorMessage;
            }

            UpdateVideoUi(ViewModel);
        });
    }

    private bool IsCurrentVideo(IVideoPlaybackBackend backend, long version)
    {
        return _isAttached &&
            ReferenceEquals(_videoBackend, backend) &&
            _videoVersion == version;
    }

    private void ClearVideo()
    {
        _videoVersion++;
        var backend = _videoBackend;
        _videoBackend = null;
        if (backend is not null)
        {
            backend.StateChanged -= OnVideoStateChanged;
            backend.TimeChanged -= OnVideoTimeChanged;
            backend.FrameAvailable -= OnVideoFrameAvailable;
            try
            {
                backend.Dispose();
            }
            catch
            {
            }
        }

        var bitmap = _videoBitmap;
        _videoBitmap = null;
        bitmap?.Dispose();
        VideoFrameImage.Source = null;
        VideoFrameImage.IsVisible = false;
        VideoUnavailable.IsVisible = false;
        VideoLoading.IsVisible = false;
        VideoBigPlayButton.IsVisible = false;
        VideoControls.IsVisible = false;
        VideoPlaceholder.IsVisible = true;
        _videoLoading = false;
        _videoMissing = false;
        _videoError = null;
        _videoSyncingSlider = true;
        try
        {
            VideoSeekSlider.Maximum = 1;
            VideoSeekSlider.Value = 0;
            VideoSeekSlider.IsEnabled = false;
            VideoTimeText.Text = "0:00 / 0:00";
        }
        finally
        {
            _videoSyncingSlider = false;
        }
    }

    private void UpdateVideoUi(FileBlockViewModel? viewModel)
    {
        var backend = _videoBackend;
        if (backend is null)
        {
            VideoUnavailable.IsVisible = false;
            VideoLoading.IsVisible = false;
            VideoBigPlayButton.IsVisible = false;
            VideoControls.IsVisible = false;
            return;
        }

        if (!backend.IsAvailable)
        {
            ShowVideoFallback(
                backend.UnavailableReason ?? UnavailableVideoPlaybackBackend.DefaultReason);
            return;
        }

        if (_videoMissing)
        {
            ShowVideoFallback("File not found.");
            return;
        }

        if (_videoError is not null)
        {
            ShowVideoFallback(_videoError);
            return;
        }

        VideoUnavailable.IsVisible = false;
        VideoLoading.IsVisible = _videoLoading;

        var ready = !_videoLoading && backend.IsLoaded;
        VideoControls.IsVisible = ready;
        VideoBigPlayButton.IsVisible = ready && !backend.IsPlaying;
        VideoPlayPauseIcon.IconKey = backend.IsPlaying ? "pause" : "play";
        AutomationProperties.SetName(
            VideoPlayPauseButton,
            backend.IsPlaying ? "Pause video" : "Play video");
        VideoMuteIcon.IconKey = backend.IsMuted ? "volume-x" : "volume";
        AutomationProperties.SetName(VideoMuteButton, backend.IsMuted ? "Unmute video" : "Mute video");
        VideoPlaceholder.IsVisible = !VideoFrameImage.IsVisible &&
            !_videoLoading &&
            !VideoBigPlayButton.IsVisible &&
            !VideoUnavailable.IsVisible;
        UpdateVideoTimeAndSlider(backend);
    }

    private void ShowVideoFallback(string message)
    {
        VideoUnavailable.IsVisible = true;
        VideoUnavailableText.Text = string.IsNullOrWhiteSpace(message)
            ? UnavailableVideoPlaybackBackend.DefaultReason
            : message;
        VideoLoading.IsVisible = false;
        VideoBigPlayButton.IsVisible = false;
        VideoControls.IsVisible = false;
        VideoPlaceholder.IsVisible = false;
    }

    private void UpdateVideoTimeAndSlider(IVideoPlaybackBackend backend)
    {
        var position = backend.Position;
        var duration = backend.Duration;
        VideoTimeText.Text = FormatPlaybackTime(position) + " / " + FormatPlaybackTime(duration);
        _videoSyncingSlider = true;
        try
        {
            if (duration > TimeSpan.Zero)
            {
                var maximum = Math.Max(0.001, duration.TotalSeconds);
                VideoSeekSlider.Maximum = maximum;
                VideoSeekSlider.Value = Math.Clamp(position.TotalSeconds, 0d, maximum);
                VideoSeekSlider.IsEnabled = true;
            }
            else
            {
                VideoSeekSlider.Maximum = 1;
                VideoSeekSlider.Value = 0;
                VideoSeekSlider.IsEnabled = false;
            }
        }
        finally
        {
            _videoSyncingSlider = false;
        }
    }

    private void ApplyVideoFrame(int width, int height, byte[] pixels)
    {
        if (width <= 0 || height <= 0 || pixels.Length < width * height * 4)
        {
            return;
        }

        if (_videoBitmap is null ||
            _videoBitmap.PixelSize.Width != width ||
            _videoBitmap.PixelSize.Height != height)
        {
            var old = _videoBitmap;
            _videoBitmap = new WriteableBitmap(
                new PixelSize(width, height),
                new Vector(96d, 96d),
                PixelFormat.Bgra8888,
                AlphaFormat.Premul);
            VideoFrameImage.Source = _videoBitmap;
            old?.Dispose();
        }

        var rowBytes = width * 4;
        using (var locked = _videoBitmap.Lock())
        {
            for (var y = 0; y < height; y++)
            {
                Marshal.Copy(
                    pixels,
                    y * rowBytes,
                    IntPtr.Add(locked.Address, y * locked.RowBytes),
                    rowBytes);
            }
        }

        VideoFrameImage.IsVisible = true;
        VideoPlaceholder.IsVisible = false;
    }

    private void OnVideoStateChanged(object? sender, EventArgs e)
    {
        if (sender is not IVideoPlaybackBackend backend)
        {
            return;
        }

        RunOnUi(() =>
        {
            if (!_isAttached || !ReferenceEquals(_videoBackend, backend))
            {
                return;
            }

            if (backend.IsAvailable && !string.IsNullOrWhiteSpace(backend.ErrorMessage))
            {
                _videoError = backend.ErrorMessage;
            }

            UpdateVideoUi(ViewModel);
        });
    }

    private void OnVideoTimeChanged(object? sender, EventArgs e)
    {
        if (sender is not IVideoPlaybackBackend backend)
        {
            return;
        }

        RunOnUi(() =>
        {
            if (_isAttached && ReferenceEquals(_videoBackend, backend))
            {
                UpdateVideoTimeAndSlider(backend);
            }
        });
    }

    private void OnVideoFrameAvailable(object? sender, VideoFrameEventArgs e)
    {
        if (sender is not IVideoPlaybackBackend backend)
        {
            return;
        }

        var width = e.Width;
        var height = e.Height;
        var pixels = e.Pixels;
        RunOnUi(() =>
        {
            if (_isAttached && ReferenceEquals(_videoBackend, backend))
            {
                ApplyVideoFrame(width, height, pixels);
            }
        });
    }

    private void StartPdf(FileBlockViewModel viewModel)
    {
        ClearPdf();
        var url = viewModel.Url.Trim();
        _pdfMissing = IsMissingLocal(url, EffectiveStore);
        _pdfError = null;
        _pdfLoading = false;
        _pdfPageCount = 0;
        _pdfResult = null;

        if (_pdfMissing)
        {
            _pdfError = "File not found.";
            UpdatePdfUi(viewModel);
            return;
        }

        _pdfLoading = true;
        UpdatePdfUi(viewModel);
        var cts = new CancellationTokenSource();
        _pdfCts = cts;
        var version = ++_pdfVersion;
        var service = ResolvePdfService();
        _ = LoadPdfAsync(service, url, version, cts);
    }

    private async Task LoadPdfAsync(
        PdfPreviewService service,
        string url,
        long version,
        CancellationTokenSource cts)
    {
        try
        {
            var result = await service.RenderAsync(url, cts.Token);
            RunOnUi(() => ApplyPdfResult(result, version, cts));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            RunOnUi(() => ApplyPdfError(version, cts, ex));
        }
    }

    private bool IsCurrentPdf(long version, CancellationTokenSource cts)
    {
        return _isAttached &&
            _pdfVersion == version &&
            ReferenceEquals(_pdfCts, cts);
    }

    private void ApplyPdfResult(PdfPreviewResult result, long version, CancellationTokenSource cts)
    {
        if (!IsCurrentPdf(version, cts))
        {
            return;
        }

        _pdfCts = null;
        cts.Dispose();
        _pdfResult = result;
        _pdfPageCount = result.PageCount;
        _pdfLoading = false;
        _pdfError = null;
        _pdfMissing = false;
        PdfImage.Source = result.Image;
        UpdatePdfUi(ViewModel);
    }

    private void ApplyPdfError(long version, CancellationTokenSource cts, Exception exception)
    {
        if (!IsCurrentPdf(version, cts))
        {
            return;
        }

        _pdfCts = null;
        cts.Dispose();
        _pdfLoading = false;
        _pdfResult = null;
        _pdfError = exception switch
        {
            FileNotFoundException => "File not found.",
            PlatformNotSupportedException => "PDF preview is not supported on this device.",
            _ => "Couldn't render PDF preview.",
        };
        PdfImage.Source = null;
        UpdatePdfUi(ViewModel);
    }

    private void ClearPdf()
    {
        _pdfVersion++;
        CancelTokenSource(ref _pdfCts);
        _pdfResult = null;
        _pdfLoading = false;
        _pdfError = null;
        _pdfMissing = false;
        _pdfPageCount = 0;
        PdfImage.Source = null;
        PdfImage.IsVisible = false;
        PdfLoading.IsVisible = false;
        PdfErrorState.IsVisible = false;
        PdfErrorText.Text = string.Empty;
    }

    private void UpdatePdfUi(FileBlockViewModel? viewModel)
    {
        var hasImage = _pdfResult is not null && _pdfError is null && !_pdfLoading;
        PdfImage.IsVisible = hasImage;
        PdfLoading.IsVisible = _pdfLoading;
        PdfErrorState.IsVisible = _pdfError is not null;
        PdfErrorText.Text = _pdfError ?? string.Empty;
        if (viewModel is not null)
        {
            PdfOpenAreaButton.IsEnabled = !_pdfMissing;
            PdfMetaText.Text = BuildPdfMeta(viewModel);
        }
    }

    private string BuildPdfMeta(FileBlockViewModel viewModel)
    {
        var text = viewModel.FormattedFileSize;
        if (_pdfPageCount > 0)
        {
            text += " · " + (_pdfPageCount == 1 ? "1 page" : _pdfPageCount.ToString(CultureInfo.InvariantCulture) + " pages");
        }

        if (_pdfMissing || _pdfError == "File not found.")
        {
            text += " · File not found";
        }

        return text;
    }

    private void OnBrowseRequested(object? sender, EventArgs e)
    {
        _ = BrowseAsync();
    }

    private void OnRetryClick(object? sender, RoutedEventArgs e)
    {
        RetryOrBrowse();
    }

    private void OnRetryRequested(object? sender, EventArgs e)
    {
        RetryOrBrowse();
    }

    private void RetryOrBrowse()
    {
        if (ViewModel is null)
        {
            return;
        }

        if (_lastFailedSources.Count > 0)
        {
            _ = ImportSourcesAsync(_lastFailedSources);
        }
        else
        {
            _ = BrowseAsync();
        }
    }

    private void OnCancelRequested(object? sender, EventArgs e)
    {
        CancelTokenSource(ref _pickerCts);
        CancelUpload();
    }

    private void OnReplaceClick(object? sender, RoutedEventArgs e)
    {
        _ = BrowseAsync();
    }

    private void OnRemoveClick(object? sender, RoutedEventArgs e)
    {
        RemoveAttachment();
    }

    private void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        _ = OpenFileAsync();
    }

    private void OnBigPlayClick(object? sender, RoutedEventArgs e)
    {
        PlayFromBigButton();
    }

    private void OnPlayPauseClick(object? sender, RoutedEventArgs e)
    {
        TogglePlayPause();
    }

    private void OnMuteClick(object? sender, RoutedEventArgs e)
    {
        ToggleMute();
    }

    private void OnSeekValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (_videoSyncingSlider)
        {
            return;
        }

        var backend = _videoBackend;
        if (backend is null || !backend.IsAvailable || !backend.IsLoaded)
        {
            return;
        }

        var maximum = VideoSeekSlider.Maximum > 0d ? VideoSeekSlider.Maximum : 1d;
        var seconds = Math.Clamp(e.NewValue, 0d, maximum);
        backend.Seek(TimeSpan.FromSeconds(seconds));
        UpdateVideoTimeAndSlider(backend);
    }

    private void CancelUpload()
    {
        var cts = _uploadCts;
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
    }

    private void ClearPickerCts(CancellationTokenSource cts)
    {
        if (ReferenceEquals(_pickerCts, cts))
        {
            _pickerCts = null;
            cts.Dispose();
        }
    }

    private static void CancelTokenSource(ref CancellationTokenSource? field)
    {
        var cts = Interlocked.Exchange(ref field, null);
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

    private void UpdateRetryAffordance(FileBlockViewModel? viewModel)
    {
        var canRetry = viewModel is not null &&
            viewModel.IsContentEditable &&
            viewModel.HasUploadError &&
            _lastFailedSources.Count > 0;
        PART_RetryButton.IsVisible = canRetry;
        PART_UploadCard.CanRetry = canRetry;
    }

    private static IReadOnlyList<FileImportSource> CollectRetryableFailures(
        IReadOnlyList<FileImportSource> sources,
        FileImportResult result)
    {
        var failed = new List<FileImportSource>();
        for (var i = 0; i < sources.Count && i < result.Items.Count; i++)
        {
            var item = result.Items[i];
            if (item.Succeeded || item.Canceled)
            {
                continue;
            }

            if (string.Equals(item.Error, FileRejectionMessage, StringComparison.Ordinal))
            {
                continue;
            }

            failed.Add(sources[i]);
        }

        return failed;
    }

    private static FileImportResult RejectSources(
        IReadOnlyList<FileImportSource> sources,
        string message)
    {
        return new FileImportResult(
            sources.Select(source => new FileImportItemResult(source.FileName, false, false, null, null, message)).ToList());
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

    private void FocusEditorSurface()
    {
        var surface = this.FindAncestorOfType<EditorSurface>();
        if (surface is not null && surface.IsAttachedToVisualTree())
        {
            surface.Focus();
        }
    }
}
