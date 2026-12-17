using System.Text.Json.Nodes;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ContentEditableCommandGuardsTests
{
    private static Attributes NonEditableAttributes(Attributes? attributes = null)
    {
        return (attributes ?? Attributes.Empty).Set(AttributeKeys.ContentEditable, false);
    }

    private static Node Paragraph(
        string text,
        bool? contentEditable = null,
        string? id = null,
        Attributes? extra = null)
    {
        var attributes = extra ?? Attributes.Empty;
        if (contentEditable.HasValue)
        {
            attributes = attributes.Set(AttributeKeys.ContentEditable, contentEditable.Value);
        }

        return new Node(BlockTypes.Paragraph, attributes, TextDelta.FromPlainText(text), id: id);
    }

    private static Node NonEditable(Node node)
    {
        return node.WithAttributes(NonEditableAttributes(node.Attributes));
    }

    private static Node EditableOverride(Node node, bool editable = true)
    {
        return node.WithAttributes(node.Attributes.Set(AttributeKeys.ContentEditable, editable));
    }

    private static EditorState Collapsed(Document document, NodePath path, int offset)
    {
        return new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    private static EditorState Ranged(
        Document document,
        NodePath startPath,
        int startOffset,
        NodePath endPath,
        int endOffset)
    {
        return new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(startPath, startOffset),
                new DocumentPosition(endPath, endOffset)));
    }

    private static Node ColumnListWithNonEditableDescendant()
    {
        var nonEditableLeaf = Paragraph("non-editable leaf", contentEditable: false, id: "non-editable-leaf");
        var editableLeaf = Paragraph("editable leaf", id: "editable-leaf");
        var nonEditableColumn = new Node(
            BlockTypes.Column,
            Attributes.Empty.Set(AttributeKeys.ColumnWidth, JsonValue.Create(0.5)),
            children: [nonEditableLeaf],
            id: "non-editable-column");
        var editableColumn = new Node(
            BlockTypes.Column,
            Attributes.Empty.Set(AttributeKeys.ColumnWidth, JsonValue.Create(0.5)),
            children: [editableLeaf],
            id: "editable-column");
        return new Node(
            BlockTypes.ColumnList,
            children: [nonEditableColumn, editableColumn],
            id: "column-list");
    }

    [Fact]
    public void NonEditableTextBlockRejectsEditingFormattingAndShortcutsWithoutMutation()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("abc", contentEditable: false, id: "non-editable"),
            Paragraph("def", id: "editable"),
        ]));
        var state = Collapsed(document, new NodePath(0), 1);
        var documentBefore = state.Document;
        var selectionBefore = state.Selection;
        var pendingBefore = state.PendingMarks;

        Assert.False(TextEditingCommands.InsertText(state, "x"));
        Assert.False(TextEditingCommands.InsertMultilineText(state, "x\ny"));
        Assert.False(TextEditingCommands.InsertNewline(state));
        Assert.False(TextEditingCommands.InsertSoftLineBreak(state));
        Assert.False(TextEditingCommands.ReplaceRange(
            state,
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(0), 1),
            "x"));
        Assert.False(TextEditingCommands.DeleteBackward(state));
        Assert.False(TextEditingCommands.DeleteForward(state));
        Assert.False(TextEditingCommands.DeleteBackwardWord(state));
        Assert.False(TextEditingCommands.DeleteForwardWord(state));

        Assert.Same(documentBefore, state.Document);
        Assert.Equal(selectionBefore, state.Selection);
        Assert.Equal(pendingBefore, state.PendingMarks);
        Assert.Equal(0, state.History.UndoCount);

        state.SetSelection(new DocumentSelection(new NodePath(0), 0, 2));
        var selectedDocument = state.Document;
        Assert.False(TextEditingCommands.InsertText(state, "X"));
        Assert.False(TextEditingCommands.DeleteSelection(state));
        Assert.False(FormattingCommands.ToggleBold(state));
        Assert.False(FormattingCommands.SetLink(state, "https://example.com"));
        Assert.False(FormattingCommands.SetTextColor(state, "#ff0000"));
        Assert.False(FormattingCommands.SetBackgroundColor(state, "#ffee00"));
        Assert.False(FormattingCommands.SetAlignment(state, "center"));
        Assert.False(FormattingCommands.SetTextDirection(state, "rtl"));
        Assert.False(FormattingCommands.ClearFormatting(state));
        Assert.False(FormattingCommands.ToggleBold(state, true));

        Assert.Same(selectedDocument, state.Document);
        Assert.True(state.PendingMarks.IsEmpty);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void NonEditableParagraphBlockRejectsMarkdownShortcutAndInputSessionMutations()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("-", contentEditable: false),
        ]));
        var state = Collapsed(document, new NodePath(0), 1);
        var documentBefore = state.Document;

        Assert.False(TextEditingCommands.InsertText(state, " "));
        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, " "));
        var context = new CharacterShortcutContext(state, " ");
        Assert.False(new BlockPrefixShortcutRule().TryHandle(context));
        Assert.Same(documentBefore, state.Document);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
        Assert.Equal("-", state.Document.Root.Children[0].Delta!.PlainText);

        var session = new InputSession(state);
        Assert.False(session.Replace(0, 0, "x", isComposing: false));
        Assert.False(session.Preedit("x"));
        Assert.False(session.Commit("x"));
        Assert.Same(documentBefore, state.Document);
        Assert.Equal(0, state.History.UndoCount);
    }

    [Fact]
    public void ExplicitTrueDescendantAllowsTextEditingButRejectsStructuralChanges()
    {
        var island = Paragraph("island", contentEditable: true);
        var nonEditableColumn = new Node(
            BlockTypes.Column,
            NonEditableAttributes(),
            children: [island]);
        var document = new Document(new Node(BlockTypes.Page, children: [nonEditableColumn]));
        var state = Collapsed(document, new NodePath(0, 0), 3);
        var before = state.Document;

        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.True(TextEditingCommands.InsertText(state, "!"));
        Assert.Equal("isl!and", state.Document.GetNode(new NodePath(0, 0)).Delta!.PlainText);
        state.SetSelection(new DocumentSelection(new NodePath(0, 0), 0, 3));
        Assert.True(FormattingCommands.ToggleBold(state));
        Assert.True(TextEditingCommands.DeleteSelection(state));
        Assert.Equal("!and", state.Document.GetNode(new NodePath(0, 0)).Delta!.PlainText);

        state.SetCaret(new DocumentPosition(new NodePath(0, 0), 1));
        var afterText = state.Document;
        Assert.False(TextEditingCommands.InsertNewline(state));
        Assert.False(TextEditingCommands.InsertMultilineText(state, "a\nb"));
        Assert.False(BlockCommands.InsertBlockAfter(state, new NodePath(0, 0), BlockTypes.Paragraph).HasValue);
        Assert.False(BlockCommands.DuplicateBlock(state, new NodePath(0, 0)));
        Assert.False(BlockCommands.DeleteBlock(state, new NodePath(0, 0)));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(0, 0), new NodePath(0), before: true));
        Assert.Same(afterText, state.Document);
    }

    [Fact]
    public void SelectionSpanningEditableAndNonEditableBlocksRejectsWholeOperationButCopyWorks()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("one"),
            Paragraph("two", contentEditable: false),
            Paragraph("three"),
        ]));
        var state = Ranged(document, new NodePath(0), 1, new NodePath(2), 1);
        var documentBefore = state.Document;

        var payload = ClipboardCommands.Copy(state);
        Assert.NotNull(payload);
        Assert.Equal("ne\ntwo\nt", payload.PlainText);
        Assert.Null(ClipboardCommands.Cut(state));
        Assert.False(ClipboardCommands.Paste(state, payload));
        Assert.False(TextEditingCommands.InsertText(state, "X"));
        Assert.False(TextEditingCommands.DeleteSelection(state));
        Assert.False(TextEditingCommands.DeleteBackward(state));
        Assert.False(TextEditingCommands.InsertNewline(state));
        Assert.False(FormattingCommands.ToggleBold(state));
        Assert.False(FormattingCommands.SetAlignment(state, "center"));
        Assert.False(FormattingCommands.ClearFormatting(state));
        Assert.False(BlockCommands.SetBlockType(state, BlockTypes.Heading));

        Assert.Same(documentBefore, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(
            new DocumentSelection(
                new DocumentPosition(new NodePath(0), 1),
                new DocumentPosition(new NodePath(2), 1)),
            state.Selection);
    }

    [Fact]
    public void NavigationAndSelectionOperationsRemainAllowedInsideNonEditableBlocks()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("abc", contentEditable: false),
            Paragraph("def"),
        ]));
        var state = Collapsed(document, new NodePath(0), 1);
        var documentBefore = state.Document;

        Assert.True(SelectionCommands.MoveRight(state));
        Assert.Equal(new DocumentPosition(new NodePath(0), 2), state.Selection!.Start);
        Assert.True(SelectionCommands.SelectAll(state));
        Assert.True(state.Selection is { IsCollapsed: false });
        var payload = ClipboardCommands.Copy(state);
        Assert.NotNull(payload);
        Assert.Equal("abc\ndef", payload.PlainText);
        Assert.Same(documentBefore, state.Document);
    }

    [Fact]
    public void CrossBlockBoundaryDeletesRejectNonEditableNeighbour()
    {
        var previousNonEditable = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("def", contentEditable: false),
            Paragraph("abc"),
        ]));
        var backwardState = Collapsed(previousNonEditable, new NodePath(1), 0);
        var backwardBefore = backwardState.Document;
        Assert.False(TextEditingCommands.DeleteBackward(backwardState));
        Assert.False(TextEditingCommands.DeleteBackwardWord(backwardState));
        Assert.Same(backwardBefore, backwardState.Document);
        Assert.Equal(0, backwardState.History.UndoCount);

        var nextNonEditable = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("abc"),
            Paragraph("def", contentEditable: false),
        ]));
        var forwardState = Collapsed(nextNonEditable, new NodePath(0), 3);
        var forwardBefore = forwardState.Document;
        Assert.False(TextEditingCommands.DeleteForward(forwardState));
        Assert.False(TextEditingCommands.DeleteForwardWord(forwardState));
        Assert.Same(forwardBefore, forwardState.Document);
        Assert.Equal(0, forwardState.History.UndoCount);
    }

    [Fact]
    public void NonEditableBlockRejectsStructuralBlockCommands()
    {
        var todo = new Node(
            BlockTypes.TodoList,
            NonEditableAttributes(),
            TextDelta.FromPlainText("task"));
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("abc", contentEditable: false),
            Paragraph("def"),
            todo,
        ]));
        var state = Collapsed(document, new NodePath(0), 1);
        var documentBefore = state.Document;

        Assert.False(BlockCommands.SetBlockType(state, BlockTypes.Heading));
        Assert.False(BlockCommands.SetBlockTypeAt(state, new NodePath(0), BlockTypes.Heading));
        Assert.False(BlockCommands.ToggleTodo(state, new NodePath(2)));
        Assert.False(BlockCommands.SetBlockAttributes(
            state,
            new NodePath(0),
            Attributes.Empty.Set(AttributeKeys.Align, "center")));
        Assert.Null(BlockCommands.InsertBlockBefore(state, new NodePath(0), BlockTypes.Paragraph));
        Assert.Null(BlockCommands.InsertBlockAfter(state, new NodePath(0), BlockTypes.Paragraph));
        Assert.Null(BlockCommands.InsertBlockAtAnchor(state, new NodePath(0), BlockTypes.Paragraph));
        Assert.Null(BlockCommands.InsertBlockAtSelection(state, BlockTypes.Paragraph));
        Assert.Null(BlockCommands.InsertColumns(state, 2, new NodePath(0)));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(0), new NodePath(1), before: true));
        Assert.False(BlockCommands.DuplicateBlock(state, new NodePath(0)));
        Assert.False(BlockCommands.DeleteBlock(state, new NodePath(0)));
        Assert.False(BlockCommands.Indent(state));
        Assert.False(BlockCommands.Outdent(state));

        Assert.Same(documentBefore, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        state.SetCaret(new DocumentPosition(new NodePath(1), 3));
        var editableDocument = state.Document;
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(1), new NodePath(0), before: true));
        Assert.Same(editableDocument, state.Document);
        Assert.True(TextEditingCommands.InsertText(state, "!"));
        Assert.Equal("def!", state.Document.GetNode(new NodePath(1)).Delta!.PlainText);
    }

    [Fact]
    public void ContainerWithNonEditableDescendantRejectsDeleteMoveResizeAndCloningPreservesMarker()
    {
        var columnList = ColumnListWithNonEditableDescendant();
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            columnList,
            Paragraph("sibling"),
        ]));
        var state = Collapsed(document, new NodePath(0, 1, 0), 2);
        var documentBefore = state.Document;

        Assert.False(BlockCommands.DeleteBlock(state, new NodePath(0)));
        Assert.False(BlockCommands.MoveBlock(state, new NodePath(0), new NodePath(1), before: true));
        Assert.False(BlockCommands.ResizeColumns(state, new NodePath(0), [0.4, 0.6]));
        Assert.False(BlockCommands.ResetColumnWidths(state, new NodePath(0)));
        Assert.False(BlockCommands.SetBlockAttributes(
            state,
            new NodePath(0, 0, 0),
            Attributes.Empty.Set(AttributeKeys.Align, "center")));
        Assert.Same(documentBefore, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        var cloneState = Collapsed(document, new NodePath(0, 0, 0), 1);
        Assert.True(BlockCommands.DuplicateBlock(cloneState, new NodePath(0)));
        var clone = cloneState.Document.GetNode(new NodePath(1));
        Assert.True(ContentEditablePolicy.IsContentEditable(cloneState.Document, new NodePath(1)));
        Assert.False(ContentEditablePolicy.IsContentEditable(cloneState.Document, new NodePath(1, 0, 0)));
        Assert.False(clone.Children[0].Children[0].Attributes.GetBool(AttributeKeys.ContentEditable, true));

        var nonEditableList = NonEditable(columnList);
        var nonEditableDocument = new Document(new Node(BlockTypes.Page, children:
        [
            nonEditableList,
            Paragraph("sibling"),
        ]));
        var nonEditableState = Collapsed(nonEditableDocument, new NodePath(0, 1, 0), 1);
        var nonEditableBefore = nonEditableState.Document;
        Assert.False(ContentEditablePolicy.IsContentEditable(nonEditableState.Document, new NodePath(0, 1, 0)));
        Assert.False(BlockCommands.DeleteBlock(nonEditableState, new NodePath(0, 1)));
        Assert.False(BlockCommands.MoveBlock(nonEditableState, new NodePath(0, 1), new NodePath(1), before: true));
        Assert.Null(BlockCommands.InsertBlockAfter(nonEditableState, new NodePath(0, 1), BlockTypes.Paragraph));
        Assert.False(BlockCommands.SetBlockAttributes(
            nonEditableState,
            new NodePath(0, 1, 0),
            Attributes.Empty.Set(AttributeKeys.Align, "center")));
        Assert.False(BlockCommands.DuplicateBlock(nonEditableState, new NodePath(0, 1)));
        Assert.Same(nonEditableBefore, nonEditableState.Document);
    }

    [Fact]
    public void IndentAndOutdentRespectNonEditableSourceAndTargetParents()
    {
        var nonEditablePreviousDocument = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("previous", contentEditable: false),
            Paragraph("target"),
        ]));
        var indentState = Collapsed(nonEditablePreviousDocument, new NodePath(1), 1);
        var indentBefore = indentState.Document;
        Assert.False(BlockCommands.CanIndent(indentState));
        Assert.False(BlockCommands.Indent(indentState));
        Assert.Same(indentBefore, indentState.Document);

        var nonEditableSourceDocument = new Document(new Node(BlockTypes.Page, children:
        [
            new Node(BlockTypes.ColumnList, children:
            [
                new Node(BlockTypes.Column, children: [Paragraph("inside non-editable column", contentEditable: false)]),
            ]),
        ]));
        var outdentState = Collapsed(nonEditableSourceDocument, new NodePath(0, 0, 0), 1);
        var outdentBefore = outdentState.Document;
        Assert.False(BlockCommands.CanOutdent(outdentState));
        Assert.False(BlockCommands.Outdent(outdentState));
        Assert.Same(outdentBefore, outdentState.Document);

        var nonEditableParentDocument = new Document(new Node(BlockTypes.Page, children:
        [
            new Node(BlockTypes.ColumnList, children:
            [
                new Node(
                    BlockTypes.Column,
                    NonEditableAttributes(),
                    children: [Paragraph("inside", contentEditable: true)]),
            ]),
        ]));
        var nonEditableParentState = Collapsed(nonEditableParentDocument, new NodePath(0, 0, 0), 1);
        var nonEditableParentBefore = nonEditableParentState.Document;
        Assert.False(BlockCommands.CanOutdent(nonEditableParentState));
        Assert.False(BlockCommands.Outdent(nonEditableParentState));
        Assert.Same(nonEditableParentBefore, nonEditableParentState.Document);
    }

    [Fact]
    public void NonEditableTableRejectsStructureCommandsButNavigationStillMovesCaret()
    {
        var table = NonEditable(TableCommands.CreateTableNode(2, 2));
        var document = new Document(new Node(BlockTypes.Page, children: [table]));
        var state = Collapsed(document, new NodePath(0, 0, 0), 0);
        var before = state.Document;

        Assert.False(TableCommands.AddRow(state, new NodePath(0)));
        Assert.False(TableCommands.AddColumn(state, new NodePath(0)));
        Assert.False(TableCommands.DeleteRow(state, new NodePath(0), 0));
        Assert.False(TableCommands.DeleteColumn(state, new NodePath(0), 0));
        Assert.False(TableCommands.DeleteTable(state, new NodePath(0)));
        Assert.False(TableCommands.SetHeaderRow(state, new NodePath(0), true));
        Assert.False(TableCommands.SetHeaderColumn(state, new NodePath(0), true));
        Assert.False(TableCommands.ToggleHeaderRow(state, new NodePath(0)));
        Assert.False(TableCommands.ToggleHeaderColumn(state, new NodePath(0)));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [0.4, 0.6]));
        Assert.False(TableCommands.ResetColumnWidths(state, new NodePath(0)));
        Assert.Null(TableCommands.InsertTable(state, anchorPath: new NodePath(0)));
        Assert.Same(before, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.False(TextEditingCommands.InsertText(state, "x"));

        Assert.True(TableCommands.NavigateCell(state, forward: true));
        Assert.Equal(new NodePath(0, 1, 0), state.Selection!.Start.Path);
        Assert.Same(before, state.Document);

        state.SetCaret(new DocumentPosition(new NodePath(0, 3, 0), 0));
        Assert.True(TableCommands.NavigateCell(state, forward: true));
        Assert.Same(before, state.Document);
        Assert.Equal(4, state.Document.GetNode(new NodePath(0)).Children.Count);
    }

    [Fact]
    public void SingleNonEditableTableCellBlocksTableStructureCommands()
    {
        var table = TableCommands.CreateTableNode(2, 2);
        var cells = table.Children.ToArray();
        cells[0] = NonEditable(cells[0]);
        table = table.WithChildren(cells);
        var document = new Document(new Node(BlockTypes.Page, children: [table]));
        var state = Collapsed(document, new NodePath(0, 1, 0), 0);
        var before = state.Document;

        Assert.False(TableCommands.AddRow(state, new NodePath(0)));
        Assert.False(TableCommands.AddColumn(state, new NodePath(0)));
        Assert.False(TableCommands.DeleteRow(state, new NodePath(0), 1));
        Assert.False(TableCommands.DeleteColumn(state, new NodePath(0), 1));
        Assert.False(TableCommands.SetHeaderRow(state, new NodePath(0), true));
        Assert.False(TableCommands.ResizeColumns(state, new NodePath(0), [0.3, 0.7]));
        Assert.Null(BlockCommands.InsertBlockAtAnchor(state, new NodePath(0, 0), BlockTypes.Paragraph));
        Assert.Same(before, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        var nonEditableCellState = Collapsed(document, new NodePath(0, 0, 0), 0);
        Assert.False(TextEditingCommands.InsertText(nonEditableCellState, "x"));
        Assert.False(FormattingCommands.ToggleBold(nonEditableCellState));
    }

    [Fact]
    public void ExplicitTrueTableCellRemainsEditableInNonEditableTableButStructureIsGuarded()
    {
        var table = NonEditable(TableCommands.CreateTableNode(1, 1));
        var cell = table.Children[0];
        var paragraph = EditableOverride(cell.Children[0]);
        table = table.WithChildren([cell.WithChildren([paragraph])]);
        var document = new Document(new Node(BlockTypes.Page, children: [table]));
        var state = Collapsed(document, new NodePath(0, 0, 0), 0);

        Assert.True(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0, 0, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(state.Document, new NodePath(0)));
        Assert.True(TextEditingCommands.InsertText(state, "x"));
        Assert.Equal("x", state.Document.GetNode(new NodePath(0, 0, 0)).Delta!.PlainText);
        var before = state.Document;
        Assert.False(TableCommands.AddRow(state, new NodePath(0)));
        Assert.Same(before, state.Document);
    }

    [Fact]
    public void PageRootNonEditableRejectsPageOperationsWhileExplicitTrueChildStaysEditable()
    {
        var page = new Node(
            BlockTypes.Page,
            NonEditableAttributes(),
            children: [Paragraph("a"), Paragraph("b"), Paragraph("island", contentEditable: true)]);
        var state = Ranged(new Document(page), new NodePath(0), 0, new NodePath(1), 1);
        var before = state.Document;

        Assert.False(TextEditingCommands.InsertText(state, "x"));
        Assert.False(TextEditingCommands.DeleteSelection(state));
        Assert.False(BlockCommands.DeleteBlock(state, new NodePath(0)));
        Assert.False(BlockCommands.SetBlockType(state, BlockTypes.Heading));
        Assert.Null(BlockCommands.InsertBlockBefore(state, new NodePath(0), BlockTypes.Paragraph));
        var payload = ClipboardCommands.Copy(state);
        Assert.NotNull(payload);
        Assert.Null(ClipboardCommands.Cut(state));
        Assert.False(ClipboardCommands.Paste(state, payload));
        Assert.Same(before, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        state.SetCaret(new DocumentPosition(new NodePath(2), 0));
        Assert.True(TextEditingCommands.InsertText(state, "I"));
        Assert.Equal("Iisland", state.Document.GetNode(new NodePath(2)).Delta!.PlainText);
        Assert.False(BlockCommands.InsertBlockAfter(state, new NodePath(2), BlockTypes.Paragraph).HasValue);

        Assert.True(BlockCommands.SetPageContentEditable(state, true));
        Assert.True(ContentEditablePolicy.IsPageContentEditable(state.Document));
        state.SetCaret(new DocumentPosition(new NodePath(0), 1));
        Assert.True(TextEditingCommands.InsertText(state, "Z"));
        Assert.Equal("aZ", state.Document.GetNode(new NodePath(0)).Delta!.PlainText);
    }
}
