namespace Unieditor.Core.Input;

/// <summary>
/// Stable command identifiers resolved by <see cref="StandardKeymap"/> and dispatched by an
/// input adapter. Movement commands move the caret or collapse a selection, while their
/// Extend counterparts keep the selection anchor and extend to the new focus position.
/// </summary>
public static class EditorCommandIds
{
    public const string Undo = "undo";
    public const string Redo = "redo";
    public const string SelectAll = "selectAll";
    public const string Copy = "copy";
    public const string Cut = "cut";
    public const string Paste = "paste";
    public const string ToggleBold = "toggleBold";
    public const string ToggleItalic = "toggleItalic";
    public const string ToggleUnderline = "toggleUnderline";
    public const string ToggleStrikethrough = "toggleStrikethrough";
    public const string ToggleInlineCode = "toggleInlineCode";
    public const string OpenLink = "openLink";
    public const string InsertNewline = "insertNewline";
    public const string InsertSoftLineBreak = "insertSoftLineBreak";
    public const string DeleteBackward = "deleteBackward";
    public const string DeleteForward = "deleteForward";
    public const string DeleteBackwardWord = "deleteBackwardWord";
    public const string DeleteForwardWord = "deleteForwardWord";
    public const string Indent = "indent";
    public const string Outdent = "outdent";
    public const string MoveLeft = "moveLeft";
    public const string MoveRight = "moveRight";
    public const string MoveWordLeft = "moveWordLeft";
    public const string MoveWordRight = "moveWordRight";
    public const string MoveLineStart = "moveLineStart";
    public const string MoveLineEnd = "moveLineEnd";
    public const string MoveDocumentStart = "moveDocumentStart";
    public const string MoveDocumentEnd = "moveDocumentEnd";
    public const string MoveUp = "moveUp";
    public const string MoveDown = "moveDown";
    public const string MovePageUp = "movePageUp";
    public const string MovePageDown = "movePageDown";
    public const string ExtendLeft = "extendLeft";
    public const string ExtendRight = "extendRight";
    public const string ExtendWordLeft = "extendWordLeft";
    public const string ExtendWordRight = "extendWordRight";
    public const string ExtendLineStart = "extendLineStart";
    public const string ExtendLineEnd = "extendLineEnd";
    public const string ExtendDocumentStart = "extendDocumentStart";
    public const string ExtendDocumentEnd = "extendDocumentEnd";
    public const string ExtendUp = "extendUp";
    public const string ExtendDown = "extendDown";
    public const string ExtendPageUp = "extendPageUp";
    public const string ExtendPageDown = "extendPageDown";
    public const string ClearSelection = "clearSelection";
}
