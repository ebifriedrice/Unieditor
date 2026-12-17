using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class DocumentPersistenceTests
{
    [Fact]
    public void SaveDocumentXmlRoundTripsDocumentAndLoadsIntoAnotherEditor()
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

        var compact = editor.SaveDocumentXml(indented: false);
        var indented = editor.SaveDocumentXml();

        Assert.DoesNotContain('\n', compact);
        Assert.Contains('\n', indented);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>", compact);

        var reparsed = DocumentXml.Deserialize(compact, editor.State.BlockRegistry);
        Assert.Equal(2, reparsed.Root.Children.Count);
        Assert.Equal("hi", reparsed.Root.Children[0].Delta!.PlainText);
        Assert.True(reparsed.Root.Children[0].Delta!.Runs[0].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal(BlockTypes.Heading, reparsed.Root.Children[1].Type);
        Assert.Equal(2, reparsed.Root.Children[1].Attributes.GetInt(AttributeKeys.Level));

        var loadedEditor = new EditorViewModel(Document.Blank());
        loadedEditor.LoadDocumentXml(compact);

        Assert.Equal(2, loadedEditor.Blocks.Count);
        var loadedParagraph = Assert.IsType<ParagraphBlockViewModel>(loadedEditor.Blocks[0]);
        Assert.Equal("hi", loadedParagraph.Content.Text);
        Assert.True(Assert.Single(loadedParagraph.Content.Runs).Bold);
        var loadedHeading = Assert.IsType<HeadingBlockViewModel>(loadedEditor.Blocks[1]);
        Assert.Equal(2, loadedHeading.Level);
        Assert.Equal("Title", loadedHeading.Content.Text);
    }

    [Fact]
    public void LoadDocumentXmlResetsTreeHistorySelectionAndInput()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("old")),
            new NodePath(0),
            3);
        var editor = new EditorViewModel(state);
        editor.InsertText("!");
        Assert.True(editor.CanUndo);
        var oldBlock = editor.Blocks[0];
        var xml = DocumentXml.Serialize(
            TestHelpers.Page(
                TestHelpers.Paragraph("first"),
                TestHelpers.TextBlock(BlockTypes.Heading, "second")),
            BlockRegistry.CreateDefault());

        editor.LoadDocumentXml(xml);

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
    public void LoadDocumentXmlRejectsMalformedXmlWithoutChangingState()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("keep")),
            new NodePath(0),
            4);
        var editor = new EditorViewModel(state);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var documentBefore = state.Document;

        Assert.Throws<DocumentFormatException>(() => editor.LoadDocumentXml("<uneditor"));
        Assert.Throws<DocumentFormatException>(() => editor.LoadDocumentXml(""));
        Assert.Throws<DocumentFormatException>(() => editor.LoadDocumentXml(
            "<uneditor version=\"1\"><document><page><unknown/></page></document></uneditor>"));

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
    public void LinkCardBlocksLoadSaveAndReconcileThroughEditorViewModel()
    {
        const string xml = """
            <uneditor version="1">
              <document>
                <page>
                  <bookmark description="UI framework" site_name="Avalonia" title="Avalonia UI" url="https://avaloniaui.net"/>
                  <video provider="YouTube" thumbnail_url="https://i.ytimg.com/vi/example/hq.jpg" title="Talk" url="https://www.youtube.com/watch?v=example"/>
                  <pdf file_name="guide.pdf" url="https://example.com/files/guide.pdf"/>
                  <paragraph><text>after</text></paragraph>
                </page>
              </document>
            </uneditor>
            """;
        var editor = new EditorViewModel(Document.Blank());
        editor.LoadDocumentXml(xml);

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

        var saved = editor.SaveDocumentXml();
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>", saved);
        Assert.Contains("<bookmark ", saved);
        Assert.Contains("url=\"https://avaloniaui.net/docs\"", saved);
        Assert.Contains("thumbnail_url=\"https://avaloniaui.net/thumb.png\"", saved);
        Assert.Contains("<video ", saved);
        Assert.Contains("<pdf ", saved);
        Assert.Contains("file_name=\"guide.pdf\"", saved);

        var reloaded = new EditorViewModel(Document.Blank());
        reloaded.LoadDocumentXml(saved);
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
