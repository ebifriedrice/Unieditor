using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DocumentTextTests
{
    private static Document NestedDocument()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(
                    BlockTypes.BulletedList,
                    delta: TextDelta.FromPlainText("A"),
                    children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("A1"))]),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("B")),
            ]));

        return document;
    }

    [Fact]
    public void EnumerateTextBlocksIsVisualPreOrderExcludingRoot()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            delta: TextDelta.FromPlainText("root ignored"),
            children:
            [
                new Node(
                    BlockTypes.Paragraph,
                    delta: TextDelta.FromPlainText("First"),
                    children: [new Node(BlockTypes.Quote, delta: TextDelta.FromPlainText("Child"))]),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Second")),
            ]));

        var blocks = DocumentText.EnumerateTextBlocks(document);

        Assert.Equal(3, blocks.Count);
        Assert.Equal(new NodePath(0), blocks[0].Path);
        Assert.Equal("First", blocks[0].Node.Delta!.PlainText);
        Assert.Equal(0, blocks[0].Depth);
        Assert.Equal(new NodePath(0, 0), blocks[1].Path);
        Assert.Equal("Child", blocks[1].Node.Delta!.PlainText);
        Assert.Equal(1, blocks[1].Depth);
        Assert.Equal(new NodePath(2), blocks[2].Path);
        Assert.Equal("Second", blocks[2].Node.Delta!.PlainText);
        Assert.Equal(blocks, DocumentText.GetTextBlocks(document));
    }

    [Fact]
    public void PreviousAndNextTextBlocksSkipNonText()
    {
        var document = NestedDocument();

        Assert.True(DocumentText.TryGetPreviousTextBlock(document, new NodePath(2), out var previous));
        Assert.Equal(new NodePath(0, 0), previous.Path);
        Assert.Equal("A1", previous.Node.Delta!.PlainText);

        Assert.True(DocumentText.TryGetNextTextBlock(document, new NodePath(0, 0), out var next));
        Assert.Equal(new NodePath(2), next.Path);
        Assert.Equal("B", next.Node.Delta!.PlainText);

        Assert.True(DocumentText.TryGetNextTextBlock(document, new NodePath(0), out var child));
        Assert.Equal(new NodePath(0, 0), child.Path);

        Assert.True(DocumentText.TryGetPreviousTextBlock(document, new NodePath(0, 0), out var parent));
        Assert.Equal(new NodePath(0), parent.Path);

        Assert.False(DocumentText.TryGetPreviousTextBlock(document, new NodePath(0), out _));
        Assert.False(DocumentText.TryGetNextTextBlock(document, new NodePath(2), out _));
        Assert.True(DocumentText.TryGetPreviousTextBlock(document, new NodePath(1), out var beforeDivider));
        Assert.Equal(new NodePath(0, 0), beforeDivider.Path);
        Assert.True(DocumentText.TryGetNextTextBlock(document, new NodePath(1), out var afterDivider));
        Assert.Equal(new NodePath(2), afterDivider.Path);
    }

    [Fact]
    public void DocumentStartEndAndBlockLookupHelpersRespectTextBlocks()
    {
        var document = NestedDocument();

        Assert.Equal(new DocumentPosition(new NodePath(0), 0), DocumentText.GetDocumentStartPosition(document));
        Assert.Equal(new DocumentPosition(new NodePath(2), 1), DocumentText.GetDocumentEndPosition(document));

        Assert.True(DocumentText.TryGetTextBlock(document, new NodePath(0, 0), out var block));
        Assert.Equal(1, block.Depth);
        Assert.False(DocumentText.TryGetTextBlock(document, new NodePath(1), out _));
        Assert.False(DocumentText.TryGetTextBlock(document, NodePath.Root, out _));

        var node = document.GetNode(new NodePath(0, 0));
        Assert.Equal("A1", DocumentText.GetBlockText(node));
        Assert.Equal(2, DocumentText.GetBlockLength(node));
        Assert.Equal(0, DocumentText.GetBlockLength(document, new NodePath(1)));
        Assert.Equal(2, DocumentText.GetBlockLength(document, new NodePath(0, 0)));
        Assert.Equal(new DocumentPosition(new NodePath(0, 0), 2), DocumentText.GetBlockEnd(document, new NodePath(0, 0)));
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), DocumentText.GetBlockStart(new NodePath(0)));
        Assert.True(DocumentText.TryGetBlockLength(document, new NodePath(2), out var length));
        Assert.Equal(1, length);
        Assert.False(DocumentText.TryGetBlockLength(document, new NodePath(1), out _));

        Assert.Null(DocumentText.GetDocumentStartPosition(EditingTestHelpers.BlankPage()));
        Assert.Null(DocumentText.GetDocumentEndPosition(EditingTestHelpers.BlankPage()));
    }

    [Fact]
    public void ClampPositionClampsOffsetsAndFallsBackToFirstTextBlock()
    {
        var document = NestedDocument();

        Assert.Equal(
            new DocumentPosition(new NodePath(0, 0), 2),
            DocumentText.ClampPosition(document, new DocumentPosition(new NodePath(0, 0), 99)));
        Assert.Equal(
            new DocumentPosition(new NodePath(0), 1),
            DocumentText.ClampPosition(document, new DocumentPosition(new NodePath(0), 99)));
        Assert.Equal(
            new DocumentPosition(new NodePath(0), 0),
            DocumentText.ClampPosition(document, new DocumentPosition(new NodePath(1), 5)));
        Assert.Equal(
            new DocumentPosition(new NodePath(0), 0),
            DocumentText.ClampPosition(document, new DocumentPosition(new NodePath(99), 0)));

        var empty = EditingTestHelpers.BlankPage();
        Assert.False(DocumentText.TryClampPosition(empty, new DocumentPosition(new NodePath(0), 0), out _));
        Assert.Throws<InvalidOperationException>(
            () => DocumentText.ClampPosition(empty, new DocumentPosition(new NodePath(0), 0)));
        Assert.Throws<ArgumentNullException>(() => DocumentText.EnumerateTextBlocks(null!));
    }

    [Fact]
    public void SelectionSlicesCoverPartialFirstFullIntermediatePartialLastAndSkipNonText()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hello")),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
                new Node(BlockTypes.Heading, delta: TextDelta.FromPlainText("World")),
            ]));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 2),
            new DocumentPosition(new NodePath(3), 3));

        var slices = DocumentText.GetSelectionSlices(document, selection);

        Assert.Equal(3, slices.Count);
        Assert.Equal(new NodePath(0), slices[0].Path);
        Assert.Equal(2, slices[0].Start);
        Assert.Equal(5, slices[0].End);
        Assert.True(slices[0].IsFirst);
        Assert.False(slices[0].IsLast);
        Assert.True(slices[0].IsPartialStart);
        Assert.False(slices[0].IsPartialEnd);
        Assert.Equal(3, slices[0].Length);

        Assert.Equal(new NodePath(2), slices[1].Path);
        Assert.Equal(0, slices[1].Start);
        Assert.Equal(0, slices[1].End);
        Assert.True(slices[1].IsWholeBlock);
        Assert.False(slices[1].IsFirst);
        Assert.False(slices[1].IsLast);
        Assert.Empty(slices[1].Node.Delta!.PlainText);

        Assert.Equal(new NodePath(3), slices[2].Path);
        Assert.Equal(0, slices[2].Start);
        Assert.Equal(3, slices[2].End);
        Assert.True(slices[2].IsLast);
        Assert.True(slices[2].IsPartialEnd);
        Assert.False(slices[2].IsPartialStart);
        Assert.Equal(3, slices[2].Length);
    }

    [Fact]
    public void SelectionSlicesIncludeBoundaryBlocksAtZeroOffsets()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var selection = DocumentSelection.Create(new NodePath(1), 0, 0);

        var collapsedSlices = DocumentText.GetSelectionSlices(document, selection);
        Assert.Single(collapsedSlices);
        Assert.True(collapsedSlices[0].IsCollapsed);
        Assert.True(collapsedSlices[0].IsFirst);
        Assert.True(collapsedSlices[0].IsLast);
        Assert.Equal(0, collapsedSlices[0].Start);
        Assert.Equal(0, collapsedSlices[0].End);

        var range = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 5),
            new DocumentPosition(new NodePath(1), 0));
        var slices = DocumentText.GetSelectionSlices(document, range);
        Assert.Equal(2, slices.Count);
        Assert.Equal(5, slices[0].Start);
        Assert.Equal(5, slices[0].End);
        Assert.Equal(0, slices[1].Start);
        Assert.Equal(0, slices[1].End);
        Assert.True(slices[0].IsFirst);
        Assert.True(slices[1].IsLast);
        Assert.Equal(0, slices[0].Length + slices[1].Length);
    }

    [Fact]
    public void SelectionSlicesHandleCollapsedNonTextAndNonTextEndpointsGracefully()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("One")),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Two")),
            ]));

        var collapsedDivider = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0));
        Assert.Empty(DocumentText.GetSelectionSlices(document, collapsedDivider));

        var fromDivider = new DocumentSelection(
            new DocumentPosition(new NodePath(1), 0),
            new DocumentPosition(new NodePath(2), 2));
        var slices = DocumentText.GetSelectionSlices(document, fromDivider);
        Assert.Single(slices);
        Assert.Equal(new NodePath(2), slices[0].Path);
        Assert.Equal(0, slices[0].Start);
        Assert.Equal(2, slices[0].End);
        Assert.True(slices[0].IsFirst);
        Assert.True(slices[0].IsLast);

        var toDivider = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(1), 0));
        var other = DocumentText.GetSelectionSlices(document, toDivider);
        Assert.Single(other);
        Assert.Equal(new NodePath(0), other[0].Path);
        Assert.Equal(1, other[0].Start);
        Assert.Equal(3, other[0].End);
        Assert.True(other[0].IsFirst);
        Assert.True(other[0].IsLast);
    }

    [Fact]
    public void SelectionSlicesNormalizeReversedSelectionAndSupportStateOverload()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("Hello", "World");
        var state = new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(1), 3),
                new DocumentPosition(new NodePath(0), 2)));

        var slices = DocumentText.GetSelectionSlices(state);

        Assert.Equal(2, slices.Count);
        Assert.Equal(new NodePath(0), slices[0].Path);
        Assert.Equal(2, slices[0].Start);
        Assert.Equal(5, slices[0].End);
        Assert.Equal(new NodePath(1), slices[1].Path);
        Assert.Equal(0, slices[1].Start);
        Assert.Equal(3, slices[1].End);
        Assert.Empty(DocumentText.GetSelectionSlices(new EditorState(document, null)));
    }
}
