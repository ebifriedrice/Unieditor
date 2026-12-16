using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class EditorCommandTests
{
    [Fact]
    public void UndoRedoCommandsTrackCanUndoCanRedoAndRefreshState()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("abc")),
            new NodePath(0),
            3);
        var editor = new EditorViewModel(state);
        Assert.False(editor.CanUndo);
        Assert.False(editor.CanRedo);
        Assert.False(editor.UndoCommand.CanExecute(null));
        Assert.False(editor.RedoCommand.CanExecute(null));
        var changed = new List<string?>();
        editor.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        editor.InsertText("d");

        Assert.True(editor.CanUndo);
        Assert.False(editor.CanRedo);
        Assert.True(editor.UndoCommand.CanExecute(null));
        Assert.Contains(nameof(EditorViewModel.CanUndo), changed);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("abcd", block.Content.Text);

        editor.UndoCommand.Execute(null);

        Assert.False(editor.CanUndo);
        Assert.True(editor.CanRedo);
        Assert.False(editor.UndoCommand.CanExecute(null));
        Assert.True(editor.RedoCommand.CanExecute(null));
        Assert.Equal("abc", block.Content.Text);
        Assert.Equal(3, block.CaretOffset);
        Assert.Contains(nameof(EditorViewModel.CanRedo), changed);

        editor.RedoCommand.Execute(null);

        Assert.True(editor.CanUndo);
        Assert.False(editor.CanRedo);
        Assert.Equal("abcd", block.Content.Text);
        Assert.Equal(4, block.CaretOffset);
    }

    [Theory]
    [InlineData("bold", InlineKeys.Bold)]
    [InlineData("italic", InlineKeys.Italic)]
    [InlineData("underline", InlineKeys.Underline)]
    [InlineData("strikethrough", InlineKeys.Strikethrough)]
    [InlineData("code", InlineKeys.Code)]
    public void ToggleMarkCommandsFormatSelectionAndUpdateActiveFlags(string command, string key)
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            0,
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);

        Action toggle = command switch
        {
            "bold" => () => editor.ToggleBoldCommand.Execute(null),
            "italic" => () => editor.ToggleItalicCommand.Execute(null),
            "underline" => () => editor.ToggleUnderlineCommand.Execute(null),
            "strikethrough" => () => editor.ToggleStrikethroughCommand.Execute(null),
            "code" => () => editor.ToggleInlineCodeCommand.Execute(null),
            _ => throw new InvalidOperationException("Unknown test command."),
        };
        Func<EditorViewModel, bool> active = command switch
        {
            "bold" => vm => vm.IsBoldActive,
            "italic" => vm => vm.IsItalicActive,
            "underline" => vm => vm.IsUnderlineActive,
            "strikethrough" => vm => vm.IsStrikethroughActive,
            "code" => vm => vm.IsInlineCodeActive,
            _ => throw new InvalidOperationException("Unknown test command."),
        };
        Func<InlineRun, bool> runFlag = command switch
        {
            "bold" => run => run.Bold,
            "italic" => run => run.Italic,
            "underline" => run => run.Underline,
            "strikethrough" => run => run.Strikethrough,
            "code" => run => run.Code,
            _ => throw new InvalidOperationException("Unknown test command."),
        };

        toggle();

        Assert.True(FormattingCommands.IsMarkActive(state, key));
        Assert.True(active(editor));
        Assert.Contains(block.Content.Runs, run => run.Text == "he" && runFlag(run));

        toggle();

        Assert.False(FormattingCommands.IsMarkActive(state, key));
        Assert.False(active(editor));
        Assert.DoesNotContain(block.Content.Runs, run => runFlag(run));
    }

    [Fact]
    public void CollapsedToggleSetsPendingMarkAndAffectsNextInsertion()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hi")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);

        editor.ToggleBoldCommand.Execute(null);

        Assert.True(state.PendingMarks.GetBool(InlineKeys.Bold));
        Assert.True(editor.IsBoldActive);

        editor.InsertText("!");

        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("hi!", block.Content.Text);
        Assert.Equal(2, block.Content.Runs.Count);
        Assert.False(block.Content.Runs[0].Bold);
        Assert.True(block.Content.Runs[1].Bold);
        Assert.Equal("!", block.Content.Runs[1].Text);
    }

    [Fact]
    public void SetHeadingAndSetParagraphConvertBlocksWithLevelAndRejectInvalidLevels()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("Title")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);

        Assert.True(editor.SetHeading(3));

        var heading = Assert.IsType<HeadingBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(BlockTypes.Heading, heading.Type);
        Assert.Equal(3, heading.Level);
        Assert.Equal(3, state.Document.Root.Children[0].Attributes.GetInt(AttributeKeys.Level));

        Assert.True(editor.SetParagraph());

        var paragraph = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
        Assert.False(state.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.Level));

        Assert.True(editor.SetBlockType(BlockTypes.Heading, 4));
        Assert.Equal(4, Assert.IsType<HeadingBlockViewModel>(editor.Blocks[0]).Level);
        Assert.False(editor.SetBlockType("unknown_type", null));
        Assert.False(editor.SetBlockType(BlockTypes.Divider));
        Assert.IsType<HeadingBlockViewModel>(editor.Blocks[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => editor.SetHeading(7));
    }

    [Theory]
    [InlineData("bulleted")]
    [InlineData("numbered")]
    [InlineData("todo")]
    [InlineData("quote")]
    public void ListTodoAndQuoteMethodsConvertSelectedParagraph(string target)
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("item")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);
        var original = editor.Blocks[0];

        var changed = target switch
        {
            "bulleted" => editor.SetBulletedList(),
            "numbered" => editor.SetNumberedList(),
            "todo" => editor.SetTodoList(),
            "quote" => editor.SetQuote(),
            _ => throw new InvalidOperationException("Unknown test target."),
        };

        Assert.True(changed);
        var node = state.Document.Root.Children[0];
        var expectedType = target switch
        {
            "bulleted" => BlockTypes.BulletedList,
            "numbered" => BlockTypes.NumberedList,
            "todo" => BlockTypes.TodoList,
            "quote" => BlockTypes.Quote,
            _ => throw new InvalidOperationException("Unknown test target."),
        };
        Assert.Equal(expectedType, node.Type);
        var converted = Assert.Single(editor.Blocks);
        Assert.NotSame(original, converted);
        Assert.Equal(expectedType, converted.Type);
        Assert.Equal("item", Assert.IsAssignableFrom<TextBlockViewModel>(converted).Content.Text);
        switch (target)
        {
            case "bulleted":
                Assert.IsType<BulletedListBlockViewModel>(converted);
                break;
            case "numbered":
                Assert.IsType<NumberedListBlockViewModel>(converted);
                break;
            case "todo":
                var todo = Assert.IsType<TodoBlockViewModel>(converted);
                Assert.False(todo.IsChecked);
                break;
            case "quote":
                Assert.IsType<QuoteBlockViewModel>(converted);
                break;
        }
    }

    [Fact]
    public void TodoToggleCommandAndEditorMethodFlipCheckedStateThroughHistory()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.TextBlock(BlockTypes.TodoList, "task")),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state);
        var todo = Assert.IsType<TodoBlockViewModel>(editor.Blocks[0]);

        todo.ToggleCommand.Execute(null);

        Assert.True(todo.IsChecked);
        Assert.True(state.Document.Root.Children[0].Attributes.GetBool(AttributeKeys.Checked));
        Assert.True(editor.CanUndo);

        editor.UndoCommand.Execute(null);

        Assert.False(todo.IsChecked);
        Assert.False(state.Document.Root.Children[0].Attributes.GetBool(AttributeKeys.Checked));
        Assert.Same(todo, editor.Blocks[0]);

        Assert.True(editor.ToggleTodo(todo));
        Assert.True(todo.IsChecked);
        Assert.False(editor.ToggleTodo(null));
    }

    [Fact]
    public void IndentOutdentAndSelectAllCommandsUpdateTreeAndSelection()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("a"), TestHelpers.Paragraph("b")),
            new NodePath(1),
            0);
        var editor = new EditorViewModel(state);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);

        editor.IndentCommand.Execute(null);

        Assert.Single(editor.Blocks);
        Assert.True(editor.Blocks[0].HasChildren);
        Assert.Same(second, Assert.Single(editor.Blocks[0].Children));
        Assert.Equal(new NodePath(0, 0), second.Path);
        Assert.Equal(1, second.Depth);

        editor.OutdentCommand.Execute(null);

        Assert.Equal(2, editor.Blocks.Count);
        Assert.Same(second, editor.Blocks[1]);
        Assert.Equal(new NodePath(1), second.Path);
        Assert.Equal(0, second.Depth);

        var allState = new EditorState(
            TestHelpers.Page(TestHelpers.Paragraph("abc"), TestHelpers.Paragraph("de")));
        var allEditor = new EditorViewModel(allState);

        allEditor.SelectAllCommand.Execute(null);

        Assert.NotNull(allState.Selection);
        Assert.Equal(new DocumentPosition(new NodePath(0), 0), allState.Selection.Start);
        Assert.Equal(new DocumentPosition(new NodePath(1), 2), allState.Selection.End);
        var first = Assert.IsType<ParagraphBlockViewModel>(allEditor.Blocks[0]);
        var secondBlock = Assert.IsType<ParagraphBlockViewModel>(allEditor.Blocks[1]);
        Assert.Equal(0, first.SelectionStart);
        Assert.Equal(3, first.SelectionEnd);
        Assert.False(first.HasCaret);
        Assert.Equal(0, secondBlock.SelectionStart);
        Assert.Equal(2, secondBlock.SelectionEnd);
        Assert.False(secondBlock.HasCaret);
    }

    [Fact]
    public void IsEditableFalseBlocksAllEditingCommandsButAllowsSelection()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("a"), TestHelpers.Paragraph("b")),
            new NodePath(1),
            0);
        var editor = new EditorViewModel(state);
        editor.InsertText("x");
        var documentBefore = state.Document;
        var selectionBefore = state.Selection;
        var pendingBefore = state.PendingMarks;
        editor.IsEditable = false;

        editor.InsertText("y");
        Assert.False(editor.InsertNewline());
        editor.ToggleBoldCommand.Execute(null);
        Assert.False(editor.SetHeading(2));
        Assert.False(editor.SetBlockType(BlockTypes.Quote));
        editor.IndentCommand.Execute(null);
        editor.OutdentCommand.Execute(null);

        Assert.Same(documentBefore, state.Document);
        Assert.Equal(selectionBefore, state.Selection);
        Assert.Equal(pendingBefore, state.PendingMarks);

        editor.SelectAllCommand.Execute(null);
        Assert.NotNull(state.Selection);
        Assert.NotEqual(selectionBefore, state.Selection);
    }

    [Fact]
    public void IsEditableFalseBlocksTodoToggleCommandAndMethod()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.TextBlock(BlockTypes.TodoList, "task")),
            new NodePath(0),
            0);
        var editor = new EditorViewModel(state) { IsEditable = false };
        var todo = Assert.IsType<TodoBlockViewModel>(editor.Blocks[0]);

        todo.ToggleCommand.Execute(null);

        Assert.False(todo.IsChecked);
        Assert.False(editor.ToggleTodo(todo));
        Assert.False(state.Document.Root.Children[0].Attributes.GetBool(AttributeKeys.Checked));
        Assert.False(editor.CanUndo);
    }
}
