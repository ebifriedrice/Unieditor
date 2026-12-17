using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ColumnResizeXmlTests
{
    private static Node Paragraph(string text, string? id = null)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text), id: id);
    }

    private static Node Column(string? id, params Node[] children)
    {
        return new Node(
            BlockTypes.Column,
            children: children.Length == 0 ? [Paragraph("cell")] : children,
            id: id);
    }

    private static Document ColumnDocument()
    {
        var list = new Node(
            BlockTypes.ColumnList,
            children:
            [
                Column("col-a", Paragraph("left", "left-id")),
                Column("col-b", Paragraph("right", "right-id")),
            ],
            id: "list-id");
        return new Document(new Node(BlockTypes.Page, children: [Paragraph("intro", "intro-id"), list]));
    }

    [Fact]
    public void ResizedColumnWidthsSerializeAsNumbersAndReloadToTheSameLayout()
    {
        var state = new EditorState(
            ColumnDocument(),
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 1)));
        Assert.True(BlockCommands.ResizeColumns(state, new NodePath(1), [1d, 3d]));

        var xml = DocumentXml.Serialize(state.Document, indented: false);
        Assert.Contains("width=\"0.25\"", xml);
        Assert.Contains("width=\"0.75\"", xml);

        var parsed = DocumentXml.Deserialize(xml);
        var columns = parsed.Root.Children[1].Children;
        Assert.Equal(0.25d, columns[0].Attributes.GetDouble(AttributeKeys.ColumnWidth));
        Assert.Equal(0.75d, columns[1].Attributes.GetDouble(AttributeKeys.ColumnWidth));

        var reloaded = DocumentXml.Deserialize(xml);
        var reloadedList = reloaded.Root.Children[1];
        Assert.Equal(new[] { 0.25d, 0.75d }, ColumnLayout.ResolveWidths(reloadedList));
        Assert.Equal("left", reloadedList.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal("right", reloadedList.Children[1].Children[0].Delta!.PlainText);

        var reloadedState = new EditorState(
            reloaded,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 1)));
        Assert.True(BlockCommands.ResetColumnWidths(reloadedState, new NodePath(1)));
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(reloadedState.Document.Root.Children[1]));
        var resetXml = DocumentXml.Serialize(reloadedState.Document, indented: false);
        Assert.DoesNotContain("width=", resetXml);
    }

    [Fact]
    public void RawDocumentXmlWidthsAreNormalizedDuringResolution()
    {
        const string xml = """
            <uneditor version="1"><document><page><column-list><column width="1"><paragraph><text>a</text></paragraph></column><column width="3"><paragraph><text>b</text></paragraph></column></column-list></page></document></uneditor>
            """;
        var document = DocumentXml.Deserialize(xml);
        Assert.Equal(new[] { 0.25d, 0.75d }, ColumnLayout.ResolveWidths(document.Root.Children[0]));

        const string malformed = """
            <uneditor version="1"><document><page><column-list><column width="wide"><paragraph><text>a</text></paragraph></column><column width="0"><paragraph><text>b</text></paragraph></column></column-list></page></document></uneditor>
            """;
        var malformedDocument = DocumentXml.Deserialize(malformed);
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(malformedDocument.Root.Children[0]));
    }

    [Fact]
    public void DuplicatingColumnListPreservesWidthsWithFreshNodeIds()
    {
        var state = new EditorState(ColumnDocument());
        Assert.True(BlockCommands.ResizeColumns(state, new NodePath(1), [0.25d, 0.75d]));
        var originalList = state.Document.Root.Children[1];
        var originalFirstId = originalList.Children[0].Id;
        var originalSecondId = originalList.Children[1].Id;

        Assert.True(BlockCommands.DuplicateBlock(state, new NodePath(1)));

        var duplicated = state.Document.Root.Children[2];
        Assert.Equal(BlockTypes.ColumnList, duplicated.Type);
        Assert.NotEqual(originalList.Id, duplicated.Id);
        Assert.Equal(new[] { 0.25d, 0.75d }, ColumnLayout.ResolveWidths(duplicated));
        Assert.NotEqual(originalFirstId, duplicated.Children[0].Id);
        Assert.NotEqual(originalSecondId, duplicated.Children[1].Id);
        Assert.Equal(originalFirstId, state.Document.Root.Children[1].Children[0].Id);

        Assert.True(BlockCommands.ResizeColumns(state, new NodePath(2), [0.75d, 0.25d]));
        Assert.Equal(new[] { 0.25d, 0.75d }, ColumnLayout.ResolveWidths(state.Document.Root.Children[1]));
        Assert.Equal(new[] { 0.75d, 0.25d }, ColumnLayout.ResolveWidths(state.Document.Root.Children[2]));
    }

    [Fact]
    public void MovingColumnListPreservesStoredWidths()
    {
        var state = new EditorState(ColumnDocument());
        Assert.True(BlockCommands.ResizeColumns(state, new NodePath(1), [0.3d, 0.7d]));
        var listNode = state.Document.Root.Children[1];

        Assert.True(BlockCommands.MoveBlock(state, new NodePath(1), new NodePath(0), before: true));

        var moved = state.Document.Root.Children[0];
        Assert.Equal(listNode.Id, moved.Id);
        Assert.Equal(new[] { 0.3d, 0.7d }, ColumnLayout.ResolveWidths(moved));
        Assert.Equal(
            new[] { 0.3d, 0.7d },
            ColumnLayout.ResolveWidths(DocumentXml.Deserialize(DocumentXml.Serialize(state.Document)).Root.Children[0]));
    }
}
