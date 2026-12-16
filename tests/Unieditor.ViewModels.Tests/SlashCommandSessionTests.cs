using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SlashCommandSessionTests
{
    [Fact]
    public void TypingQueryUpdatesDocumentQueryMenuFilterAndCaretInPlace()
    {
        (string Query, BlockInsertKind[] Expected)[] cases =
        [
            ("head", [BlockInsertKind.Heading1, BlockInsertKind.Heading2, BlockInsertKind.Heading3]),
            ("h2", [BlockInsertKind.Heading2]),
            ("bullet", [BlockInsertKind.BulletedList]),
            ("todo", [BlockInsertKind.TodoList]),
            ("columns", [BlockInsertKind.Columns2, BlockInsertKind.Columns3]),
            ("code", [BlockInsertKind.CodeBlock]),
            ("equation", [BlockInsertKind.MathBlock]),
        ];

        foreach (var (query, expected) in cases)
        {
            var editor = SlashTestHelpers.EditorAt();
            editor.InsertText("/");
            editor.InsertText(query);

            var path = new NodePath(0);
            Assert.Equal("/" + query, SlashTestHelpers.BlockText(editor.State.Document, path));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, 1 + query.Length)),
                editor.State.Selection);
            Assert.True(editor.Slash.IsOpen);
            Assert.Equal(query, editor.Slash.Query);
            Assert.Equal(query, editor.Slash.Menu.Query);
            Assert.Equal(expected, editor.Slash.Menu.Items.Select(item => item.Kind));
            Assert.Equal(0, editor.Slash.Menu.SelectedIndex);
            Assert.Equal(expected[0], editor.Slash.Menu.SelectedItem?.Kind);
            Assert.True(editor.Slash.Menu.HasItems);
        }
    }

    [Fact]
    public void DismissClosesSessionWithoutEditingTextAndStopsFurtherFiltering()
    {
        var editor = SlashTestHelpers.EditorAt();
        editor.InsertText("/");
        editor.InsertText("head");
        var documentBefore = editor.State.Document;
        var selectionBefore = editor.State.Selection;
        var undoCountBefore = editor.State.History.UndoCount;
        var path = new NodePath(0);

        editor.Slash.Dismiss();

        Assert.False(editor.Slash.IsOpen);
        Assert.Same(documentBefore, editor.State.Document);
        Assert.Equal(selectionBefore, editor.State.Selection);
        Assert.Equal("/head", SlashTestHelpers.BlockText(editor.State.Document, path));
        Assert.Equal(5, editor.State.Selection!.Start.Offset);
        Assert.Equal(undoCountBefore, editor.State.History.UndoCount);
        Assert.Equal(string.Empty, editor.Slash.Query);
        Assert.Equal(string.Empty, editor.Slash.Menu.Query);
        Assert.Equal(editor.Slash.Menu.AllItems, editor.Slash.Menu.Items);
        Assert.Equal(0, editor.Slash.Menu.SelectedIndex);
        Assert.Same(editor.Slash.Menu.AllItems[0], editor.Slash.Menu.SelectedItem);
        Assert.Equal(NodePath.Root, editor.Slash.BlockPath);
        Assert.Equal(0, editor.Slash.StartOffset);

        editor.InsertText("x");

        Assert.Equal("/headx", SlashTestHelpers.BlockText(editor.State.Document, path));
        Assert.False(editor.Slash.IsOpen);
        Assert.Equal(string.Empty, editor.Slash.Query);
        Assert.Equal(string.Empty, editor.Slash.Menu.Query);
        Assert.Equal(editor.Slash.Menu.AllItems, editor.Slash.Menu.Items);
    }

    [Fact]
    public void HandleKeyRoutesNavigationEnterAndEscapeWhileSessionIsOpen()
    {
        var navEditor = SlashTestHelpers.EditorAt();
        navEditor.InsertText("/");
        navEditor.InsertText("head");
        Assert.Equal(BlockInsertKind.Heading1, navEditor.Slash.Menu.SelectedItem?.Kind);

        Assert.True(navEditor.HandleKey(new KeyGesture(EditorKey.Down)));
        Assert.Equal(BlockInsertKind.Heading2, navEditor.Slash.Menu.SelectedItem?.Kind);
        Assert.True(navEditor.HandleKey(new KeyGesture(EditorKey.Down)));
        Assert.Equal(BlockInsertKind.Heading3, navEditor.Slash.Menu.SelectedItem?.Kind);
        Assert.True(navEditor.HandleKey(new KeyGesture(EditorKey.Down)));
        Assert.Equal(BlockInsertKind.Heading1, navEditor.Slash.Menu.SelectedItem?.Kind);
        Assert.True(navEditor.HandleKey(new KeyGesture(EditorKey.Up)));
        Assert.Equal(BlockInsertKind.Heading3, navEditor.Slash.Menu.SelectedItem?.Kind);

        Assert.True(navEditor.HandleKey(new KeyGesture(EditorKey.Escape)));

        Assert.False(navEditor.Slash.IsOpen);
        Assert.Equal("/head", SlashTestHelpers.BlockText(navEditor.State.Document, new NodePath(0)));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
            navEditor.State.Selection);

        Assert.True(navEditor.HandleKey(new KeyGesture(EditorKey.Escape)));
        Assert.Null(navEditor.State.Selection);

        var enterEditor = SlashTestHelpers.EditorAt();
        enterEditor.InsertText("/");
        enterEditor.InsertText("h2");
        Assert.Equal(BlockInsertKind.Heading2, enterEditor.Slash.Menu.SelectedItem?.Kind);

        Assert.True(enterEditor.HandleKey(new KeyGesture(EditorKey.Enter)));

        Assert.False(enterEditor.Slash.IsOpen);
        var heading = Assert.Single(enterEditor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Heading, heading.Type);
        Assert.Equal(2, heading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal(string.Empty, heading.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            enterEditor.State.Selection);
    }

    [Fact]
    public void BackspaceDeletesQueryThenSlashAndClosesWhenSlashDisappears()
    {
        var editor = SlashTestHelpers.EditorAt();
        editor.InsertText("/");
        editor.InsertText("head");
        var path = new NodePath(0);

        string[] expectedTexts = ["/hea", "/he", "/h", "/"];
        string[] expectedQueries = ["hea", "he", "h", string.Empty];
        for (var i = 0; i < expectedTexts.Length; i++)
        {
            Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Backspace)));

            Assert.Equal(expectedTexts[i], SlashTestHelpers.BlockText(editor.State.Document, path));
            Assert.Equal(
                expectedTexts[i].Length,
                editor.State.Selection!.Start.Offset);
            Assert.True(editor.Slash.IsOpen);
            Assert.Equal(expectedQueries[i], editor.Slash.Query);
            Assert.Equal(expectedQueries[i], editor.Slash.Menu.Query);
            Assert.True(editor.Slash.Menu.HasItems);
            Assert.Equal(0, editor.Slash.Menu.SelectedIndex);
        }

        Assert.True(editor.HandleKey(new KeyGesture(EditorKey.Backspace)));

        Assert.Equal(string.Empty, SlashTestHelpers.BlockText(editor.State.Document, path));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
            editor.State.Selection);
        Assert.False(editor.Slash.IsOpen);
        Assert.Equal(string.Empty, editor.Slash.Query);
        Assert.Equal(string.Empty, editor.Slash.Menu.Query);
        Assert.Equal(editor.Slash.Menu.AllItems, editor.Slash.Menu.Items);
        Assert.Equal(0, editor.Slash.Menu.SelectedIndex);
    }

    [Fact]
    public void MovingCaretWithinQueryNarrowsQueryAndMovingBeforeSlashCloses()
    {
        var editor = SlashTestHelpers.EditorAt("x /head", 7);
        var path = new NodePath(0);
        Assert.True(editor.TryOpenAt(path, 2));
        Assert.True(editor.Slash.IsOpen);
        Assert.Equal("head", editor.Slash.Query);

        editor.SetCaret(new DocumentPosition(path, 6));

        Assert.True(editor.Slash.IsOpen);
        Assert.Equal("hea", editor.Slash.Query);
        Assert.Equal("hea", editor.Slash.Menu.Query);
        Assert.Equal(
            [BlockInsertKind.Heading1, BlockInsertKind.Heading2, BlockInsertKind.Heading3],
            editor.Slash.Menu.Items.Select(item => item.Kind));

        editor.SetCaret(new DocumentPosition(path, 3));

        Assert.True(editor.Slash.IsOpen);
        Assert.Equal(string.Empty, editor.Slash.Query);
        Assert.Equal(editor.Slash.Menu.AllItems, editor.Slash.Menu.Items);

        editor.SetCaret(new DocumentPosition(path, 2));

        Assert.False(editor.Slash.IsOpen);
        Assert.Equal("x /head", SlashTestHelpers.BlockText(editor.State.Document, path));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 2)),
            editor.State.Selection);

        var beforeSlash = SlashTestHelpers.EditorAt("x /head", 7);
        Assert.True(beforeSlash.TryOpenAt(path, 2));
        beforeSlash.SetCaret(new DocumentPosition(path, 1));

        Assert.False(beforeSlash.Slash.IsOpen);
        Assert.Equal("x /head", SlashTestHelpers.BlockText(beforeSlash.State.Document, path));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 1)),
            beforeSlash.State.Selection);
    }

    [Fact]
    public void RangeSelectionOrCaretMovingToAnotherBlockClosesSession()
    {
        var rangedEditor = SlashTestHelpers.EditorAt("/head", 5);
        var path = new NodePath(0);
        Assert.True(rangedEditor.TryOpenAt(path, 0));

        rangedEditor.SetSelection(DocumentSelection.Create(path, 1, 3));

        Assert.False(rangedEditor.Slash.IsOpen);
        Assert.Equal("/head", SlashTestHelpers.BlockText(rangedEditor.State.Document, path));
        Assert.Equal(DocumentSelection.Create(path, 1, 3), rangedEditor.State.Selection);
        Assert.Equal(string.Empty, rangedEditor.Slash.Query);

        var acrossBlocks = SlashTestHelpers.EditorAt(
            path,
            5,
            TestHelpers.Paragraph("/head"),
            TestHelpers.Paragraph("next"));
        Assert.True(acrossBlocks.TryOpenAt(path, 0));
        Assert.True(acrossBlocks.Slash.IsOpen);

        acrossBlocks.SetCaret(new DocumentPosition(new NodePath(1), 0));

        Assert.False(acrossBlocks.Slash.IsOpen);
        Assert.Equal("/head", SlashTestHelpers.BlockText(acrossBlocks.State.Document, path));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            acrossBlocks.State.Selection);
        Assert.Equal(string.Empty, acrossBlocks.Slash.Query);
        Assert.Equal(string.Empty, acrossBlocks.Slash.Menu.Query);
        Assert.Equal(acrossBlocks.Slash.Menu.AllItems, acrossBlocks.Slash.Menu.Items);
    }

    [Fact]
    public void RemovingSlashCharacterClosesSession()
    {
        var editor = SlashTestHelpers.EditorAt("/head", 5);
        var path = new NodePath(0);
        Assert.True(editor.TryOpenAt(path, 0));
        Assert.True(editor.Slash.IsOpen);

        var node = editor.State.Document.GetNode(path);
        var transaction = editor.State.CreateTransaction();
        transaction.SetDelta(path, node.Delta!.Delete(0, 1));
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, 4)));
        transaction.HistoryKind = HistoryKind.Structural;

        Assert.True(editor.State.Apply(transaction));

        Assert.False(editor.Slash.IsOpen);
        Assert.Equal("head", SlashTestHelpers.BlockText(editor.State.Document, path));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 4)),
            editor.State.Selection);
        Assert.Equal(string.Empty, editor.Slash.Query);
        Assert.Equal(string.Empty, editor.Slash.Menu.Query);
        Assert.Equal(editor.Slash.Menu.AllItems, editor.Slash.Menu.Items);
        Assert.Equal(0, editor.Slash.Menu.SelectedIndex);
    }

    [Fact]
    public void DeletingBlockAndUndoingClosesSessionSafely()
    {
        var path = new NodePath(0);
        var editor = SlashTestHelpers.EditorAt(
            path,
            3,
            TestHelpers.Paragraph("/he"),
            TestHelpers.Paragraph("next"));
        Assert.True(editor.TryOpenAt(path, 0));
        Assert.True(editor.Slash.IsOpen);
        Assert.Equal("he", editor.Slash.Query);

        Assert.True(editor.DeleteBlock(path));

        Assert.False(editor.Slash.IsOpen);
        var remaining = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal("next", remaining.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            editor.State.Selection);

        Assert.True(editor.State.Undo());

        Assert.False(editor.Slash.IsOpen);
        Assert.Equal(2, editor.State.Document.Root.Children.Count);
        Assert.Equal("/he", SlashTestHelpers.BlockText(editor.State.Document, path));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 3)),
            editor.State.Selection);

        var undoEditor = SlashTestHelpers.EditorAt();
        undoEditor.InsertText("/");
        undoEditor.InsertText("head");
        Assert.True(undoEditor.Slash.IsOpen);

        Assert.True(undoEditor.State.Undo());

        Assert.False(undoEditor.Slash.IsOpen);
        Assert.Equal(string.Empty, SlashTestHelpers.BlockText(undoEditor.State.Document, path));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
            undoEditor.State.Selection);
        Assert.Equal(string.Empty, undoEditor.Slash.Query);
        Assert.Equal(string.Empty, undoEditor.Slash.Menu.Query);
        Assert.Equal(undoEditor.Slash.Menu.AllItems, undoEditor.Slash.Menu.Items);
    }

    [Fact]
    public void SessionRaisesObservableNotificationsForOpenQueryAndClose()
    {
        var editor = SlashTestHelpers.EditorAt();
        var changed = new List<string?>();
        editor.Slash.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        editor.InsertText("/");

        Assert.Contains(nameof(SlashCommandSession.IsOpen), changed);
        Assert.Contains(nameof(SlashCommandSession.BlockPath), changed);
        Assert.Contains(nameof(SlashCommandSession.StartOffset), changed);
        Assert.Contains(nameof(SlashCommandSession.StartPosition), changed);

        changed.Clear();
        editor.InsertText("head");

        Assert.Contains(nameof(SlashCommandSession.Query), changed);
        Assert.Equal("head", editor.Slash.Query);

        changed.Clear();
        editor.Slash.Dismiss();

        Assert.Contains(nameof(SlashCommandSession.IsOpen), changed);
        Assert.Contains(nameof(SlashCommandSession.Query), changed);
        Assert.Contains(nameof(SlashCommandSession.BlockPath), changed);
        Assert.Contains(nameof(SlashCommandSession.StartOffset), changed);
        Assert.Contains(nameof(SlashCommandSession.StartPosition), changed);
    }
}
