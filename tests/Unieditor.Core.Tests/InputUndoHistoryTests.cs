using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InputUndoHistoryTests
{
    private static EditorSnapshot Snapshot(string text)
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text))]));
        var position = new DocumentPosition(new NodePath(0), text.Length);
        return new EditorSnapshot(
            document,
            DocumentSelection.Collapsed(position),
            position,
            Attributes.Empty);
    }

    [Fact]
    public void DiscardOpenCompositionRemovesOnlyTheOpenCompositionEntry()
    {
        var manager = new UndoManager();
        var s0 = Snapshot("a");
        var s1 = Snapshot("ab");
        var s2 = Snapshot("abc");
        manager.Record(s0, s1, HistoryKind.Structural);
        manager.Record(s1, s2, HistoryKind.Composition);
        Assert.Equal(2, manager.UndoCount);
        Assert.True(manager.IsGroupOpen);

        Assert.True(manager.DiscardOpenComposition());
        Assert.False(manager.DiscardOpenComposition());

        Assert.Equal(1, manager.UndoCount);
        Assert.False(manager.IsGroupOpen);
        Assert.Equal(HistoryKind.Structural, manager.UndoEntries[0].Kind);
        Assert.Equal(s1, manager.UndoEntries[0].After);
        Assert.True(manager.TryUndo(out var undone));
        Assert.Equal(s0, undone);
        Assert.False(manager.CanUndo);
    }

    [Fact]
    public void DiscardOpenCompositionWorksWhenPersistentDocumentsAreDistinctInstances()
    {
        var manager = new UndoManager();
        var before = Snapshot("same");
        var after = Snapshot("same");
        Assert.NotSame(before.Document, after.Document);
        manager.Record(before, after, HistoryKind.Composition);
        Assert.Equal(1, manager.UndoCount);

        Assert.True(manager.DiscardOpenComposition());

        Assert.Equal(0, manager.UndoCount);
        Assert.False(manager.CanUndo);
        Assert.False(manager.IsGroupOpen);
    }

    [Fact]
    public void DiscardOpenCompositionDoesNotDiscardTypingOrSealedEntries()
    {
        var manager = new UndoManager();
        var s0 = Snapshot("");
        var s1 = Snapshot("a");
        var s2 = Snapshot("ab");
        manager.Record(s0, s1, HistoryKind.Typing);

        Assert.False(manager.DiscardOpenComposition());
        Assert.Equal(1, manager.UndoCount);
        Assert.True(manager.IsGroupOpen);
        Assert.True(manager.TryUndo(out var undone));
        Assert.Equal(s0, undone);

        manager.Record(s0, s1, HistoryKind.Structural);
        manager.Record(s1, s2, HistoryKind.Composition);
        manager.FinishComposition();
        Assert.False(manager.DiscardOpenComposition());
        Assert.Equal(2, manager.UndoCount);
    }

    [Fact]
    public void DiscardOpenCompositionRestoresRedoStackButFinishCompositionDropsIt()
    {
        var manager = new UndoManager();
        var s0 = Snapshot("");
        var s1 = Snapshot("a");
        var branch = Snapshot("branch");
        manager.Record(s0, s1, HistoryKind.Structural);
        Assert.True(manager.TryUndo(out _));
        Assert.Equal(1, manager.RedoCount);

        manager.Record(s0, branch, HistoryKind.Composition);
        Assert.Equal(1, manager.UndoCount);
        Assert.Equal(0, manager.RedoCount);

        Assert.True(manager.DiscardOpenComposition());
        Assert.Equal(0, manager.UndoCount);
        Assert.Equal(1, manager.RedoCount);
        Assert.True(manager.TryRedo(out var redone));
        Assert.Equal(s1, redone);

        var committed = new UndoManager();
        committed.Record(s0, s1, HistoryKind.Structural);
        Assert.True(committed.TryUndo(out _));
        committed.Record(s0, branch, HistoryKind.Composition);
        committed.FinishComposition();
        Assert.False(committed.DiscardOpenComposition());
        Assert.Equal(0, committed.RedoCount);
        Assert.Equal(1, committed.UndoCount);
    }
}
