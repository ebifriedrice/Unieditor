#pragma warning disable xUnit1051
using Unieditor.Avalonia.Services;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Files;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class FileImportServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "unieditor-import-" + Guid.NewGuid().ToString("N"));
    private readonly FileAttachmentStore _store;

    public FileImportServiceTests()
    {
        _store = new FileAttachmentStore(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
        }
    }

    private static EditorViewModel CreateEditor(params Node[] blocks)
    {
        var document = BlockTestSupport.Page(blocks);
        var start = DocumentText.GetDocumentStartPosition(document)!.Value;
        return new EditorViewModel(new EditorState(document, DocumentSelection.Collapsed(start)))
        {
            IsEditable = true,
        };
    }

    private static Node Paragraph(string text, string? id = null) =>
        BlockTestSupport.TextBlock(BlockTypes.Paragraph, text, id: id);

    private static Node EmptyImage(string id = "image-id") =>
        BlockTestSupport.NonTextBlock(BlockTypes.Image, id: id);

    private static Node EmptyFile(string id = "file-id") =>
        BlockTestSupport.NonTextBlock(BlockTypes.File, id: id);

    private static FileImportSource SourceOfFixture(string fixture, string? mime = null)
    {
        return FileImportSource.FromBytes(fixture, TestFixtures.BytesOf(fixture), mime);
    }

    private static FileImportSource PngSource(string name = "preview.png") =>
        FileImportSource.FromBytes(name, TestFixtures.BytesOf("preview.png"), "image/png");

    private static FileImportSource PdfSource(string name = "doc.pdf") =>
        FileImportSource.FromBytes(name, TestFixtures.BytesOf("doc.pdf"), "application/pdf");

    private static FileImportSource TextSource(string name = "notes.txt", string content = "hello") =>
        FileImportSource.FromBytes(name, System.Text.Encoding.UTF8.GetBytes(content), "text/plain");

    private string StoredPath(StoredFileAttachment attachment)
    {
        var path = _store.TryResolveLocalPath(attachment.Url);
        Assert.NotNull(path);
        Assert.StartsWith(_store.RootDirectory, path);
        Assert.True(File.Exists(path), $"Missing stored file {path}");
        return path!;
    }

    [Fact]
    public async Task ImportIntoEmptyImageBlockFillsInPlacePreservingIdAndSelectionWithOneUndo()
    {
        var editor = CreateEditor(EmptyImage(), Paragraph("tail", "tail-id"));
        try
        {
            editor.State.SetSelection(new DocumentSelection(
                new DocumentPosition(new NodePath(1), 1),
                new DocumentPosition(new NodePath(1), 3)));
            var selection = editor.State.Selection;
            var image = Assert.IsType<ImageBlockViewModel>(editor.Blocks[0]);
            var service = new FileImportService(_store);

            var result = await service.ImportIntoBlockAsync(editor, new NodePath(0), [PngSource()]);

            var item = Assert.Single(result.Items);
            Assert.True(item.Succeeded);
            Assert.False(item.Canceled);
            Assert.Equal(new NodePath(0), item.BlockPath);
            Assert.NotNull(item.Attachment);
            Assert.Equal("preview.png", item.Attachment!.FileName);
            Assert.Equal(FileMediaKind.Image, item.Attachment.MediaKind);
            Assert.Equal(0, result.FailedCount);
            Assert.False(result.HasFailures);
            Assert.False(result.IsCanceled);

            Assert.True(image.HasFile);
            Assert.True(image.IsImage);
            Assert.Equal("image-id", editor.State.Document.Root.Children[0].Id);
            Assert.Equal("preview.png", image.FileName);
            Assert.Equal(new Uri(StoredPath(item.Attachment)).AbsoluteUri, image.Url);
            Assert.Equal(TestFixtures.BytesOf("preview.png").Length, image.FileSize);
            Assert.Equal("image/png", image.MimeType);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(selection, editor.State.Selection);
            Assert.False(image.IsUploading);
            Assert.False(image.HasUploadError);

            editor.UndoCommand.Execute(null);
            Assert.True(image.IsEmpty);
            Assert.True(image.ShowUploadCard);
            Assert.Equal("image-id", editor.State.Document.Root.Children[0].Id);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportIntoFileBlockReplacesAttachmentForAnyKindAndPreservesNode()
    {
        var editor = CreateEditor(EmptyFile(), Paragraph("tail"));
        try
        {
            var file = Assert.IsType<FileBlockViewModel>(editor.Blocks[0]);
            var service = new FileImportService(_store);

            var first = await service.ImportIntoBlockAsync(editor, new NodePath(0), [PdfSource()]);
            Assert.True(Assert.Single(first.Items).Succeeded);
            Assert.True(file.IsPdf);
            Assert.Equal("file-id", editor.State.Document.Root.Children[0].Id);
            Assert.Equal(1, editor.State.History.UndoCount);
            var firstUrl = file.Url;

            var second = await service.ImportIntoBlockAsync(editor, new NodePath(0), [TextSource("notes.txt", "updated")]);
            Assert.True(Assert.Single(second.Items).Succeeded);
            Assert.True(file.IsGenericFile);
            Assert.False(file.IsPdf);
            Assert.Equal("notes.txt", file.DisplayFileName);
            Assert.NotEqual(firstUrl, file.Url);
            Assert.Equal("file-id", editor.State.Document.Root.Children[0].Id);
            Assert.Equal(2, editor.State.History.UndoCount);
            Assert.Equal("updated", await File.ReadAllTextAsync(StoredPath(FileAttachmentAttributes.Read(editor.State.Document.Root.Children[0].Attributes)!)));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportIntoImageBlockRejectsNonImageAndSurfacesCardError()
    {
        var editor = CreateEditor(EmptyImage(), Paragraph("tail"));
        try
        {
            var image = Assert.IsType<ImageBlockViewModel>(editor.Blocks[0]);
            var service = new FileImportService(_store);

            var result = await service.ImportIntoBlockAsync(editor, new NodePath(0), [PdfSource()]);

            var item = Assert.Single(result.Items);
            Assert.False(item.Succeeded);
            Assert.Equal("Only images can be added here.", item.Error);
            Assert.Equal(1, result.FailedCount);
            Assert.True(image.IsEmpty);
            Assert.False(image.HasFile);
            Assert.True(image.HasUploadError);
            Assert.Equal("Only images can be added here.", image.UploadError);
            Assert.Equal("doc.pdf", image.UploadFileName);
            Assert.False(image.IsUploading);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(BlockTypes.Image, editor.State.Document.Root.Children[0].Type);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportIntoLoadedFileBlockWithMultipleFilesReplacesFirstAndInsertsExtraAfter()
    {
        var existing = FileAttachmentAttributes.CreatePatch(
            new StoredFileAttachment("file:///old", "old.txt", 3, "text/plain", FileMediaKind.Generic));
        var editor = CreateEditor(
            BlockTestSupport.NonTextBlock(BlockTypes.File, existing, id: "target-id"),
            Paragraph("tail", "tail-id"));
        try
        {
            var target = Assert.IsType<FileBlockViewModel>(editor.Blocks[0]);
            var service = new FileImportService(_store);

            var result = await service.ImportIntoBlockAsync(
                editor,
                new NodePath(0),
                [PngSource("photo.png"), PdfSource("doc.pdf")]);

            Assert.Equal(2, result.SucceededCount);
            Assert.False(result.HasFailures);
            Assert.True(target.IsImage);
            Assert.Equal("photo.png", target.FileName);
            Assert.Equal("target-id", editor.State.Document.Root.Children[0].Id);
            Assert.Equal(4, editor.State.Document.Root.Children.Count);
            Assert.Equal(BlockTypes.File, editor.State.Document.Root.Children[1].Type);
            var extra = Assert.IsType<FileBlockViewModel>(editor.Blocks[1]);
            Assert.True(extra.IsPdf);
            Assert.Equal("doc.pdf", extra.FileName);
            Assert.Equal(new NodePath(1), Assert.Single(result.Items, item => item.FileName == "doc.pdf").BlockPath);
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[2].Type);
            Assert.Equal("tail-id", editor.State.Document.Root.Children[3].Id);
            Assert.Equal(2, editor.State.History.UndoCount);
            Assert.Equal(new NodePath(2), editor.State.Selection!.Start.Path);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportIntoImageBlockWithMixedFilesImportsImagesAndRejectsOthers()
    {
        var editor = CreateEditor(EmptyImage(), Paragraph("tail"));
        try
        {
            var image = Assert.IsType<ImageBlockViewModel>(editor.Blocks[0]);
            var service = new FileImportService(_store);

            var result = await service.ImportIntoBlockAsync(
                editor,
                new NodePath(0),
                [TextSource(), PngSource("a.png"), PdfSource("b.pdf"), PngSource("c.png")]);

            Assert.Equal(4, result.Items.Count);
            Assert.Equal("notes.txt", result.Items[0].FileName);
            Assert.Equal("Only images can be added here.", result.Items[0].Error);
            Assert.True(result.Items[1].Succeeded);
            Assert.False(result.Items[2].Succeeded);
            Assert.Equal("Only images can be added here.", result.Items[2].Error);
            Assert.True(result.Items[3].Succeeded);
            Assert.True(image.IsImage);
            Assert.Equal("a.png", image.FileName);
            Assert.True(image.HasUploadError);
            Assert.Equal("Only images can be added here.", image.UploadError);
            Assert.Equal(4, editor.State.Document.Root.Children.Count);
            Assert.IsType<ImageBlockViewModel>(editor.Blocks[1]);
            Assert.Equal("c.png", editor.Blocks[1].FileAttachmentName());
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[2].Type);
            Assert.Equal("tail", editor.State.Document.Root.Children[3].Delta!.PlainText);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportAtReplacesEmptyParagraphInsertsSequentialFilesAndUndoesPerFile()
    {
        var editor = CreateEditor(
            new Node(BlockTypes.Paragraph, delta: Unieditor.Core.Text.TextDelta.Empty, id: "empty"),
            Paragraph("tail", "tail-id"));
        try
        {
            var service = new FileImportService(_store);

            var result = await service.ImportAtAsync(
                editor,
                new NodePath(0),
                before: false,
                [PngSource("photo.png"), TextSource("notes.txt", "file body")]);

            Assert.Equal(2, result.SucceededCount);
            Assert.Equal(new NodePath(0), result.Items[0].BlockPath);
            Assert.Equal(new NodePath(1), result.Items[1].BlockPath);
            var blocks = editor.State.Document.Root.Children;
            Assert.Equal(4, blocks.Count);
            Assert.Equal(BlockTypes.Image, blocks[0].Type);
            Assert.Equal("empty", blocks[0].Id);
            Assert.True(Assert.IsType<ImageBlockViewModel>(editor.Blocks[0]).IsImage);
            Assert.Equal(BlockTypes.File, blocks[1].Type);
            Assert.True(Assert.IsType<FileBlockViewModel>(editor.Blocks[1]).IsGenericFile);
            Assert.Equal(BlockTypes.Paragraph, blocks[2].Type);
            Assert.Equal("tail-id", blocks[3].Id);
            Assert.Equal(new NodePath(2), editor.State.Selection!.Start.Path);
            Assert.Equal(2, editor.State.History.UndoCount);
            Assert.Equal("file body", await File.ReadAllTextAsync(StoredPath(result.Items[1].Attachment!)));

            editor.UndoCommand.Execute(null);
            Assert.Equal(3, editor.State.Document.Root.Children.Count);
            Assert.Equal(BlockTypes.Image, editor.State.Document.Root.Children[0].Type);
            Assert.Equal("tail-id", editor.State.Document.Root.Children[2].Id);

            editor.UndoCommand.Execute(null);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[0].Type);
            Assert.Equal("empty", editor.State.Document.Root.Children[0].Id);
            Assert.Equal(string.Empty, editor.State.Document.Root.Children[0].Delta!.PlainText);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportAtBeforeAnchorInsertsBeforeAndKeepsExistingParagraphs()
    {
        var editor = CreateEditor(Paragraph("head", "head-id"), Paragraph("tail", "tail-id"));
        try
        {
            var service = new FileImportService(_store);

            var result = await service.ImportAtAsync(editor, new NodePath(1), before: true, [PdfSource()]);

            Assert.True(Assert.Single(result.Items).Succeeded);
            var blocks = editor.State.Document.Root.Children;
            Assert.Equal(4, blocks.Count);
            Assert.Equal("head-id", blocks[0].Id);
            Assert.Equal(BlockTypes.File, blocks[1].Type);
            Assert.Equal(BlockTypes.Paragraph, blocks[2].Type);
            Assert.Equal("tail-id", blocks[3].Id);
            Assert.Equal(BlockTypes.File, editor.State.Document.Root.Children[1].Type);
            Assert.Equal("doc.pdf", Assert.IsType<FileBlockViewModel>(editor.Blocks[1]).FileName);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportAtUsesSelectionAnchorWhenNoAnchorPathIsSupplied()
    {
        var editor = CreateEditor(Paragraph("head", "head-id"));
        try
        {
            editor.State.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)));
            var service = new FileImportService(_store);

            var result = await service.ImportAtAsync(editor, null, before: false, [PngSource()]);

            Assert.True(Assert.Single(result.Items).Succeeded);
            Assert.Equal(new NodePath(1), result.Items[0].BlockPath);
            Assert.Equal(BlockTypes.Image, editor.State.Document.Root.Children[1].Type);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportAtReportsFailuresWithoutInsertingAndContinuesWithRemainingFiles()
    {
        var editor = CreateEditor(Paragraph("seed", "seed-id"));
        try
        {
            var service = new FileImportService(_store);
            var failing = new FileImportSource(
                "broken.png",
                100,
                "image/png",
                null,
                _ => throw new FileNotFoundException("missing"));
            var good = PngSource("good.png");

            var result = await service.ImportAtAsync(editor, new NodePath(0), before: false, [failing, good]);

            Assert.Equal(2, result.Items.Count);
            Assert.False(result.Items[0].Succeeded);
            Assert.Equal("The file could not be found.", result.Items[0].Error);
            Assert.Equal("broken.png", result.Items[0].FileName);
            Assert.True(result.Items[1].Succeeded);
            Assert.Equal(1, result.SucceededCount);
            Assert.Equal(1, result.FailedCount);
            Assert.Equal(BlockTypes.Image, editor.State.Document.Root.Children[1].Type);
            Assert.Equal("good.png", Assert.IsType<ImageBlockViewModel>(editor.Blocks[1]).FileName);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportRejectsReadOnlyEditorAndMissingTargetWithoutHistory()
    {
        var editor = CreateEditor(EmptyImage(), Paragraph("tail"));
        try
        {
            var service = new FileImportService(_store);
            editor.IsEditable = false;

            var intoResult = await service.ImportIntoBlockAsync(editor, new NodePath(0), [PngSource()]);
            Assert.Equal("The editor is read-only.", Assert.Single(intoResult.Items).Error);
            Assert.False(intoResult.Items[0].Succeeded);

            var atResult = await service.ImportAtAsync(editor, new NodePath(1), before: false, [PngSource()]);
            Assert.Equal("The editor is read-only.", Assert.Single(atResult.Items).Error);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);

            editor.IsEditable = true;
            var missingTarget = await service.ImportIntoBlockAsync(editor, new NodePath(9), [PngSource()]);
            Assert.Equal("The block is no longer available.", Assert.Single(missingTarget.Items).Error);
            var badAnchor = await service.ImportAtAsync(editor, new NodePath(9), before: false, [PngSource()]);
            Assert.Equal("There is no place to insert the file.", Assert.Single(badAnchor.Items).Error);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportIntoBlockCancellationClearsUploadStateAndMarksRemainingCanceled()
    {
        var editor = CreateEditor(EmptyFile(), Paragraph("tail"));
        try
        {
            var file = Assert.IsType<FileBlockViewModel>(editor.Blocks[0]);
            var gate = new TaskCompletionSource<Stream>(TaskCreationOptions.RunContinuationsAsynchronously);
            var source = new FileImportSource("slow.txt", 10, "text/plain", null, _ => gate.Task);
            var service = new FileImportService(_store);
            using var cts = new CancellationTokenSource();

            var importTask = service.ImportIntoBlockAsync(
                editor,
                new NodePath(0),
                [source, TextSource("second.txt")],
                cancellationToken: cts.Token);

            Assert.True(file.IsUploading);
            Assert.Equal("slow.txt", file.UploadFileName);
            Assert.True(file.ShowUploadCard);

            cts.Cancel();
            gate.SetResult(new MemoryStream(TestFixtures.BytesOf("notes.txt")));
            var result = await importTask;

            Assert.True(result.IsCanceled);
            Assert.Equal(2, result.Items.Count);
            Assert.All(result.Items, item =>
            {
                Assert.True(item.Canceled);
                Assert.False(item.Succeeded);
            });
            Assert.False(file.IsUploading);
            Assert.False(file.HasFile);
            Assert.False(file.HasUploadError);
            Assert.True(file.ShowUploadCard);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportIntoBlockKeepsPreviousAttachmentWhenReplacementUploadFails()
    {
        var existing = FileAttachmentAttributes.CreatePatch(
            new StoredFileAttachment("file:///old", "old.txt", 3, "text/plain", FileMediaKind.Generic));
        var editor = CreateEditor(
            BlockTestSupport.NonTextBlock(BlockTypes.File, existing, id: "target-id"),
            Paragraph("tail"));
        try
        {
            var target = Assert.IsType<FileBlockViewModel>(editor.Blocks[0]);
            var service = new FileImportService(_store);
            var failing = new FileImportSource(
                "broken.txt",
                10,
                "text/plain",
                null,
                _ => throw new IOException("disk unplugged"));

            var result = await service.ImportIntoBlockAsync(editor, new NodePath(0), [failing]);

            var item = Assert.Single(result.Items);
            Assert.False(item.Succeeded);
            Assert.Equal("The file could not be read.", item.Error);
            Assert.True(target.HasFile);
            Assert.Equal("old.txt", target.FileName);
            Assert.Equal("file:///old", target.Url);
            Assert.True(target.HasUploadError);
            Assert.Equal("The file could not be read.", target.UploadError);
            Assert.False(target.IsUploading);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportIntoBlockObservablyUploadsAndReportsProgressToTargetAndCaller()
    {
        var editor = CreateEditor(EmptyFile(), Paragraph("tail"));
        try
        {
            var file = Assert.IsType<FileBlockViewModel>(editor.Blocks[0]);
            var bytes = new byte[150_000];
            Random.Shared.NextBytes(bytes);
            var gate = new TaskCompletionSource<Stream>(TaskCreationOptions.RunContinuationsAsynchronously);
            var source = new FileImportSource("data.bin", bytes.Length, null, null, _ => gate.Task);
            var service = new FileImportService(_store);
            var reports = new List<double>();

            var importTask = service.ImportIntoBlockAsync(
                editor,
                new NodePath(0),
                [source],
                new InlineProgress(reports.Add));

            Assert.True(file.IsUploading);
            Assert.Equal("data.bin", file.UploadFileName);
            Assert.Equal("146.5 KB", file.FormattedUploadFileSize);
            Assert.True(file.ShowUploadCard);
            Assert.False(file.ShowLoadedContent);

            gate.SetResult(new MemoryStream(bytes));
            var result = await importTask;

            Assert.True(Assert.Single(result.Items).Succeeded);
            Assert.False(file.IsUploading);
            Assert.False(file.HasUploadError);
            Assert.True(file.HasFile);
            Assert.Equal(bytes.Length, file.FileSize);
            Assert.NotEmpty(reports);
            Assert.Equal(0d, reports[0]);
            Assert.Equal(1d, reports[^1]);
            Assert.Contains(reports, value => value is > 0d and < 1d);
            Assert.Equal(1, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportSanitizesUntrustedNamesAndStoresSanitizedMetadata()
    {
        var editor = CreateEditor(EmptyFile(), Paragraph("tail"));
        try
        {
            var file = Assert.IsType<FileBlockViewModel>(editor.Blocks[0]);
            var service = new FileImportService(_store);

            var result = await service.ImportIntoBlockAsync(
                editor,
                new NodePath(0),
                [TextSource("../../evil?.txt", "safe content")]);

            var item = Assert.Single(result.Items);
            Assert.True(item.Succeeded);
            Assert.Equal("evil_.txt", item.Attachment!.FileName);
            Assert.Equal("evil_.txt", file.FileName);
            Assert.EndsWith("-evil_.txt", StoredPath(item.Attachment));
            Assert.Equal("text/plain", file.MimeType);
            Assert.True(file.IsGenericFile);
            var attrs = editor.State.Document.Root.Children[0].Attributes;
            Assert.Equal("evil_.txt", attrs.GetString(AttributeKeys.FileName));
            Assert.Equal("generic", attrs.GetString(AttributeKeys.MediaKind));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public async Task ImportIntoBlockWithEmptySourceListReturnsEmptyResult()
    {
        var editor = CreateEditor(EmptyImage(), Paragraph("tail"));
        try
        {
            var service = new FileImportService(_store);
            var into = await service.ImportIntoBlockAsync(editor, new NodePath(0), []);
            var at = await service.ImportAtAsync(editor, new NodePath(1), before: false, []);

            Assert.Same(FileImportResult.Empty, into);
            Assert.Same(FileImportResult.Empty, at);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    private sealed class InlineProgress : IProgress<double>
    {
        private readonly Action<double> _report;

        public InlineProgress(Action<double> report)
        {
            _report = report;
        }

        public void Report(double value) => _report(value);
    }
}

internal static class FileBlockTestExtensions
{
    public static string FileAttachmentName(this BlockViewModel block)
    {
        return block is Unieditor.ViewModels.Blocks.FileAttachmentBlockViewModel attachment
            ? attachment.FileName
            : string.Empty;
    }
}
