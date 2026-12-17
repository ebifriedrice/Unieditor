namespace Unieditor.Core.Editing;

/// <summary>
/// Snapshot-based undo and redo stacks with coalescing rules for typing and IME
/// composition. Grouping is explicit: no timers are involved, and a group stays open until
/// another kind of edit, a manual selection change, a call to <see cref="SealOpenGroup"/> or
/// <see cref="FinishComposition"/>, or undo/redo closes it.
/// </summary>
public sealed class UndoManager
{
    public const int DefaultMaxDepth = 200;

    private readonly List<UndoEntry> _undo = new();
    private readonly List<UndoEntry> _redo = new();
    private List<UndoEntry>? _compositionRedoBackup;
    private HistoryKind? _openKind;

    public UndoManager(int maxDepth = DefaultMaxDepth)
    {
        if (maxDepth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDepth), maxDepth, "Max undo depth must be positive.");
        }

        MaxDepth = maxDepth;
    }

    public int MaxDepth { get; }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public int UndoCount => _undo.Count;

    public int RedoCount => _redo.Count;

    public IReadOnlyList<UndoEntry> UndoEntries => _undo.AsReadOnly();

    public IReadOnlyList<UndoEntry> RedoEntries => _redo.AsReadOnly();

    public bool IsGroupOpen => _openKind.HasValue;

    /// <summary>
    /// Records one transition according to <paramref name="kind"/>. Identical before/after
    /// snapshots are ignored so no-op composition updates cannot create empty undo steps.
    /// </summary>
    public void Record(EditorSnapshot before, EditorSnapshot after, HistoryKind kind)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        if (kind == HistoryKind.None)
        {
            SealOpenGroup();
            return;
        }

        if (before.Equals(after))
        {
            if (_openKind.HasValue && _openKind != kind)
            {
                SealOpenGroup();
            }

            return;
        }

        switch (kind)
        {
            case HistoryKind.Typing:
                if (_openKind == HistoryKind.Typing && _undo.Count > 0)
                {
                    _undo[^1] = _undo[^1] with { After = after };
                    return;
                }

                PushOpenEntry(new UndoEntry(before, after, HistoryKind.Typing), HistoryKind.Typing);
                return;

            case HistoryKind.Composition:
                if (_openKind == HistoryKind.Composition && _undo.Count > 0)
                {
                    var merged = _undo[^1] with { After = after };
                    if (merged.Before.Equals(merged.After))
                    {
                        _undo.RemoveAt(_undo.Count - 1);
                        _openKind = null;
                        RestoreCompositionRedo();
                    }
                    else
                    {
                        _undo[^1] = merged;
                    }

                    return;
                }

                PushOpenEntry(new UndoEntry(before, after, HistoryKind.Composition), HistoryKind.Composition);
                return;

            case HistoryKind.Structural:
                SealOpenGroup();
                _undo.Add(new UndoEntry(before, after, HistoryKind.Structural));
                EnforceMaxDepth();
                _redo.Clear();
                return;

            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown history kind.");
        }
    }

    /// <summary>
    /// Closes any open typing or composition group so the next edit starts a fresh step.
    /// </summary>
    public void SealOpenGroup()
    {
        if (_openKind == HistoryKind.Composition)
        {
            _compositionRedoBackup = null;
        }

        _openKind = null;
    }

    /// <summary>
    /// Closes an open composition group. A subsequent composition update creates a new step.
    /// </summary>
    public void FinishComposition()
    {
        if (_openKind == HistoryKind.Composition)
        {
            _openKind = null;
            _compositionRedoBackup = null;
        }
    }

    /// <summary>
    /// Removes the currently open composition entry and closes the group. Cancelling an IME
    /// composition after the document has been restored to its pre-composition content must
    /// leave no undo step behind, even though persistent document edits produce fresh node
    /// and document instances that are not reference-equal to the snapshots before the edit.
    /// </summary>
    public bool DiscardOpenComposition()
    {
        if (_openKind != HistoryKind.Composition)
        {
            return false;
        }

        _openKind = null;
        if (_undo.Count > 0 && _undo[^1].Kind == HistoryKind.Composition)
        {
            _undo.RemoveAt(_undo.Count - 1);
        }

        RestoreCompositionRedo();
        return true;
    }

    /// <summary>
    /// Returns the snapshot the next undo would restore without consuming history. Used by
    /// read-only guards that reject an undo before it can pop the entry.
    /// </summary>
    public bool TryPeekUndo(out EditorSnapshot snapshot)
    {
        if (_undo.Count == 0)
        {
            snapshot = null!;
            return false;
        }

        snapshot = _undo[^1].Before;
        return true;
    }

    /// <summary>
    /// Returns the snapshot the next redo would restore without consuming history. Used by
    /// read-only guards that reject a redo before it can pop the entry.
    /// </summary>
    public bool TryPeekRedo(out EditorSnapshot snapshot)
    {
        if (_redo.Count == 0)
        {
            snapshot = null!;
            return false;
        }

        snapshot = _redo[^1].After;
        return true;
    }

    public bool TryUndo(out EditorSnapshot snapshot)
    {
        SealOpenGroup();
        if (_undo.Count == 0)
        {
            snapshot = null!;
            return false;
        }

        var entry = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(entry);
        snapshot = entry.Before;
        return true;
    }

    public EditorSnapshot? Undo()
    {
        return TryUndo(out var snapshot) ? snapshot : null;
    }

    public bool Undo(out EditorSnapshot snapshot)
    {
        return TryUndo(out snapshot);
    }

    public bool TryRedo(out EditorSnapshot snapshot)
    {
        SealOpenGroup();
        if (_redo.Count == 0)
        {
            snapshot = null!;
            return false;
        }

        var entry = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(entry);
        EnforceMaxDepth();
        snapshot = entry.After;
        return true;
    }

    public EditorSnapshot? Redo()
    {
        return TryRedo(out var snapshot) ? snapshot : null;
    }

    public bool Redo(out EditorSnapshot snapshot)
    {
        return TryRedo(out snapshot);
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        _compositionRedoBackup = null;
        _openKind = null;
    }

    private void PushOpenEntry(UndoEntry entry, HistoryKind kind)
    {
        SealOpenGroup();
        _compositionRedoBackup = kind == HistoryKind.Composition && _redo.Count > 0
            ? new List<UndoEntry>(_redo)
            : null;
        _undo.Add(entry);
        EnforceMaxDepth();
        _redo.Clear();
        _openKind = kind;
    }

    private void RestoreCompositionRedo()
    {
        if (_compositionRedoBackup is null)
        {
            return;
        }

        _redo.Clear();
        _redo.AddRange(_compositionRedoBackup);
        _compositionRedoBackup = null;
    }

    private void EnforceMaxDepth()
    {
        if (_undo.Count > MaxDepth)
        {
            _undo.RemoveRange(0, _undo.Count - MaxDepth);
        }
    }
}
