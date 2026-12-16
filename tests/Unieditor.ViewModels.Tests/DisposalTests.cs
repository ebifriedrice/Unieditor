using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class DisposalTests
{
    [Fact]
    public void DisposeUnsubscribesFromStateChangesAndIsIdempotent()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("a")),
            new NodePath(0),
            1);
        var editor = new EditorViewModel(state);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var inputBefore = editor.Input.Text;

        editor.Dispose();
        editor.Dispose();

        Assert.True(TextEditingCommands.InsertText(state, "b"));
        state.SetCaret(new DocumentPosition(new NodePath(0), 2));

        Assert.Equal("ab", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("a", block.Content.Text);
        Assert.Equal(1, block.CaretOffset);
        Assert.Equal(1, block.SelectionStart);
        Assert.False(editor.CanUndo);
        Assert.Equal(inputBefore, editor.Input.Text);
    }
}
