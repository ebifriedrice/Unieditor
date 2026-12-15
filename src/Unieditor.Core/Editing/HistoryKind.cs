namespace Unieditor.Core.Editing;

/// <summary>
/// Classifies how an edit participates in undo history.
/// </summary>
public enum HistoryKind
{
    /// <summary>
    /// A discrete structural edit. Every structural edit becomes its own sealed undo step.
    /// </summary>
    Structural,

    /// <summary>
    /// Text typing that coalesces with an open typing step.
    /// </summary>
    Typing,

    /// <summary>
    /// IME preedit updates that coalesce until composition finishes.
    /// </summary>
    Composition,

    /// <summary>
    /// An edit that is deliberately excluded from history and leaves redo intact.
    /// </summary>
    None,
}
