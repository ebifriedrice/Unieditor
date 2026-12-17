using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ScopedSelectAllTests
{
    private static Node Paragraph(string text)
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text));
    }

    private static Node Code(string text)
    {
        return new Node(BlockTypes.Code, delta: TextDelta.FromPlainText(text));
    }

    private static Node Callout(string text)
    {
        return new Node(BlockTypes.Callout, delta: TextDelta.FromPlainText(text));
    }

    private static Node Cell(int row, int column, params Node[] children)
    {
        var attributes = Attributes.Empty
            .Set(AttributeKeys.RowPosition, AttributeValue.From(row))
            .Set(AttributeKeys.ColPosition, AttributeValue.From(column));
        return new Node(BlockTypes.TableCell, attributes, children: children);
    }

    private static Node Table(int rows, int columns, params Node[] cells)
    {
        var attributes = Attributes.Empty
            .Set(AttributeKeys.ColsLen, AttributeValue.From(columns))
            .Set(AttributeKeys.RowsLen, AttributeValue.From(rows));
        return new Node(BlockTypes.Table, attributes, children: cells);
    }

    private static Node Column(params Node[] children)
    {
        return new Node(BlockTypes.Column, children: children);
    }

    private static Node ColumnList(params Node[] columns)
    {
        return new Node(BlockTypes.ColumnList, children: columns);
    }

    private static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    private static EditorState StateAt(Document document, NodePath path, int offset = 0)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    private static DocumentSelection Span(
        NodePath startPath,
        int startOffset,
        NodePath endPath,
        int endOffset)
    {
        return new DocumentSelection(
            new DocumentPosition(startPath, startOffset),
            new DocumentPosition(endPath, endOffset));
    }

    [Fact]
    public void PlainParagraphSelectionStaysDocumentWide()
    {
        var document = Page(Paragraph("Hello"), new Node(BlockTypes.Divider), Paragraph("World"));
        var state = StateAt(document, new NodePath(0), 2);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0), 0, new NodePath(2), 5), state.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), state.SelectionAnchor);
        Assert.False(SelectionCommands.SelectAll(state));
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void TableCellExpandsFromCellToTableToDocument()
    {
        var document = Page(
            Paragraph("Before"),
            Table(
                2,
                2,
                Cell(0, 0, Paragraph("A1")),
                Cell(0, 1, Paragraph("B1"), Paragraph("B2")),
                Cell(1, 0, Paragraph("C1")),
                Cell(1, 1, Paragraph("D1"))),
            Paragraph("After"));
        var state = StateAt(document, new NodePath(1, 1, 0), 1);
        var cellStart = new NodePath(1, 1, 0);
        var cellSecond = new NodePath(1, 1, 1);
        var tableStart = new NodePath(1, 0, 0);
        var tableEnd = new NodePath(1, 3, 0);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(cellStart, 0, cellSecond, 2), state.Selection);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(tableStart, 0, tableEnd, 2), state.Selection);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0), 0, new NodePath(2), 5), state.Selection);

        Assert.False(SelectionCommands.SelectAll(state));
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void CodeBlockExpandsFromCodeToDocument()
    {
        var document = Page(Paragraph("Before"), Code("let x = 1;"), Paragraph("After"));
        var state = StateAt(document, new NodePath(1), 3);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(1), 0, new NodePath(1), 10), state.Selection);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0), 0, new NodePath(2), 5), state.Selection);

        Assert.False(SelectionCommands.SelectAll(state));
    }

    [Fact]
    public void CalloutExpandsFromCalloutToDocument()
    {
        var document = Page(Callout("Note"), Paragraph("Outside"));
        var state = StateAt(document, new NodePath(0), 2);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0), 0, new NodePath(0), 4), state.Selection);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0), 0, new NodePath(1), 7), state.Selection);

        Assert.False(SelectionCommands.SelectAll(state));
    }

    [Fact]
    public void ColumnExpandsFromColumnToColumnListToDocument()
    {
        var document = Page(
            Paragraph("Before"),
            ColumnList(Column(Paragraph("Left")), Column(Paragraph("Right"))),
            Paragraph("After"));
        var state = StateAt(document, new NodePath(1, 0, 0), 2);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(1, 0, 0), 0, new NodePath(1, 0, 0), 4), state.Selection);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(1, 0, 0), 0, new NodePath(1, 1, 0), 5), state.Selection);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0), 0, new NodePath(2), 5), state.Selection);

        Assert.False(SelectionCommands.SelectAll(state));

        state.SetSelection(Span(new NodePath(1, 0, 0), 1, new NodePath(1, 1, 0), 1));
        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(1, 0, 0), 0, new NodePath(1, 1, 0), 5), state.Selection);
    }

    [Fact]
    public void IdenticalOuterScopesAreSkippedWhileExpanding()
    {
        var document = Page(ColumnList(Column(Paragraph("Only"))), Paragraph("Outside"));
        var state = StateAt(document, new NodePath(0, 0, 0), 1);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0, 0, 0), 0, new NodePath(0, 0, 0), 4), state.Selection);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0, 0, 0), 0, new NodePath(1), 7), state.Selection);

        Assert.False(SelectionCommands.SelectAll(state));

        var single = StateAt(Page(Code("only")), new NodePath(0), 2);
        Assert.True(SelectionCommands.SelectAll(single));
        Assert.Equal(Span(new NodePath(0), 0, new NodePath(0), 4), single.Selection);
        Assert.False(SelectionCommands.SelectAll(single));
    }

    [Fact]
    public void ExistingRangeSpanningScopesUsesInnermostContainingScope()
    {
        var document = Page(
            Paragraph("Before"),
            Table(
                2,
                2,
                Cell(0, 0, Paragraph("A1")),
                Cell(0, 1, Paragraph("B1")),
                Cell(1, 0, Paragraph("C1")),
                Cell(1, 1, Paragraph("D1"))),
            Paragraph("After"));
        var state = StateAt(document, new NodePath(1, 0, 0), 1);
        state.SetSelection(Span(new NodePath(1, 0, 0), 1, new NodePath(1, 1, 0), 1));

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(1, 0, 0), 0, new NodePath(1, 3, 0), 2), state.Selection);

        state.SetSelection(Span(new NodePath(1, 2, 0), 1, new NodePath(2), 2));
        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0), 0, new NodePath(2), 5), state.Selection);
    }

    [Fact]
    public void EmptyDocumentAndEmptyTableCellEdgeCases()
    {
        var emptyDocument = new EditorState(EditingTestHelpers.BlankPage());
        Assert.False(SelectionCommands.SelectAll(emptyDocument));
        Assert.Null(emptyDocument.Selection);
        emptyDocument.SelectAll();
        Assert.Null(emptyDocument.Selection);

        var document = Page(
            Table(
                2,
                2,
                Cell(0, 0, Paragraph(string.Empty)),
                Cell(0, 1, Paragraph("B1")),
                Cell(1, 0, Paragraph("C1")),
                Cell(1, 1, Paragraph("D1"))),
            Paragraph("After"));
        var state = StateAt(document, new NodePath(0, 0, 0), 0);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0, 0, 0), 0, new NodePath(0, 3, 0), 2), state.Selection);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0, 0, 0), 0, new NodePath(1), 5), state.Selection);

        Assert.False(SelectionCommands.SelectAll(state));

        var allEmpty = Page(Table(1, 1, Cell(0, 0, Paragraph(string.Empty))));
        var emptyCellState = StateAt(allEmpty, new NodePath(0, 0, 0), 0);
        Assert.False(SelectionCommands.SelectAll(emptyCellState));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
            emptyCellState.Selection);

        var noTextScopes = Page(Table(1, 1, Cell(0, 0)));
        Assert.Null(DocumentText.GetScopeSelection(noTextScopes, new NodePath(0)));
        Assert.Null(DocumentText.GetScopeSelection(noTextScopes, new NodePath(0, 0)));
    }

    [Fact]
    public void ScopedSelectAllDoesNotCreateUndoAndUndoStillWorks()
    {
        var document = Page(Table(1, 1, Cell(0, 0, Paragraph(string.Empty))));
        var state = StateAt(document, new NodePath(0, 0, 0), 0);
        var transaction = state.CreateTransaction();
        transaction.SetDelta(new NodePath(0, 0, 0), TextDelta.FromPlainText("ab"));
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 2)));
        transaction.HistoryKind = HistoryKind.Typing;
        Assert.True(state.Apply(transaction));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(SelectionCommands.SelectAll(state));
        Assert.Equal(Span(new NodePath(0, 0, 0), 0, new NodePath(0, 0, 0), 2), state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal(string.Empty, state.Document.GetNode(new NodePath(0, 0, 0)).Delta!.PlainText);
        Assert.Equal(0, state.History.UndoCount);
        Assert.False(state.CanUndo);

        Assert.True(state.Redo());
        Assert.Equal("ab", state.Document.GetNode(new NodePath(0, 0, 0)).Delta!.PlainText);
    }

    [Fact]
    public void EditorStateSelectAllUsesScopedSelection()
    {
        var document = Page(
            Paragraph("Before"),
            Table(
                1,
                2,
                Cell(0, 0, Paragraph("A")),
                Cell(0, 1, Paragraph("B"))),
            Paragraph("After"));
        var state = StateAt(document, new NodePath(1, 1, 0), 1);

        state.SelectAll();
        Assert.Equal(Span(new NodePath(1, 1, 0), 0, new NodePath(1, 1, 0), 1), state.Selection);

        state.SelectAll();
        Assert.Equal(Span(new NodePath(1, 0, 0), 0, new NodePath(1, 1, 0), 1), state.Selection);
    }
}
