using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class ClipboardCommandTests
{
    [Fact]
    public async Task CopyAsyncWritesCorePayloadToClipboardWithoutChangingDocument()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            1,
            new NodePath(0),
            4);
        var editor = new EditorViewModel(state);
        var fake = new FakeClipboard();
        Assert.False(editor.CanCopy);
        Assert.False(editor.CopyCommand.CanExecute(null));

        editor.Clipboard = fake;

        Assert.True(editor.CanCopy);
        Assert.True(editor.CanCut);
        Assert.True(editor.CanPaste);
        Assert.True(editor.CopyCommand.CanExecute(null));

        await editor.CopyAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, fake.SetCount);
        Assert.NotNull(fake.Payload);
        Assert.Equal("ell", fake.Payload!.PlainText);
        Assert.True(fake.Payload.HasRichContent);
        Assert.NotNull(fake.Payload.RichDocument);
        Assert.Equal("ell", Assert.Single(fake.Payload.RichDocument!.Root.Children).Delta!.PlainText);
        Assert.Equal("hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(state.Selection, new DocumentSelection(new NodePath(0), 1, 4));
    }

    [Fact]
    public async Task CopyAsyncNoOpsWithoutClipboardOrClipboardPayload()
    {
        var rangeState = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            1,
            new NodePath(0),
            4);
        var noClipboard = new EditorViewModel(rangeState);

        await noClipboard.CopyAsync(TestContext.Current.CancellationToken);

        Assert.Equal("hello", rangeState.Document.Root.Children[0].Delta!.PlainText);

        var collapsedState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            2);
        var fake = new FakeClipboard();
        var collapsedEditor = new EditorViewModel(collapsedState) { Clipboard = fake };
        Assert.False(collapsedEditor.CanCopy);

        await collapsedEditor.CopyAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, fake.SetCount);
        Assert.Null(fake.Payload);
    }

    [Fact]
    public async Task CutAsyncWritesPayloadAndDeletesSelectionInOneHistoryStep()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            1,
            new NodePath(0),
            4);
        var fake = new FakeClipboard();
        var editor = new EditorViewModel(state) { Clipboard = fake };
        Assert.True(editor.CutCommand.CanExecute(null));

        await editor.CutAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, fake.SetCount);
        Assert.Equal("ell", fake.Payload?.PlainText);
        Assert.Equal("ho", state.Document.Root.Children[0].Delta!.PlainText);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("ho", block.Content.Text);
        Assert.NotNull(state.Selection);
        Assert.True(state.Selection.IsCollapsed);
        Assert.Equal(new DocumentPosition(new NodePath(0), 1), state.Selection.Start);
        Assert.Equal(1, block.CaretOffset);
        Assert.True(editor.CanUndo);

        editor.UndoCommand.Execute(null);

        Assert.Equal("hello", block.Content.Text);
        Assert.False(editor.CanUndo);
        Assert.True(fake.SetCount == 1);
    }

    [Fact]
    public async Task PasteAsyncDelegatesPayloadToCorePasteAndNoOpsWhenMissing()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("ac")),
            new NodePath(0),
            1);
        var fake = new FakeClipboard();
        var editor = new EditorViewModel(state);
        await editor.PasteAsync(TestContext.Current.CancellationToken);
        Assert.Equal("ac", state.Document.Root.Children[0].Delta!.PlainText);

        editor.Clipboard = fake;
        await editor.PasteAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, fake.GetCount);
        Assert.Equal("ac", state.Document.Root.Children[0].Delta!.PlainText);

        fake.Payload = new ClipboardPayload("b");
        editor.SetCaret(new DocumentPosition(new NodePath(0), 1));

        await editor.PasteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, fake.GetCount);
        Assert.Equal("abc", state.Document.Root.Children[0].Delta!.PlainText);
        var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("abc", block.Content.Text);
        Assert.Equal(2, block.CaretOffset);
        Assert.True(editor.CanUndo);
    }

    [Fact]
    public async Task PastingRichPayloadFromAnotherEditorPreservesInlineFormatting()
    {
        var bold = TestHelpers.Attrs((InlineKeys.Bold, true));
        var sourceNode = new Node(
            BlockTypes.Paragraph,
            delta: new TextDelta(new TextInsert("hi", bold)));
        var sourceState = TestHelpers.Ranged(
            TestHelpers.Page(sourceNode),
            new NodePath(0),
            0,
            new NodePath(0),
            2);
        var fake = new FakeClipboard();
        var source = new EditorViewModel(sourceState) { Clipboard = fake };

        await source.CopyAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(fake.Payload?.RichDocument);
        Assert.True(fake.Payload!.HasRichContent);
        var targetState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("x")),
            new NodePath(0),
            0);
        var target = new EditorViewModel(targetState) { Clipboard = fake };

        await target.PasteAsync(TestContext.Current.CancellationToken);

        var block = Assert.IsType<ParagraphBlockViewModel>(target.Blocks[0]);
        Assert.Equal("hix", block.Content.Text);
        Assert.Contains(block.Content.Runs, run => run.Text == "hi" && run.Bold);
    }

    [Fact]
    public void HandleKeyClipboardGesturesInvokeFakeClipboard()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            1,
            new NodePath(0),
            4);
        var fake = new FakeClipboard();
        var editor = new EditorViewModel(state) { Clipboard = fake };

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.C, KeyModifiers.Control)));
        Assert.Equal("ell", fake.Payload?.PlainText);
        Assert.Equal("hello", state.Document.Root.Children[0].Delta!.PlainText);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.X, KeyModifiers.Control)));
        Assert.Equal("ell", fake.Payload?.PlainText);
        Assert.Equal("ho", state.Document.Root.Children[0].Delta!.PlainText);

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.V, KeyModifiers.Control)));
        Assert.Equal("hello", state.Document.Root.Children[0].Delta!.PlainText);
    }

    [Fact]
    public async Task ClipboardCanExecuteTracksClipboardSelectionAndEditableState()
    {
        var state = TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            1,
            new NodePath(0),
            4);
        var editor = new EditorViewModel(state);
        var fake = new FakeClipboard();

        Assert.False(editor.CanCopy);
        Assert.False(editor.CanCut);
        Assert.False(editor.CanPaste);
        Assert.False(editor.CopyCommand.CanExecute(null));
        Assert.False(editor.CutCommand.CanExecute(null));
        Assert.False(editor.PasteCommand.CanExecute(null));

        editor.Clipboard = fake;

        Assert.True(editor.CopyCommand.CanExecute(null));
        Assert.True(editor.CutCommand.CanExecute(null));
        Assert.True(editor.PasteCommand.CanExecute(null));

        editor.IsEditable = false;

        Assert.True(editor.CanCopy);
        Assert.False(editor.CanCut);
        Assert.False(editor.CanPaste);
        Assert.True(editor.CopyCommand.CanExecute(null));
        Assert.False(editor.CutCommand.CanExecute(null));
        Assert.False(editor.PasteCommand.CanExecute(null));

        await editor.CutAsync(TestContext.Current.CancellationToken);
        fake.Payload = new ClipboardPayload("zz");
        await editor.PasteAsync(TestContext.Current.CancellationToken);

        Assert.Equal("hello", state.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(0, fake.SetCount);
        Assert.Equal(0, fake.GetCount);

        await editor.CopyAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, fake.SetCount);
        Assert.Equal("ell", fake.Payload?.PlainText);

        editor.IsEditable = true;
        editor.SetCaret(new DocumentPosition(new NodePath(0), 0));

        Assert.False(editor.CanCopy);
        Assert.False(editor.CopyCommand.CanExecute(null));
    }
}
