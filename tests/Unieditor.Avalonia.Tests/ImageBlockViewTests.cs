#pragma warning disable xUnit1051
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Services;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Files;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class ImageBlockViewTests
{
    private static Node Paragraph(string text, string? id = null) =>
        BlockTestSupport.TextBlock(BlockTypes.Paragraph, text, id: id);

    private static Node EmptyImage(string id = "image-id") =>
        BlockTestSupport.NonTextBlock(BlockTypes.Image, id: id);

    private static StoredFileAttachment AttachmentOf(FileImportSource source, TempAttachmentStore store)
    {
        return store.SaveBytes(source.FileName, TestFixtures.BytesOf(source.FileName), source.MimeType);
    }

    [AvaloniaFact]
    public void EmptyImageBlockShowsUploadCardAndPickerImportsStaticImageIntoPreview()
    {
        using var store = new TempAttachmentStore();
        FilePickerMode? requestedMode = null;
        IReadOnlyList<FileImportSource> pickerResult =
            [FileImportSource.FromBytes("preview.png", TestFixtures.BytesOf("preview.png"), "image/png")];
        var (editor, block, view, window) = FileViewTestSupport.ShowImageEditor(
            store,
            [EmptyImage(), Paragraph("tail", "tail-id")],
            configureView: candidate =>
            {
                candidate.FilePickerOverride = (mode, _) =>
                {
                    requestedMode = mode;
                    return Task.FromResult(pickerResult);
                };
            });
        try
        {
            var uploadCard = view.UploadCard;
            var browseState = FileViewTestSupport.FindClass<Grid>(uploadCard, "file-upload-browse-state");
            Assert.True(browseState.IsVisible);
            Assert.Equal("Add an image", FileViewTestSupport.FindClass<TextBlock>(uploadCard, "file-upload-title").Text);
            Assert.Equal(
                "Click to browse or drag and drop",
                browseState.GetVisualDescendants().OfType<TextBlock>()
                    .Single(text => text.Classes.Contains("file-upload-subtitle")).Text);
            Assert.False(view.Preview.IsLoading);
            Assert.False(view.Preview.HasError);
            Assert.True(uploadCard.IsVisible);

            editor.State.SetSelection(new DocumentSelection(
                new DocumentPosition(new NodePath(1), 1),
                new DocumentPosition(new NodePath(1), 3)));
            var selection = editor.State.Selection;

            FileViewTestSupport.Click(uploadCard.BrowseButton);

            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => block.HasFile && view.Preview.CurrentImage is not null && !view.Preview.IsLoading));

            Assert.Equal(FilePickerMode.Images, requestedMode);
            Assert.True(block.IsImage);
            Assert.Equal("preview.png", block.FileName);
            Assert.Equal("image/png", block.MimeType);
            Assert.Equal("2.4 KB", block.FormattedFileSize);
            Assert.Equal("image-id", editor.State.Document.Root.Children[0].Id);
            Assert.Equal(selection, editor.State.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.False(uploadCard.IsVisible);
            Assert.False(uploadCard.IsEffectivelyVisible);

            var mediaCard = Assert.Single(
                view.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("image-media-card"));
            Assert.True(mediaCard.IsVisible);

            var decoded = view.Preview.CurrentImage;
            Assert.NotNull(decoded);
            Assert.Equal(480, decoded!.Width);
            Assert.Equal(270, decoded.Height);
            Assert.Equal(1, decoded.FrameCount);
            Assert.True(view.Preview.PreviewImage.HasBitmap);
            Assert.False(view.Preview.PreviewImage.IsAnimationRunning);
            Assert.True(view.Preview.PreviewImage.Bounds.Width > 0d);
            Assert.True(view.Preview.PreviewImage.Bounds.Height > 0d);

            var storedPath = store.Store.TryResolveLocalPath(block.Url);
            Assert.NotNull(storedPath);
            Assert.Equal(TestFixtures.BytesOf("preview.png"), File.ReadAllBytes(storedPath!));

            var openButton = FileViewTestSupport.FindButton(view, "Open image externally");
            var replaceButton = FileViewTestSupport.FindButton(view, "Replace image");
            var removeButton = FileViewTestSupport.FindButton(view, "Remove image");
            Assert.True(openButton.IsEnabled);
            Assert.True(replaceButton.IsEnabled);
            Assert.True(removeButton.IsEnabled);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickingUploadCardDoesNotMoveSelectionOrCaret()
    {
        using var store = new TempAttachmentStore();
        var (editor, _, view, window) = FileViewTestSupport.ShowImageEditor(
            store,
            [EmptyImage(), Paragraph("select me", "tail-id")],
            configureView: candidate =>
            {
                candidate.FilePickerOverride = (_, _) =>
                    Task.FromResult<IReadOnlyList<FileImportSource>>(Array.Empty<FileImportSource>());
            });
        try
        {
            editor.State.SetSelection(new DocumentSelection(
                new DocumentPosition(new NodePath(1), 1),
                new DocumentPosition(new NodePath(1), 4)));
            var selection = editor.State.Selection;

            var browsePoint = FileViewTestSupport.CenterInWindow(window, view.UploadCard.BrowseAreaButton);
            InputTestSupport.Click(window, browsePoint);
            FileViewTestSupport.Pump(window);

            Assert.Equal(selection, editor.State.Selection);
            Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void UploadingStateShowsFileNameAndCancelAbortsCleanly()
    {
        using var store = new TempAttachmentStore();
        var gate = new TaskCompletionSource<Stream>(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocking = FileViewTestSupport.BlockingSource("slow.png", "image/png", gate);
        var (editor, block, view, window) = FileViewTestSupport.ShowImageEditor(
            store,
            [EmptyImage(), Paragraph("tail")],
            configureView: candidate =>
            {
                candidate.FilePickerOverride = (_, _) =>
                    Task.FromResult<IReadOnlyList<FileImportSource>>([blocking]);
            });
        try
        {
            var browseTask = view.ImportSourcesAsync([blocking]);
            Assert.True(FileViewTestSupport.WaitUntil(window, () => block.IsUploading));

            var uploadCard = view.UploadCard;
            var uploadingState = FileViewTestSupport.FindClass<Grid>(uploadCard, "file-upload-uploading-state");
            var browseState = FileViewTestSupport.FindClass<Grid>(uploadCard, "file-upload-browse-state");
            Assert.True(uploadingState.IsVisible);
            Assert.False(browseState.IsVisible);
            Assert.Equal("slow.png", FileViewTestSupport.FindClass<TextBlock>(uploadCard, "file-upload-filename").Text);
            Assert.Equal(
                "10 B",
                uploadingState.GetVisualDescendants().OfType<TextBlock>()
                    .Single(text => text.Classes.Contains("file-upload-subtitle")).Text);

            FileViewTestSupport.Click(uploadCard.CancelButton);
            gate.SetResult(new MemoryStream(TestFixtures.BytesOf("preview.png")));
            Assert.True(FileViewTestSupport.WaitUntil(window, () => browseTask.IsCompleted));
            var result = browseTask.GetAwaiter().GetResult();

            Assert.True(result.IsCanceled);
            Assert.Equal(0, result.SucceededCount);
            Assert.False(block.IsUploading);
            Assert.False(block.HasUploadError);
            Assert.True(block.IsEmpty);
            Assert.False(uploadingState.IsVisible);
            Assert.True(browseState.IsVisible);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(string.Empty, block.Url);
        }
        finally
        {
            if (!gate.Task.IsCompleted)
            {
                gate.TrySetResult(new MemoryStream(TestFixtures.BytesOf("preview.png")));
            }

            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ErrorStateOffersRetryAndSuccessfulRetryLoadsImage()
    {
        using var store = new TempAttachmentStore();
        var png = TestFixtures.BytesOf("preview.png");
        var opens = 0;
        var flaky = new FileImportSource(
            "photo.png",
            png.Length,
            "image/png",
            null,
            _ =>
            {
                if (Interlocked.Increment(ref opens) == 1)
                {
                    throw new IOException("read failed");
                }

                return Task.FromResult<Stream>(new MemoryStream(png));
            });
        var (editor, block, view, window) = FileViewTestSupport.ShowImageEditor(
            store,
            [EmptyImage(), Paragraph("tail")],
            configureView: candidate =>
            {
                candidate.FilePickerOverride = (_, _) =>
                    Task.FromResult<IReadOnlyList<FileImportSource>>([flaky]);
            });
        try
        {
            var browseTask = view.ImportSourcesAsync([flaky]);
            Assert.True(FileViewTestSupport.WaitUntil(window, () => browseTask.IsCompleted));
            var failed = browseTask.GetAwaiter().GetResult();
            Assert.False(Assert.Single(failed.Items).Succeeded);
            Assert.True(block.IsEmpty);
            Assert.True(block.HasUploadError);
            Assert.Equal("The file could not be read.", block.UploadError);
            Assert.False(block.IsUploading);

            var uploadCard = view.UploadCard;
            var errorState = FileViewTestSupport.FindClass<Grid>(uploadCard, "file-upload-error-state");
            Assert.True(errorState.IsVisible);
            Assert.Equal(
                "The file could not be read.",
                FileViewTestSupport.FindClass<TextBlock>(uploadCard, "file-upload-error-title").Text);
            Assert.True(uploadCard.CanRetry);
            Assert.True(uploadCard.RetryButton.IsVisible);

            FileViewTestSupport.Click(uploadCard.RetryButton);

            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => block.HasFile && view.Preview.CurrentImage is not null && !view.Preview.IsLoading));
            Assert.Equal(2, opens);
            Assert.False(block.HasUploadError);
            Assert.False(errorState.IsVisible);
            Assert.False(uploadCard.CanRetry);
            Assert.True(block.IsImage);
            Assert.Equal("photo.png", block.FileName);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NonImageDropOnImageCardShowsReplaceErrorAndReplaceFillsCard()
    {
        using var store = new TempAttachmentStore();
        var pickerResult = new List<FileImportSource>
        {
            FileImportSource.FromBytes("doc.pdf", TestFixtures.BytesOf("doc.pdf"), "application/pdf"),
        };
        var (editor, block, view, window) = FileViewTestSupport.ShowImageEditor(
            store,
            [EmptyImage(), Paragraph("tail")],
            configureView: candidate =>
            {
                candidate.FilePickerOverride = (_, _) =>
                    Task.FromResult<IReadOnlyList<FileImportSource>>(pickerResult.ToList());
            });
        try
        {
            var browseTask = view.ImportSourcesAsync(pickerResult.ToList());
            Assert.True(FileViewTestSupport.WaitUntil(window, () => browseTask.IsCompleted));
            var result = browseTask.GetAwaiter().GetResult();
            Assert.Equal("Only images can be added here.", Assert.Single(result.Items).Error);
            Assert.True(block.HasUploadError);
            Assert.True(block.IsEmpty);
            var uploadCard = view.UploadCard;
            Assert.True(FileViewTestSupport.FindClass<Grid>(uploadCard, "file-upload-error-state").IsVisible);
            Assert.False(uploadCard.CanRetry);
            Assert.False(uploadCard.RetryButton.IsVisible);
            Assert.True(uploadCard.ReplaceButton.IsEnabled);

            pickerResult.Clear();
            pickerResult.Add(FileImportSource.FromBytes("preview.png", TestFixtures.BytesOf("preview.png"), "image/png"));
            FileViewTestSupport.Click(uploadCard.ReplaceButton);

            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => block.HasFile && view.Preview.CurrentImage is not null && !view.Preview.IsLoading));
            Assert.False(block.HasUploadError);
            Assert.Equal("preview.png", block.FileName);
            Assert.True(view.Preview.CurrentImage!.Width > 0);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LoadedImageToolbarReplacesAnimatedImageRemovesAndUndoRestores()
    {
        using var store = new TempAttachmentStore();
        var initial = store.SaveFixture("preview.png");
        var scheduler = new FakeImageAnimationScheduler();
        var pickerResult = new List<FileImportSource>
        {
            FileImportSource.FromBytes("anim.gif", TestFixtures.BytesOf("anim.gif"), "image/gif"),
        };
        var openUrls = new List<string>();
        var (editor, block, view, window) = FileViewTestSupport.ShowImageEditor(
            store,
            [FileViewTestSupport.AttachmentBlock(BlockTypes.Image, initial, "image-id"), Paragraph("tail")],
            configureView: candidate =>
            {
                candidate.FilePickerOverride = (_, _) =>
                    Task.FromResult<IReadOnlyList<FileImportSource>>(pickerResult.ToList());
                candidate.FileOpenOverride = url =>
                {
                    openUrls.Add(url);
                    return Task.FromResult(true);
                };
                candidate.ImageSchedulerOverride = scheduler;
            });
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => view.Preview.CurrentImage is not null && !view.Preview.IsLoading));
            var removeButton = FileViewTestSupport.FindButton(view, "Remove image");
            var replaceButton = FileViewTestSupport.FindButton(view, "Replace image");
            var openButton = FileViewTestSupport.FindButton(view, "Open image externally");

            FileViewTestSupport.Click(openButton);
            Assert.True(FileViewTestSupport.WaitUntil(window, () => openUrls.Count == 1));
            Assert.Equal(block.Url, openUrls[0]);
            var undoBeforeReplace = editor.State.History.UndoCount;

            editor.IsEditable = false;
            FileViewTestSupport.Pump(window);
            Assert.False(replaceButton.IsEnabled);
            Assert.False(removeButton.IsEnabled);
            Assert.True(openButton.IsEnabled);
            editor.IsEditable = true;
            FileViewTestSupport.Pump(window);
            Assert.True(replaceButton.IsEnabled);

            FileViewTestSupport.Click(replaceButton);

            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => block.FileName == "anim.gif" &&
                    view.Preview.CurrentImage is { FrameCount: 4 } &&
                    view.Preview.PreviewImage.IsAnimationRunning));
            var animated = view.Preview.CurrentImage!;
            Assert.True(animated.IsAnimated);
            Assert.Equal(0, view.Preview.PreviewImage.FrameIndex);
            Assert.Equal(TimeSpan.FromMilliseconds(250), scheduler.PendingInterval);
            Assert.True(scheduler.FireNext());
            Assert.Equal(1, view.Preview.PreviewImage.FrameIndex);
            Assert.Equal(undoBeforeReplace + 1, editor.State.History.UndoCount);

            FileViewTestSupport.Click(removeButton);
            FileViewTestSupport.Pump(window);
            Assert.True(block.IsEmpty);
            Assert.False(block.HasFile);
            Assert.True(view.UploadCard.IsVisible);
            Assert.True(FileViewTestSupport.FindClass<Grid>(view.UploadCard, "file-upload-browse-state").IsVisible);
            Assert.Null(view.Preview.CurrentImage);
            Assert.True(animated.IsDisposed);
            Assert.Equal(undoBeforeReplace + 2, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => block.FileName == "anim.gif" && view.Preview.CurrentImage is not null && !view.Preview.IsLoading));
            Assert.Equal(undoBeforeReplace + 1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DetachingDisposesDecodedAnimatedImageAndStopsAnimation()
    {
        using var store = new TempAttachmentStore();
        var attachment = store.SaveFixture("anim.gif");
        var scheduler = new FakeImageAnimationScheduler();
        var (editor, _, view, window) = FileViewTestSupport.ShowImageEditor(
            store,
            [FileViewTestSupport.AttachmentBlock(BlockTypes.Image, attachment), Paragraph("tail")],
            configureView: candidate => candidate.ImageSchedulerOverride = scheduler);
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => view.Preview.CurrentImage is not null && view.Preview.PreviewImage.IsAnimationRunning));
            var decoded = view.Preview.CurrentImage!;
            Assert.False(decoded.IsDisposed);

            window.Close();
            FileViewTestSupport.Pump(window);

            Assert.True(decoded.IsDisposed);
            Assert.False(view.Preview.PreviewImage.IsAnimationRunning);
            Assert.False(view.Preview.PreviewImage.HasBitmap);
            Assert.Null(view.Preview.CurrentImage);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MissingAndCorruptImageFilesShowErrorStateWithoutCrashing()
    {
        using var store = new TempAttachmentStore();
        var missing = new StoredFileAttachment(
            store.MissingUrl("gone.png"),
            "gone.png",
            10,
            "image/png",
            FileMediaKind.Image);
        var existing = store.SaveBytes("preview.png", TestFixtures.BytesOf("preview.png"), "image/png");
        var corrupt = store.SaveBytes("broken.png", "not an image"u8.ToArray(), "image/png");
        var document = BlockTestSupport.Page(
            FileViewTestSupport.AttachmentBlock(BlockTypes.Image, missing),
            FileViewTestSupport.AttachmentBlock(BlockTypes.Image, corrupt),
            FileViewTestSupport.AttachmentBlock(BlockTypes.Image, existing),
            Paragraph("tail"));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(3), 0))));
        var registry = BlockViewRegistry.CreateDefault();
        registry.Register<ImageBlockViewModel>(_ => new ImageBlockView
        {
            StoreOverride = store.Store,
            ReaderOverride = store.Reader,
        });
        var window = TestThemeSupport.ShowEditor(editor, viewRegistry: registry, height: 700);
        try
        {
            FileViewTestSupport.Pump(window);
            var missingView = Assert.IsType<ImageBlockView>(Assert.IsType<EditorSurface>(window.Content).FindBlockView(editor.Blocks[0]));
            var corruptView = Assert.IsType<ImageBlockView>(Assert.IsType<EditorSurface>(window.Content).FindBlockView(editor.Blocks[1]));
            var validView = Assert.IsType<ImageBlockView>(Assert.IsType<EditorSurface>(window.Content).FindBlockView(editor.Blocks[2]));

            Assert.True(FileViewTestSupport.WaitUntil(window, () => missingView.Preview.HasError));
            Assert.Equal("File not found.", missingView.Preview.ErrorMessage);
            Assert.True(FileViewTestSupport.FindClass<Border>(missingView.Preview, "file-preview-error").IsVisible);

            Assert.True(FileViewTestSupport.WaitUntil(window, () => corruptView.Preview.HasError));
            Assert.Equal("Couldn't load this image.", corruptView.Preview.ErrorMessage);

            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => validView.Preview.CurrentImage is not null && !validView.Preview.IsLoading));
            Assert.False(validView.Preview.HasError);
            Assert.Equal(480, validView.Preview.CurrentImage!.Width);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SetFileDragOverTogglesViewAndUploadCardClasses()
    {
        using var store = new TempAttachmentStore();
        var (editor, _, view, window) = FileViewTestSupport.ShowImageEditor(
            store,
            [EmptyImage(), Paragraph("tail")]);
        try
        {
            view.SetFileDragOver(true);
            Assert.True(view.IsDragOver);
            Assert.Contains("drag-over", view.Classes);
            Assert.True(view.UploadCard.IsDragOver);
            Assert.Contains("drag-over", view.UploadCard.CardBorder.Classes);

            view.SetFileDragOver(false);
            Assert.False(view.IsDragOver);
            Assert.DoesNotContain("drag-over", view.Classes);
            Assert.False(view.UploadCard.IsDragOver);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
