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
        if (!IsEditable || !IsSelectionContentEditable)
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
        if (!IsEditable || !IsSelectionContentEditable)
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
        if (!IsEditable || !IsSelectionContentEditable)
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
        if (!IsEditable || !IsSelectionContentEditable)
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

    /// <summary>
    /// Applies a block alignment to every text block touched by the selection, or the caret
    /// block when collapsed. Null, empty, whitespace-only and "left" input remove the
    /// attribute; "center" and "right" are accepted case-insensitively. Returns false when
    /// the editor is read-only, the value is invalid or nothing changed.
    /// </summary>
    public bool SetAlignment(string? alignment)
    {
        if (!IsEditable || !IsSelectionContentEditable)
        {
            return false;
        }

        return FormattingCommands.SetAlignment(State, alignment);
    }

    /// <summary>
    /// Returns the common alignment for the text blocks touched by the selection, or null
    /// for the left default, mixed alignments or a missing selection. Read-only queries work
    /// regardless of <see cref="IsEditable"/>.
    /// </summary>
    public string? GetAlignment()
    {
        return FormattingCommands.GetAlignment(State);
    }

    /// <summary>
    /// Returns whether every text block touched by the selection resolves to
    /// <paramref name="alignment"/>. Read-only queries work regardless of
    /// <see cref="IsEditable"/>.
    /// </summary>
    public bool IsAlignmentActive(string alignment)
    {
        return FormattingCommands.IsAlignmentActive(State, alignment);
    }

    /// <summary>
    /// Applies a block text direction to every text block touched by the selection, or the
    /// caret block when collapsed. Null, empty and whitespace-only input remove the
    /// attribute; "auto", "ltr" and "rtl" are accepted case-insensitively. Returns false
    /// when the editor is read-only, the value is invalid or nothing changed.
    /// </summary>
    public bool SetTextDirection(string? direction)
    {
        if (!IsEditable || !IsSelectionContentEditable)
        {
            return false;
        }

        return FormattingCommands.SetTextDirection(State, direction);
    }

    /// <summary>
    /// Returns the common text direction for the text blocks touched by the selection, or
    /// null when absent or mixed. Read-only queries work regardless of
    /// <see cref="IsEditable"/>.
    /// </summary>
    public string? GetTextDirection()
    {
        return FormattingCommands.GetTextDirection(State);
    }

    /// <summary>
    /// Clears supported inline formatting from the selection, or clears pending overrides
    /// at a collapsed caret. Returns false when the editor is read-only or nothing changed.
    /// </summary>
    public bool ClearFormatting()
    {
        if (!IsEditable || !IsSelectionContentEditable)
        {
            return false;
        }

        return FormattingCommands.ClearFormatting(State);
    }
}
