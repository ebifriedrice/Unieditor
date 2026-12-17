using Unieditor.Core.Commands;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    /// <summary>
    /// Applies an inline href to the current selection after trimming. Null, empty or
    /// whitespace-only input removes the link. Returns false when the editor is read-only or
    /// the selection cannot accept a link.
    /// </summary>
    public bool SetLink(string? url)
    {
        if (!IsEditable || !IsSelectionContentEditable)
        {
            return false;
        }

        return FormattingCommands.SetLink(State, url);
    }

    /// <summary>
    /// Removes the inline href from the current selection. Returns false when the editor is
    /// read-only or the selection carries no link to remove.
    /// </summary>
    public bool RemoveLink()
    {
        if (!IsEditable || !IsSelectionContentEditable)
        {
            return false;
        }

        return FormattingCommands.SetLink(State, null);
    }
}
