using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class TableContentEditableCommandsTests
{
    private static Node Cell(int row, int column, string text, string? id = null, Attributes? attributes = null)
    {
        var cellAttributes = (attributes ?? Attributes.Empty)
            .Set(AttributeKeys.RowPosition, AttributeValue.From(row))
            .Set(AttributeKeys.ColPosition, AttributeValue.From(column));
        return new Node(
            BlockTypes.TableCell,
            cellAttributes,
            children:
            [
                new Node(
                    BlockTypes.Paragraph,
                    delta: TextDelta.FromPlainText(text),
                    id: $"paragraph-{row}-{column}"),
            ],
            id: id ?? $"cell-{row}-{column}");
    }

    private static Node Table(int rows, int columns, params Node[] cells)
    {
        return new Node(
            BlockTypes.Table,
            Attributes.Empty
                .Set(AttributeKeys.ColsLen, AttributeValue.From(columns))
                .Set(AttributeKeys.RowsLen, AttributeValue.From(rows)),
            children: cells,
            id: "table-id");
    }

    private static Node DefaultTable(bool nonEditable = false)
    {
        var cells = new Node[4];
        var texts = new[] { "A", "B", "C", "D" };
        for (var index = 0; index < cells.Length; index++)
        {
            cells[index] = Cell(index / 2, index % 2, texts[index]);
        }

        var table = Table(2, 2, cells);
        return nonEditable
            ? table.WithAttributes(table.Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(false)))
            : table;
    }

    private static NodePath CellPath(int row, int column) => new(0, row * 2 + column);

    private static NodePath CellParagraphPath(int row, int column) => CellPath(row, column).Append(0);

    private static EditorState StateAt(Document document, NodePath path, int offset)
    {
        return new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    [Fact]
    public void SetCellContentEditableLocksOnlyTargetCellPreservesNodeStateAndUndoesInOneStep()
    {
        var cellWithAttrs = Cell(
            0,
            1,
            "hello",
            id: "target-cell",
            attributes: Attributes.Empty.Set("customMeta", "keep"));
        var document = new Document(
            new Node(
                BlockTypes.Page,
                children:
                [
                    Table(
                        2,
                        2,
                        Cell(0, 0, "A"),
                        cellWithAttrs,
                        Cell(1, 0, "C"),
                        Cell(1, 1, "D")),
                ]));
        var state = StateAt(document, CellParagraphPath(0, 1), 2);
        Assert.True(FormattingCommands.ToggleBold(state));
        var pending = state.PendingMarks;
        var selection = state.Selection;
        var beforeCell = state.Document.GetNode(CellPath(0, 1));
        var beforeParagraph = state.Document.GetNode(CellParagraphPath(0, 1));
        var unrelatedBefore = beforeCell.Attributes.Remove(AttributeKeys.ContentEditable);

        Assert.True(TableCommands.SetCellContentEditable(state, new NodePath(0), 0, 1, false));

        var lockedCell = state.Document.GetNode(CellPath(0, 1));
        var lockedParagraph = state.Document.GetNode(CellParagraphPath(0, 1));
        Assert.Equal("target-cell", lockedCell.Id);
        Assert.Equal(beforeCell.Children.Count, lockedCell.Children.Count);
        Assert.Equal(beforeParagraph.Id, lockedParagraph.Id);
        Assert.Equal("hello", lockedParagraph.Delta!.PlainText);
        Assert.Equal(unrelatedBefore, lockedCell.Attributes.Remove(AttributeKeys.ContentEditable));
        Assert.False(lockedCell.Attributes.GetBool(AttributeKeys.ContentEditable, defaultValue: true));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 1)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellParagraphPath(0, 1)));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 0)));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(pending, state.PendingMarks);
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(0), 0, 1, false));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(TableCommands.ToggleCellContentEditable(state, new NodePath(0), 0, 1));
        var unlockedCell = state.Document.GetNode(CellPath(0, 1));
        Assert.False(unlockedCell.Attributes.ContainsKey(AttributeKeys.ContentEditable));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 1)));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(pending, state.PendingMarks);
        Assert.Equal(2, state.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 1)));
        Assert.True(state.Redo());
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 1)));
    }

    [Fact]
    public void CellPathOverloadResolvesCellOrDescendantAndRejectsInvalidPaths()
    {
        var document = new Document(
            new Node(BlockTypes.Page, children: [DefaultTable(), new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("outside"))]));
        var state = StateAt(document, CellParagraphPath(0, 1), 0);

        Assert.True(TableCommands.SetCellContentEditable(state, CellPath(0, 1), false));
        var cell = state.Document.GetNode(CellPath(0, 1));
        Assert.False(cell.Attributes.GetBool(AttributeKeys.ContentEditable, defaultValue: true));
        Assert.False(state.Document.GetNode(CellParagraphPath(0, 1)).Attributes.ContainsKey(AttributeKeys.ContentEditable));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(TableCommands.ToggleCellContentEditable(state, CellParagraphPath(0, 1)));
        Assert.False(state.Document.GetNode(CellPath(0, 1)).Attributes.ContainsKey(AttributeKeys.ContentEditable));
        Assert.Equal(2, state.History.UndoCount);

        Assert.False(TableCommands.SetCellContentEditable(state, NodePath.Root, false));
        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(0), false));
        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(0, 1, 0), true));
        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(0, 99), false));
        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(1), false));
        Assert.False(TableCommands.ToggleCellContentEditable(state, NodePath.Root));
        Assert.False(TableCommands.ToggleCellContentEditable(state, new NodePath(0)));
        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(0), -1, 0, false));
        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(0), 0, 2, false));
        Assert.False(TableCommands.ToggleCellContentEditable(state, new NodePath(0), 2, 0));
        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(1), false));
        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(0), 0, 1, true));
        Assert.Equal(2, state.History.UndoCount);
    }

    [Fact]
    public void NonEditableTableCellCanBeReenabledAsExplicitTrueIslandAndUndoesEvenWhenAncestorLocked()
    {
        var table = DefaultTable(nonEditable: true);
        var document = new Document(new Node(BlockTypes.Page, children: [table]));
        var state = StateAt(document, CellParagraphPath(1, 1), 0);

        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(1, 1)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellParagraphPath(1, 1)));
        Assert.False(ContentEditablePolicy.IsSelectionContentEditable(state.Document, state.Selection));

        Assert.True(TableCommands.ToggleCellContentEditable(state, new NodePath(0), 1, 1));

        var islandCell = state.Document.GetNode(CellPath(1, 1));
        Assert.True(islandCell.Attributes.GetBool(AttributeKeys.ContentEditable));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(1, 1)));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellParagraphPath(1, 1)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.True(ContentEditablePolicy.IsSelectionContentEditable(state.Document, state.Selection));
        Assert.True(TextEditingCommands.InsertText(state, "!"));
        Assert.Equal("!D", state.Document.GetNode(CellParagraphPath(1, 1)).Delta!.PlainText);
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal("D", state.Document.GetNode(CellParagraphPath(1, 1)).Delta!.PlainText);
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(1, 1)));

        Assert.True(state.Undo());
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(1, 1)));
        Assert.False(state.Document.GetNode(CellPath(1, 1)).Attributes.ContainsKey(AttributeKeys.ContentEditable));
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(state.Redo());
        Assert.True(state.Document.GetNode(CellPath(1, 1)).Attributes.GetBool(AttributeKeys.ContentEditable));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(1, 1)));

        Assert.False(TableCommands.SetCellContentEditable(state, new NodePath(0), 1, 1, true));
        Assert.True(TableCommands.SetCellContentEditable(state, new NodePath(0), 1, 1, false));
        var lockedAgain = state.Document.GetNode(CellPath(1, 1));
        Assert.False(lockedAgain.Attributes.GetBool(AttributeKeys.ContentEditable, defaultValue: true));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(1, 1)));

        Assert.True(TableCommands.ToggleCellContentEditable(state, CellPath(1, 1)));
        Assert.True(state.Document.GetNode(CellPath(1, 1)).Attributes.GetBool(AttributeKeys.ContentEditable));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(1, 1)));
    }

    [Fact]
    public void NonEditablePageAllowsExplicitTrueCellIslandAndPreservesUndoRedo()
    {
        var document = new Document(
            new Node(
                BlockTypes.Page,
                Attributes.Empty.Set(AttributeKeys.ContentEditable, AttributeValue.From(false)),
                children: [DefaultTable()]));
        var state = StateAt(document, CellParagraphPath(0, 0), 1);

        Assert.True(TableCommands.SetCellContentEditable(state, new NodePath(0), 0, 0, true));
        Assert.True(state.Document.GetNode(CellPath(0, 0)).Attributes.GetBool(AttributeKeys.ContentEditable));
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellParagraphPath(0, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 1)));
        Assert.True(TextEditingCommands.InsertText(state, "X"));
        Assert.Equal("AX", state.Document.GetNode(CellParagraphPath(0, 0)).Delta!.PlainText);

        Assert.True(state.Undo());
        Assert.Equal("A", state.Document.GetNode(CellParagraphPath(0, 0)).Delta!.PlainText);
        Assert.True(state.Undo());
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellParagraphPath(0, 0)));
        Assert.True(state.Redo());
        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 0)));
    }

    [Fact]
    public void LockedCellRejectsTypingImeFormattingAndTableStructuralEditsButToggleAndUndoRedoWork()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [DefaultTable()]));
        var state = StateAt(document, CellParagraphPath(0, 0), 1);
        Assert.True(TableCommands.SetCellContentEditable(state, new NodePath(0), 0, 0, false));
        var lockedDocument = state.Document;
        var lockedSelection = state.Selection;
        var lockedHistory = state.History.UndoCount;

        Assert.False(TextEditingCommands.InsertText(state, "x"));
        Assert.False(TextEditingCommands.InsertNewline(state));
        Assert.False(TextEditingCommands.DeleteBackward(state));
        Assert.False(TextEditingCommands.DeleteForward(state));
        Assert.False(FormattingCommands.ToggleBold(state));
        Assert.False(BlockCommands.SetBlockTypeAt(state, CellParagraphPath(0, 0), BlockTypes.Heading));
        var session = new InputSession(state);
        Assert.False(session.Replace(0, 0, "x", isComposing: false));
        Assert.False(session.Preedit("x"));
        Assert.False(session.Commit("x"));
        Assert.False(TableCommands.AddRow(state, new NodePath(0)));
        Assert.False(TableCommands.AddColumn(state, new NodePath(0)));
        Assert.False(TableCommands.DeleteRow(state, new NodePath(0), 1));
        Assert.False(TableCommands.DeleteColumn(state, new NodePath(0), 1));
        Assert.False(TableCommands.MoveRow(state, new NodePath(0), 0, 1));
        Assert.False(TableCommands.ClearRowContents(state, new NodePath(0), 0));
        Assert.False(TableCommands.ClearColumnContents(state, new NodePath(0), 1));
        Assert.False(TableCommands.SetHeaderRow(state, new NodePath(0), true));
        Assert.False(BlockCommands.DeleteBlock(state, CellPath(0, 0)));
        Assert.False(TableCommands.DeleteTable(state, CellPath(0, 0)));
        Assert.Same(lockedDocument, state.Document);
        Assert.Equal(lockedSelection, state.Selection);
        Assert.Equal(lockedHistory, state.History.UndoCount);

        state.SetCaret(new DocumentPosition(CellParagraphPath(0, 1), 0));
        Assert.True(TextEditingCommands.InsertText(state, "Y"));
        Assert.Equal("YB", state.Document.GetNode(CellParagraphPath(0, 1)).Delta!.PlainText);
        var afterOtherCellEdit = state.Document;

        Assert.True(state.Undo());
        Assert.Same(lockedDocument, state.Document);
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, CellPath(0, 0)));
        Assert.True(state.Redo());
        Assert.Same(afterOtherCellEdit, state.Document);

        Assert.True(TableCommands.ToggleCellContentEditable(state, new NodePath(0), 0, 0));
        state.SetCaret(new DocumentPosition(CellParagraphPath(0, 0), 1));
        Assert.True(TextEditingCommands.InsertText(state, "Z"));
        Assert.Equal("AZ", state.Document.GetNode(CellParagraphPath(0, 0)).Delta!.PlainText);
        Assert.True(TableCommands.ClearRowContents(state, new NodePath(0), 1));
    }
}
