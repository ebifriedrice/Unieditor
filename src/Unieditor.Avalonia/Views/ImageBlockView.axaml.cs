using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Services;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Block view for an image attachment. Empty and uploading states are delegated to the shared
/// <see cref="FileUploadCard"/>; a loaded image renders through <see cref="ImagePreviewView"/>
/// (static or animated GIF/WebP) with replace/remove/open actions and an error banner for
/// failed replacements. Picking, retrying, cancelling and dropping all funnel through
/// <see cref="FileImportService.ImportIntoBlockAsync"/> so progress and errors stay on the
/// block view model and each attachment change is one undoable attribute patch. Clicking the
/// toolbar or upload card never moves the editor caret because the editor surface treats
/// attachment block views as interactive controls.
/// </summary>
public partial class ImageBlockView : UserControl
{
    private const string RejectionMessage = "Only images can be added here.";

    private ImageBlockViewModel? _observedViewModel;
    private CancellationTokenSource? _pickerCts;
    private CancellationTokenSource? _uploadCts;
    private IReadOnlyList<FileImportSource> _lastFailedSources = Array.Empty<FileImportSource>();
    private IFileAttachmentStore? _storeOverride;
    private IFileAttachmentReader? _readerOverride;
    private bool _isDragOver;

    public ImageBlockView()
    {
        InitializeComponent();
        DetachedFromVisualTree += (_, _) => OnDetached();
        DataContextChanged += (_, _) => OnDataContextChanged();
    }

    internal IFileAttachmentStore? StoreOverride
    {
        get => _storeOverride;
        set
        {
            _storeOverride = value;
            PART_Preview.StoreOverride = value;
        }
    }

    internal IFileAttachmentReader? ReaderOverride
    {
        get => _readerOverride;
        set
        {
            _readerOverride = value;
            PART_Preview.ReaderOverride = value;
        }
    }

    internal Func<FilePickerMode, CancellationToken, Task<IReadOnlyList<FileImportSource>>>? FilePickerOverride { get; set; }

    internal Func<string, Task<bool>>? FileOpenOverride { get; set; }

    internal IImageAnimationScheduler? ImageSchedulerOverride
    {
        get => PART_Preview.SchedulerOverride;
        set => PART_Preview.SchedulerOverride = value;
    }

    internal FileUploadCard UploadCard => PART_UploadCard;

    internal ImagePreviewView Preview => PART_Preview;

    internal Button RetryButton => PART_RetryButton;

    internal bool IsDragOver => _isDragOver;

    private IFileAttachmentStore EffectiveStore => _storeOverride ?? FileAttachmentRuntime.Store;

    private ImageBlockViewModel? ViewModel => DataContext as ImageBlockViewModel;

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
                ? await FilePickerOverride(FilePickerMode.Images, cts.Token)
                : await FileAttachmentRuntime.Picker.PickAsync(
                    TopLevel.GetTopLevel(this),
                    FilePickerMode.Images,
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

    internal async Task<bool> OpenImageAsync()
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

    private void OnDataContextChanged()
    {
        if (_observedViewModel is not null)
        {
            _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _observedViewModel = ViewModel;
        _lastFailedSources = Array.Empty<FileImportSource>();
        if (_observedViewModel is not null)
        {
            _observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        UpdateRetryAffordance(_observedViewModel);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or nameof(FileAttachmentBlockViewModel.HasUploadError) or
            nameof(FileAttachmentBlockViewModel.UploadError) or
            nameof(FileAttachmentBlockViewModel.UploadFileName))
        {
            UpdateRetryAffordance(ViewModel);
        }
    }

    private void OnDetached()
    {
        CancelTokenSource(ref _pickerCts);
        CancelTokenSource(ref _uploadCts);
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
        _ = OpenImageAsync();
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

    private void UpdateRetryAffordance(ImageBlockViewModel? viewModel)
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

            if (string.Equals(item.Error, RejectionMessage, StringComparison.Ordinal))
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

    private void FocusEditorSurface()
    {
        var surface = this.FindAncestorOfType<EditorSurface>();
        if (surface is not null && surface.IsAttachedToVisualTree())
        {
            surface.Focus();
        }
    }
}
