#pragma warning disable xUnit1051
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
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

public sealed class FileBlockViewTests
{
    private static Node Paragraph(string text) => BlockTestSupport.TextBlock(BlockTypes.Paragraph, text);

    private static (EditorViewModel Editor, FileBlockViewModel Block, FileBlockView View, Window Window)
        ShowFileBlock(
            TempAttachmentStore store,
            string blockType,
            StoredFileAttachment attachment,
            Func<FileBlockView, FileBlockView>? configure = null,
            bool editable = true)
    {
        var editor = FileViewTestSupport.CreateEditor(
            FileViewTestSupport.AttachmentBlock(blockType, attachment, "file-id"),
            Paragraph("tail"));
        editor.IsEditable = editable;
        var view = new FileBlockView
        {
            StoreOverride = store.Store,
            ReaderOverride = store.Reader,
        };
        if (configure is not null)
        {
            view = configure(view);
        }

        var window = FileViewTestSupport.ShowFileEditor(editor, view);
        var block = Assert.IsType<FileBlockViewModel>(editor.Blocks[0]);
        return (editor, block, view, window);
    }

    private static Button VisibleButton(Visual root, string automationName)
    {
        return Assert.Single(
            root.GetVisualDescendants().OfType<Button>(),
            button => string.Equals(AutomationProperties.GetName(button), automationName, StringComparison.Ordinal) &&
                button.IsEffectivelyVisible);
    }

    private static byte[] RedFrame(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 0;
            pixels[i + 1] = 0;
            pixels[i + 2] = 255;
            pixels[i + 3] = 255;
        }

        return pixels;
    }

    [AvaloniaFact]
    public void VideoPlayerDrivesPlaybackStateTimeSeekMuteFramesAndOpen()
    {
        using var store = new TempAttachmentStore();
        var attachment = store.SaveFixture("clip.mp4");
        var fake = new FakeVideoPlaybackBackend();
        var opened = new List<string>();
        var (editor, block, view, window) = ShowFileBlock(
            store,
            BlockTypes.File,
            attachment,
            candidate =>
            {
                candidate.BackendFactoryOverride = () => fake;
                candidate.FileOpenOverride = url =>
                {
                    opened.Add(url);
                    return Task.FromResult(true);
                };
                return candidate;
            });
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(window, () => view.VideoControlsPanel.IsVisible));
            Assert.Equal(1, fake.LoadCount);
            Assert.NotNull(fake.LoadedSource);
            Assert.Equal(block.Url, fake.LoadedSource!.Url);
            Assert.NotNull(fake.LoadedSource.LocalPath);
            Assert.True(File.Exists(fake.LoadedSource.LocalPath!));
            Assert.EndsWith("-clip.mp4", fake.LoadedSource.LocalPath);
            Assert.True(view.VideoBigPlayButtonControl.IsVisible);
            Assert.Equal("0:00 / 0:03", view.VideoTimeTextBlock.Text);
            Assert.Equal(3d, view.VideoSeekSliderControl.Maximum, precision: 3);
            Assert.Equal(0d, view.VideoSeekSliderControl.Value, precision: 3);
            Assert.True(view.VideoSeekSliderControl.IsEnabled);
            Assert.Equal("play", view.VideoPlayPauseIconControl.IconKey);
            var card = FileViewTestSupport.FindClass<Border>(view, "video-card");
            Assert.True(card.Bounds.Width > 0d);
            Assert.InRange(card.Bounds.Width / card.Bounds.Height, 1.7d, 1.85d);

            FileViewTestSupport.Click(view.VideoBigPlayButtonControl);
            FileViewTestSupport.Pump(window);
            Assert.Equal(1, fake.PlayCount);
            Assert.True(fake.IsPlaying);
            Assert.False(view.VideoBigPlayButtonControl.IsVisible);
            Assert.Equal("pause", view.VideoPlayPauseIconControl.IconKey);
            Assert.Equal("Pause video", AutomationProperties.GetName(view.VideoPlayPauseButtonControl));

            fake.Position = TimeSpan.FromSeconds(1);
            fake.RaiseTimeChanged();
            FileViewTestSupport.Pump(window);
            Assert.Equal("0:01 / 0:03", view.VideoTimeTextBlock.Text);
            Assert.Equal(1d, view.VideoSeekSliderControl.Value, precision: 3);

            view.VideoSeekSliderControl.Value = 2d;
            FileViewTestSupport.Pump(window);
            Assert.Equal(1, fake.SeekCount);
            Assert.Equal(TimeSpan.FromSeconds(2), fake.SeekPositions[0]);
            Assert.Equal(TimeSpan.FromSeconds(2), fake.Position);
            Assert.Equal("0:02 / 0:03", view.VideoTimeTextBlock.Text);

            FileViewTestSupport.Click(view.VideoPlayPauseButtonControl);
            FileViewTestSupport.Pump(window);
            Assert.False(fake.IsPlaying);
            Assert.True(view.VideoBigPlayButtonControl.IsVisible);
            Assert.Equal("play", view.VideoPlayPauseIconControl.IconKey);
            Assert.True(fake.ToggleCount >= 1 || fake.PauseCount >= 1);

            FileViewTestSupport.Click(view.VideoMuteButtonControl);
            FileViewTestSupport.Pump(window);
            Assert.True(fake.IsMuted);
            Assert.Equal("volume-x", FileViewTestSupport.FindClass<Icon>(view.VideoMuteButtonControl, "video-control-icon").IconKey);
            Assert.Equal("Unmute video", AutomationProperties.GetName(view.VideoMuteButtonControl));
            FileViewTestSupport.Click(view.VideoMuteButtonControl);
            FileViewTestSupport.Pump(window);
            Assert.False(fake.IsMuted);

            var framePixels = RedFrame(64, 32);
            fake.RaiseFrame(64, 32, framePixels);
            FileViewTestSupport.Pump(window);
            var bitmap = Assert.IsType<WriteableBitmap>(view.VideoFrameView.Source);
            Assert.True(view.VideoFrameView.IsVisible);
            Assert.Equal(new PixelSize(64, 32), bitmap.PixelSize);
            using (var locked = bitmap.Lock())
            {
                var pixel = new byte[4];
                Marshal.Copy(locked.Address, pixel, 0, 4);
                Assert.Equal(0, pixel[0]);
                Assert.Equal(0, pixel[1]);
                Assert.Equal(255, pixel[2]);
                Assert.Equal(255, pixel[3]);
            }

            FileViewTestSupport.Click(VisibleButton(view, "Open video externally"));
            Assert.True(FileViewTestSupport.WaitUntil(window, () => opened.Count == 1));
            Assert.Equal(block.Url, opened[0]);

            fake.RaiseEnded();
            FileViewTestSupport.Pump(window);
            Assert.True(view.VideoBigPlayButtonControl.IsVisible);
            Assert.Equal("0:03 / 0:03", view.VideoTimeTextBlock.Text);
            FileViewTestSupport.Click(view.VideoBigPlayButtonControl);
            FileViewTestSupport.Pump(window);
            Assert.Equal(2, fake.PlayCount);

            var removeButton = VisibleButton(view, "Remove video");
            FileViewTestSupport.Click(removeButton);
            FileViewTestSupport.Pump(window);
            Assert.True(block.IsEmpty);
            Assert.True(view.UploadCard.IsVisible);
            Assert.Equal(1, fake.DisposeCount);
            Assert.Null(view.VideoFrameView.Source);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
            store.Dispose();
        }
    }

    [AvaloniaFact]
    public void VideoLoadingStateCompletesAndBackendLoadFailureFallsBack()
    {
        using var store = new TempAttachmentStore();
        var attachment = store.SaveFixture("clip.mp4");
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fake = new FakeVideoPlaybackBackend { LoadGate = gate };
        var (editor, _, view, window) = ShowFileBlock(
            store,
            BlockTypes.File,
            attachment,
            candidate =>
            {
                candidate.BackendFactoryOverride = () => fake;
                return candidate;
            });
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(window, () => view.VideoLoadingPanel.IsVisible));
            Assert.False(view.VideoControlsPanel.IsVisible);
            Assert.False(view.VideoBigPlayButtonControl.IsVisible);
            Assert.False(view.VideoUnavailablePanel.IsVisible);

            gate.SetResult(true);
            Assert.True(FileViewTestSupport.WaitUntil(window, () => view.VideoControlsPanel.IsVisible));
            Assert.False(view.VideoLoadingPanel.IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
            store.Dispose();
        }

        using var failingStore = new TempAttachmentStore();
        var failingAttachment = failingStore.SaveFixture("clip.mp4");
        var failing = new FakeVideoPlaybackBackend { LoadException = new InvalidOperationException("boom") };
        var (failingEditor, _, failingView, failingWindow) = ShowFileBlock(
            failingStore,
            BlockTypes.File,
            failingAttachment,
            candidate =>
            {
                candidate.BackendFactoryOverride = () => failing;
                return candidate;
            });
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(
                failingWindow,
                () => failingView.VideoUnavailablePanel.IsVisible));
            Assert.Equal("Video could not be loaded.", failingView.VideoUnavailableTextBlock.Text);
            Assert.False(failingView.VideoControlsPanel.IsVisible);
            Assert.False(failingView.VideoBigPlayButtonControl.IsVisible);
            Assert.Contains(
                failingView.GetVisualDescendants().OfType<Button>(),
                button => button.IsEffectivelyVisible &&
                    string.Equals(AutomationProperties.GetName(button), "Open video externally", StringComparison.Ordinal));
        }
        finally
        {
            failingWindow.Close();
            failingEditor.Dispose();
            failingStore.Dispose();
        }
    }

    [AvaloniaFact]
    public void UnavailableBackendShowsFallbackCardAndOpensFileExternallyWhileKeepingSelection()
    {
        using var store = new TempAttachmentStore();
        var attachment = store.SaveFixture("clip.mp4");
        var opened = new List<string>();
        var (editor, block, view, window) = ShowFileBlock(
            store,
            BlockTypes.File,
            attachment,
            candidate =>
            {
                candidate.BackendFactoryOverride = () => new UnavailableVideoPlaybackBackend();
                candidate.FileOpenOverride = url =>
                {
                    opened.Add(url);
                    return Task.FromResult(true);
                };
                return candidate;
            });
        try
        {
            editor.State.SetSelection(new DocumentSelection(
                new DocumentPosition(new NodePath(1), 1),
                new DocumentPosition(new NodePath(1), 3)));
            var selection = editor.State.Selection;

            Assert.True(FileViewTestSupport.WaitUntil(window, () => view.VideoUnavailablePanel.IsVisible));
            Assert.Equal("Inline player unavailable.", view.VideoUnavailableTextBlock.Text);
            Assert.False(view.VideoControlsPanel.IsVisible);
            Assert.False(view.VideoBigPlayButtonControl.IsVisible);
            Assert.False(view.VideoLoadingPanel.IsVisible);
            Assert.False(view.VideoFrameView.IsVisible);

            FileViewTestSupport.Click(VisibleButton(view, "Open video externally"));
            Assert.True(FileViewTestSupport.WaitUntil(window, () => opened.Count == 1));
            Assert.Equal(block.Url, opened[0]);
            Assert.Equal(selection, editor.State.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
            store.Dispose();
        }
    }

    [AvaloniaFact]
    public void MissingVideoFileShowsFileNotFoundWithoutLoadingBackend()
    {
        using var store = new TempAttachmentStore();
        var attachment = new StoredFileAttachment(
            store.MissingUrl("gone.mp4"),
            "gone.mp4",
            10,
            "video/mp4",
            FileMediaKind.Video);
        var fake = new FakeVideoPlaybackBackend();
        var (editor, _, view, window) = ShowFileBlock(
            store,
            BlockTypes.File,
            attachment,
            candidate =>
            {
                candidate.BackendFactoryOverride = () => fake;
                return candidate;
            });
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(window, () => view.VideoUnavailablePanel.IsVisible));
            Assert.True(view.IsVideoMissingState);
            Assert.Equal("File not found.", view.VideoUnavailableTextBlock.Text);
            Assert.Equal(0, fake.LoadCount);
            Assert.False(view.VideoControlsPanel.IsVisible);
            Assert.Contains("File not found", view.VideoMetaTextBlock.Text);
        }
        finally
        {
            window.Close();
            editor.Dispose();
            store.Dispose();
        }
    }

    [AvaloniaFact]
    public void PdfAttachmentRendersFirstPageShowsMetadataAndOpensExternally()
    {
        using var store = new TempAttachmentStore();
        var attachment = store.SaveFixture("doc.pdf");
        var opened = new List<string>();
        var (editor, block, view, window) = ShowFileBlock(
            store,
            BlockTypes.File,
            attachment,
            candidate =>
            {
                candidate.FileOpenOverride = url =>
                {
                    opened.Add(url);
                    return Task.FromResult(true);
                };
                return candidate;
            },
            editable: false);
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => view.PdfPreviewImage.Source is not null && !view.IsPdfLoadingState,
                timeoutMs: 12000));

            Assert.Equal(1, view.PdfPageCount);
            Assert.Null(view.CurrentPdfError);
            Assert.True(view.PdfPreviewImage.IsVisible);
            Assert.False(view.PdfLoadingPanel.IsVisible);
            Assert.False(view.PdfErrorPanel.IsVisible);
            Assert.True(view.PdfOpenAreaButtonControl.IsEnabled);
            var image = view.PdfPreviewImage.Source;
            Assert.NotNull(image);
            Assert.Equal(1, image!.FrameCount);
            Assert.False(image.IsAnimated);
            Assert.Equal(PdfPreviewService.PreviewWidth, image.Width);
            Assert.Equal("doc.pdf", block.DisplayFileName);
            Assert.Contains("6.6 KB", view.PdfMetaTextBlock.Text);
            Assert.Contains("1 page", view.PdfMetaTextBlock.Text);
            Assert.True(view.PdfPreviewImage.Bounds.Width > 100d);
            Assert.True(view.PdfPreviewImage.Bounds.Height > 50d);

            FileViewTestSupport.Click(view.PdfOpenAreaButtonControl);
            Assert.True(FileViewTestSupport.WaitUntil(window, () => opened.Count == 1));
            Assert.Equal(block.Url, opened[0]);

            var replaceButtons = FileViewTestSupport.ButtonsNamed(view, "Replace PDF");
            Assert.All(replaceButtons, button => Assert.False(button.IsEnabled));
            var removeButtons = FileViewTestSupport.ButtonsNamed(view, "Remove PDF");
            Assert.All(removeButtons, button => Assert.False(button.IsEnabled));

            window.Close();
            FileViewTestSupport.Pump(window);
            Assert.Null(view.PdfPreviewImage.Source);
        }
        finally
        {
            window.Close();
            editor.Dispose();
            store.Dispose();
        }
    }

    [AvaloniaFact]
    public void PdfCorruptAndMissingFilesShowErrorCards()
    {
        using var store = new TempAttachmentStore();
        var corrupt = store.SaveBytes("broken.pdf", "not a pdf"u8.ToArray(), "application/pdf");
        var opened = new List<string>();
        var (editor, corruptBlock, corruptView, corruptWindow) = ShowFileBlock(
            store,
            BlockTypes.File,
            corrupt,
            candidate =>
            {
                candidate.FileOpenOverride = url =>
                {
                    opened.Add(url);
                    return Task.FromResult(true);
                };
                return candidate;
            });
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(
                corruptWindow,
                () => corruptView.CurrentPdfError is not null,
                timeoutMs: 12000));
            Assert.Equal("Couldn't render PDF preview.", corruptView.CurrentPdfError);
            Assert.True(corruptView.PdfErrorPanel.IsVisible);
            Assert.Equal("Couldn't render PDF preview.", corruptView.PdfErrorTextBlock.Text);
            Assert.False(corruptView.PdfPreviewImage.IsVisible);
            Assert.False(corruptView.PdfLoadingPanel.IsVisible);
            Assert.True(corruptView.PdfOpenAreaButtonControl.IsEnabled);
            Assert.Contains("9 B", corruptView.PdfMetaTextBlock.Text);

            FileViewTestSupport.Click(corruptView.PdfOpenAreaButtonControl);
            Assert.True(FileViewTestSupport.WaitUntil(corruptWindow, () => opened.Count == 1));
            Assert.Equal(corruptBlock.Url, opened[0]);
        }
        finally
        {
            corruptWindow.Close();
            editor.Dispose();
        }

        var missing = new StoredFileAttachment(
            store.MissingUrl("gone.pdf"),
            "gone.pdf",
            100,
            "application/pdf",
            FileMediaKind.Pdf);
        var (missingEditor, _, missingView, missingWindow) = ShowFileBlock(store, BlockTypes.File, missing);
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(missingWindow, () => missingView.CurrentPdfError is not null));
            Assert.Equal("File not found.", missingView.CurrentPdfError);
            Assert.True(missingView.PdfErrorPanel.IsVisible);
            Assert.False(missingView.PdfLoadingPanel.IsVisible);
            Assert.False(missingView.PdfPreviewImage.IsVisible);
            Assert.False(missingView.PdfOpenAreaButtonControl.IsEnabled);
            Assert.Contains("File not found", missingView.PdfMetaTextBlock.Text);
        }
        finally
        {
            missingWindow.Close();
            missingEditor.Dispose();
            store.Dispose();
        }
    }

    [AvaloniaFact]
    public void GenericFileCardShowsMetadataOpensAndReplacesWithImagePreview()
    {
        using var store = new TempAttachmentStore();
        var attachment = store.SaveFixture("notes.txt");
        var opened = new List<string>();
        var pickerResult = new List<FileImportSource>
        {
            FileViewTestSupport.FixtureSource("preview.png"),
        };
        var (editor, block, view, window) = ShowFileBlock(
            store,
            BlockTypes.File,
            attachment,
            candidate =>
            {
                candidate.FileOpenOverride = url =>
                {
                    opened.Add(url);
                    return Task.FromResult(true);
                };
                candidate.FilePickerOverride = (mode, _) => Task.FromResult<IReadOnlyList<FileImportSource>>(pickerResult.ToList());
                return candidate;
            });
        try
        {
            FileViewTestSupport.Pump(window);
            var card = FileViewTestSupport.FindClass<Border>(view, "file-attachment-card");
            Assert.True(card.IsVisible);
            Assert.Equal("TXT", view.FileExtTextBlock.Text);
            Assert.Equal("52 B", view.GenericMetaTextBlock.Text);
            Assert.Equal("notes.txt", block.DisplayFileName);
            var title = Assert.Single(
                card.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("file-title"));
            Assert.Equal("notes.txt", title.Text);

            editor.State.SetSelection(new DocumentSelection(
                new DocumentPosition(new NodePath(1), 1),
                new DocumentPosition(new NodePath(1), 3)));
            var selection = editor.State.Selection;
            FileViewTestSupport.Click(VisibleButton(view, "Open file"));
            Assert.True(FileViewTestSupport.WaitUntil(window, () => opened.Count == 1));
            Assert.Equal(block.Url, opened[0]);
            Assert.Equal(selection, editor.State.Selection);

            editor.IsEditable = false;
            FileViewTestSupport.Pump(window);
            Assert.All(FileViewTestSupport.ButtonsNamed(view, "Replace file"), button => Assert.False(button.IsEnabled));
            Assert.All(FileViewTestSupport.ButtonsNamed(view, "Remove file"), button => Assert.False(button.IsEnabled));
            Assert.All(FileViewTestSupport.ButtonsNamed(view, "Open file"), button => Assert.True(button.IsEnabled));
            editor.IsEditable = true;
            FileViewTestSupport.Pump(window);

            var undoBefore = editor.State.History.UndoCount;
            var replaceButtons = FileViewTestSupport.ButtonsNamed(view, "Replace file");
            FileViewTestSupport.Click(Assert.Single(replaceButtons, button => button.IsEffectivelyVisible));

            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => block.IsImage &&
                    view.FileImagePreview.CurrentImage is not null &&
                    !view.FileImagePreview.IsLoading));

            Assert.Equal("preview.png", block.DisplayFileName);
            Assert.False(card.IsVisible);
            Assert.True(FileViewTestSupport.FindClass<Border>(view, "image-media-card").IsVisible);
            Assert.Equal(480, view.FileImagePreview.CurrentImage!.Width);
            Assert.Equal("2.4 KB", view.FileImageMetaTextBlock.Text);
            Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
            store.Dispose();
        }
    }

    [AvaloniaFact]
    public void EmptyFileBlockUploadsAnyPickedFileWithOneUndoAndMissingFileMetadata()
    {
        using var store = new TempAttachmentStore();
        var pickerModes = new List<FilePickerMode>();
        var pickerResult = new List<FileImportSource>
        {
            FileViewTestSupport.FixtureSource("notes.txt"),
        };
        var editor = FileViewTestSupport.CreateEditor(
            BlockTestSupport.NonTextBlock(BlockTypes.File, id: "file-id"),
            Paragraph("tail"));
        var view = new FileBlockView
        {
            StoreOverride = store.Store,
            ReaderOverride = store.Reader,
            FilePickerOverride = (mode, _) =>
            {
                pickerModes.Add(mode);
                return Task.FromResult<IReadOnlyList<FileImportSource>>(pickerResult.ToList());
            },
        };
        var window = FileViewTestSupport.ShowFileEditor(editor, view);
        try
        {
            var block = Assert.IsType<FileBlockViewModel>(editor.Blocks[0]);
            Assert.True(view.UploadCard.IsVisible);
            Assert.Equal("Upload a file", FileViewTestSupport.FindClass<TextBlock>(view.UploadCard, "file-upload-title").Text);

            FileViewTestSupport.Click(view.UploadCard.BrowseButton);
            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => block.HasFile && !view.UploadCard.IsVisible));

            Assert.Equal([FilePickerMode.AnyFile], pickerModes);
            Assert.True(block.IsGenericFile);
            Assert.Equal("notes.txt", block.FileName);
            Assert.Equal("52 B", block.FormattedFileSize);
            Assert.Equal("file-id", editor.State.Document.Root.Children[0].Id);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.True(FileViewTestSupport.FindClass<Border>(view, "file-attachment-card").IsVisible);
            Assert.Equal("TXT", view.FileExtTextBlock.Text);

            var missing = new StoredFileAttachment(
                store.MissingUrl("gone.bin"),
                "gone.bin",
                5,
                "application/octet-stream",
                FileMediaKind.Generic);
            var missingEditor = FileViewTestSupport.CreateEditor(
                FileViewTestSupport.AttachmentBlock(BlockTypes.File, missing),
                Paragraph("tail"));
            var missingView = new FileBlockView
            {
                StoreOverride = store.Store,
                ReaderOverride = store.Reader,
            };
            var missingWindow = FileViewTestSupport.ShowFileEditor(missingEditor, missingView);
            try
            {
                FileViewTestSupport.Pump(missingWindow);
                Assert.Contains("File not found", missingView.GenericMetaTextBlock.Text);
                Assert.Equal("BIN", missingView.FileExtTextBlock.Text);
            }
            finally
            {
                missingWindow.Close();
                missingEditor.Dispose();
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
            store.Dispose();
        }
    }

    [AvaloniaFact]
    public void EmbeddedImageInFileBlockUsesReusableAnimatedPreviewAndDisposesOnReplace()
    {
        using var store = new TempAttachmentStore();
        var attachment = store.SaveFixture("anim.gif");
        var scheduler = new FakeImageAnimationScheduler();
        var (editor, block, view, window) = ShowFileBlock(
            store,
            BlockTypes.File,
            attachment,
            candidate =>
            {
                candidate.ImageSchedulerOverride = scheduler;
                return candidate;
            });
        try
        {
            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => view.FileImagePreview.CurrentImage is not null &&
                    view.FileImagePreview.PreviewImage.IsAnimationRunning));
            var first = view.FileImagePreview.CurrentImage!;
            Assert.Equal(4, first.FrameCount);
            Assert.True(block.IsImage);
            Assert.Contains("3.4 KB", view.FileImageMetaTextBlock.Text ?? string.Empty);
            Assert.Equal(0, view.FileImagePreview.PreviewImage.FrameIndex);
            Assert.True(scheduler.FireNext());
            Assert.Equal(1, view.FileImagePreview.PreviewImage.FrameIndex);

            var replacement = store.SaveFixture("preview.png", "replacement.png");
            Assert.True(block.SetAttachment(replacement));
            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => view.FileImagePreview.CurrentImage is { FrameCount: 1, Width: 480 } &&
                    !view.FileImagePreview.IsLoading));
            Assert.True(first.IsDisposed);
            Assert.Equal("replacement.png", block.DisplayFileName);
            Assert.Equal("2.4 KB", view.FileImageMetaTextBlock.Text);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
            store.Dispose();
        }
    }
}
