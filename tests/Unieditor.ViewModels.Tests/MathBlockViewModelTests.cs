using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class MathBlockViewModelTests
{
    private static (EditorViewModel Editor, MathBlockViewModel Block) CreateMathBlock(
        string? latex = null,
        Attributes? extraAttributes = null,
        string? id = null)
    {
        var attributes = extraAttributes ?? Attributes.Empty;
        if (latex is not null)
        {
            attributes = attributes.Set(AttributeKeys.Latex, latex);
        }

        var node = TestHelpers.NonTextBlock(BlockTypes.Math, attributes, id: id);
        var editor = new EditorViewModel(TestHelpers.Page(node));
        return (editor, Assert.IsType<MathBlockViewModel>(Assert.Single(editor.Blocks)));
    }

    [Fact]
    public void MathBlockInitializesLatexDraftAndEditingDefaultsFromNodeAttribute()
    {
        var (editor, block) = CreateMathBlock("x^2");

        Assert.Equal(BlockTypes.Math, block.Type);
        Assert.False(block.IsTextBlock);
        Assert.Empty(block.Children);
        Assert.Equal("x^2", block.Latex);
        Assert.Equal("x^2", block.DraftLatex);
        Assert.Equal("x^2", block.PreviewLatex);
        Assert.False(block.IsEditing);
        Assert.Same(editor, block.Editor);
        Assert.Equal(new NodePath(0), block.Path);

        var (_, missing) = CreateMathBlock();
        Assert.Equal(string.Empty, missing.Latex);
        Assert.Equal(string.Empty, missing.DraftLatex);
        Assert.Equal(string.Empty, missing.PreviewLatex);
        Assert.False(missing.IsEditing);

        var (_, emptyAttribute) = CreateMathBlock(string.Empty);
        Assert.Equal(string.Empty, emptyAttribute.Latex);
        Assert.True(emptyAttribute.Node.Attributes.ContainsKey(AttributeKeys.Latex));
    }

    [Fact]
    public void BeginEditCommandSnapshotsDraftAndNotifiesPreviewWithoutReenteringEdit()
    {
        var (_, block) = CreateMathBlock("x^2");
        var changed = new List<string?>();
        block.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        block.BeginEditCommand.Execute(null);

        Assert.True(block.IsEditing);
        Assert.Equal("x^2", block.DraftLatex);
        Assert.Equal("x^2", block.PreviewLatex);
        Assert.Contains(nameof(MathBlockViewModel.IsEditing), changed);
        Assert.Contains(nameof(MathBlockViewModel.PreviewLatex), changed);

        block.DraftLatex = "x^3";
        Assert.Equal("x^3", block.PreviewLatex);
        Assert.Contains(nameof(MathBlockViewModel.DraftLatex), changed);
        Assert.Contains(nameof(MathBlockViewModel.PreviewLatex), changed);

        changed.Clear();
        block.BeginEdit();

        Assert.True(block.IsEditing);
        Assert.Equal("x^3", block.DraftLatex);
        Assert.Empty(changed);
    }

    [Fact]
    public void CommitEditWritesLatexInSingleStructuralStepAndSupportsUndoRedo()
    {
        var (editor, block) = CreateMathBlock(
            "x^2",
            TestHelpers.Attrs((AttributeKeys.Align, "center")),
            id: "math-id");
        block.BeginEditCommand.Execute(null);
        block.DraftLatex = "\\frac{1}{2}";
        Assert.False(editor.CanUndo);
        Assert.Equal("x^2", block.Latex);

        block.CommitEditCommand.Execute(null);

        Assert.False(block.IsEditing);
        Assert.Equal("\\frac{1}{2}", block.Latex);
        Assert.Equal("\\frac{1}{2}", block.DraftLatex);
        Assert.Equal("\\frac{1}{2}", block.PreviewLatex);
        var node = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal("math-id", node.Id);
        Assert.Equal(BlockTypes.Math, node.Type);
        Assert.Null(node.Delta);
        Assert.Equal("\\frac{1}{2}", node.Attributes.GetString(AttributeKeys.Latex));
        Assert.Equal("center", node.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(1, editor.State.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);
        Assert.True(editor.CanUndo);
        Assert.Same(block, editor.Blocks[0]);

        editor.UndoCommand.Execute(null);

        Assert.Equal("x^2", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Latex));
        Assert.Equal("x^2", block.Latex);
        Assert.Equal("x^2", block.DraftLatex);
        Assert.Equal("x^2", block.PreviewLatex);
        Assert.False(block.IsEditing);
        Assert.Same(block, editor.Blocks[0]);
        Assert.True(editor.CanRedo);

        editor.RedoCommand.Execute(null);

        Assert.Equal("\\frac{1}{2}", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Latex));
        Assert.Equal("\\frac{1}{2}", block.Latex);
        Assert.Equal("\\frac{1}{2}", block.DraftLatex);
        Assert.Same(block, editor.Blocks[0]);
    }

    [Fact]
    public void CommitEditUnchangedAcceptsDraftWithoutRecordingHistory()
    {
        var (editor, block) = CreateMathBlock();
        block.BeginEditCommand.Execute(null);
        block.CommitEditCommand.Execute(null);

        Assert.False(block.IsEditing);
        Assert.Equal(string.Empty, block.Latex);
        Assert.Equal(0, editor.State.History.UndoCount);
        Assert.False(editor.State.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.Latex));

        var (savedEditor, savedBlock) = CreateMathBlock("x^2");
        savedBlock.BeginEditCommand.Execute(null);
        savedBlock.CommitEditCommand.Execute(null);

        Assert.False(savedBlock.IsEditing);
        Assert.Equal("x^2", savedBlock.Latex);
        Assert.Equal(0, savedEditor.State.History.UndoCount);
    }

    [Fact]
    public void CommitEditIsBlockedWhenEditorIsReadOnly()
    {
        var (editor, block) = CreateMathBlock("x^2");
        block.BeginEditCommand.Execute(null);
        block.DraftLatex = "changed";
        editor.IsEditable = false;

        block.CommitEditCommand.Execute(null);

        Assert.True(block.IsEditing);
        Assert.Equal("x^2", block.Latex);
        Assert.Equal("changed", block.DraftLatex);
        Assert.Equal("changed", block.PreviewLatex);
        Assert.Equal("x^2", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Latex));
        Assert.Equal(0, editor.State.History.UndoCount);
        Assert.False(editor.CanUndo);
    }

    [Fact]
    public void CancelEditRestoresDraftAndLeavesDocumentAndHistoryUntouched()
    {
        var (editor, block) = CreateMathBlock("x^2");
        block.BeginEditCommand.Execute(null);
        block.DraftLatex = "changed";
        var changed = new List<string?>();
        block.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        block.CancelEditCommand.Execute(null);

        Assert.False(block.IsEditing);
        Assert.Equal("x^2", block.Latex);
        Assert.Equal("x^2", block.DraftLatex);
        Assert.Equal("x^2", block.PreviewLatex);
        Assert.Contains(nameof(MathBlockViewModel.DraftLatex), changed);
        Assert.Contains(nameof(MathBlockViewModel.PreviewLatex), changed);
        Assert.Contains(nameof(MathBlockViewModel.IsEditing), changed);
        Assert.Equal("x^2", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Latex));
        Assert.Equal(0, editor.State.History.UndoCount);

        changed.Clear();
        block.CancelEditCommand.Execute(null);
        Assert.Empty(changed);
    }

    [Fact]
    public void NodeUpdatesRefreshLatexAndDraftWhenIdleButPreserveDraftWhileEditing()
    {
        var (editor, block) = CreateMathBlock(
            "old",
            TestHelpers.Attrs((AttributeKeys.Align, "left")),
            id: "math-1");

        Assert.True(BlockCommands.SetBlockAttributes(
            editor.State,
            new NodePath(0),
            TestHelpers.Attrs((AttributeKeys.Latex, "external"))));

        Assert.Same(block, editor.Blocks[0]);
        Assert.Equal("external", block.Latex);
        Assert.Equal("external", block.DraftLatex);
        Assert.Equal("external", block.PreviewLatex);
        Assert.False(block.IsEditing);
        Assert.Equal("left", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(1, editor.State.History.UndoCount);

        block.BeginEdit();
        block.DraftLatex = "draft";
        Assert.True(BlockCommands.SetBlockAttributes(
            editor.State,
            new NodePath(0),
            TestHelpers.Attrs((AttributeKeys.Latex, "external2"))));

        Assert.Equal("external2", block.Latex);
        Assert.Equal("draft", block.DraftLatex);
        Assert.Equal("draft", block.PreviewLatex);
        Assert.True(block.IsEditing);
        Assert.Equal(2, editor.State.History.UndoCount);

        block.CancelEdit();

        Assert.False(block.IsEditing);
        Assert.Equal("external2", block.DraftLatex);
        Assert.Equal("external2", block.PreviewLatex);
    }

    [Fact]
    public void DocumentReplacementResetsEditingStateAndRefreshesLatex()
    {
        var node = TestHelpers.NonTextBlock(
            BlockTypes.Math,
            TestHelpers.Attrs((AttributeKeys.Latex, "old")),
            id: "math-1");
        var editor = new EditorViewModel(TestHelpers.Page(node));
        var block = Assert.IsType<MathBlockViewModel>(Assert.Single(editor.Blocks));
        block.BeginEdit();
        block.DraftLatex = "draft";

        editor.ReplaceDocument(TestHelpers.Page(TestHelpers.NonTextBlock(
            BlockTypes.Math,
            TestHelpers.Attrs((AttributeKeys.Latex, "fresh")),
            id: "math-1")));

        Assert.Same(block, Assert.Single(editor.Blocks));
        Assert.False(block.IsEditing);
        Assert.Equal("fresh", block.Latex);
        Assert.Equal("fresh", block.DraftLatex);
        Assert.Equal("fresh", block.PreviewLatex);

        block.BeginEdit();
        block.DraftLatex = "again";
        editor.ReplaceDocument(TestHelpers.Page(TestHelpers.Paragraph("plain")));

        Assert.False(block.IsEditing);
        Assert.Equal("fresh", block.DraftLatex);
        Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));

        editor.ReplaceDocument(TestHelpers.Page(TestHelpers.NonTextBlock(
            BlockTypes.Math,
            TestHelpers.Attrs((AttributeKeys.Latex, "loaded")))));

        var loaded = Assert.IsType<MathBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal("loaded", loaded.Latex);
        Assert.Equal("loaded", loaded.DraftLatex);
        Assert.Equal("loaded", loaded.PreviewLatex);
        Assert.False(loaded.IsEditing);
    }

    [Fact]
    public void InsertMathBlockReplacesEmptyParagraphAndPlacesCaretInFollowingParagraph()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph(string.Empty)),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);
        var original = editor.Blocks[0];

        Assert.True(editor.InsertMathBlock("x^2"));

        Assert.Equal(2, editor.Blocks.Count);
        var math = Assert.IsType<MathBlockViewModel>(editor.Blocks[0]);
        Assert.NotSame(original, math);
        Assert.Equal(BlockTypes.Math, math.Type);
        Assert.False(math.IsTextBlock);
        Assert.Empty(math.Children);
        Assert.Equal("x^2", math.Latex);
        Assert.Equal("x^2", math.DraftLatex);
        Assert.Equal("x^2", math.PreviewLatex);
        Assert.False(math.IsEditing);

        var mathNode = editor.State.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Math, mathNode.Type);
        Assert.Null(mathNode.Delta);
        Assert.Equal("x^2", mathNode.Attributes.GetString(AttributeKeys.Latex));

        var following = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        Assert.Equal(new NodePath(1), following.Path);
        Assert.True(following.HasCaret);
        Assert.Equal(0, following.CaretOffset);
        Assert.Equal(0, following.SelectionStart);
        Assert.Equal(0, following.SelectionEnd);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            editor.Selection);
        Assert.Equal(1, editor.State.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);
        Assert.True(editor.CanUndo);

        editor.UndoCommand.Execute(null);

        var restored = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[0].Type);
        Assert.True(restored.HasCaret);
        Assert.Equal(0, restored.CaretOffset);
        Assert.False(editor.CanUndo);
        Assert.True(editor.CanRedo);

        editor.RedoCommand.Execute(null);

        Assert.Equal(2, editor.Blocks.Count);
        var redoneMath = Assert.IsType<MathBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("x^2", redoneMath.Latex);
        var redoneFollowing = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
        Assert.True(redoneFollowing.HasCaret);
    }

    [Fact]
    public void InsertMathBlockAfterContentOmitsEmptyLatexAndReusesTrailingParagraph()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);
        var original = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));

        Assert.True(editor.InsertMathBlock());

        Assert.Equal(3, editor.Blocks.Count);
        Assert.Same(original, editor.Blocks[0]);
        Assert.Equal("hello", original.Content.Text);
        Assert.False(original.HasCaret);
        var math = Assert.IsType<MathBlockViewModel>(editor.Blocks[1]);
        Assert.Equal(new NodePath(1), math.Path);
        Assert.Equal(string.Empty, math.Latex);
        Assert.Equal(string.Empty, math.DraftLatex);
        Assert.Equal(string.Empty, math.PreviewLatex);
        var mathNode = editor.State.Document.Root.Children[1];
        Assert.Null(mathNode.Delta);
        Assert.False(mathNode.Attributes.ContainsKey(AttributeKeys.Latex));
        var following = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
        Assert.Equal(new NodePath(2), following.Path);
        Assert.True(following.HasCaret);
        Assert.Equal(0, following.CaretOffset);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            editor.Selection);

        var reuseState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hello"), TestHelpers.Paragraph(string.Empty)),
            new NodePath(0),
            0);
        var reuseEditor = new EditorViewModel(reuseState);

        Assert.True(reuseEditor.InsertMathBlock("y"));

        Assert.Equal(3, reuseEditor.Blocks.Count);
        var reuseMath = Assert.IsType<MathBlockViewModel>(reuseEditor.Blocks[1]);
        Assert.Equal("y", reuseMath.Latex);
        Assert.Equal("y", reuseMath.Node.Attributes.GetString(AttributeKeys.Latex));
        var reuseFollowing = Assert.IsType<ParagraphBlockViewModel>(reuseEditor.Blocks[2]);
        Assert.True(reuseFollowing.HasCaret);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            reuseEditor.Selection);
    }

    [Fact]
    public void InsertMathBlockIsBlockedWhenReadOnlyOrSelectionIsMissing()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph(string.Empty)),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);
        editor.IsEditable = false;
        var documentBefore = editor.State.Document;

        Assert.False(editor.InsertMathBlock("x^2"));
        Assert.Same(documentBefore, editor.State.Document);
        Assert.Equal(0, editor.State.History.UndoCount);
        Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));

        var noSelectionEditor = new EditorViewModel(
            TestHelpers.Page(TestHelpers.NonTextBlock(BlockTypes.Divider)));
        Assert.Null(noSelectionEditor.Selection);
        Assert.False(noSelectionEditor.InsertMathBlock("x^2"));
        Assert.IsType<DividerBlockViewModel>(Assert.Single(noSelectionEditor.Blocks));
        Assert.Equal(0, noSelectionEditor.State.History.UndoCount);
    }

    [Fact]
    public void TypedInlineMathReachesParagraphPresentationRunAndCaretOverlay()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph(string.Empty)),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);

        editor.InsertText("$");
        editor.InsertText("x");
        editor.InsertText("^");
        editor.InsertText("2");
        editor.InsertText("$");

        var block = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(InlineMathFormat.Placeholder, block.Content.Text);
        Assert.Equal("$x^2$", block.Content.PlainText);
        var run = Assert.Single(block.Content.Runs);
        Assert.Equal(InlineMathFormat.Placeholder, run.Text);
        Assert.Equal("x^2", run.InlineMath);
        Assert.Equal("x^2", run.RawAttributes!.GetString(InlineKeys.InlineMath));
        Assert.True(block.HasCaret);
        Assert.Equal(1, block.CaretOffset);
        Assert.Equal(1, block.SelectionStart);
        Assert.Equal(1, block.SelectionEnd);
        Assert.True(editor.CanUndo);
    }
}
