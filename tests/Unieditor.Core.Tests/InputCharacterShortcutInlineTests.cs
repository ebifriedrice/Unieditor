using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InputCharacterShortcutInlineTests
{
    private static EditorState StateAtEnd(string text)
    {
        return InputTestHelpers.StateAt(InputTestHelpers.Page(InputTestHelpers.Paragraph(text)), text.Length);
    }

    [Fact]
    public void TypingClosingStarsAfterStarStarBoldTextConvertsToBoldAndRemovesDelimiters()
    {
        var state = StateAtEnd("**bold*");

        Assert.True(TextEditingCommands.InsertText(state, "*"));

        var block = state.Document.Root.Children[0];
        var delta = block.Delta!;
        Assert.Equal("bold", delta.PlainText);
        var run = Assert.Single(delta.Runs);
        Assert.Equal("bold", run.Text);
        Assert.True(run.Attributes.GetBool(InlineKeys.Bold));
        Assert.False(run.Attributes.ContainsKey(InlineKeys.Italic));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 4)),
            state.Selection);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);

        Assert.True(state.Undo());
        Assert.Equal("**bold*", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 7)),
            state.Selection);
        Assert.True(state.Redo());
        Assert.Equal("bold", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.True(state.Document.Root.Children[0].Delta!.Runs[0].Attributes.GetBool(InlineKeys.Bold));
    }

    [Fact]
    public void TypingClosingStarAfterSingleStarContentAppliesItalic()
    {
        var state = StateAtEnd("*hi");

        Assert.True(TextEditingCommands.InsertText(state, "*"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("hi", delta.PlainText);
        var run = Assert.Single(delta.Runs);
        Assert.True(run.Attributes.GetBool(InlineKeys.Italic));
        Assert.False(run.Attributes.ContainsKey(InlineKeys.Bold));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);
    }

    [Fact]
    public void TypingClosingUnderscoreAfterUnderscoreContentAppliesItalic()
    {
        var state = StateAtEnd("_hi");

        Assert.True(TextEditingCommands.InsertText(state, "_"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("hi", delta.PlainText);
        var run = Assert.Single(delta.Runs);
        Assert.True(run.Attributes.GetBool(InlineKeys.Italic));
        Assert.Equal(new DocumentPosition(new NodePath(0), 2), state.Selection!.Start);
    }

    [Fact]
    public void TypingClosingTildeAfterDoubleTildeContentAppliesStrikethrough()
    {
        var state = StateAtEnd("~~gone~");

        Assert.True(TextEditingCommands.InsertText(state, "~"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("gone", delta.PlainText);
        var run = Assert.Single(delta.Runs);
        Assert.True(run.Attributes.GetBool(InlineKeys.Strikethrough));
        Assert.Equal(new DocumentPosition(new NodePath(0), 4), state.Selection!.Start);
    }

    [Fact]
    public void TypingClosingBacktickAfterContentAppliesInlineCode()
    {
        var state = StateAtEnd("`x + y");

        Assert.True(TextEditingCommands.InsertText(state, "`"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("x + y", delta.PlainText);
        var run = Assert.Single(delta.Runs);
        Assert.True(run.Attributes.GetBool(InlineKeys.Code));
        Assert.Equal(new DocumentPosition(new NodePath(0), 5), state.Selection!.Start);
    }

    [Fact]
    public void InlineConversionPreservesContentAttributesAndSurroundingRuns()
    {
        var color = InputTestHelpers.Attrs((InlineKeys.FontColor, "red"));
        var italic = InputTestHelpers.Attrs((InlineKeys.Italic, true));
        var underline = InputTestHelpers.Attrs((InlineKeys.Underline, true));
        var bold = InputTestHelpers.Attrs((InlineKeys.Bold, true));
        var document = InputTestHelpers.Page(
            InputTestHelpers.Paragraph(
                ("pre ", color),
                ("**", null),
                ("bo", italic),
                ("ld*", underline),
                (" tail", null)));
        var state = InputTestHelpers.StateAt(document, 11);

        Assert.True(TextEditingCommands.InsertText(state, "*"));

        var delta = state.Document.Root.Children[0].Delta!;
        Assert.Equal("pre bold tail", delta.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 8)),
            state.Selection);
        Assert.Equal(4, delta.Runs.Count);
        Assert.Equal("pre ", delta.Runs[0].Text);
        Assert.Equal(color, delta.Runs[0].Attributes);
        Assert.Equal("bo", delta.Runs[1].Text);
        Assert.True(delta.Runs[1].Attributes.GetBool(InlineKeys.Italic));
        Assert.True(delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.False(delta.Runs[1].Attributes.ContainsKey(InlineKeys.Underline));
        Assert.Equal("ld", delta.Runs[2].Text);
        Assert.True(delta.Runs[2].Attributes.GetBool(InlineKeys.Underline));
        Assert.True(delta.Runs[2].Attributes.GetBool(InlineKeys.Bold));
        Assert.False(delta.Runs[2].Attributes.ContainsKey(InlineKeys.Italic));
        Assert.Equal(" tail", delta.Runs[3].Text);
        Assert.Equal(Attributes.Empty, delta.Runs[3].Attributes);
    }

    [Fact]
    public void DoubleStarBoldWinsOverItalicEvenWhenOuterStarsLookLikeEmphasis()
    {
        var state = StateAtEnd("**value*");

        Assert.True(TextEditingCommands.InsertText(state, "*"));

        var run = Assert.Single(state.Document.Root.Children[0].Delta!.Runs);
        Assert.Equal("value", run.Text);
        Assert.True(run.Attributes.GetBool(InlineKeys.Bold));
        Assert.False(run.Attributes.ContainsKey(InlineKeys.Italic));
    }

    [Fact]
    public void InlineRuleDoesNotMatchEmptyWhitespaceNewlineOrDelimiterContent()
    {
        var cases = new (string Text, string Input)[]
        {
            ("**", "*"),
            ("** bold*", "*"),
            ("**bold *", "*"),
            ("**a\nb*", "*"),
            ("*a*b", "*"),
            ("a*content*", "*"),
            ("a*b", "*"),
            ("snake_case", "_"),
            ("snake_case_", "_"),
            ("~~ ~~", "~"),
            ("``", "`"),
            ("` spaced`", "`"),
        };

        foreach (var (text, input) in cases)
        {
            var state = StateAtEnd(text);
            var before = state.Document.Root.Children[0].Delta!;
            var beforeText = before.PlainText;

            Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, input), text);
            Assert.Same(before, state.Document.Root.Children[0].Delta);
            Assert.Equal(beforeText, state.Document.Root.Children[0].Delta!.PlainText);
            Assert.Equal(0, state.History.UndoCount);
        }
    }

    [Fact]
    public void NonCollapsedSelectionIsNotHandledByInlineRule()
    {
        var document = InputTestHelpers.Page(InputTestHelpers.Paragraph("**bold*"));
        var state = new EditorState(document, new DocumentSelection(new NodePath(0), 0, 2));

        Assert.False(CharacterShortcutPipeline.Default.TryHandle(state, "*"));
        Assert.Equal("**bold*", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(0, state.History.UndoCount);

        Assert.True(TextEditingCommands.InsertText(state, "*"));
        Assert.Equal("*bold*", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.False(state.Document.Root.Children[0].Delta!.Runs[0].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
    }

    [Fact]
    public void UnmatchedDelimiterFallsThroughToOrdinaryInsertionWithTypingHistory()
    {
        var state = StateAtEnd("**");

        Assert.True(TextEditingCommands.InsertText(state, "*"));

        Assert.Equal("***", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(new DocumentPosition(new NodePath(0), 3), state.Selection!.Start);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);
        Assert.Empty(state.Document.Root.Children[0].Delta!.Runs[0].Attributes);
    }
}
