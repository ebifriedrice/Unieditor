using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingUndoManagerTests
{
    private static EditorSnapshot Snapshot(
        int index,
        DocumentSelection? selection = null,
        DocumentPosition? anchor = null,
        Attributes? pending = null)
    {
        var document = new Document(
            new Node(
                BlockTypes.Page,
                children: [EditingTestHelpers.Paragraph($"doc-{index}")]));
        return new EditorSnapshot(
            document,
            selection,
            anchor,
            pending ?? Attributes.Empty);
    }

    [Fact]
    public void StructuralEditsPushSealedEntriesAndClearRedo()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var manager = new UndoManager();

        manager.Record(s0, s1, HistoryKind.Structural);

        Assert.Equal(1, manager.UndoCount);
        Assert.Equal(0, manager.RedoCount);
        Assert.False(manager.IsGroupOpen);
        var first = manager.UndoEntries[0];
        Assert.Equal(s0, first.Before);
        Assert.Equal(s1, first.After);
        Assert.Equal(HistoryKind.Structural, first.Kind);

        manager.Record(s1, s2, HistoryKind.Structural);
        Assert.Equal(2, manager.UndoCount);
        Assert.False(manager.IsGroupOpen);

        Assert.True(manager.TryUndo(out var undone));
        Assert.Equal(s1, undone);
        Assert.True(manager.CanRedo);

        Assert.True(manager.TryRedo(out var redone));
        Assert.Equal(s2, redone);
        Assert.False(manager.CanRedo);
    }

    [Fact]
    public void TypingCoalescesUntilAnotherKindOrSealIsRecorded()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var s3 = Snapshot(3);
        var s4 = Snapshot(4);
        var s5 = Snapshot(5);
        var manager = new UndoManager();

        manager.Record(s0, s1, HistoryKind.Typing);
        manager.Record(s1, s2, HistoryKind.Typing);
        manager.Record(s2, s3, HistoryKind.Typing);

        Assert.Equal(1, manager.UndoCount);
        Assert.True(manager.IsGroupOpen);
        var typing = manager.UndoEntries[0];
        Assert.Equal(s0, typing.Before);
        Assert.Equal(s3, typing.After);
        Assert.Equal(HistoryKind.Typing, typing.Kind);

        manager.Record(s3, s4, HistoryKind.Structural);
        Assert.Equal(2, manager.UndoCount);
        Assert.False(manager.IsGroupOpen);

        manager.Record(s4, s5, HistoryKind.Typing);
        Assert.Equal(3, manager.UndoCount);
        Assert.True(manager.IsGroupOpen);

        Assert.True(manager.TryUndo(out var undone));
        Assert.Equal(s4, undone);
        Assert.True(manager.TryUndo(out undone));
        Assert.Equal(s3, undone);
        Assert.True(manager.TryUndo(out undone));
        Assert.Equal(s0, undone);
        Assert.False(manager.CanUndo);
    }

    [Fact]
    public void TypingAfterSealStartsANewUndoStep()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var manager = new UndoManager();

        manager.Record(s0, s1, HistoryKind.Typing);
        manager.SealOpenGroup();
        Assert.False(manager.IsGroupOpen);

        manager.Record(s1, s2, HistoryKind.Typing);

        Assert.Equal(2, manager.UndoCount);
        Assert.Equal(HistoryKind.Typing, manager.UndoEntries[1].Kind);
        Assert.Equal(s1, manager.UndoEntries[1].Before);
        Assert.Equal(s2, manager.UndoEntries[1].After);
    }

    [Fact]
    public void CompositionGroupsUpdatesUntilFinishComposition()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var s3 = Snapshot(3);
        var s4 = Snapshot(4);
        var manager = new UndoManager();

        manager.Record(s0, s1, HistoryKind.Composition);
        manager.Record(s1, s2, HistoryKind.Composition);
        manager.Record(s2, s3, HistoryKind.Composition);

        Assert.Equal(1, manager.UndoCount);
        Assert.True(manager.IsGroupOpen);
        var entry = manager.UndoEntries[0];
        Assert.Equal(s0, entry.Before);
        Assert.Equal(s3, entry.After);
        Assert.Equal(HistoryKind.Composition, entry.Kind);

        manager.FinishComposition();
        Assert.False(manager.IsGroupOpen);

        manager.Record(s3, s4, HistoryKind.Composition);
        Assert.Equal(2, manager.UndoCount);
        Assert.True(manager.IsGroupOpen);
        Assert.Equal(s3, manager.UndoEntries[1].Before);
        Assert.Equal(s4, manager.UndoEntries[1].After);

        Assert.True(manager.TryUndo(out var undone));
        Assert.Equal(s3, undone);
        Assert.True(manager.TryUndo(out undone));
        Assert.Equal(s0, undone);
    }

    [Fact]
    public void SwitchingBetweenTypingAndCompositionSealsThePreviousGroup()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var s3 = Snapshot(3);
        var manager = new UndoManager();

        manager.Record(s0, s1, HistoryKind.Typing);
        manager.Record(s1, s2, HistoryKind.Composition);
        manager.Record(s2, s3, HistoryKind.Composition);

        Assert.Equal(2, manager.UndoCount);
        Assert.Equal(HistoryKind.Typing, manager.UndoEntries[0].Kind);
        Assert.Equal(HistoryKind.Composition, manager.UndoEntries[1].Kind);
        Assert.Equal(s1, manager.UndoEntries[1].Before);
        Assert.Equal(s3, manager.UndoEntries[1].After);
    }

    [Fact]
    public void IdenticalCompositionEntryIsDroppedWithoutClearingRedo()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var manager = new UndoManager();
        manager.Record(s0, s1, HistoryKind.Structural);
        Assert.True(manager.TryUndo(out _));
        Assert.Equal(1, manager.RedoCount);

        manager.Record(s1, s1, HistoryKind.Composition);

        Assert.Equal(0, manager.UndoCount);
        Assert.Equal(1, manager.RedoCount);
        Assert.False(manager.IsGroupOpen);
        Assert.True(manager.TryRedo(out var redone));
        Assert.Equal(s1, redone);
    }

    [Fact]
    public void CompositionReturningToInitialSnapshotDropsTheOpenEntry()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var manager = new UndoManager();

        manager.Record(s0, s1, HistoryKind.Composition);
        Assert.Equal(1, manager.UndoCount);
        Assert.True(manager.IsGroupOpen);

        manager.Record(s1, s0, HistoryKind.Composition);

        Assert.Equal(0, manager.UndoCount);
        Assert.False(manager.IsGroupOpen);
        Assert.False(manager.CanUndo);
    }

    [Fact]
    public void IdenticalRecordOfAnotherKindSealsTheOpenGroup()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var manager = new UndoManager();
        manager.Record(s0, s1, HistoryKind.Typing);
        Assert.True(manager.IsGroupOpen);

        manager.Record(s1, s1, HistoryKind.Structural);

        Assert.False(manager.IsGroupOpen);
        Assert.Equal(1, manager.UndoCount);
        Assert.Equal(s1, manager.UndoEntries[0].After);
    }

    [Fact]
    public void NoneRecordsNoHistoryPreservesRedoAndSealsOpenGroup()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var s3 = Snapshot(3);
        var manager = new UndoManager();
        manager.Record(s0, s1, HistoryKind.Structural);
        Assert.True(manager.TryUndo(out _));
        Assert.Equal(1, manager.RedoCount);

        manager.Record(s0, s2, HistoryKind.None);

        Assert.Equal(0, manager.UndoCount);
        Assert.Equal(1, manager.RedoCount);
        Assert.False(manager.IsGroupOpen);

        var typingManager = new UndoManager();
        typingManager.Record(s0, s1, HistoryKind.Typing);
        Assert.True(typingManager.IsGroupOpen);

        typingManager.Record(s1, s2, HistoryKind.None);

        Assert.Equal(1, typingManager.UndoCount);
        Assert.False(typingManager.IsGroupOpen);
        Assert.Equal(s1, typingManager.UndoEntries[0].After);

        typingManager.Record(s2, s3, HistoryKind.Typing);
        Assert.Equal(2, typingManager.UndoCount);
        Assert.Equal(s2, typingManager.UndoEntries[1].Before);
        Assert.Equal(s3, typingManager.UndoEntries[1].After);
    }

    [Fact]
    public void NewEditAfterUndoClearsRedo()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var branch = Snapshot(9);
        var manager = new UndoManager();
        manager.Record(s0, s1, HistoryKind.Structural);
        manager.Record(s1, s2, HistoryKind.Structural);
        Assert.True(manager.TryUndo(out _));
        Assert.Equal(1, manager.RedoCount);

        manager.Record(s1, branch, HistoryKind.Structural);

        Assert.Equal(0, manager.RedoCount);
        Assert.False(manager.CanRedo);
        Assert.Equal(2, manager.UndoCount);

        var typingManager = new UndoManager();
        typingManager.Record(s0, s1, HistoryKind.Typing);
        Assert.True(typingManager.TryUndo(out _));
        Assert.Equal(1, typingManager.RedoCount);
        typingManager.Record(s0, branch, HistoryKind.Typing);
        Assert.Equal(0, typingManager.RedoCount);
        Assert.Equal(1, typingManager.UndoCount);

        var compositionManager = new UndoManager();
        compositionManager.Record(s0, s1, HistoryKind.Composition);
        Assert.True(compositionManager.TryUndo(out _));
        Assert.Equal(1, compositionManager.RedoCount);
        compositionManager.Record(s0, branch, HistoryKind.Composition);
        Assert.Equal(0, compositionManager.RedoCount);
    }

    [Fact]
    public void UndoAndRedoMoveEntriesBetweenStacksWithoutRecording()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var s3 = Snapshot(3);
        var manager = new UndoManager();
        manager.Record(s0, s1, HistoryKind.Structural);
        manager.Record(s1, s2, HistoryKind.Structural);
        manager.Record(s2, s3, HistoryKind.Structural);

        Assert.True(manager.Undo(out var undone));
        Assert.Equal(s2, undone);
        Assert.Equal(2, manager.UndoCount);
        Assert.Equal(1, manager.RedoCount);
        Assert.True(manager.Undo(out undone));
        Assert.Equal(s1, undone);
        Assert.True(manager.Undo(out undone));
        Assert.Equal(s0, undone);
        Assert.False(manager.CanUndo);
        Assert.Equal(3, manager.RedoCount);
        Assert.False(manager.Undo(out _));

        Assert.True(manager.Redo(out var redone));
        Assert.Equal(s1, redone);
        Assert.True(manager.Redo(out redone));
        Assert.Equal(s2, redone);
        Assert.True(manager.Redo(out redone));
        Assert.Equal(s3, redone);
        Assert.Equal(3, manager.UndoCount);
        Assert.Equal(0, manager.RedoCount);
        Assert.Null(manager.Redo());

        Assert.Equal(
            [HistoryKind.Structural, HistoryKind.Structural, HistoryKind.Structural],
            manager.UndoEntries.Select(entry => entry.Kind));
    }

    [Fact]
    public void OpenGroupIsSealedByUndoAndRedo()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var manager = new UndoManager();
        manager.Record(s0, s1, HistoryKind.Composition);
        Assert.True(manager.IsGroupOpen);

        Assert.True(manager.TryUndo(out var undone));
        Assert.Equal(s0, undone);
        Assert.False(manager.IsGroupOpen);

        Assert.True(manager.TryRedo(out var redone));
        Assert.Equal(s1, redone);
        Assert.False(manager.IsGroupOpen);

        manager.Record(s1, s2, HistoryKind.Composition);
        Assert.Equal(2, manager.UndoCount);
        Assert.Equal(s1, manager.UndoEntries[1].Before);
    }

    [Fact]
    public void UndoDepthEvictsOldestEntries()
    {
        var snapshots = Enumerable.Range(0, 6).Select(index => Snapshot(index)).ToArray();
        var manager = new UndoManager(maxDepth: 3);
        Assert.Equal(3, manager.MaxDepth);

        for (var i = 0; i < 5; i++)
        {
            manager.Record(snapshots[i], snapshots[i + 1], HistoryKind.Structural);
        }

        Assert.Equal(3, manager.UndoCount);
        Assert.True(manager.TryUndo(out var undone));
        Assert.Equal(snapshots[4], undone);
        Assert.True(manager.TryUndo(out undone));
        Assert.Equal(snapshots[3], undone);
        Assert.True(manager.TryUndo(out undone));
        Assert.Equal(snapshots[2], undone);
        Assert.False(manager.CanUndo);

        Assert.Throws<ArgumentOutOfRangeException>(() => new UndoManager(maxDepth: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UndoManager(maxDepth: -5));
    }

    [Fact]
    public void DefaultUndoDepthIsTwoHundredWithOldestEviction()
    {
        var manager = new UndoManager();
        Assert.Equal(200, UndoManager.DefaultMaxDepth);
        Assert.Equal(200, manager.MaxDepth);

        var snapshots = Enumerable.Range(0, 206).Select(index => Snapshot(index)).ToArray();
        for (var i = 0; i < 205; i++)
        {
            manager.Record(snapshots[i], snapshots[i + 1], HistoryKind.Structural);
        }

        Assert.Equal(200, manager.UndoCount);
        EditorSnapshot? lastUndone = null;
        for (var i = 0; i < 200; i++)
        {
            Assert.True(manager.TryUndo(out var undone));
            lastUndone = undone;
        }

        Assert.False(manager.CanUndo);
        Assert.Equal(snapshots[5], lastUndone);
    }

    [Fact]
    public void ClearResetsStacksAndOpenGroup()
    {
        var s0 = Snapshot(0);
        var s1 = Snapshot(1);
        var s2 = Snapshot(2);
        var manager = new UndoManager();
        manager.Record(s0, s1, HistoryKind.Typing);
        Assert.True(manager.IsGroupOpen);
        manager.Record(s1, s2, HistoryKind.Structural);
        Assert.True(manager.TryUndo(out _));
        Assert.True(manager.CanUndo);
        Assert.True(manager.CanRedo);

        manager.Clear();

        Assert.Equal(0, manager.UndoCount);
        Assert.Equal(0, manager.RedoCount);
        Assert.False(manager.CanUndo);
        Assert.False(manager.CanRedo);
        Assert.False(manager.IsGroupOpen);
        Assert.Empty(manager.UndoEntries);
        Assert.Empty(manager.RedoEntries);
        Assert.False(manager.TryUndo(out _));
        Assert.False(manager.TryRedo(out _));
    }

    [Fact]
    public void SnapshotsDifferingOnlyInSelectionAnchorOrMarksAreDistinct()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var selection = DocumentSelection.Create(new NodePath(0), 1, 3);
        var before = new EditorSnapshot(document, selection, new DocumentPosition(new NodePath(0), 1), Attributes.Empty);
        var afterAnchor = new EditorSnapshot(document, selection, new DocumentPosition(new NodePath(0), 3), Attributes.Empty);
        var marks = Attributes.From([new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, true)]);
        var afterMarks = new EditorSnapshot(document, selection, new DocumentPosition(new NodePath(0), 1), marks);
        var manager = new UndoManager();

        manager.Record(before, afterAnchor, HistoryKind.Structural);
        manager.Record(afterAnchor, afterMarks, HistoryKind.Structural);

        Assert.Equal(2, manager.UndoCount);
        Assert.Equal(afterAnchor, manager.UndoEntries[0].After);
        Assert.Equal(afterMarks, manager.UndoEntries[1].After);
        Assert.Throws<ArgumentNullException>(() => manager.Record(null!, afterMarks, HistoryKind.Structural));
        Assert.Throws<ArgumentNullException>(() => manager.Record(before, null!, HistoryKind.Structural));
    }
}
