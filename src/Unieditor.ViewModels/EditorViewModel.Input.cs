using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    public void InsertText(string text)
    {
        if (!IsEditable || !IsSelectionContentEditable || string.IsNullOrEmpty(text))
        {
            return;
        }

        var slashTrigger = TryGetSlashTrigger(text, out var blockPath, out var slashOffset);
        TextEditingCommands.InsertText(State, text, Shortcuts);
        if (slashTrigger)
        {
            Slash.TryOpenAt(blockPath, slashOffset);
        }
    }

    /// <summary>
    /// Tries to open a slash command session for an existing slash character at
    /// <paramref name="slashOffset"/> in <paramref name="blockPath"/>. Mainly useful for tests
    /// and programmatic UI adapters; typed input normally opens through <see cref="InsertText"/>.
    /// </summary>
    public bool TryOpenAt(NodePath blockPath, int slashOffset)
    {
        return Slash.TryOpenAt(blockPath, slashOffset);
    }

    private bool TryGetSlashTrigger(string text, out NodePath blockPath, out int slashOffset)
    {
        blockPath = default;
        slashOffset = 0;
        if (!string.Equals(text, "/", StringComparison.Ordinal))
        {
            return false;
        }

        var selection = State.Selection;
        if (selection is null ||
            !selection.IsCollapsed ||
            !DocumentText.TryGetTextBlock(State.Document, selection.Start.Path, out var block))
        {
            return false;
        }

        var blockText = block.Node.Delta!.PlainText;
        var offset = Math.Clamp(selection.Start.Offset, 0, blockText.Length);
        if (offset > 0 && !char.IsWhiteSpace(blockText[offset - 1]))
        {
            return false;
        }

        blockPath = selection.Start.Path;
        slashOffset = offset;
        return true;
    }

    public bool InsertNewline()
    {
        if (!IsEditable || !IsSelectionContentEditable)
        {
            return false;
        }

        return TextEditingCommands.InsertNewline(State, Shortcuts);
    }

    public bool HandleKey(KeyGesture gesture)
    {
        if (Slash.IsOpen && gesture.Modifiers == KeyModifiers.None)
        {
            switch (gesture.Key)
            {
                case EditorKey.Up:
                    Slash.MoveSelection(-1);
                    return true;

                case EditorKey.Down:
                    Slash.MoveSelection(1);
                    return true;

                case EditorKey.Enter:
                    Slash.ExecuteSelected();
                    return true;

                case EditorKey.Escape:
                    Slash.Dismiss();
                    return true;
            }
        }

        if (gesture.Modifiers == KeyModifiers.None && gesture.Key == EditorKey.Escape)
        {
            if (Toolbar.IsLinkEditorOpen)
            {
                Toolbar.CancelLinkEditor();
                return true;
            }

            if (Toolbar.IsBlockTypePickerOpen)
            {
                Toolbar.CloseBlockTypePicker();
                return true;
            }

            if (Toolbar.IsColorMenuOpen)
            {
                Toolbar.CloseColorMenu();
                return true;
            }
        }

        if (IsEditable &&
            gesture.Key == EditorKey.Tab &&
            gesture.Modifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            var forward = gesture.Modifiers == KeyModifiers.None;
            if (TableCommands.NavigateCell(State, forward))
            {
                return true;
            }
        }

        if (!Keymap.TryResolve(gesture, out var commandId))
        {
            return false;
        }

        switch (commandId)
        {
            case EditorCommandIds.Undo:
                Undo();
                return true;

            case EditorCommandIds.Redo:
                Redo();
                return true;

            case EditorCommandIds.SelectAll:
                SelectAll();
                return true;

            case EditorCommandIds.Copy:
                _ = CopyAsync();
                return true;

            case EditorCommandIds.Cut:
                if (!IsEditable || !IsSelectionContentEditable)
                {
                    return false;
                }

                _ = CutAsync();
                return true;

            case EditorCommandIds.Paste:
                if (!IsEditable || !IsSelectionContentEditable)
                {
                    return false;
                }

                _ = PasteAsync();
                return true;

            case EditorCommandIds.ToggleBold:
                return ExecuteEditable(ToggleBold);

            case EditorCommandIds.ToggleItalic:
                return ExecuteEditable(ToggleItalic);

            case EditorCommandIds.ToggleUnderline:
                return ExecuteEditable(ToggleUnderline);

            case EditorCommandIds.ToggleStrikethrough:
                return ExecuteEditable(ToggleStrikethrough);

            case EditorCommandIds.ToggleInlineCode:
                return ExecuteEditable(ToggleInlineCode);

            case EditorCommandIds.OpenLink:
                if (!IsEditable || !Toolbar.IsVisible || !CanEditSelection)
                {
                    return false;
                }

                Toolbar.OpenLinkEditor();
                return true;

            case EditorCommandIds.InsertNewline:
                return ExecuteEditable(() => TextEditingCommands.InsertNewline(State, Shortcuts));

            case EditorCommandIds.InsertSoftLineBreak:
                return ExecuteEditable(() => TextEditingCommands.InsertSoftLineBreak(State));

            case EditorCommandIds.DeleteBackward:
                return ExecuteEditable(() => TextEditingCommands.DeleteBackward(State));

            case EditorCommandIds.DeleteForward:
                return ExecuteEditable(() => TextEditingCommands.DeleteForward(State));

            case EditorCommandIds.DeleteBackwardWord:
                return ExecuteEditable(() => TextEditingCommands.DeleteBackwardWord(State));

            case EditorCommandIds.DeleteForwardWord:
                return ExecuteEditable(() => TextEditingCommands.DeleteForwardWord(State));

            case EditorCommandIds.Indent:
                return ExecuteEditable(() => BlockCommands.Indent(State));

            case EditorCommandIds.Outdent:
                return ExecuteEditable(() => BlockCommands.Outdent(State));

            case EditorCommandIds.MoveLeft:
                SelectionCommands.MoveLeft(State);
                return true;

            case EditorCommandIds.MoveRight:
                SelectionCommands.MoveRight(State);
                return true;

            case EditorCommandIds.MoveWordLeft:
                SelectionCommands.MoveWordLeft(State);
                return true;

            case EditorCommandIds.MoveWordRight:
                SelectionCommands.MoveWordRight(State);
                return true;

            case EditorCommandIds.MoveLineStart:
                SelectionCommands.MoveLineStart(State);
                return true;

            case EditorCommandIds.MoveLineEnd:
                SelectionCommands.MoveLineEnd(State);
                return true;

            case EditorCommandIds.MoveDocumentStart:
                SelectionCommands.MoveDocumentStart(State);
                return true;

            case EditorCommandIds.MoveDocumentEnd:
                SelectionCommands.MoveDocumentEnd(State);
                return true;

            case EditorCommandIds.ExtendLeft:
                SelectionCommands.MoveLeft(State, extend: true);
                return true;

            case EditorCommandIds.ExtendRight:
                SelectionCommands.MoveRight(State, extend: true);
                return true;

            case EditorCommandIds.ExtendWordLeft:
                SelectionCommands.MoveWordLeft(State, extend: true);
                return true;

            case EditorCommandIds.ExtendWordRight:
                SelectionCommands.MoveWordRight(State, extend: true);
                return true;

            case EditorCommandIds.ExtendLineStart:
                SelectionCommands.MoveLineStart(State, extend: true);
                return true;

            case EditorCommandIds.ExtendLineEnd:
                SelectionCommands.MoveLineEnd(State, extend: true);
                return true;

            case EditorCommandIds.ExtendDocumentStart:
                SelectionCommands.MoveDocumentStart(State, extend: true);
                return true;

            case EditorCommandIds.ExtendDocumentEnd:
                SelectionCommands.MoveDocumentEnd(State, extend: true);
                return true;

            case EditorCommandIds.MoveUp:
            case EditorCommandIds.MoveDown:
            case EditorCommandIds.MovePageUp:
            case EditorCommandIds.MovePageDown:
            case EditorCommandIds.ExtendUp:
            case EditorCommandIds.ExtendDown:
            case EditorCommandIds.ExtendPageUp:
            case EditorCommandIds.ExtendPageDown:
                return false;

            case EditorCommandIds.ClearSelection:
                State.SetSelection(null);
                return true;

            default:
                return false;
        }
    }

    private bool ExecuteEditable(Action action)
    {
        if (!IsEditable || !CanEditSelection)
        {
            return false;
        }

        action();
        return true;
    }
}
