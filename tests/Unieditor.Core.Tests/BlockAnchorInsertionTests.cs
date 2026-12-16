using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class BlockAnchorInsertionTests
{
    private static EditorState StateWith(params Node[] blocks)
    {
        var page = new Node(BlockTypes.Page, children: blocks);
        var state = new EditorState(new Document(page));
        var start = DocumentText.GetDocumentStartPosition(state.Document)!.Value;
        state.SetSelection(DocumentSelection.Collapsed(start));
        return state;
    }

    private static Node Paragraph(string text)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text));
    }

    private static Node EmptyZoom(Node node)
    {
        var delta = node.Delta;
        return new Node(
            node.Type,
            node.Attributes,
            delta,
            node.Children,
            id: "preserved");
    }

    [Fact]
    public void InsertBlockAtAnchorReplacesEmptyPlainParagraphInPlaceAndSelectsFollowingParagraph()
    {
        var attributes = new AttributesBuilder().WithUrl("file:///a.png").Build();
        var state = StateWith(
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty, id: "empty"),
            Paragraph("tail"));

        var path = BlockCommands.InsertBlockAtAnchor(state, new NodePath(0), BlockTypes.Image, attributes);

        Assert.Equal(new NodePath(0), path);
        Assert.Equal(BlockTypes.Image, state.Document.Root.Children[0].Type);
        Assert.Equal("empty", state.Document.Root.Children[0].Id);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[1].Type);
        Assert.Equal(string.Empty, state.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[2].Type);
        Assert.Equal("tail", state.Document.Root.Children[2].Delta!.PlainText);
        Assert.Equal(new NodePath(1), state.Selection!.Start.Path);
        Assert.Equal(1, state.History.UndoCount);

        state.Undo();
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
        Assert.Equal("empty", state.Document.Root.Children[0].Id);
        Assert.Equal("tail", state.Document.Root.Children[1].Delta!.PlainText);
    }

    [Fact]
    public void InsertBlockAtAnchorAfterSelectsNextTextBlockWithoutExtraParagraph()
    {
        var state = StateWith(Paragraph("head"), Paragraph("tail"));

        var path = BlockCommands.InsertBlockAtAnchor(state, new NodePath(0), BlockTypes.File);

        Assert.Equal(new NodePath(1), path);
        Assert.Equal(BlockTypes.File, state.Document.Root.Children[1].Type);
        Assert.Equal(4, state.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[2].Type);
        Assert.Equal("tail", state.Document.Root.Children[3].Delta!.PlainText);
        Assert.Equal(new NodePath(2), state.Selection!.Start.Path);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void InsertBlockAtAnchorBeforeInsertsAtAnchorIndexAndDoesNotReplaceEmptyParagraph()
    {
        var state = StateWith(Paragraph("head"), new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));

        var path = BlockCommands.InsertBlockAtAnchor(state, new NodePath(1), BlockTypes.Image, before: true);

        Assert.Equal(new NodePath(1), path);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
        Assert.Equal(BlockTypes.Image, state.Document.Root.Children[1].Type);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[2].Type);
        Assert.Equal(new NodePath(2), state.Selection!.Start.Path);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void InsertBlockAtAnchorAppendsFollowingParagraphWhenNoneExists()
    {
        var state = StateWith(Paragraph("only"));

        var path = BlockCommands.InsertBlockAtAnchor(state, new NodePath(0), BlockTypes.File);

        Assert.Equal(new NodePath(1), path);
        Assert.Equal(3, state.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.File, state.Document.Root.Children[1].Type);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[2].Type);
        Assert.Equal(new NodePath(2), state.Selection!.Start.Path);
    }

    [Fact]
    public void InsertBlockAtAnchorRejectsRootAndMissingAnchorsWithoutHistory()
    {
        var state = StateWith(Paragraph("only"));

        Assert.Null(BlockCommands.InsertBlockAtAnchor(state, NodePath.Root, BlockTypes.Image));
        Assert.Null(BlockCommands.InsertBlockAtAnchor(state, new NodePath(5), BlockTypes.Image));
        Assert.Equal(0, state.History.UndoCount);
        Assert.Single(state.Document.Root.Children);
    }

    [Fact]
    public void InsertBlockAtAnchorPreservesUnrelatedAttributesAndEmptyParagraphTextHome()
    {
        var state = StateWith(new Node(BlockTypes.Paragraph, delta: TextDelta.Empty, attributes: Attributes.Empty.Set("align", "center")));

        var path = BlockCommands.InsertBlockAtAnchor(state, new NodePath(0), BlockTypes.Image);

        Assert.Equal(new NodePath(1), path);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
        Assert.Equal("center", state.Document.Root.Children[0].Attributes.GetString("align"));
    }

    private sealed class AttributesBuilder
    {
        private readonly List<KeyValuePair<string, System.Text.Json.Nodes.JsonNode?>> _entries = new();

        public AttributesBuilder WithUrl(string url)
        {
            _entries.Add(new KeyValuePair<string, System.Text.Json.Nodes.JsonNode?>(
                AttributeKeys.Url,
                System.Text.Json.Nodes.JsonValue.Create(url)));
            return this;
        }

        public Attributes Build() => Attributes.From(_entries);
    }
}
