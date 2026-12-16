using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InputSessionMappingTests
{
    private static Document NestedDocumentWithEmptyBlocks()
    {
        return new Document(new Node(
            BlockTypes.Page,
            delta: TextDelta.FromPlainText("root ignored"),
            children:
            [
                new Node(
                    BlockTypes.BulletedList,
                    delta: TextDelta.FromPlainText("A"),
                    children:
                    [
                        new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("A1")),
                    ]),
                new Node(BlockTypes.Divider),
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("B")),
                new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            ]));
    }

    [Fact]
    public void ConstructorFlattensTextBlocksInDocumentOrderWithSeparatorsAndEmptyBlocks()
    {
        var state = new EditorState(NestedDocumentWithEmptyBlocks());
        var session = new InputSession(state);

        Assert.Equal("A\nA1\nB\n", session.Text);
        Assert.Equal(7, session.Text.Length);
        Assert.Equal(4, session.Segments.Count);

        Assert.Equal(new NodePath(0), session.Segments[0].Path);
        Assert.Equal(0, session.Segments[0].FlatStart);
        Assert.Equal(1, session.Segments[0].Length);
        Assert.Equal("A", session.Segments[0].Text);

        Assert.Equal(new NodePath(0, 0), session.Segments[1].Path);
        Assert.Equal(2, session.Segments[1].FlatStart);
        Assert.Equal(2, session.Segments[1].Length);
        Assert.Equal("A1", session.Segments[1].Text);

        Assert.Equal(new NodePath(2), session.Segments[2].Path);
        Assert.Equal(5, session.Segments[2].FlatStart);
        Assert.Equal(1, session.Segments[2].Length);
        Assert.Equal("B", session.Segments[2].Text);

        Assert.Equal(new NodePath(3), session.Segments[3].Path);
        Assert.Equal(7, session.Segments[3].FlatStart);
        Assert.Equal(0, session.Segments[3].Length);
        Assert.Equal(string.Empty, session.Segments[3].Text);
        Assert.Equal(7, session.Segments[3].FlatEnd);
    }

    [Fact]
    public void ToFlatOffsetMapsTextBlocksAndClampsOffsetsAndRejectsOtherPaths()
    {
        var session = new InputSession(new EditorState(NestedDocumentWithEmptyBlocks()));

        Assert.Equal(0, session.ToFlatOffset(new DocumentPosition(new NodePath(0), 0)));
        Assert.Equal(1, session.ToFlatOffset(new DocumentPosition(new NodePath(0), 99)));
        Assert.Equal(3, session.ToFlatOffset(new DocumentPosition(new NodePath(0, 0), 1)));
        Assert.Equal(5, session.ToFlatOffset(new DocumentPosition(new NodePath(2), 0)));
        Assert.Equal(7, session.ToFlatOffset(new DocumentPosition(new NodePath(3), 0)));
        Assert.Equal(-1, session.ToFlatOffset(new DocumentPosition(NodePath.Root, 0)));
        Assert.Equal(-1, session.ToFlatOffset(new DocumentPosition(new NodePath(1), 0)));
        Assert.Equal(-1, session.ToFlatOffset(new DocumentPosition(new NodePath(9), 0)));
    }

    [Fact]
    public void FromFlatOffsetMapsContentSeparatorsAndClampsOutOfRange()
    {
        var session = new InputSession(new EditorState(NestedDocumentWithEmptyBlocks()));

        Assert.Equal(new DocumentPosition(new NodePath(0), 0), session.FromFlatOffset(0));
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), session.FromFlatOffset(1));
        Assert.Equal(new DocumentPosition(new NodePath(0, 0), 0), session.FromFlatOffset(2));
        Assert.Equal(new DocumentPosition(new NodePath(0, 0), 2), session.FromFlatOffset(4));
        Assert.Equal(new DocumentPosition(new NodePath(2), 0), session.FromFlatOffset(5));
        Assert.Equal(new DocumentPosition(new NodePath(2), 1), session.FromFlatOffset(6));
        Assert.Equal(new DocumentPosition(new NodePath(3), 0), session.FromFlatOffset(7));
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), session.FromFlatOffset(-5));
        Assert.Equal(new DocumentPosition(new NodePath(3), 0), session.FromFlatOffset(999));
    }

    [Fact]
    public void EmptyBlockBoundariesMapDeterministically()
    {
        var state = new EditorState(InputTestHelpers.Page(
            InputTestHelpers.Paragraph(string.Empty),
            InputTestHelpers.Paragraph(string.Empty),
            InputTestHelpers.Paragraph(string.Empty)));
        var session = new InputSession(state);

        Assert.Equal("\n\n", session.Text);
        Assert.Equal(3, session.Segments.Count);
        Assert.Equal(0, session.Segments[0].FlatStart);
        Assert.Equal(1, session.Segments[1].FlatStart);
        Assert.Equal(2, session.Segments[2].FlatStart);

        for (var flat = 0; flat <= 2; flat++)
        {
            var position = session.FromFlatOffset(flat);
            Assert.Equal(new NodePath(flat), position.Path);
            Assert.Equal(0, position.Offset);
            Assert.Equal(flat, session.ToFlatOffset(position));
        }

        var mixed = new InputSession(new EditorState(InputTestHelpers.Page(
            InputTestHelpers.Paragraph("A"),
            InputTestHelpers.Paragraph(string.Empty),
            InputTestHelpers.Paragraph("B"))));
        Assert.Equal("A\n\nB", mixed.Text);
        Assert.Equal(4, mixed.Text.Length);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), mixed.FromFlatOffset(1));
        Assert.Equal(new DocumentPosition(new NodePath(1), 0), mixed.FromFlatOffset(2));
        Assert.Equal(new DocumentPosition(new NodePath(2), 0), mixed.FromFlatOffset(3));
        Assert.Equal(new DocumentPosition(new NodePath(2), 1), mixed.FromFlatOffset(4));
        for (var flat = 0; flat <= mixed.Text.Length; flat++)
        {
            var roundTrip = mixed.ToFlatOffset(mixed.FromFlatOffset(flat));
            Assert.Equal(flat, roundTrip);
        }
    }

    [Fact]
    public void PositionRoundTripsForEveryBlockBoundaryOffset()
    {
        var session = new InputSession(new EditorState(NestedDocumentWithEmptyBlocks()));
        foreach (var segment in session.Segments)
        {
            for (var offset = 0; offset <= segment.Length; offset++)
            {
                var position = new DocumentPosition(segment.Path, offset);
                var flat = session.ToFlatOffset(position);
                Assert.Equal(segment.FlatStart + offset, flat);
                Assert.Equal(position, session.FromFlatOffset(flat));
            }
        }
    }

    [Fact]
    public void SelectionFlatOffsetsMapCollapsedAndCrossBlockSelections()
    {
        var document = InputTestHelpers.Page(
            InputTestHelpers.Paragraph("Hello"),
            new Node(BlockTypes.Divider),
            InputTestHelpers.Paragraph("World"));
        var collapsed = new InputSession(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 2))));
        Assert.Equal("Hello\nWorld", collapsed.Text);
        Assert.Equal(8, collapsed.SelectionStart);
        Assert.Equal(8, collapsed.SelectionEnd);

        var range = new InputSession(new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 2),
                new DocumentPosition(new NodePath(2), 3))));
        Assert.Equal(2, range.SelectionStart);
        Assert.Equal(9, range.SelectionEnd);

        var withoutSelection = new InputSession(new EditorState(document));
        Assert.Equal(0, withoutSelection.SelectionStart);
        Assert.Equal(0, withoutSelection.SelectionEnd);
    }

    [Fact]
    public void RefreshRebuildsMapAfterExternalDocumentChanges()
    {
        var state = new EditorState(InputTestHelpers.Page(InputTestHelpers.Paragraph("One")));
        var session = new InputSession(state);
        Assert.Equal("One", session.Text);
        Assert.Equal(1, session.ToFlatOffset(new DocumentPosition(new NodePath(0), 1)));

        state.SetCaret(new DocumentPosition(new NodePath(0), 3));
        Assert.True(TextEditingCommands.InsertNewline(state));
        Assert.True(TextEditingCommands.InsertText(state, "Two"));
        Assert.Equal("One", session.Text);

        session.Refresh();

        Assert.Equal("One\nTwo", session.Text);
        Assert.Equal(2, session.Segments.Count);
        Assert.Equal(7, session.SelectionStart);
        Assert.Equal(4, session.ToFlatOffset(new DocumentPosition(new NodePath(1), 0)));
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), session.FromFlatOffset(3));
        Assert.Equal(new DocumentPosition(new NodePath(1), 0), session.FromFlatOffset(4));
    }

    [Fact]
    public void DocumentWithoutTextBlocksProducesEmptySafeSession()
    {
        var dividerOnly = new Document(new Node(BlockTypes.Page, children: [new Node(BlockTypes.Divider)]));
        var session = new InputSession(new EditorState(dividerOnly));

        Assert.Equal(string.Empty, session.Text);
        Assert.Empty(session.Segments);
        Assert.Equal(0, session.SelectionStart);
        Assert.Equal(0, session.SelectionEnd);
        Assert.Equal(-1, session.ToFlatOffset(new DocumentPosition(NodePath.Root, 0)));
        Assert.Equal(new DocumentPosition(NodePath.Root, 0), session.FromFlatOffset(0));
        Assert.Equal(new DocumentPosition(NodePath.Root, 0), session.FromFlatOffset(-3));
        Assert.Equal(new DocumentPosition(NodePath.Root, 0), session.FromFlatOffset(10));
        var blank = new InputSession(EditorState.Blank(withInitialText: false));
        Assert.Equal(string.Empty, blank.Text);
        Assert.Empty(blank.Segments);
    }

    [Fact]
    public void SurrogatePairsUseUtf16CodeUnitOffsets()
    {
        var document = InputTestHelpers.Page(InputTestHelpers.Paragraph("a😀b"));
        var state = new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 3)));
        var session = new InputSession(state);

        Assert.Equal(4, session.Text.Length);
        Assert.Equal("😀", session.Text.Substring(1, 2));
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), session.FromFlatOffset(3));
        Assert.Equal(3, session.SelectionStart);
        Assert.Equal(3, session.ToFlatOffset(new DocumentPosition(new NodePath(0), 3)));
    }
}
