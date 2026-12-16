using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class EditorLinkCardTests
{
    private static EditorViewModel BlankEditor()
    {
        return TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph(string.Empty)),
            new NodePath(0),
            0);
    }

    [Fact]
    public void InsertLinkCardCreatesBookmarkAndMovesCaretToFollowingParagraph()
    {
        var editor = BlankEditor();
        var data = new LinkCardData(
            Url: "https://avaloniaui.net",
            Title: "Avalonia UI",
            Description: "Cross-platform .NET UI",
            SiteName: "Avalonia",
            ThumbnailUrl: "https://avaloniaui.net/thumb.png",
            Provider: "Avalonia",
            FileName: "avalonia.pdf");

        Assert.True(editor.InsertLinkCard(BlockTypes.Bookmark, data));

        Assert.Equal(2, editor.Blocks.Count);
        var card = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[0]);
        Assert.Equal(BlockTypes.Bookmark, card.Type);
        Assert.True(card.IsBookmark);
        Assert.Equal("https://avaloniaui.net", card.Url);
        Assert.Equal("Avalonia UI", card.Title);
        Assert.Equal("Cross-platform .NET UI", card.Description);
        Assert.Equal("Avalonia", card.SiteName);
        Assert.Equal("https://avaloniaui.net/thumb.png", card.ThumbnailUrl);
        Assert.Equal("Avalonia", card.Provider);
        Assert.Equal("avalonia.pdf", card.FileName);
        Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            editor.Selection);
        Assert.Equal(1, editor.State.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);

        editor.UndoCommand.Execute(null);
        var restored = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(string.Empty, restored.Content.Text);
        Assert.False(editor.CanUndo);
        editor.RedoCommand.Execute(null);
        Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[0]);
    }

    [Fact]
    public void InsertLinkCardInsertsVideoAndPdfAfterNonEmptyParagraph()
    {
        var editor = TestHelpers.EditorAt(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            2);

        Assert.True(editor.InsertLinkCard(
            BlockTypes.Video,
            new LinkCardData(
                "https://www.youtube.com/watch?v=example",
                Title: "Talk",
                Provider: "YouTube",
                ThumbnailUrl: "https://i.ytimg.com/vi/example/hqdefault.jpg")));

        Assert.Equal(3, editor.Blocks.Count);
        Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var video = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[1]);
        Assert.Equal(BlockTypes.Video, video.Type);
        Assert.True(video.IsVideo);
        Assert.Equal("Talk", video.Title);
        Assert.Equal("YouTube", video.Provider);
        Assert.Equal("youtube.com", video.DisplaySiteName);
        Assert.Equal("https://i.ytimg.com/vi/example/hqdefault.jpg", video.ThumbnailUrl);
        Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
        Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);

        var pdfEditor = BlankEditor();
        Assert.True(pdfEditor.InsertLinkCard(
            BlockTypes.Pdf,
            new LinkCardData(
                "https://example.com/files/guide.pdf",
                FileName: "guide.pdf")));
        var pdf = Assert.IsType<LinkCardBlockViewModel>(pdfEditor.Blocks[0]);
        Assert.Equal(BlockTypes.Pdf, pdf.Type);
        Assert.True(pdf.IsPdf);
        Assert.Equal("guide.pdf", pdf.DisplayTitle);
        Assert.Equal("example.com", pdf.DisplayDomain);
    }

    [Fact]
    public void InsertLinkCardTrimsUrlAndSkipsBlankMetadataFields()
    {
        var editor = BlankEditor();

        Assert.True(editor.InsertLinkCard(
            BlockTypes.Bookmark,
            new LinkCardData(
                "  https://example.com/page  ",
                Title: "   ",
                Description: "  A description  ",
                SiteName: null,
                ThumbnailUrl: "",
                Provider: "  ",
                FileName: "  ")));

        var node = Assert.Single(editor.State.Document.Root.Children, n => n.Type == BlockTypes.Bookmark);
        Assert.Equal("https://example.com/page", node.Attributes.GetString(AttributeKeys.Url));
        Assert.Equal("A description", node.Attributes.GetString(AttributeKeys.Description));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Title));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.SiteName));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.ThumbnailUrl));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Provider));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.FileName));
    }

    [Theory]
    [InlineData(BlockTypes.Paragraph)]
    [InlineData(BlockTypes.Heading)]
    [InlineData(BlockTypes.Callout)]
    [InlineData(BlockTypes.Math)]
    [InlineData("link")]
    [InlineData("")]
    public void InsertLinkCardRejectsNonCardBlockTypes(string blockType)
    {
        var editor = BlankEditor();
        var document = editor.State.Document;

        Assert.False(editor.InsertLinkCard(
            blockType,
            new LinkCardData("https://example.com")));

        Assert.Same(document, editor.State.Document);
        Assert.Equal(0, editor.State.History.UndoCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///tmp/card")]
    [InlineData("mailto:someone@example.com")]
    [InlineData("http://[")]
    public void InsertLinkCardRejectsInvalidUrls(string? url)
    {
        var editor = BlankEditor();
        var document = editor.State.Document;

        Assert.False(editor.InsertLinkCard(
            BlockTypes.Bookmark,
            new LinkCardData(url!)));

        Assert.Same(document, editor.State.Document);
        Assert.Equal(0, editor.State.History.UndoCount);
    }

    [Fact]
    public void InsertLinkCardRespectsReadOnlyAndMissingSelection()
    {
        var readOnly = BlankEditor();
        readOnly.IsEditable = false;
        var document = readOnly.State.Document;

        Assert.False(readOnly.InsertLinkCard(
            BlockTypes.Bookmark,
            new LinkCardData("https://example.com")));
        Assert.Same(document, readOnly.State.Document);
        Assert.Equal(0, readOnly.State.History.UndoCount);

        var noSelection = new EditorViewModel(TestHelpers.Page(TestHelpers.Paragraph("text")));
        Assert.Null(noSelection.Selection);
        Assert.False(noSelection.InsertLinkCard(
            BlockTypes.Video,
            new LinkCardData("https://example.com/video")));
        Assert.Equal(0, noSelection.State.History.UndoCount);
    }

    [Fact]
    public void UpdateLinkCardPatchesAndClearsMetadataPreservingNodeIdentityAndChildren()
    {
        var original = TestHelpers.NonTextBlock(
            BlockTypes.Bookmark,
            TestHelpers.Attrs(
                (AttributeKeys.Url, "https://old.example"),
                (AttributeKeys.Title, "Old title"),
                (AttributeKeys.Description, "Old description"),
                (AttributeKeys.SiteName, "Old site"),
                (AttributeKeys.ThumbnailUrl, "https://old.example/thumb.png"),
                (AttributeKeys.Provider, "Old provider"),
                (AttributeKeys.FileName, "old.pdf"),
                ("custom", "keep")),
            children: [TestHelpers.Paragraph("child")],
            id: "card-id");
        var editor = new EditorViewModel(
            new EditorState(
                TestHelpers.Page(original, TestHelpers.Paragraph("tail")),
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 2))));
        var selectionBefore = editor.Selection;

        Assert.True(editor.UpdateLinkCard(
            new NodePath(0),
            new LinkCardData(
                "  https://new.example/page  ",
                Title: "  New title  ",
                Description: null,
                SiteName: "New Site",
                ThumbnailUrl: "   ",
                Provider: string.Empty,
                FileName: "new.pdf")));

        var node = editor.State.Document.Root.Children[0];
        Assert.Equal("card-id", node.Id);
        Assert.Equal(BlockTypes.Bookmark, node.Type);
        Assert.Single(node.Children);
        Assert.Equal("child", node.Children[0].Delta!.PlainText);
        Assert.Equal("https://new.example/page", node.Attributes.GetString(AttributeKeys.Url));
        Assert.Equal("New title", node.Attributes.GetString(AttributeKeys.Title));
        Assert.Equal("New Site", node.Attributes.GetString(AttributeKeys.SiteName));
        Assert.Equal("new.pdf", node.Attributes.GetString(AttributeKeys.FileName));
        Assert.Equal("keep", node.Attributes.GetString("custom"));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Description));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.ThumbnailUrl));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Provider));
        Assert.Equal(selectionBefore, editor.Selection);
        Assert.Equal(1, editor.State.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);

        var block = Assert.IsType<LinkCardBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("New title", block.DisplayTitle);
        Assert.Equal("new.example", block.DisplayDomain);
        Assert.Equal(string.Empty, block.ThumbnailUrl);

        Assert.False(editor.UpdateLinkCard(
            new NodePath(0),
            new LinkCardData(
                "https://new.example/page",
                Title: "New title",
                SiteName: "New Site",
                FileName: "new.pdf")));
        Assert.Equal(1, editor.State.History.UndoCount);

        editor.UndoCommand.Execute(null);
        var restored = editor.State.Document.Root.Children[0];
        Assert.Equal("card-id", restored.Id);
        Assert.Equal("https://old.example", restored.Attributes.GetString(AttributeKeys.Url));
        Assert.Equal("Old title", restored.Attributes.GetString(AttributeKeys.Title));
        Assert.Equal("Old description", restored.Attributes.GetString(AttributeKeys.Description));
        Assert.Equal("Old site", restored.Attributes.GetString(AttributeKeys.SiteName));
        Assert.Equal("https://old.example/thumb.png", restored.Attributes.GetString(AttributeKeys.ThumbnailUrl));
        Assert.Equal("Old provider", restored.Attributes.GetString(AttributeKeys.Provider));
        Assert.Equal("old.pdf", restored.Attributes.GetString(AttributeKeys.FileName));
        Assert.Equal("child", Assert.Single(restored.Children).Delta!.PlainText);
        Assert.Equal(0, editor.State.History.UndoCount);
        Assert.True(editor.State.Redo());
        Assert.Equal("https://new.example/page", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Url));
    }

    [Theory]
    [InlineData(BlockTypes.Bookmark)]
    [InlineData(BlockTypes.Video)]
    [InlineData(BlockTypes.Pdf)]
    public void UpdateLinkCardAcceptsEveryLinkCardType(string type)
    {
        var editor = new EditorViewModel(TestHelpers.Page(
            TestHelpers.NonTextBlock(type, TestHelpers.Attrs((AttributeKeys.Url, "https://example.com")))));

        Assert.True(editor.UpdateLinkCard(
            new NodePath(0),
            new LinkCardData("https://example.com/updated", Title: "Updated")));
        var node = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal(type, node.Type);
        Assert.Equal("https://example.com/updated", node.Attributes.GetString(AttributeKeys.Url));
        Assert.Equal("Updated", node.Attributes.GetString(AttributeKeys.Title));
    }

    [Fact]
    public void UpdateLinkCardRejectsNonCardMissingPathInvalidUrlAndReadOnly()
    {
        var paragraph = TestHelpers.Paragraph("text");
        var card = TestHelpers.NonTextBlock(
            BlockTypes.Bookmark,
            TestHelpers.Attrs((AttributeKeys.Url, "https://example.com")));
        var editor = new EditorViewModel(
            new EditorState(
                TestHelpers.Page(paragraph, card),
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0))));
        var documentBefore = editor.State.Document;

        Assert.False(editor.UpdateLinkCard(new NodePath(0), new LinkCardData("https://example.com")));
        Assert.False(editor.UpdateLinkCard(new NodePath(9), new LinkCardData("https://example.com")));
        Assert.False(editor.UpdateLinkCard(NodePath.Root, new LinkCardData("https://example.com")));
        Assert.False(editor.UpdateLinkCard(new NodePath(1), new LinkCardData("ftp://example.com")));
        Assert.False(editor.UpdateLinkCard(new NodePath(1), new LinkCardData("javascript:alert(1)")));
        Assert.False(editor.UpdateLinkCard(new NodePath(1), new LinkCardData("")));
        Assert.False(editor.UpdateLinkCard(new NodePath(1), null!));
        Assert.Same(documentBefore, editor.State.Document);
        Assert.Equal(0, editor.State.History.UndoCount);

        editor.IsEditable = false;
        Assert.False(editor.UpdateLinkCard(
            new NodePath(1),
            new LinkCardData("https://example.com/updated", Title: "Blocked")));
        Assert.Same(documentBefore, editor.State.Document);
        Assert.Equal(0, editor.State.History.UndoCount);
        Assert.Equal("https://example.com", card.Attributes.GetString(AttributeKeys.Url));
    }
}
