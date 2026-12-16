using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Files;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// Shared presentation model for void image and file blocks. The attachment metadata mirrors
/// the node's attributes and is refreshed whenever the editor reconciles a new snapshot.
/// Friendly display properties fill gaps safely (a missing file name falls back to the URL's
/// last segment and a missing size formats as 0 B) so views never have to parse attributes.
/// Transient upload state (progress, file name, error) lives on the view model rather than in
/// the document: it survives no serialization and is cleared on replacement, removal or document
/// reload. Attachment mutations go through BlockCommands.SetBlockAttributes as one structural
/// undo step and respect read-only mode, preserving node ids, unrelated attributes and the
/// editor selection.
/// </summary>
public abstract partial class FileAttachmentBlockViewModel : BlockViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFile))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(ShowUploadCard))]
    [NotifyPropertyChangedFor(nameof(ShowLoadedContent))]
    [NotifyPropertyChangedFor(nameof(DisplayFileName))]
    [NotifyPropertyChangedFor(nameof(IsImage))]
    [NotifyPropertyChangedFor(nameof(IsVideo))]
    [NotifyPropertyChangedFor(nameof(IsPdf))]
    [NotifyPropertyChangedFor(nameof(IsGenericFile))]
    private string _url = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayFileName))]
    private string _fileName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedFileSize))]
    [NotifyPropertyChangedFor(nameof(HasFileSize))]
    private long _fileSize;

    [ObservableProperty]
    private string _mimeType = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsImage))]
    [NotifyPropertyChangedFor(nameof(IsVideo))]
    [NotifyPropertyChangedFor(nameof(IsPdf))]
    [NotifyPropertyChangedFor(nameof(IsGenericFile))]
    private FileMediaKind _mediaKind = FileMediaKind.Generic;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowUploadCard))]
    [NotifyPropertyChangedFor(nameof(ShowLoadedContent))]
    [NotifyPropertyChangedFor(nameof(ShowUploadBrowseState))]
    [NotifyPropertyChangedFor(nameof(ShowUploadingState))]
    [NotifyPropertyChangedFor(nameof(ShowUploadErrorState))]
    private bool _isUploading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UploadPercent))]
    [NotifyPropertyChangedFor(nameof(UploadPercentText))]
    private double _uploadProgress;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedUploadFileSize))]
    private long _uploadFileSize;

    [ObservableProperty]
    private string _uploadFileName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUploadError))]
    [NotifyPropertyChangedFor(nameof(ShowUploadBrowseState))]
    [NotifyPropertyChangedFor(nameof(ShowUploadErrorState))]
    private string? _uploadError;

    protected FileAttachmentBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        RefreshFromNode(node);
    }

    /// <summary>The Core block type this view model is allowed to update.</summary>
    public abstract string ExpectedBlockType { get; }

    /// <summary>Whether this block only accepts image files (image blocks) or any file.</summary>
    public abstract bool CanAcceptImagesOnly { get; }

    public bool HasFile => !string.IsNullOrWhiteSpace(Url);

    public bool IsEmpty => !HasFile;

    /// <summary>
    /// True while the empty upload card (or uploading progress card) should be shown instead
    /// of a loaded preview. Replacing an attachment shows progress in place of the preview.
    /// </summary>
    public bool ShowUploadCard => IsEmpty || IsUploading;

    public bool ShowLoadedContent => HasFile && !IsUploading;

    public bool IsImage => HasFile && MediaKind == FileMediaKind.Image;

    public bool IsVideo => HasFile && MediaKind == FileMediaKind.Video;

    public bool IsPdf => HasFile && MediaKind == FileMediaKind.Pdf;

    public bool IsGenericFile => HasFile && MediaKind == FileMediaKind.Generic;

    public string DisplayFileName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(FileName))
            {
                return FileName;
            }

            var derived = FileAttachmentClassifier.GetFileNameFromUrl(Url);
            return derived.Length > 0 ? derived : "File";
        }
    }

    public bool HasFileSize => FileSize > 0;

    public string FormattedFileSize => FileAttachmentClassifier.FormatFileSize(FileSize);

    public int UploadPercent => (int)Math.Round(Math.Clamp(UploadProgress, 0d, 1d) * 100d);

    public string UploadPercentText => UploadPercent.ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";

    public string FormattedUploadFileSize => FileAttachmentClassifier.FormatFileSize(UploadFileSize);

    public bool HasUploadError => !string.IsNullOrWhiteSpace(UploadError);

    /// <summary>True while the empty upload card should show its browse affordance.</summary>
    public bool ShowUploadBrowseState => !IsUploading && !HasUploadError;

    /// <summary>True while the upload card should show filename, progress and cancel.</summary>
    public bool ShowUploadingState => IsUploading;

    /// <summary>True while the upload card should show an error message and retry/replace.</summary>
    public bool ShowUploadErrorState => !IsUploading && HasUploadError;

    /// <summary>
    /// Returns whether a file of <paramref name="mediaKind"/> may be attached to this block.
    /// Image blocks accept only images; file blocks accept any file kind.
    /// </summary>
    public bool CanAccept(FileMediaKind mediaKind)
    {
        return !CanAcceptImagesOnly || mediaKind == FileMediaKind.Image;
    }

    /// <summary>
    /// Replaces the block's attachment metadata in one structural undo step. Returns false
    /// without touching the document when the editor is read-only, the path no longer points
    /// at the expected block type, the URL is blank or the block rejects the media kind.
    /// Returns true when the node already carries the identical attachment, clearing transient
    /// upload state without recording a no-op undo entry.
    /// </summary>
    public bool SetAttachment(StoredFileAttachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        if (!Editor.IsEditable ||
            string.IsNullOrWhiteSpace(attachment.Url) ||
            !CanAccept(attachment.MediaKind) ||
            !IsExpectedBlock())
        {
            return false;
        }

        var patch = FileAttachmentAttributes.CreatePatch(attachment);
        if (!BlockCommands.SetBlockAttributes(Editor.State, Path, patch))
        {
            var current = Editor.State.Document.TryGetNode(Path, out var node) && node is not null
                ? node.Attributes
                : Node.Attributes;
            if (FileAttachmentAttributes.Read(current) == attachment)
            {
                ClearUploadState();
                return true;
            }

            return false;
        }

        ClearUploadState();
        return true;
    }

    /// <summary>
    /// Removes every attachment attribute from the block so it returns to its empty upload
    /// card while keeping the node, its id and unrelated attributes. Records one structural
    /// undo step; returns false when the editor is read-only, the block is not the expected
    /// type or there is nothing to remove.
    /// </summary>
    public bool ClearAttachment()
    {
        if (!Editor.IsEditable || !IsExpectedBlock())
        {
            return false;
        }

        var changed = BlockCommands.SetBlockAttributes(
            Editor.State,
            Path,
            FileAttachmentAttributes.CreateRemovalPatch());
        if (changed || !HasFile)
        {
            ClearUploadState();
        }

        return changed;
    }

    /// <summary>Starts a transient upload presentation for a file name and optional size.</summary>
    public void BeginUpload(string fileName, long fileSize = 0)
    {
        var name = string.IsNullOrWhiteSpace(fileName)
            ? "file"
            : FileAttachmentClassifier.SanitizeFileName(fileName);
        UploadFileName = name;
        UploadFileSize = Math.Max(0, fileSize);
        UploadProgress = 0d;
        UploadError = null;
        IsUploading = true;
    }

    /// <summary>Updates upload progress; values are clamped to 0..1.</summary>
    public void SetUploadProgress(double progress)
    {
        UploadProgress = double.IsFinite(progress) ? Math.Clamp(progress, 0d, 1d) : 0d;
    }

    /// <summary>
    /// Ends an upload attempt with an error message while keeping the error visible on the
    /// card. Null or whitespace clears the error without marking a failure.
    /// </summary>
    public void SetUploadError(string? message, string? fileName = null, long fileSize = 0)
    {
        IsUploading = false;
        UploadProgress = 0d;
        if (message is not null)
        {
            UploadError = string.IsNullOrWhiteSpace(message) ? "Upload failed." : message;
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                UploadFileName = FileAttachmentClassifier.SanitizeFileName(fileName);
            }

            if (fileSize > 0)
            {
                UploadFileSize = fileSize;
            }
        }
        else
        {
            UploadError = null;
        }
    }

    /// <summary>Clears every transient upload field (progress, in-flight name and error).</summary>
    public void ClearUploadState()
    {
        IsUploading = false;
        UploadProgress = 0d;
        UploadFileName = string.Empty;
        UploadFileSize = 0;
        UploadError = null;
    }

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        RefreshFromNode(node);
    }

    internal override void OnDocumentReplaced()
    {
        base.OnDocumentReplaced();
        ClearUploadState();
    }

    /// <summary>
    /// Maps a stored attachment to the effective media kind for this block. Subclasses may
    /// override to coerce or validate classification.
    /// </summary>
    protected virtual FileMediaKind ResolveMediaKind(StoredFileAttachment attachment)
    {
        return attachment.MediaKind;
    }

    private bool IsExpectedBlock()
    {
        return !Path.IsRoot &&
            Editor.State.Document.TryGetNode(Path, out var node) &&
            node is not null &&
            string.Equals(node.Type, ExpectedBlockType, StringComparison.Ordinal);
    }

    private void RefreshFromNode(Node node)
    {
        var attachment = FileAttachmentAttributes.Read(node.Attributes);
        if (attachment is null)
        {
            Url = string.Empty;
            FileName = string.Empty;
            FileSize = 0;
            MimeType = string.Empty;
            MediaKind = FileMediaKind.Generic;
            return;
        }

        Url = attachment.Url;
        FileName = attachment.FileName;
        FileSize = attachment.FileSize;
        MimeType = attachment.MimeType;
        MediaKind = ResolveMediaKind(attachment);
    }
}
