namespace Unieditor.Avalonia.Services;

/// <summary>
/// Process-wide defaults and headless-test seams for file attachment services. Views resolve
/// their services here unless an instance override is supplied, which keeps production views
/// zero-configuration while letting tests redirect storage to a temporary folder and replace
/// OS dialogs or external launchers without touching the real desktop.
/// </summary>
internal static class FileAttachmentRuntime
{
    private static IFileAttachmentStore _store = FileAttachmentStore.Default;
    private static IFileAttachmentReader _reader = new FileAttachmentReader(FileAttachmentStore.Default);
    private static PdfPreviewService? _pdfPreview;

    internal static IFileAttachmentStore Store
    {
        get => _store;
        set
        {
            _store = value ?? throw new ArgumentNullException(nameof(value));
            _reader = new FileAttachmentReader(_store);
            _pdfPreview = null;
        }
    }

    internal static IFileAttachmentReader Reader
    {
        get => _reader;
        set
        {
            _reader = value ?? throw new ArgumentNullException(nameof(value));
            _pdfPreview = null;
        }
    }

    internal static PdfPreviewService PdfPreview => _pdfPreview ??= new PdfPreviewService(_reader);

    internal static FilePickerService Picker { get; set; } = FilePickerService.Default;

    internal static Func<string, Task<bool>>? OpenOverride { get; set; }

    internal static void Reset(IFileAttachmentStore? store = null)
    {
        _store = store ?? FileAttachmentStore.Default;
        _reader = new FileAttachmentReader(_store);
        _pdfPreview = null;
        Picker = FilePickerService.Default;
        OpenOverride = null;
    }
}
