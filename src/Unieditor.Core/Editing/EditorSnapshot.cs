using Unieditor.Core.Documents;

namespace Unieditor.Core.Editing;

/// <summary>
/// The complete restorable editing state captured for one side of an undo step. Composition
/// UI state is intentionally excluded because it is ephemeral and never restored.
/// </summary>
public sealed record EditorSnapshot(
    Document Document,
    DocumentSelection? Selection,
    DocumentPosition? SelectionAnchor,
    Attributes PendingMarks);

/// <summary>
/// One undo history entry connecting two editing snapshots.
/// </summary>
public sealed record UndoEntry(EditorSnapshot Before, EditorSnapshot After, HistoryKind Kind);
