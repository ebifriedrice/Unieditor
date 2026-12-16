using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class EditorFormattingTests
{
    private static Node Paragraph(params (string Text, Attributes? Attributes)[] runs)
    {
        var operations = new List<TextOperation>();
        foreach (var (text, attributes) in runs)
        {
            operations.Add(new TextInsert(text, attributes));
        }

        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromOperations(operations));
    }

    private static Attributes AttributesAt(Node node, int offset)
    {
        var position = 0;
        foreach (var run in node.Delta!.Runs)
        {
            var next = position + run.Text.Length;
            if (offset >= position && offset < next)
            {
                return run.Attributes;
            }

            position = next;
        }

        throw new InvalidOperationException($"No character exists at offset {offset}.");
    }

    [Fact]
    public void ColorWrappersSetRemoveQueryAndUndoOnSelection()
    {
        var document = TestHelpers.Page(Paragraph(("hello", null)));
        var selection = DocumentSelection.Create(new NodePath(0), 0, 5);
        var state = new EditorState(document, selection);
        var editor = new EditorViewModel(state);

        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Null(editor.GetBackgroundColorAtSelection());

        Assert.True(editor.SetTextColor("  #112233  "));
        Assert.Equal("#112233", editor.GetTextColorAtSelection());
        Assert.True(editor.IsTextColorActive("#112233"));
        Assert.True(editor.SetBackgroundColor("  #FDE68A  "));
        Assert.Equal("#FDE68A", editor.GetBackgroundColorAtSelection());
        Assert.True(editor.IsBackgroundColorActive("#fde68a"));
        Assert.Equal(2, state.History.UndoCount);
        Assert.Equal(selection, state.Selection);

        Assert.True(editor.RemoveTextColor());
        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal("#FDE68A", editor.GetBackgroundColorAtSelection());
        Assert.True(editor.RemoveBackgroundColor());
        Assert.Null(editor.GetBackgroundColorAtSelection());
        Assert.False(editor.RemoveTextColor());
        Assert.Equal(4, state.History.UndoCount);

        editor.UndoCommand.Execute(null);
        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal("#FDE68A", editor.GetBackgroundColorAtSelection());

        editor.UndoCommand.Execute(null);
        Assert.Equal("#112233", editor.GetTextColorAtSelection());

        editor.RedoCommand.Execute(null);
        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal("#FDE68A", editor.GetBackgroundColorAtSelection());
        Assert.Equal(selection, state.Selection);
    }

    [Fact]
    public void FormattingWrappersRespectIsEditableForMutationsAndKeepQueriesAvailable()
    {
        var document = TestHelpers.Page(Paragraph(("hello", null)));
        var selection = DocumentSelection.Create(new NodePath(0), 0, 5);
        var state = new EditorState(document, selection);
        var editor = new EditorViewModel(state);

        Assert.True(editor.SetTextColor("red"));
        Assert.True(editor.SetBackgroundColor("yellow"));
        Assert.True(editor.SetAlignment("center"));
        Assert.True(editor.SetTextDirection("rtl"));
        Assert.Equal(4, state.History.UndoCount);

        var documentBefore = state.Document;
        var selectionBefore = state.Selection;
        editor.IsEditable = false;

        Assert.False(editor.SetTextColor("blue"));
        Assert.False(editor.RemoveTextColor());
        Assert.False(editor.SetBackgroundColor("blue"));
        Assert.False(editor.RemoveBackgroundColor());
        Assert.False(editor.SetAlignment("right"));
        Assert.False(editor.SetTextDirection("ltr"));
        Assert.False(editor.ClearFormatting());
        Assert.Same(documentBefore, state.Document);
        Assert.Equal(selectionBefore, state.Selection);
        Assert.Equal(4, state.History.UndoCount);
        Assert.Equal("red", editor.GetTextColorAtSelection());
        Assert.Equal("yellow", editor.GetBackgroundColorAtSelection());
        Assert.Equal("center", editor.GetAlignment());
        Assert.Equal("rtl", editor.GetTextDirection());
        Assert.True(editor.IsTextColorActive("red"));
        Assert.True(editor.IsBackgroundColorActive("yellow"));
        Assert.True(editor.IsAlignmentActive("center"));

        editor.IsEditable = true;
        Assert.True(editor.RemoveTextColor());
        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal(5, state.History.UndoCount);
    }

    [Fact]
    public void AlignmentDirectionAndClearWrappersValidateForwardAndUndo()
    {
        var document = TestHelpers.Page(
            Paragraph(("ab", null)),
            Paragraph(("cd", null)));
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 1),
            new DocumentPosition(new NodePath(1), 1));
        var state = new EditorState(document, selection);
        var editor = new EditorViewModel(state);

        Assert.False(editor.SetAlignment("justify"));
        Assert.False(editor.SetAlignment("left"));
        Assert.False(editor.SetTextDirection("vertical"));
        Assert.False(editor.SetTextDirection(null));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(editor.SetAlignment("CENTER"));
        Assert.Equal("center", editor.GetAlignment());
        Assert.True(editor.IsAlignmentActive("center"));
        Assert.True(editor.SetTextDirection("RTL"));
        Assert.Equal("rtl", editor.GetTextDirection());
        Assert.Equal(2, state.History.UndoCount);
        Assert.True(editor.SetTextColor("red"));
        Assert.True(editor.ClearFormatting());
        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal("center", editor.GetAlignment());
        Assert.Equal("rtl", editor.GetTextDirection());
        Assert.Equal(4, state.History.UndoCount);
        Assert.Equal(selection, state.Selection);

        editor.UndoCommand.Execute(null);
        Assert.Equal("red", editor.GetTextColorAtSelection());
        editor.UndoCommand.Execute(null);
        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal("rtl", editor.GetTextDirection());
        editor.UndoCommand.Execute(null);
        Assert.Null(editor.GetTextDirection());
        Assert.Equal("center", editor.GetAlignment());
        editor.RedoCommand.Execute(null);
        Assert.Equal("rtl", editor.GetTextDirection());
    }

    [Fact]
    public void CollapsedFormattingWrappersUsePendingMarksAndClearPendingOverrides()
    {
        var document = TestHelpers.Page(Paragraph(
            ("A", TestHelpers.Attrs((InlineKeys.FontColor, "red"), (InlineKeys.Bold, true))),
            ("B", null)));
        var path = new NodePath(0);
        var selection = DocumentSelection.Collapsed(new DocumentPosition(path, 1));
        var state = new EditorState(document, selection);
        var editor = new EditorViewModel(state);

        Assert.Equal("red", editor.GetTextColorAtSelection());
        Assert.True(editor.IsTextColorActive("red"));
        Assert.True(editor.SetTextColor("blue"));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal("blue", editor.GetTextColorAtSelection());
        Assert.True(editor.IsTextColorActive("blue"));
        Assert.True(editor.SetBackgroundColor("yellow"));
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal("yellow", editor.GetBackgroundColorAtSelection());

        Assert.True(editor.RemoveTextColor());
        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal(0, state.History.UndoCount);
        Assert.True(editor.ClearFormatting());
        Assert.True(state.PendingMarks.IsEmpty);
        Assert.Same(document, state.Document);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Null(editor.GetBackgroundColorAtSelection());
        Assert.False(editor.ClearFormatting());

        Assert.True(editor.SetAlignment("center"));
        Assert.Equal("center", state.Document.GetNode(path).Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("center", editor.GetAlignment());
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(selection, state.Selection);
        Assert.True(editor.SetTextDirection("rtl"));
        Assert.Equal("rtl", state.Document.GetNode(path).Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("rtl", editor.GetTextDirection());
        Assert.Equal(2, state.History.UndoCount);
    }

    [Fact]
    public void FormattingQueriesReturnNullWhenSelectionIsMissing()
    {
        var document = TestHelpers.Page(Paragraph(("hello", null)));
        var state = new EditorState(document, selection: null);
        var editor = new EditorViewModel(state);

        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Null(editor.GetBackgroundColorAtSelection());
        Assert.Null(editor.GetAlignment());
        Assert.Null(editor.GetTextDirection());
        Assert.False(editor.IsTextColorActive("red"));
        Assert.False(editor.IsBackgroundColorActive("yellow"));
        Assert.False(editor.IsAlignmentActive("center"));
    }
}
