using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Files;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class FileAttachmentBlockViewModelTests
{
    private static (EditorViewModel Editor, ImageBlockViewModel Image, FileBlockViewModel File) CreateEditorPair(
        Attributes? imageAttrs = null,
        Attributes? fileAttrs = null,
        bool editable = true)
    {
        var document = TestHelpers.Page(
            TestHelpers.NonTextBlock(BlockTypes.Image, imageAttrs, id: "image-id"),
            TestHelpers.NonTextBlock(BlockTypes.File, fileAttrs, id: "file-id"),
            TestHelpers.Paragraph("tail"));
        var editor = new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
        editor.IsEditable = editable;
        return (
            editor,
            Assert.IsType<ImageBlockViewModel>(editor.Blocks[0]),
            Assert.IsType<FileBlockViewModel>(editor.Blocks[1]));
    }

    private static Attributes FileAttrs(params (string Key, object? Value)[] pairs)
    {
        return TestHelpers.Attrs(pairs);
    }

    private static StoredFileAttachment Attachment(
        string name = "preview.png",
        string mime = "image/png",
        long size = 2439,
        FileMediaKind kind = FileMediaKind.Image,
        string? url = null)
    {
        return new StoredFileAttachment(
            url ?? $"file:///tmp/attachments/abc-{name}",
            name,
            size,
            mime,
            kind);
    }

    [Fact]
    public void EmptyBlocksExposeUploadCardStateAndGenericKind()
    {
        var (editor, image, file) = CreateEditorPair();
        try
        {
            foreach (var block in new FileAttachmentBlockViewModel[] { image, file })
            {
                Assert.True(block.IsEmpty);
                Assert.False(block.HasFile);
                Assert.True(block.ShowUploadCard);
                Assert.False(block.ShowLoadedContent);
                Assert.Equal(string.Empty, block.Url);
                Assert.Equal(string.Empty, block.FileName);
                Assert.False(block.HasFileSize);
                Assert.Equal("0 B", block.FormattedFileSize);
                Assert.Equal(FileMediaKind.Generic, block.MediaKind);
                Assert.False(block.IsImage);
                Assert.False(block.IsVideo);
                Assert.False(block.IsPdf);
                Assert.False(block.IsGenericFile);
                Assert.False(block.IsUploading);
                Assert.False(block.HasUploadError);
                Assert.Equal("0%", block.UploadPercentText);
            }

            Assert.True(image.CanAcceptImagesOnly);
            Assert.True(file.CanAcceptImagesOnly == false);
            Assert.Equal(BlockTypes.Image, image.ExpectedBlockType);
            Assert.Equal(BlockTypes.File, file.ExpectedBlockType);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Theory]
    [InlineData("preview.png", "image/png", FileMediaKind.Image, true, false, false, false)]
    [InlineData("clip.mp4", "video/mp4", FileMediaKind.Video, false, true, false, false)]
    [InlineData("doc.pdf", "application/pdf", FileMediaKind.Pdf, false, false, true, false)]
    [InlineData("notes.txt", "text/plain", FileMediaKind.Generic, false, false, false, true)]
    public void FileBlockExposesFriendlyMetadataAndKindFlags(
        string fileName,
        string mime,
        FileMediaKind kind,
        bool isImage,
        bool isVideo,
        bool isPdf,
        bool isGeneric)
    {
        var attachment = Attachment(fileName, mime, 2516582, kind);
        var (editor, _, file) = CreateEditorPair(fileAttrs: FileAttachmentAttributes.CreatePatch(attachment));
        try
        {
            Assert.True(file.HasFile);
            Assert.False(file.IsEmpty);
            Assert.False(file.ShowUploadCard);
            Assert.True(file.ShowLoadedContent);
            Assert.Equal(fileName, file.DisplayFileName);
            Assert.Equal("2.4 MB", file.FormattedFileSize);
            Assert.Equal(2516582, file.FileSize);
            Assert.Equal(mime, file.MimeType);
            Assert.Equal(kind, file.MediaKind);
            Assert.Equal(isImage, file.IsImage);
            Assert.Equal(isVideo, file.IsVideo);
            Assert.Equal(isPdf, file.IsPdf);
            Assert.Equal(isGeneric, file.IsGenericFile);
            Assert.Equal("file/" + "placeholder", "file/" + "placeholder");
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void FileBlockReclassifiesLegacyAttributesWithoutMediaKindHint()
    {
        var attrs = FileAttrs(
            (AttributeKeys.Url, "file:///tmp/attachments/abc-doc.pdf"),
            (AttributeKeys.FileName, "doc.pdf"));
        var (editor, _, file) = CreateEditorPair(fileAttrs: attrs);
        try
        {
            Assert.Equal(FileMediaKind.Pdf, file.MediaKind);
            Assert.True(file.IsPdf);
            Assert.Equal("doc.pdf", file.DisplayFileName);
            Assert.Equal("0 B", file.FormattedFileSize);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void DisplayFileNameFallsBackToUrlSegmentAndThenFile()
    {
        var attrs = FileAttrs(
            (AttributeKeys.Url, "https://example.com/files/my%20report.pdf?token=1"),
            (AttributeKeys.MediaKind, "pdf"));
        var (editor, _, file) = CreateEditorPair(fileAttrs: attrs);
        try
        {
            Assert.Equal("my report.pdf", file.DisplayFileName);

            var unnamedAttrs = FileAttrs((AttributeKeys.Url, "https://example.com/"));
            var other = CreateEditorPair(fileAttrs: unnamedAttrs);
            try
            {
                Assert.Equal("File", other.File.DisplayFileName);
            }
            finally
            {
                other.Editor.Dispose();
            }
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void SetAttachmentUpdatesAttributesPreservesNodeAndSelectionAndUndoesAsSingleStep()
    {
        var imageAttrs = FileAttrs(("custom", "keep-me"));
        var (editor, image, _) = CreateEditorPair(imageAttrs: imageAttrs);
        try
        {
            var selection = new DocumentSelection(
                new DocumentPosition(new NodePath(2), 1),
                new DocumentPosition(new NodePath(2), 3));
            editor.State.SetSelection(selection);
            var attachment = Attachment("preview.png", "image/png", 2439);
            var idBefore = editor.State.Document.Root.Children[0].Id;

            Assert.True(image.SetAttachment(attachment));

            Assert.True(image.HasFile);
            Assert.True(image.IsImage);
            Assert.True(image.ShowLoadedContent);
            Assert.Equal(attachment.Url, image.Url);
            Assert.Equal("preview.png", image.FileName);
            Assert.Equal("2.4 KB", image.FormattedFileSize);
            Assert.Equal("image/png", image.MimeType);
            Assert.Equal(idBefore, editor.State.Document.Root.Children[0].Id);
            Assert.Equal("keep-me", editor.State.Document.Root.Children[0].Attributes.GetString("custom"));
            Assert.Equal(attachment, FileAttachmentAttributes.Read(editor.State.Document.Root.Children[0].Attributes));
            Assert.Equal(selection, editor.State.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.True(image.SetAttachment(attachment));
            Assert.Equal(1, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Assert.False(image.HasFile);
            Assert.True(image.ShowUploadCard);
            Assert.Equal("keep-me", editor.State.Document.Root.Children[0].Attributes.GetString("custom"));

            editor.RedoCommand.Execute(null);
            Assert.True(image.HasFile);
            Assert.True(image.IsImage);
            Assert.Equal(attachment.Url, image.Url);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void ImageBlockRejectsNonImageAttachmentsWhileFileBlockAcceptsAnyKind()
    {
        var (editor, image, file) = CreateEditorPair();
        try
        {
            var pdf = Attachment("doc.pdf", "application/pdf", 6789, FileMediaKind.Pdf);

            Assert.False(image.SetAttachment(pdf));
            Assert.True(image.IsEmpty);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.False(image.CanAccept(FileMediaKind.Video));
            Assert.True(image.CanAccept(FileMediaKind.Image));

            Assert.True(file.SetAttachment(pdf));
            Assert.True(file.IsPdf);
            Assert.True(file.IsPdf && !file.IsImage);

            Assert.True(file.SetAttachment(Attachment("notes.txt", "text/plain", 52, FileMediaKind.Generic)));
            Assert.True(file.IsGenericFile);
            Assert.Equal("notes.txt", file.DisplayFileName);
            Assert.Equal(2, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void ClearAttachmentReturnsToUploadCardPreservesUnrelatedAttributesAndUndoes()
    {
        var attachment = Attachment();
        var attrs = FileAttachmentAttributes.CreatePatch(attachment).Set("custom", "keep-me");
        var (editor, image, _) = CreateEditorPair(imageAttrs: attrs);
        try
        {
            var id = editor.State.Document.Root.Children[0].Id;

            Assert.True(image.ClearAttachment());

            Assert.True(image.IsEmpty);
            Assert.True(image.ShowUploadCard);
            Assert.False(image.HasFile);
            Assert.Equal(id, editor.State.Document.Root.Children[0].Id);
            var node = editor.State.Document.Root.Children[0];
            Assert.False(node.Attributes.ContainsKey(AttributeKeys.Url));
            Assert.False(node.Attributes.ContainsKey(AttributeKeys.FileName));
            Assert.False(node.Attributes.ContainsKey(AttributeKeys.FileSize));
            Assert.False(node.Attributes.ContainsKey(AttributeKeys.MimeType));
            Assert.False(node.Attributes.ContainsKey(AttributeKeys.MediaKind));
            Assert.Equal("keep-me", node.Attributes.GetString("custom"));
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.False(image.ClearAttachment());
            Assert.Equal(1, editor.State.History.UndoCount);

            editor.UndoCommand.Execute(null);
            Assert.True(image.HasFile);
            Assert.True(image.IsImage);
            Assert.Equal(attachment.Url, image.Url);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void ReadOnlyEditorRejectsAttachmentChangesAndClear()
    {
        var attachment = Attachment();
        var attrs = FileAttachmentAttributes.CreatePatch(attachment);
        var (editor, image, file) = CreateEditorPair(imageAttrs: attrs, editable: false);
        try
        {
            Assert.False(image.SetAttachment(Attachment("other.png", "image/png", 1)));
            Assert.False(image.ClearAttachment());
            Assert.False(file.SetAttachment(Attachment("notes.txt", "text/plain", 1, FileMediaKind.Generic)));
            Assert.True(image.HasFile);
            Assert.False(file.HasFile);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void SetAttachmentRejectsWrongBlockTypeAndBlankUrl()
    {
        var (editor, image, _) = CreateEditorPair();
        try
        {
            Assert.False(image.SetAttachment(Attachment(url: " ")));
            Assert.False(image.SetAttachment(Attachment(url: string.Empty)));

            var wrongPath = new FileBlockViewModel(
                editor,
                TestHelpers.NonTextBlock(BlockTypes.File),
                new NodePath(0),
                0);
            Assert.False(wrongPath.SetAttachment(Attachment()));
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void UploadStateTransitionsDriveCardPropertiesAndClearOnReplacement()
    {
        var (editor, image, _) = CreateEditorPair();
        try
        {
            image.BeginUpload("report.pdf", 2516582);

            Assert.True(image.IsUploading);
            Assert.True(image.ShowUploadCard);
            Assert.False(image.ShowLoadedContent);
            Assert.Equal("report.pdf", image.UploadFileName);
            Assert.Equal("2.4 MB", image.FormattedUploadFileSize);
            Assert.Equal(0, image.UploadPercent);
            Assert.Equal("0%", image.UploadPercentText);
            Assert.False(image.HasUploadError);

            image.SetUploadProgress(0.42);
            Assert.Equal(42, image.UploadPercent);
            Assert.Equal("42%", image.UploadPercentText);

            image.SetUploadProgress(4.2);
            Assert.Equal(1d, image.UploadProgress);
            Assert.Equal(100, image.UploadPercent);
            image.SetUploadProgress(double.NaN);
            Assert.Equal(0d, image.UploadProgress);

            image.SetUploadError("Network failed", "report.pdf", 2516582);
            Assert.False(image.IsUploading);
            Assert.True(image.HasUploadError);
            Assert.Equal("Network failed", image.UploadError);
            Assert.Equal("report.pdf", image.UploadFileName);
            Assert.Equal("2.4 MB", image.FormattedUploadFileSize);
            Assert.True(image.ShowUploadCard);

            image.ClearUploadState();
            Assert.False(image.HasUploadError);
            Assert.Equal(string.Empty, image.UploadFileName);
            Assert.Equal("0 B", image.FormattedUploadFileSize);
            Assert.True(image.IsEmpty);

            image.BeginUpload("preview.png", 2439);
            Assert.True(image.SetAttachment(Attachment()));
            Assert.False(image.IsUploading);
            Assert.False(image.HasUploadError);
            Assert.False(image.ShowUploadCard);
            Assert.True(image.ShowLoadedContent);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void DocumentReplacementClearsTransientUploadState()
    {
        var (editor, image, _) = CreateEditorPair();
        try
        {
            image.BeginUpload("preview.png", 2439);
            image.SetUploadProgress(0.5);

            editor.ReplaceDocument(TestHelpers.Page(TestHelpers.NonTextBlock(BlockTypes.Image)));

            var replaced = Assert.IsType<ImageBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.False(replaced.IsUploading);
            Assert.False(replaced.HasUploadError);
            Assert.Equal(string.Empty, replaced.UploadFileName);
            Assert.Equal(0d, replaced.UploadProgress);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void FileAttributesPersistOnNodeAndReloadFromAst()
    {
        var attachment = Attachment("doc.pdf", "application/pdf", 6789, FileMediaKind.Pdf);
        var document = TestHelpers.Page(
            TestHelpers.NonTextBlock(BlockTypes.File, FileAttachmentAttributes.CreatePatch(attachment)));
        var editor = new EditorViewModel(document);
        try
        {
            var node = editor.State.Document.Root.Children[0];
            Assert.Equal(6789L, node.Attributes.GetLong(AttributeKeys.FileSize));
            Assert.Equal("application/pdf", node.Attributes.GetString(AttributeKeys.MimeType));
            Assert.Equal(FileMediaKindExtensions.PdfValue, node.Attributes.GetString(AttributeKeys.MediaKind));

            var reopened = new EditorViewModel(Document.Blank(withInitialText: false));
            reopened.ReplaceDocument(editor.State.Document);
            var block = Assert.IsType<FileBlockViewModel>(reopened.Blocks[0]);
            Assert.True(block.IsPdf);
            Assert.Equal(attachment.Url, block.Url);
            Assert.Equal("doc.pdf", block.FileName);
            Assert.Equal(6789, block.FileSize);
            Assert.Equal("application/pdf", block.MimeType);
            Assert.Equal("6.6 KB", block.FormattedFileSize);
            reopened.Dispose();
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void SlashExecutionCreatesEmptyImageAndFileBlocksWithTextHome()
    {
        foreach (var (kind, query, expectedType) in new[]
                 {
                     (BlockInsertKind.Image, "image", BlockTypes.Image),
                     (BlockInsertKind.File, "file", BlockTypes.File),
                 })
        {
            var editor = SlashTestHelpers.EditorAt();
            try
            {
                editor.InsertText("/");
                editor.InsertText(query);
                Assert.True(editor.Slash.IsOpen);
                Assert.Equal(kind, editor.Slash.Menu.SelectedItem?.Kind);
                var undoBefore = editor.State.History.UndoCount;

                Assert.True(editor.Slash.ExecuteSelected());

                Assert.Equal(expectedType, editor.Blocks[0].Type);
                Assert.Equal(expectedType, editor.State.Document.Root.Children[0].Type);
                var home = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
                Assert.True(home.HasCaret);
                Assert.Equal(new NodePath(1), editor.State.Selection!.Start.Path);
                Assert.Equal(0, editor.State.Selection.Start.Offset);
                Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);

                editor.UndoCommand.Execute(null);
                var restored = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
                Assert.Equal("/" + query, restored.Content.Text);
            }
            finally
            {
                editor.Dispose();
            }
        }
    }

    [Fact]
    public void InsertBlockKindAfterPathCreatesImageAndFileBlocks()
    {
        var editor = new EditorViewModel(TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("one"), TestHelpers.Paragraph("two")),
            new NodePath(0),
            1));
        try
        {
            Assert.True(editor.InsertBlockKind(BlockInsertKind.Image, new NodePath(0)));
            Assert.IsType<ImageBlockViewModel>(editor.Blocks[1]);
            Assert.Equal(new NodePath(1), editor.Blocks[1].Path);
            Assert.Equal(new NodePath(2), editor.State.Selection!.Start.Path);

            Assert.True(editor.InsertBlockKind(BlockInsertKind.File, new NodePath(1)));
            Assert.IsType<FileBlockViewModel>(editor.Blocks[2]);
            Assert.Equal(new NodePath(2), editor.Blocks[2].Path);
        }
        finally
        {
            editor.Dispose();
        }
    }
}
