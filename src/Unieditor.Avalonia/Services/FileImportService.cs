using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Files;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Services;

public sealed record FileImportItemResult(
    string FileName,
    bool Succeeded,
    bool Canceled,
    StoredFileAttachment? Attachment,
    NodePath? BlockPath,
    string? Error);

public sealed record FileImportResult(IReadOnlyList<FileImportItemResult> Items)
{
    public static FileImportResult Empty { get; } = new(Array.Empty<FileImportItemResult>());

    public int SucceededCount => Items.Count(item => item.Succeeded);

    public int FailedCount => Items.Count(item => !item.Succeeded && !item.Canceled);

    public bool HasFailures => FailedCount > 0;

    public bool IsCanceled => Items.Any(item => item.Canceled);
}

/// <summary>
/// Coordinates copying picked or dropped files into the attachment store and writing the
/// resulting metadata into the document. Imports into an existing image or file block show
/// progress and errors on that block's view model and update attachments in place, preserving
/// the node id; page-level imports upload first and insert a fully populated block in one
/// structural transaction so a drop can be undone in a single step. Multi-file imports run
/// sequentially: the first file fills or lands at the drop anchor, and the remaining files
/// are inserted after it in order. Cancellation aborts the current copy, clears transient
/// upload state and marks pending items as cancelled rather than surfacing an error.
/// </summary>
public sealed class FileImportService
{
    private readonly IFileAttachmentStore _store;

    public FileImportService(IFileAttachmentStore? store = null)
    {
        _store = store ?? FileAttachmentRuntime.Store;
    }

    public async Task<FileImportResult> ImportIntoBlockAsync(
        EditorViewModel editor,
        NodePath targetPath,
        IReadOnlyList<FileImportSource> sources,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0)
        {
            return FileImportResult.Empty;
        }

        if (!editor.IsEditable)
        {
            return RejectAll(sources, "The editor is read-only.");
        }

        if (!TryGetTarget(editor, targetPath, out var target))
        {
            return RejectAll(sources, "The block is no longer available.");
        }

        if (!editor.IsContentEditable(targetPath) || !target.IsContentEditable)
        {
            return RejectAll(sources, "The block is not editable.");
        }

        var results = new List<FileImportItemResult>(sources.Count);
        var targetFilled = false;
        NodePath insertAfter = targetPath;

        for (var i = 0; i < sources.Count; i++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                target.ClearUploadState();
                AppendCanceled(results, sources, i);
                break;
            }

            var source = sources[i];
            var kind = FileAttachmentClassifier.Classify(source.FileName, source.MimeType);
            if (!target.CanAccept(kind))
            {
                var message = target.CanAcceptImagesOnly
                    ? "Only images can be added here."
                    : "This file cannot be added here.";
                target.SetUploadError(message, source.FileName, source.FileSize);
                results.Add(Failure(source, message));
                continue;
            }

            if (!targetFilled)
            {
                var result = await UploadAndFillTargetAsync(
                    editor,
                    targetPath,
                    target,
                    source,
                    progress,
                    cancellationToken);
                results.Add(result);
                if (result.Canceled)
                {
                    AppendCanceled(results, sources, i + 1);
                    break;
                }

                if (result.Succeeded)
                {
                    targetFilled = true;
                    insertAfter = result.BlockPath ?? targetPath;
                }
                else if (result.Error is not null && !target.HasUploadError)
                {
                    target.SetUploadError(result.Error, source.FileName, source.FileSize);
                }

                continue;
            }

            var extra = await UploadAndInsertAfterAsync(
                editor,
                insertAfter,
                source,
                progress,
                cancellationToken);
            results.Add(extra);
            if (extra.Canceled)
            {
                target.ClearUploadState();
                AppendCanceled(results, sources, i + 1);
                break;
            }

            if (extra.Succeeded && extra.BlockPath.HasValue)
            {
                insertAfter = extra.BlockPath.Value;
            }
            else if (extra.Error is not null)
            {
                target.SetUploadError(extra.Error, source.FileName, source.FileSize);
            }
        }

        return new FileImportResult(results);
    }

    public async Task<FileImportResult> ImportAtAsync(
        EditorViewModel editor,
        NodePath? anchorPath,
        bool before,
        IReadOnlyList<FileImportSource> sources,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0)
        {
            return FileImportResult.Empty;
        }

        if (!editor.IsEditable)
        {
            return RejectAll(sources, "The editor is read-only.");
        }

        if (!TryResolveAnchor(editor, anchorPath, out var anchor))
        {
            return RejectAll(sources, "There is no place to insert the file.");
        }

        if (!editor.IsContentEditable(anchor) || !editor.IsParentContentEditable(anchor))
        {
            return RejectAll(sources, "The block is not editable.");
        }

        var results = new List<FileImportItemResult>(sources.Count);
        var insertBefore = before;
        var currentAnchor = anchor;

        for (var i = 0; i < sources.Count; i++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                AppendCanceled(results, sources, i);
                break;
            }

            var source = sources[i];
            StoredFileAttachment attachment;
            try
            {
                attachment = await UploadSourceAsync(source, progress, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                results.Add(Canceled(source));
                AppendCanceled(results, sources, i + 1);
                break;
            }
            catch (Exception ex)
            {
                results.Add(Failure(source, DescribeException(ex)));
                continue;
            }

            if (!editor.IsEditable)
            {
                results.Add(Failure(source, "The editor is read-only."));
                continue;
            }

            if (!editor.IsContentEditable(currentAnchor) ||
                !editor.IsParentContentEditable(currentAnchor))
            {
                results.Add(Failure(source, "The block is not editable."));
                continue;
            }

            var blockType = attachment.MediaKind == FileMediaKind.Image
                ? BlockTypes.Image
                : BlockTypes.File;
            var patch = FileAttachmentAttributes.CreatePatch(attachment);
            var insertedPath = BlockCommands.InsertBlockAtAnchor(
                editor.State,
                currentAnchor,
                blockType,
                patch,
                insertBefore,
                replaceEmptyParagraph: true);
            if (!insertedPath.HasValue)
            {
                results.Add(Failure(source, "The file could not be inserted."));
                continue;
            }

            results.Add(new FileImportItemResult(
                source.FileName,
                true,
                false,
                attachment,
                insertedPath,
                null));
            currentAnchor = insertedPath.Value;
            insertBefore = false;
        }

        return new FileImportResult(results);
    }

    private async Task<FileImportItemResult> UploadAndFillTargetAsync(
        EditorViewModel editor,
        NodePath targetPath,
        FileAttachmentBlockViewModel target,
        FileImportSource source,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        target.BeginUpload(source.FileName, source.FileSize);
        var combined = new CombinedProgress(value =>
        {
            target.SetUploadProgress(value);
            progress?.Report(value);
        });

        try
        {
            var attachment = await UploadSourceAsync(source, combined, cancellationToken);
            if (!editor.IsEditable)
            {
                target.ClearUploadState();
                return Failure(source, "The editor is read-only.");
            }

            if (!editor.IsContentEditable(targetPath) || !target.IsContentEditable)
            {
                target.ClearUploadState();
                return Failure(source, "The block is not editable.");
            }

            if (!editor.TryFindBlock(targetPath, out var live) ||
                live is not FileAttachmentBlockViewModel liveTarget)
            {
                target.ClearUploadState();
                return Failure(source, "The block is no longer available.");
            }

            if (!liveTarget.SetAttachment(attachment))
            {
                var message = "The file could not be attached.";
                liveTarget.SetUploadError(message, source.FileName, source.FileSize);
                return Failure(source, message);
            }

            return new FileImportItemResult(
                source.FileName,
                true,
                false,
                attachment,
                targetPath,
                null);
        }
        catch (OperationCanceledException)
        {
            target.ClearUploadState();
            return Canceled(source);
        }
        catch (Exception ex)
        {
            var message = DescribeException(ex);
            target.SetUploadError(message, source.FileName, source.FileSize);
            return Failure(source, message);
        }
    }

    private async Task<FileImportItemResult> UploadAndInsertAfterAsync(
        EditorViewModel editor,
        NodePath anchorPath,
        FileImportSource source,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        StoredFileAttachment attachment;
        try
        {
            attachment = await UploadSourceAsync(source, progress, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return Canceled(source);
        }
        catch (Exception ex)
        {
            return Failure(source, DescribeException(ex));
        }

        if (!editor.IsEditable)
        {
            return Failure(source, "The editor is read-only.");
        }

        if (!editor.IsContentEditable(anchorPath) || !editor.IsParentContentEditable(anchorPath))
        {
            return Failure(source, "The block is not editable.");
        }

        var blockType = attachment.MediaKind == FileMediaKind.Image
            ? BlockTypes.Image
            : BlockTypes.File;
        var insertedPath = BlockCommands.InsertBlockAtAnchor(
            editor.State,
            anchorPath,
            blockType,
            FileAttachmentAttributes.CreatePatch(attachment),
            before: false,
            replaceEmptyParagraph: false);
        if (!insertedPath.HasValue)
        {
            return Failure(source, "The file could not be inserted.");
        }

        return new FileImportItemResult(
            source.FileName,
            true,
            false,
            attachment,
            insertedPath,
            null);
    }

    private async Task<StoredFileAttachment> UploadSourceAsync(
        FileImportSource source,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = await source.OpenReadAsync(cancellationToken);
        return await _store.SaveAsync(
            stream,
            source.FileName,
            source.MimeType,
            progress,
            cancellationToken);
    }

    private static bool TryGetTarget(
        EditorViewModel editor,
        NodePath targetPath,
        out FileAttachmentBlockViewModel target)
    {
        target = null!;
        if (targetPath.IsRoot ||
            !editor.TryFindBlock(targetPath, out var block) ||
            block is not FileAttachmentBlockViewModel attachmentBlock)
        {
            return false;
        }

        target = attachmentBlock;
        return true;
    }

    private static bool TryResolveAnchor(
        EditorViewModel editor,
        NodePath? anchorPath,
        out NodePath anchor)
    {
        anchor = default;
        if (anchorPath.HasValue)
        {
            if (anchorPath.Value.IsRoot ||
                !editor.State.Document.TryGetNode(anchorPath.Value, out _))
            {
                return false;
            }

            anchor = anchorPath.Value;
            return true;
        }

        var selection = editor.State.Selection;
        if (selection is null || selection.Start.Path.IsRoot)
        {
            return false;
        }

        anchor = selection.Start.Path;
        return true;
    }

    private static FileImportResult RejectAll(
        IReadOnlyList<FileImportSource> sources,
        string message)
    {
        var items = new FileImportItemResult[sources.Count];
        for (var i = 0; i < sources.Count; i++)
        {
            items[i] = Failure(sources[i], message);
        }

        return new FileImportResult(items);
    }

    private static void AppendCanceled(
        List<FileImportItemResult> results,
        IReadOnlyList<FileImportSource> sources,
        int startIndex)
    {
        for (var i = startIndex; i < sources.Count; i++)
        {
            results.Add(Canceled(sources[i]));
        }
    }

    private static FileImportItemResult Failure(FileImportSource source, string message)
    {
        return new FileImportItemResult(
            source.FileName,
            false,
            false,
            null,
            null,
            message);
    }

    private static FileImportItemResult Canceled(FileImportSource source)
    {
        return new FileImportItemResult(
            source.FileName,
            false,
            true,
            null,
            null,
            null);
    }

    private static string DescribeException(Exception exception)
    {
        return exception switch
        {
            FileNotFoundException => "The file could not be found.",
            UnauthorizedAccessException => "The file could not be read.",
            IOException => "The file could not be read.",
            HttpRequestException => "The file could not be downloaded.",
            _ => string.IsNullOrWhiteSpace(exception.Message) ? "Upload failed." : exception.Message,
        };
    }

    private sealed class CombinedProgress : IProgress<double>
    {
        private readonly Action<double> _report;

        public CombinedProgress(Action<double> report)
        {
            _report = report;
        }

        public void Report(double value) => _report(value);
    }
}
