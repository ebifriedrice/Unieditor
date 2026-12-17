using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class DocumentPersistenceTests
{
    [Fact]
    public void ImmutableDocumentLoadsIntoAnotherEditorAndPreservesRichContent()
    {
        var bold = TestHelpers.Attrs((InlineKeys.Bold, true));
        var richParagraph = new Node(
            BlockTypes.Paragraph,
            delta: new TextDelta(new TextInsert("hi", bold)));
        var heading = TestHelpers.TextBlock(
            BlockTypes.Heading,
            "Title",
            TestHelpers.Attrs((AttributeKeys.Level, 2)));
        var editor = new EditorViewModel(TestHelpers.Page(richParagraph, heading));

        var stateDocument = editor.State.Document;
        Assert.Equal(2, stateDocument.Root.Children.Count);
        Assert.Equal("hi", stateDocument.Root.Children[0].Delta!.PlainText);
        Assert.True(stateDocument.Root.Children[0].Delta!.Runs[0].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal(BlockTypes.Heading, stateDocument.Root.Children[1].Type);
        Assert.Equal(2, stateDocument.Root.Children[1].Attributes.GetInt(AttributeKeys.Level));

        var loadedEditor = new EditorViewModel(Document.Blank());
        loadedEditor.ReplaceDocument(stateDocument);

        Assert.Equal(2, loadedEditor.Blocks.Count);
        var loadedParagraph = Assert.IsType<ParagraphBlockViewModel>(loadedEditor.Blocks[0]);
        Assert.Equal("hi", loadedParagraph.Content.Text);
        Assert.True(Assert.Single(loadedParagraph.Content.Runs).Bold);
        var loadedHeading = Assert.IsType<HeadingBlockViewModel>(loadedEditor.Blocks[1]);
        Assert.Equal(2, loadedHeading.Level);
        Assert.Equal("Title", loadedHeading.Content.Text);
    }

    [Fact]
    public void ReplaceDocumentResetsTreeHistorySelectionAndInput()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("old")),
            new NodePath(0),
            3);
        var editor = new EditorViewModel(state);
        editor.InsertText("!");
        Assert.True(editor.CanUndo);
        var oldBlock = editor.Blocks[0];
        var document = TestHelpers.Page(
            TestHelpers.Paragraph("first"),
            TestHelpers.TextBlock(BlockTypes.Heading, "second"));

        editor.ReplaceDocument(document);

        Assert.Equal(2, editor.Blocks.Count);
        Assert.NotSame(oldBlock, editor.Blocks[0]);
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var second = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[1]);
        Assert.Equal("first", first.Content.Text);
        Assert.Equal("second", second.Content.Text);
        Assert.False(editor.CanUndo);
        Assert.False(editor.CanRedo);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.True(first.HasCaret);
        Assert.Equal(0, first.CaretOffset);
        Assert.False(second.HasCaret);
        Assert.Equal("first\nsecond", editor.Input.Text);

        Assert.True(editor.Input.Preedit("X"));
        Assert.Equal("Xfirst", first.Content.Text);
        Assert.Equal(0, first.CompositionStart);
        Assert.Equal(1, first.CompositionLength);
        Assert.True(editor.Input.Cancel());
        Assert.Equal("first", first.Content.Text);
    }

    [Fact]
    public void ReplaceDocumentRejectsNullDocumentWithoutChangingState()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("keep")),
            new NodePath(0),
            4);
        var editor = new EditorViewModel(state);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var documentBefore = state.Document;

        Assert.Throws<ArgumentNullException>(() => editor.ReplaceDocument(null!));

        Assert.Same(documentBefore, state.Document);
        Assert.Same(block, Assert.Single(editor.Blocks));
        Assert.Equal("keep", block.Content.Text);
        Assert.False(editor.CanUndo);
        Assert.NotNull(state.Selection);
        Assert.Equal(4, state.Selection.Start.Offset);
    }

    [Fact]
    public void ReplaceDocumentRespectsClearHistoryAndRefreshesInput()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("old")),
            new NodePath(0),
            3);
        var editor = new EditorViewModel(state);
        editor.InsertText("!");
        Assert.True(editor.CanUndo);

        editor.ReplaceDocument(TestHelpers.Page(TestHelpers.Paragraph("new")), clearHistory: false);

        Assert.True(editor.CanUndo);
        var replaced = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal("new", replaced.Content.Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            state.Selection);
        Assert.True(replaced.HasCaret);
        Assert.Equal(0, replaced.CaretOffset);
        Assert.Equal("new", editor.Input.Text);

        editor.ReplaceDocument(TestHelpers.Page(TestHelpers.Paragraph("fresh")));

        Assert.False(editor.CanUndo);
        var fresh = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal("fresh", fresh.Content.Text);
        Assert.Equal("fresh", editor.Input.Text);
        Assert.Equal(new NodePath(0), fresh.Path);
        Assert.Equal(0, fresh.CaretOffset);
    }

    [Fact]
    public void LinkCardBlocksReconcileFromAstAndUpdateImmutableAttributes()
    {
        var document = TestHelpers.Page(
            TestHelpers.NonTextBlock(
                BlockTypes.Bookmark,
                TestHelpers.Attrs(
                    (AttributeKeys.Description, "UI framework"),
                    (AttributeKeys.SiteName, "Avalonia"),
                    (AttributeKeys.Title, "Avalonia UI"),
                    (AttributeKeys.Url, "https://avaloniaui.net"))),
            TestHelpers.NonTextBlock(
                BlockTypes.Video,
                TestHelpers.Attrs(
                    (AttributeKeys.Provider, "YouTube"),
                    (AttributeKeys.ThumbnailUrl, "https://i.ytimg.com/vi/example/hq.jpg"),
                    (AttributeKeys.Title, "Talk"),
                    (AttributeKeys.Url, "https://www.youtube.com/watch?v=example"))),
            TestHelpers.NonTextBlock(
                BlockTypes.Pdf,
                TestHelpers.Attrs(
                    (AttributeKeys.FileName, "guide.pdf"),
                    (AttributeKeys.Url, "https://example.com/files/guide.pdf"))),
            TestHelpers.Paragraph("after"));
        var editor = new EditorViewModel(Document.Blank());
        editor.ReplaceDocument(document);

        Assert.Equal(4, editor.Blocks.Count);
        var bookmark = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("https://avaloniaui.net", bookmark.Url);
        Assert.Equal("Avalonia UI", bookmark.DisplayTitle);
        Assert.Equal("Avalonia", bookmark.DisplaySiteName);
        Assert.Equal("avaloniaui.net", bookmark.DisplayDomain);
        var video = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
        Assert.True(video.IsVideo);
        Assert.Equal("YouTube", video.Provider);
        Assert.Equal("youtube.com", video.DisplaySiteName);
        var pdf = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[2]);
        Assert.True(pdf.IsPdf);
        Assert.Equal("guide.pdf", pdf.DisplayTitle);
        Assert.Equal(editor.State.Document.Root.Children[0].Id, bookmark.Id);

        Assert.True(editor.UpdateLinkCard(
            new NodePath(0),
            new LinkCardData(
                "https://avaloniaui.net/docs",
                Title: "Docs",
                SiteName: "Avalonia UI",
                ThumbnailUrl: "https://avaloniaui.net/thumb.png")));
        Assert.Same(bookmark, editor.Blocks[0]);
        Assert.Equal("Docs", bookmark.Title);
        Assert.Equal("https://avaloniaui.net/docs", bookmark.Url);
        Assert.Equal("https://avaloniaui.net/thumb.png", bookmark.ThumbnailUrl);
        Assert.Equal(string.Empty, bookmark.Description);

        var bookmarkNode = editor.State.Document.Root.Children[0];
        Assert.Equal("https://avaloniaui.net/docs", bookmarkNode.Attributes.GetString(AttributeKeys.Url));
        Assert.Equal("Docs", bookmarkNode.Attributes.GetString(AttributeKeys.Title));
        Assert.Equal("Avalonia UI", bookmarkNode.Attributes.GetString(AttributeKeys.SiteName));
        Assert.Equal("https://avaloniaui.net/thumb.png", bookmarkNode.Attributes.GetString(AttributeKeys.ThumbnailUrl));
        Assert.Equal(string.Empty, bookmarkNode.Attributes.GetString(AttributeKeys.Description, string.Empty));
        var videoNode = editor.State.Document.Root.Children[1];
        Assert.Equal(BlockTypes.Video, videoNode.Type);
        Assert.Equal("https://www.youtube.com/watch?v=example", videoNode.Attributes.GetString(AttributeKeys.Url));
        var pdfNode = editor.State.Document.Root.Children[2];
        Assert.Equal(BlockTypes.Pdf, pdfNode.Type);
        Assert.Equal("guide.pdf", pdfNode.Attributes.GetString(AttributeKeys.FileName));

        var reloaded = new EditorViewModel(Document.Blank());
        reloaded.ReplaceDocument(editor.State.Document);
        Assert.IsType<LinkCardBlockViewModel>(reloaded.Blocks[0]);
        Assert.Equal("Docs", Assert.IsType<LinkCardBlockViewModel>(reloaded.Blocks[0]).Title);
        Assert.Equal("guide.pdf", Assert.IsType<LinkCardBlockViewModel>(reloaded.Blocks[2]).DisplayTitle);
    }

    [Fact]
    public void ReplaceDocumentWithoutTextBlocksClearsSelectionAndBuildsNonTextTree()
    {
        var editor = new EditorViewModel(TestHelpers.Page(TestHelpers.Paragraph("old")));

        editor.ReplaceDocument(TestHelpers.Page(TestHelpers.NonTextBlock(BlockTypes.Divider)));

        Assert.Null(editor.State.Selection);
        Assert.IsType<DividerBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(string.Empty, editor.Input.Text);
        Assert.False(editor.CanUndo);
    }
}
