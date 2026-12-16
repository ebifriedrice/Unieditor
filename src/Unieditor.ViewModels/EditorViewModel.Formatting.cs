using Unieditor.Core.Commands;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    /// <summary>
    /// Applies a trimmed inline text color to the selection or stores a pending caret
    /// override. Null, empty or whitespace-only input removes the color. Returns false when
    /// the editor is read-only or nothing changed.
    /// </summary>
    public bool SetTextColor(string? color)
    {
        if (!IsEditable)
        {
            return false;
        }

        return FormattingCommands.SetTextColor(State, color);
    }

    /// <summary>
    /// Removes the inline text color from the selection or suppresses inherited color at a
    /// collapsed caret. Returns false when the editor is read-only or nothing changed.
    /// </summary>
    public bool RemoveTextColor()
    {
        if (!IsEditable)
        {
            return false;
        }

        return FormattingCommands.RemoveTextColor(State);
    }

    /// <summary>
    /// Returns the common text color for the selection or the effective caret color.
    /// Read-only queries work regardless of <see cref="IsEditable"/>.
    /// </summary>
    public string? GetTextColorAtSelection()
    {
        return FormattingCommands.GetTextColorAtSelection(State);
    }

    /// <summary>
    /// Returns whether the effective text color matches <paramref name="color"/>.
    /// Read-only queries work regardless of <see cref="IsEditable"/>.
    /// </summary>
    public bool IsTextColorActive(string color)
    {
        return FormattingCommands.IsTextColorActive(State, color);
    }

    /// <summary>
    /// Applies a trimmed inline background color to the selection or stores a pending caret
    /// override. Null, empty or whitespace-only input removes the color. Returns false when
    /// the editor is read-only or nothing changed.
    /// </summary>
    public bool SetBackgroundColor(string? color)
    {
        if (!IsEditable)
        {
            return false;
        }

        return FormattingCommands.SetBackgroundColor(State, color);
    }

    /// <summary>
    /// Removes the inline background color from the selection or suppresses inherited
    /// background color at a collapsed caret. Returns false when the editor is read-only or
    /// nothing changed.
    /// </summary>
    public bool RemoveBackgroundColor()
    {
        if (!IsEditable)
        {
            return false;
        }

        return FormattingCommands.RemoveBackgroundColor(State);
    }

    /// <summary>
    /// Returns the common background color for the selection or the effective caret color.
    /// Read-only queries work regardless of <see cref="IsEditable"/>.
    /// </summary>
    public string? GetBackgroundColorAtSelection()
    {
        return FormattingCommands.GetBackgroundColorAtSelection(State);
    }

    /// <summary>
    /// Returns whether the effective background color matches <paramref name="color"/>.
    /// Read-only queries work regardless of <see cref="IsEditable"/>.
    /// </summary>
    public bool IsBackgroundColorActive(string color)
    {
        return FormattingCommands.IsBackgroundColorActive(State, color);
    }
}
