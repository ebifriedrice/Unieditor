#pragma warning disable xUnit1051
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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

public sealed class UneditorViewFileDropTests
{
    private static Node Paragraph(string text, string? id = null) =>
        BlockTestSupport.TextBlock(BlockTypes.Paragraph, text, id: id);

    private static (Window Window, UnieditorView View, EditorViewModel Editor) Show(
        Document document,
        double width = 760,
        double height = 700,
        FakeLongPressScheduler? longPress = null)
    {
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        var view = new UnieditorView { Editor = editor };
        if (longPress is not null)
        {
            view.Surface.SetLongPressScheduler(longPress);
        }

        var window = TestThemeSupport.ShowView(view, width, height);
        FileViewTestSupport.Pump(window);
        return (window, view, editor);
    }

    private static FileImportResult Await(Window window, Task<FileImportResult> task)
    {
        Assert.True(FileViewTestSupport.WaitUntil(window, () => task.IsCompleted, 10000));
        return task.GetAwaiter().GetResult();
    }

    private static Point BlockPoint(UnieditorView view, BlockViewModel block, double yFraction = 0.5)
    {
        var rect = BlockOverlayTestSupport.BlockRectInView(view, block);
        return new Point(rect.Left + Math.Min(120d, rect.Width / 2d), rect.Top + rect.Height * yFraction);
    }

    [AvaloniaFact]
    public void DragOverShowsPageOverlayOverParagraphsAndCardHighlightOverMediaAndClears()
    {
        var document = BlockTestSupport.Page(
            Paragraph("head", "head-id"),
            BlockTestSupport.NonTextBlock(BlockTypes.Image, id: "image-id"),
            Paragraph("tail", "tail-id"));
        var (window, view, editor) = Show(document);
        try
        {
            Assert.True(DragDrop.GetAllowDrop(view));

            var paragraphPoint = BlockPoint(view, editor.Blocks[0]);
            view.UpdateFileDragVisuals(1, paragraphPoint);
            Assert.True(view.IsFileDragActive);
            Assert.True(view.IsFileDropOverlayVisible);
            Assert.Equal("Drop files to upload", view.FileDropOverlayText);
            Assert.Null(view.FileDragTargetBlock);
            Assert.DoesNotContain("drag-over", view.Surface.FindBlockView(editor.Blocks[1])!.Classes);

            var imagePoint = BlockPoint(view, editor.Blocks[1]);
            view.UpdateFileDragVisuals(2, imagePoint);
            Assert.True(view.IsFileDragActive);
            Assert.False(view.IsFileDropOverlayVisible);
            Assert.Same(editor.Blocks[1], view.FileDragTargetBlock);
            var imageView = Assert.IsType<ImageBlockView>(view.Surface.FindBlockView(editor.Blocks[1]));
            Assert.Contains("drag-over", imageView.Classes);
            Assert.True(imageView.UploadCard.IsDragOver);
            Assert.True(DragDrop.GetAllowDrop(imageView.UploadCard));

            view.UpdateFileDragVisuals(1, paragraphPoint);
            Assert.True(view.IsFileDropOverlayVisible);
            Assert.DoesNotContain("drag-over", imageView.Classes);
            Assert.False(imageView.UploadCard.IsDragOver);

            view.ClearFileDragState();
            Assert.False(view.IsFileDragActive);
            Assert.False(view.IsFileDropOverlayVisible);
            Assert.Null(view.FileDragTargetBlock);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DropOnEmptyParagraphReplacesItAndInsertsMultipleFilesSequentially()
    {
        var blank = new Node(BlockTypes.Paragraph, delta: Unieditor.Core.Text.TextDelta.Empty, id: "blank");
        var document = BlockTestSupport.Page(
            Paragraph("head", "head-id"),
            blank,
            Paragraph("tail", "tail-id"));
        var (window, view, editor) = Show(document);
        try
        {
            var point = BlockPoint(view, editor.Blocks[1]);
            var result = Await(window, view.HandleFileDropAsync(
                [
                    FileViewTestSupport.FixtureSource("preview.png"),
                    FileImportSource.FromBytes("notes.txt", "hello"u8.ToArray(), "text/plain"),
                ],
                point));

            Assert.Equal(2, result.SucceededCount);
            Assert.False(result.HasFailures);
            Assert.Equal(new NodePath(1), result.Items[0].BlockPath);
            Assert.Equal(new NodePath(2), result.Items[1].BlockPath);
            var blocks = editor.State.Document.Root.Children;
            Assert.Equal(5, blocks.Count);
            Assert.Equal("head-id", blocks[0].Id);
            Assert.Equal(BlockTypes.Image, blocks[1].Type);
            Assert.Equal("blank", blocks[1].Id);
            Assert.Equal(BlockTypes.File, blocks[2].Type);
            Assert.Equal(BlockTypes.Paragraph, blocks[3].Type);
            Assert.Equal("tail-id", blocks[4].Id);
            Assert.True(Assert.IsType<ImageBlockViewModel>(editor.Blocks[1]).IsImage);
            Assert.True(Assert.IsType<FileBlockViewModel>(editor.Blocks[2]).IsGenericFile);
            Assert.Equal(new NodePath(3), editor.State.Selection!.Start.Path);
            Assert.Equal(2, editor.State.History.UndoCount);
            var attachment = Assert.IsType<FileBlockViewModel>(editor.Blocks[2]).Url;
            var stored = FileAttachmentRuntime.Store.TryResolveLocalPath(attachment);
            Assert.NotNull(stored);
            Assert.Equal("hello", File.ReadAllText(stored!));

            editor.UndoCommand.Execute(null);
            Assert.Equal(4, editor.State.Document.Root.Children.Count);
            Assert.Equal(BlockTypes.Image, editor.State.Document.Root.Children[1].Type);
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[2].Type);
            editor.UndoCommand.Execute(null);
            Assert.Equal(3, editor.State.Document.Root.Children.Count);
            Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[1].Type);
            Assert.Equal("blank", editor.State.Document.Root.Children[1].Id);
            Assert.Equal(string.Empty, editor.State.Document.Root.Children[1].Delta!.PlainText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DropOnImageCardFillsInPlaceAndRejectsNonImagesWithCardError()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.NonTextBlock(BlockTypes.Image, id: "image-id"),
            Paragraph("tail", "tail-id"));
        var (window, view, editor) = Show(document);
        try
        {
            var image = Assert.IsType<ImageBlockViewModel>(editor.Blocks[0]);
            var point = BlockPoint(view, image);

            var rejected = Await(window, view.HandleFileDropAsync(
                [FileViewTestSupport.FixtureSource("doc.pdf")],
                point));
            Assert.Equal("Only images can be added here.", Assert.Single(rejected.Items).Error);
            Assert.True(image.IsEmpty);
            Assert.True(image.HasUploadError);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            Assert.Equal(0, editor.State.History.UndoCount);

            editor.State.SetSelection(new DocumentSelection(
                new DocumentPosition(new NodePath(1), 1),
                new DocumentPosition(new NodePath(1), 3)));
            var selection = editor.State.Selection;
            var filled = Await(window, view.HandleFileDropAsync(
                [FileViewTestSupport.FixtureSource("preview.png")],
                point));
            Assert.True(Assert.Single(filled.Items).Succeeded);
            Assert.True(image.IsImage);
            Assert.Equal("preview.png", image.FileName);
            Assert.False(image.HasUploadError);
            Assert.Equal("image-id", editor.State.Document.Root.Children[0].Id);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(selection, editor.State.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DropOnLoadedFileCardReplacesItAndInsertsExtraFilesAfter()
    {
        var existing = FileAttachmentAttributes.CreatePatch(
            new StoredFileAttachment("file:///old", "old.txt", 3, "text/plain", FileMediaKind.Generic));
        var document = BlockTestSupport.Page(
            BlockTestSupport.NonTextBlock(BlockTypes.File, existing, id: "file-id"),
            Paragraph("tail", "tail-id"));
        var (window, view, editor) = Show(document);
        try
        {
            var target = Assert.IsType<FileBlockViewModel>(editor.Blocks[0]);
            var point = BlockPoint(view, target);

            var result = Await(window, view.HandleFileDropAsync(
                [
                    FileViewTestSupport.FixtureSource("preview.png"),
                    FileViewTestSupport.FixtureSource("doc.pdf"),
                ],
                point));

            Assert.Equal(2, result.SucceededCount);
            Assert.True(target.IsImage);
            Assert.Equal("preview.png", target.FileName);
            Assert.Equal("file-id", editor.State.Document.Root.Children[0].Id);
            var blocks = editor.State.Document.Root.Children;
            Assert.Equal(4, blocks.Count);
            Assert.Equal(BlockTypes.File, blocks[1].Type);
            var extra = Assert.IsType<FileBlockViewModel>(editor.Blocks[1]);
            Assert.True(extra.IsPdf);
            Assert.Equal("doc.pdf", extra.FileName);
            Assert.Equal(BlockTypes.Paragraph, blocks[2].Type);
            Assert.Equal("tail-id", blocks[3].Id);
            Assert.Equal(2, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DropOnParagraphInsertsBeforeOrAfterAccordingToPointerHalf()
    {
        var document = BlockTestSupport.Page(Paragraph("head", "head-id"), Paragraph("tail", "tail-id"));
        var (window, view, editor) = Show(document);
        try
        {
            var afterPoint = BlockPoint(view, editor.Blocks[0], 0.8);
            var after = Await(window, view.HandleFileDropAsync(
                [FileViewTestSupport.FixtureSource("notes.txt")],
                afterPoint));
            Assert.True(Assert.Single(after.Items).Succeeded);
            Assert.Equal(new NodePath(1), after.Items[0].BlockPath);
            var blocks = editor.State.Document.Root.Children;
            Assert.Equal(4, blocks.Count);
            Assert.Equal(BlockTypes.File, blocks[1].Type);
            Assert.Equal(BlockTypes.Paragraph, blocks[2].Type);
            Assert.Equal("tail-id", blocks[3].Id);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }

        var beforeDocument = BlockTestSupport.Page(Paragraph("head", "head-id"), Paragraph("tail", "tail-id"));
        var (beforeWindow, beforeView, beforeEditor) = Show(beforeDocument);
        try
        {
            var beforePoint = BlockPoint(beforeView, beforeEditor.Blocks[0], 0.2);
            var before = Await(beforeWindow, beforeView.HandleFileDropAsync(
                [FileViewTestSupport.FixtureSource("preview.png")],
                beforePoint));
            Assert.True(Assert.Single(before.Items).Succeeded);
            Assert.Equal(new NodePath(0), before.Items[0].BlockPath);
            var blocks = beforeEditor.State.Document.Root.Children;
            Assert.Equal(4, blocks.Count);
            Assert.Equal(BlockTypes.Image, blocks[0].Type);
            Assert.Equal(BlockTypes.Paragraph, blocks[1].Type);
            Assert.Equal("head-id", blocks[2].Id);
            Assert.Equal("tail-id", blocks[3].Id);
        }
        finally
        {
            beforeWindow.Close();
            beforeEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DropOnReadOnlyEditorRejectsWithoutDocumentChanges()
    {
        var document = BlockTestSupport.Page(Paragraph("head"));
        var (window, view, editor) = Show(document);
        try
        {
            editor.IsEditable = false;
            FileViewTestSupport.Pump(window);
            var result = Await(window, view.HandleFileDropAsync(
                [FileViewTestSupport.FixtureSource("notes.txt")],
                BlockPoint(view, editor.Blocks[0])));
            Assert.Equal("The editor is read-only.", Assert.Single(result.Items).Error);
            Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(0, editor.State.History.UndoCount);
            view.UpdateFileDragVisuals(1, BlockPoint(view, editor.Blocks[0]));
            Assert.False(view.IsFileDragActive);
            Assert.False(view.IsFileDropOverlayVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchDragOverLoadedImageScrollsWithoutSelectingOrDraggingBlock()
    {
        var preview = Task.Run(() => FileAttachmentRuntime.Store.SaveAsync(
            new MemoryStream(TestFixtures.BytesOf("preview.png")),
            "preview.png",
            "image/png")).GetAwaiter().GetResult();
        var nodes = new List<Node>();
        for (var i = 0; i < 6; i++)
        {
            nodes.Add(Paragraph($"line {i}"));
        }

        nodes.Add(FileViewTestSupport.AttachmentBlock(BlockTypes.Image, preview, "image-id"));
        for (var i = 6; i < 30; i++)
        {
            nodes.Add(Paragraph($"line {i}"));
        }

        var document = BlockTestSupport.Page(nodes.ToArray());
        var longPress = new FakeLongPressScheduler();
        var (window, view, editor) = Show(document, width: 420, height: 380, longPress: longPress);
        try
        {
            var imageBlock = editor.Blocks[6];
            var imageView = Assert.IsType<ImageBlockView>(view.Surface.FindBlockView(imageBlock));
            Assert.True(FileViewTestSupport.WaitUntil(
                window,
                () => imageView.Preview.CurrentImage is not null && !imageView.Preview.IsLoading));
            var initialCenter = BlockOverlayTestSupport.BlockCenterInView(view, imageBlock);
            var scrollViewer = view.Surface.ScrollViewer!;
            var baseOffset = Math.Max(0d, scrollViewer.Offset.Y + initialCenter.Y - 160d);
            scrollViewer.Offset = new Vector(0, baseOffset);
            FileViewTestSupport.Pump(window);
            var startInView = BlockOverlayTestSupport.BlockCenterInView(view, imageBlock);
            Assert.InRange(startInView.Y, 20d, 340d);
            var selection = editor.State.Selection;

            var start = BlockOverlayTestSupport.WindowPoint(view, window, startInView);
            var end = new Point(start.X, start.Y - 90);
            using var touch = window.TouchBegin(start, RawInputModifiers.None);
            Assert.False(longPress.HasPending);
            window.TouchMove(touch, end, RawInputModifiers.None);
            FileViewTestSupport.Pump(window);
            var offsetAfterMove = view.Surface.ScrollViewer!.Offset.Y;
            Assert.True(offsetAfterMove > baseOffset + 10, $"Expected scrolling from {baseOffset}, offset was {offsetAfterMove}");
            Assert.False(view.IsBlockDragActive);
            Assert.False(view.IsDragGhostVisible);
            Assert.Equal(selection, editor.State.Selection);
            window.TouchEnd(touch, end, RawInputModifiers.None);
            FileViewTestSupport.Pump(window);
            Assert.Equal("image-id", editor.State.Document.Root.Children[6].Id);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
