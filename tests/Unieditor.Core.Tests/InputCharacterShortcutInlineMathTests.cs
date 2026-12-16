using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InputCharacterShortcutInlineMathTests
{
    private static EditorState EmptyState()
    {
        return InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph(string.Empty)),
            0);
    }

    private static EditorState StateAtEnd(string text)
    {
        return InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph(text)),
            text.Length);
    }

    private static EditorState StateWithParagraph(Node paragraph, int offset)
    {
        return InputTestHelpers.StateAt(InputTestHelpers.Page(paragraph), offset);
    }

    private static Attributes MathAttrs(string latex)
    {
        return InlineMathFormat.CreateAttributes(latex);
    }

    [Fact]
    public void TypingDollarDelimitedLatexConvertsToInlineMathAtomWithCaretAndHistory()
    {
        var state = EmptyState();

        Assert.True(TextEditingCommands.InsertText(state, "$"));
        Assert.True(TextEditingCommands.InsertText(state, "x"));
        Assert.True(TextEditingCommands.InsertText(state, "^"));
        Assert.True(TextEditingCommands.InsertText(state, "2"));
        Assert.Equal("$x^2", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.True(TextEditingCommands.InsertText(state, "$"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal(InlineMathFormat.Placeholder, delta.PlainText);
        Assert.Equal(1, delta.Length);
        var run = Assert.Single(delta.Runs);
        Assert.Equal(InlineMathFormat.Placeholder, run.Text);
        Assert.Equal("x^2", run.Attributes.GetString(InlineKeys.InlineMath));
        Assert.Single(run.Attributes);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(state.Undo());
        Assert.Equal("$x^2", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 4)),
            state.Selection);
        Assert.True(state.Undo());
        Assert.Equal(string.Empty, state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(0, state.Selection!.Start.Offset);

        Assert.True(state.Redo());
        Assert.Equal("$x^2", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.True(state.Redo());
        var redone = state.Document.Root.Children[0].Delta!;
        Assert.Equal(InlineMathFormat.Placeholder, redone.PlainText);
        Assert.Equal("x^2", redone.Runs[0].Attributes.GetString(InlineKeys.InlineMath));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            state.Selection);
    }

    [Fact]
    public void InlineMathConversionPreservesSurroundingTextAndAttributesAndDropsAtomFormatting()
    {
        var bold = InputTestHelpers.Attrs((InlineKeys.Bold, true));
        var italic = InputTestHelpers.Attrs((InlineKeys.Italic, true));
        var paragraph = InputTestHelpers.Paragraph(
            ("pre ", bold),
            ("$", italic),
            ("x", bold),
            ("^2", italic),
            (" tail", bold));
        var state = StateWithParagraph(paragraph, 8);

        Assert.True(TextEditingCommands.InsertText(state, "$"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("pre \uFFFC tail", delta.PlainText);
        Assert.Equal(3, delta.Runs.Count);
        Assert.Equal("pre ", delta.Runs[0].Text);
        Assert.Equal(bold, delta.Runs[0].Attributes);
        Assert.Equal(InlineMathFormat.Placeholder, delta.Runs[1].Text);
        Assert.Equal(MathAttrs("x^2"), delta.Runs[1].Attributes);
        Assert.False(delta.Runs[1].Attributes.ContainsKey(InlineKeys.Bold));
        Assert.False(delta.Runs[1].Attributes.ContainsKey(InlineKeys.Italic));
        Assert.Equal(" tail", delta.Runs[2].Text);
        Assert.Equal(bold, delta.Runs[2].Attributes);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
            state.Selection);
        Assert.Equal("pre $x^2$ tail", InlineMathFormat.ToPlainText(delta));
    }

    [Fact]
    public void EscapedOpeningOrClosingDollarDoesNotConvert()
    {
        var escapedOpenerState = StateAtEnd("\\$x");
        Assert.False(CharacterShortcutPipeline.Default.TryHandle(escapedOpenerState, "$"));
        Assert.True(TextEditingCommands.InsertText(escapedOpenerState, "$"));
        Assert.Equal("\\$x$", escapedOpenerState.Document.Root.Children[0].Delta!.PlainText);
        Assert.DoesNotContain(
            escapedOpenerState.Document.Root.Children[0].Delta!.Runs,
            run => run.Attributes.ContainsKey(InlineKeys.InlineMath));
        Assert.Equal(HistoryKind.Typing, escapedOpenerState.History.UndoEntries[^1].Kind);

        var escapedClosingState = StateAtEnd("$x\\");
        Assert.False(CharacterShortcutPipeline.Default.TryHandle(escapedClosingState, "$"));
        Assert.True(TextEditingCommands.InsertText(escapedClosingState, "$"));
        Assert.Equal("$x\\$", escapedClosingState.Document.Root.Children[0].Delta!.PlainText);
        Assert.DoesNotContain(
            escapedClosingState.Document.Root.Children[0].Delta!.Runs,
            run => run.Attributes.ContainsKey(InlineKeys.InlineMath));

        var evenBackslashesState = StateAtEnd("\\\\$x");
        Assert.True(CharacterShortcutPipeline.Default.TryHandle(evenBackslashesState, "$"));
        var evenDelta = evenBackslashesState.Document.Root.Children[0].Delta!;
        Assert.Equal("\\\\\uFFFC", evenDelta.PlainText);
        Assert.Equal("x", evenDelta.Runs[^1].Attributes.GetString(InlineKeys.InlineMath));
    }

    [Fact]
    public void UnmatchedDollarAndCurrencyLikeTextStayLiteral()
    {
        var state = StateAtEnd("price 5");

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, "$"));
        Assert.True(TextEditingCommands.InsertText(state, "$"));

        Assert.Equal("price 5$", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.DoesNotContain(
            state.Document.Root.Children[0].Delta!.Runs,
            run => run.Attributes.ContainsKey(InlineKeys.InlineMath));
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);

        var currencyState = EmptyState();
        foreach (var character in new[] { "$", "5", " " })
        {
            Assert.True(TextEditingCommands.InsertText(currencyState, character.ToString()));
        }

        Assert.Equal("$5 ", currencyState.Document.Root.Children[0].Delta!.PlainText);
        Assert.DoesNotContain(
            currencyState.Document.Root.Children[0].Delta!.Runs,
            run => run.Attributes.ContainsKey(InlineKeys.InlineMath));
    }

    [Theory]
    [InlineData("$", "$$")]
    [InlineData("$ x", "$ x$")]
    [InlineData("$x ", "$x $")]
    [InlineData("$ x ", "$ x $")]
    [InlineData("", "$")]
    public void DoubleDollarEmptyContentAndWhitespaceEdgesDoNotConvert(string existing, string expectedAfterNormalInput)
    {
        var state = StateAtEnd(existing);
        var before = state.Document.Root.Children[0].Delta!;

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, "$"));
        Assert.Same(before, state.Document.Root.Children[0].Delta);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(TextEditingCommands.InsertText(state, "$"));
        Assert.Equal(expectedAfterNormalInput, state.Document.Root.Children[0].Delta!.PlainText);
        Assert.DoesNotContain(
            state.Document.Root.Children[0].Delta!.Runs,
            run => run.Attributes.ContainsKey(InlineKeys.InlineMath));
    }

    [Fact]
    public void NewlineBoundaryPreventsOpenerFromMatchingOnPreviousLine()
    {
        var state = StateAtEnd("$a\nb");

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, "$"));
        Assert.True(TextEditingCommands.InsertText(state, "$"));

        Assert.Equal("$a\nb$", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.DoesNotContain(
            state.Document.Root.Children[0].Delta!.Runs,
            run => run.Attributes.ContainsKey(InlineKeys.InlineMath));
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void NearestValidOpenerWinsWhenMultipleDollarSignsExist()
    {
        var state = StateAtEnd("$a$b");

        Assert.True(TextEditingCommands.InsertText(state, "$"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("$a\uFFFC", delta.PlainText);
        Assert.Equal(2, delta.Runs.Count);
        Assert.Equal("$a", delta.Runs[0].Text);
        Assert.Equal(Attributes.Empty, delta.Runs[0].Attributes);
        Assert.Equal(InlineMathFormat.Placeholder, delta.Runs[1].Text);
        Assert.Equal(MathAttrs("b"), delta.Runs[1].Attributes);
        Assert.Equal("$a$b$", InlineMathFormat.ToPlainText(delta));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 3)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void InlineMathAtomIsDeletedAsOneGraphemeByBackspaceAndDeleteForward()
    {
        var delta = new TextDelta(
            new TextInsert("a"),
            new TextInsert(InlineMathFormat.Placeholder, MathAttrs("x^2")),
            new TextInsert("b"));
        var document = InputTestHelpers.Page(
            new Node(BlockTypes.Paragraph, delta: delta));
        var backward = InputTestHelpers.StateAt(document, 2);

        Assert.True(TextEditingCommands.DeleteBackward(backward));
        var afterBackward = backward.Document.Root.Children[0].Delta!;
        Assert.Equal("ab", afterBackward.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            backward.Selection);
        Assert.DoesNotContain(
            afterBackward.Runs,
            run => run.Attributes.ContainsKey(InlineKeys.InlineMath));
        Assert.True(backward.Undo());
        Assert.Equal(
            InlineMathFormat.Placeholder,
            backward.Document.Root.Children[0].Delta!.Runs[1].Text);
        Assert.Equal("x^2", backward.Document.Root.Children[0].Delta!.Runs[1].Attributes.GetString(InlineKeys.InlineMath));

        var forward = InputTestHelpers.StateAt(document, 1);
        Assert.True(TextEditingCommands.DeleteForward(forward));
        var afterForward = forward.Document.Root.Children[0].Delta!;
        Assert.Equal("ab", afterForward.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)),
            forward.Selection);
        Assert.DoesNotContain(
            afterForward.Runs,
            run => run.Attributes.ContainsKey(InlineKeys.InlineMath));
    }

    [Fact]
    public void NonCollapsedSelectionAndOtherInputsAreNotHandledByInlineMathRule()
    {
        var document = InputTestHelpers.Page(InputTestHelpers.Paragraph("$x^2"));
        var ranged = new EditorState(
            document,
            new DocumentSelection(new NodePath(0), 0, 2));

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(ranged, "$"));
        Assert.Equal("$x^2", ranged.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(0, ranged.History.UndoCount);

        var state = StateAtEnd("$x^2");
        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, "x"));
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal("$x^2", state.Document.Root.Children[0].Delta!.PlainText);
    }
}
