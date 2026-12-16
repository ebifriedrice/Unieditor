using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InputCharacterShortcutPipelineTests
{
    private sealed class RecordingRule : ICharacterShortcutRule
    {
        private readonly bool _handle;
        private readonly List<string> _calls;

        public RecordingRule(string id, bool handle, List<string> calls)
        {
            Id = id;
            _handle = handle;
            _calls = calls;
        }

        public string Id { get; }

        public bool TryHandle(CharacterShortcutContext context)
        {
            _calls.Add($"{Id}:{context.Input}");
            return _handle;
        }
    }

    [Fact]
    public void DefaultPipelineContainsBuiltInRulesInOrder()
    {
        var pipeline = CharacterShortcutPipeline.CreateDefault();

        Assert.Equal(4, pipeline.Rules.Count);
        Assert.IsType<InlineDelimiterShortcutRule>(pipeline.Rules[0]);
        Assert.IsType<BlockPrefixShortcutRule>(pipeline.Rules[1]);
        Assert.IsType<HorizontalRuleShortcutRule>(pipeline.Rules[2]);
        Assert.IsType<InlineMathShortcutRule>(pipeline.Rules[3]);
        Assert.Equal(4, CharacterShortcutPipeline.Default.Rules.Count);
    }

    [Fact]
    public void CustomPipelineRunsRulesInRegistrationOrderUntilHandled()
    {
        var calls = new List<string>();
        var pipeline = new CharacterShortcutPipeline();
        pipeline.Register(new RecordingRule("first", false, calls));
        pipeline.Register(new RecordingRule("second", true, calls));
        pipeline.Register(new RecordingRule("third", true, calls));
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("")),
            0);

        Assert.True(pipeline.TryHandle(state, "x"));
        Assert.Equal(["first:x", "second:x"], calls);
        Assert.False(new CharacterShortcutPipeline().TryHandle(state, "x"));
        Assert.False(pipeline.TryHandle(state, string.Empty));
    }

    [Fact]
    public void RegisterRejectsDuplicateAndInvalidRuleIds()
    {
        var calls = new List<string>();
        var pipeline = new CharacterShortcutPipeline();
        pipeline.Register(new RecordingRule("same", false, calls));

        Assert.Throws<ArgumentException>(() => pipeline.Register(new RecordingRule("same", false, calls)));
        Assert.Throws<ArgumentException>(() => pipeline.Register(new RecordingRule(" ", false, calls)));
        Assert.Throws<ArgumentNullException>(() => pipeline.Register(null!));
        Assert.Single(pipeline.Rules);
    }

    [Fact]
    public void CustomRuleCanConsumeInputBeforeBuiltInsWhenRegisteredFirst()
    {
        var calls = new List<string>();
        var customPriority = new CharacterShortcutPipeline();
        customPriority.Register(new RecordingRule("custom", true, calls));
        customPriority.Register(new InlineDelimiterShortcutRule());
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("**bold*")),
            7);

        Assert.True(TextEditingCommands.InsertText(state, "*", customPriority));
        Assert.Equal(["custom:*"], calls);
        Assert.Equal("**bold*", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(0, state.History.UndoCount);

        var builtInsFirst = new CharacterShortcutPipeline();
        builtInsFirst.Register(new InlineDelimiterShortcutRule());
        builtInsFirst.Register(new RecordingRule("custom", true, calls));
        var secondState = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("**bold*")),
            7);
        calls.Clear();

        Assert.True(TextEditingCommands.InsertText(secondState, "*", builtInsFirst));
        Assert.Empty(calls);
        Assert.Equal("bold", secondState.Document.Root.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void CustomRuleOrderingWorksWithInlineMathRule()
    {
        var calls = new List<string>();
        var customFirst = new CharacterShortcutPipeline();
        customFirst.Register(new RecordingRule("custom", true, calls));
        customFirst.Register(new InlineMathShortcutRule());
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("$x^2")),
            4);

        Assert.True(TextEditingCommands.InsertText(state, "$", customFirst));
        Assert.Equal(["custom:$"], calls);
        Assert.Equal("$x^2", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(0, state.History.UndoCount);

        var mathFirst = new CharacterShortcutPipeline();
        mathFirst.Register(new InlineMathShortcutRule());
        mathFirst.Register(new RecordingRule("after", true, calls));
        var second = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("$x^2")),
            4);
        calls.Clear();

        Assert.True(TextEditingCommands.InsertText(second, "$", mathFirst));
        Assert.Empty(calls);
        Assert.Equal(InlineMathFormat.Placeholder, second.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("x^2", second.Document.Root.Children[0].Delta!.Runs[0].Attributes.GetString(InlineKeys.InlineMath));
    }

    [Fact]
    public void EmptyPipelineDisablesShortcutsForInsertTextAndNewline()
    {
        var empty = new CharacterShortcutPipeline();
        var prefixState = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("#")),
            1);

        Assert.True(TextEditingCommands.InsertText(prefixState, " ", empty));
        Assert.Equal(BlockTypes.Paragraph, prefixState.Document.Root.Children[0].Type);
        Assert.Equal("# ", prefixState.Document.Root.Children[0].Delta!.PlainText);

        var ruleState = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("---")),
            3);
        Assert.True(TextEditingCommands.InsertNewline(ruleState, empty));
        Assert.Equal(2, ruleState.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, ruleState.Document.Root.Children[0].Type);
        Assert.Equal(BlockTypes.Paragraph, ruleState.Document.Root.Children[1].Type);
    }

    [Fact]
    public void InsertMultilineTextBypassesShortcutPipeline()
    {
        var prefixState = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("#")),
            1);

        Assert.True(TextEditingCommands.InsertMultilineText(prefixState, " "));
        Assert.Equal(BlockTypes.Paragraph, prefixState.Document.Root.Children[0].Type);
        Assert.Equal("# ", prefixState.Document.Root.Children[0].Delta!.PlainText);

        var inlineState = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("**bold*")),
            7);
        Assert.True(TextEditingCommands.InsertMultilineText(inlineState, "*"));
        Assert.Equal("**bold**", inlineState.Document.Root.Children[0].Delta!.PlainText);
        Assert.False(inlineState.Document.Root.Children[0].Delta!.Runs.All(
            run => run.Attributes.GetBool(InlineKeys.Bold)));
        Assert.Empty(inlineState.Document.Root.Children[0].Delta!.Runs[0].Attributes);
    }

    [Fact]
    public void MultilinePasteThroughClipboardDoesNotTriggerShortcutPipeline()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("hello")),
            5);

        Assert.True(ClipboardCommands.Paste(state, new ClipboardPayload("# \n")));
        Assert.Equal(2, state.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[0].Type);
        Assert.Equal("hello# ", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.Paragraph, state.Document.Root.Children[1].Type);
        Assert.Equal(TextDelta.Empty, state.Document.Root.Children[1].Delta);
    }

    [Fact]
    public void SingleLinePlainPasteThroughClipboardDoesNotTriggerShortcutPipeline()
    {
        var prefixState = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("#")),
            1);

        Assert.True(ClipboardCommands.Paste(prefixState, new ClipboardPayload(" ")));
        Assert.Equal(BlockTypes.Paragraph, prefixState.Document.Root.Children[0].Type);
        Assert.Equal("# ", prefixState.Document.Root.Children[0].Delta!.PlainText);

        var inlineState = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("**bold*")),
            7);
        Assert.True(ClipboardCommands.Paste(inlineState, new ClipboardPayload("*")));
        Assert.Equal("**bold**", inlineState.Document.Root.Children[0].Delta!.PlainText);
        Assert.Empty(inlineState.Document.Root.Children[0].Delta!.Runs[0].Attributes);
    }

    [Fact]
    public void ShortcutConversionAndFollowingTypingUndoInOrder()
    {
        var state = InputTestHelpers.StateAt(
            InputTestHelpers.Page(InputTestHelpers.Paragraph("**bold*")),
            7);

        Assert.True(TextEditingCommands.InsertText(state, "*"));
        Assert.True(TextEditingCommands.InsertText(state, "!"));
        Assert.Equal("bold!", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(2, state.History.UndoCount);
        Assert.True(state.History.UndoEntries[0].Before.Document != state.History.UndoEntries[0].After.Document);
        Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[0].Kind);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[1].Kind);

        Assert.True(state.Undo());
        Assert.Equal("bold", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.True(state.Undo());
        Assert.Equal("**bold*", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.True(state.Redo());
        Assert.Equal("bold", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.True(state.Redo());
        Assert.Equal("bold!", state.Document.Root.Children[0].Delta!.PlainText);
    }
}
