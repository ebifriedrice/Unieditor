using System.Text.Json.Nodes;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ColumnResizeJsonTests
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

        var json = DocumentJson.Serialize(state.Document);
        Assert.Contains("\"width\":0.25", json);
        Assert.Contains("\"width\":0.75", json);

        var parsed = JsonNode.Parse(json)!;
        var columns = parsed["document"]!["children"]![1]!["children"]!.AsArray();
        Assert.Equal(0.25d, columns[0]!["data"]!["width"]!.GetValue<double>());
        Assert.Equal(0.75d, columns[1]!["data"]!["width"]!.GetValue<double>());

        var reloaded = DocumentJson.Deserialize(json);
        var reloadedList = reloaded.Root.Children[1];
        Assert.Equal(new[] { 0.25d, 0.75d }, ColumnLayout.ResolveWidths(reloadedList));
        Assert.Equal("left", reloadedList.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal("right", reloadedList.Children[1].Children[0].Delta!.PlainText);

        var reloadedState = new EditorState(
            reloaded,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 1)));
        Assert.True(BlockCommands.ResetColumnWidths(reloadedState, new NodePath(1)));
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(reloadedState.Document.Root.Children[1]));
        var resetJson = DocumentJson.Serialize(reloadedState.Document);
        Assert.DoesNotContain("\"width\"", resetJson);
    }

    [Fact]
    public void RawDocumentJsonWidthsAreNormalizedDuringResolution()
    {
        const string json = """
            {"document":{"type":"page","children":[{"type":"column_list","children":[{"type":"column","data":{"width":1},"children":[{"type":"paragraph","data":{"delta":[{"insert":"a"}]}}]},{"type":"column","data":{"width":3},"children":[{"type":"paragraph","data":{"delta":[{"insert":"b"}]}}]}]}]}}
            """;
        var document = DocumentJson.Deserialize(json);
        Assert.Equal(new[] { 0.25d, 0.75d }, ColumnLayout.ResolveWidths(document.Root.Children[0]));

        const string malformed = """
            {"document":{"type":"page","children":[{"type":"column_list","children":[{"type":"column","data":{"width":"wide"},"children":[{"type":"paragraph","data":{"delta":[{"insert":"a"}]}}]},{"type":"column","data":{"width":0},"children":[{"type":"paragraph","data":{"delta":[{"insert":"b"}]}}]}]}]}}
            """;
        var malformedDocument = DocumentJson.Deserialize(malformed);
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
            ColumnLayout.ResolveWidths(DocumentJson.Deserialize(DocumentJson.Serialize(state.Document)).Root.Children[0]));
    }
}
