using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    private bool _isPageContentEditable = true;
    private bool _isSelectionContentEditable;
    private bool _canEditSelection;

    /// <summary>
    /// True when the host is editable and the page root is effectively contenteditable.
    /// Explicit <c>contenteditable="false"</c> on the root disables page-level chrome and new
    /// top-level structure while children may still opt back in with explicit true.
    /// </summary>
    public bool IsPageContentEditable => _isPageContentEditable;

    /// <summary>
    /// Resolves effective contenteditable state for <paramref name="path"/> with nearest
    /// explicit ancestor inheritance and the host master switch applied.
    /// </summary>
    public bool IsContentEditable(NodePath path)
    {
        return ContentEditablePolicy.IsContentEditable(State.Document, path, IsEditable);
    }

    /// <summary>Alias for <see cref="IsContentEditable"/> using block wording.</summary>
    public bool IsBlockContentEditable(NodePath path)
    {
        return IsContentEditable(path);
    }

    /// <summary>Alias for <see cref="IsContentEditable"/> using path wording.</summary>
    public bool IsPathContentEditable(NodePath path)
    {
        return IsContentEditable(path);
    }

    /// <summary>
    /// Resolves document-level editability for <paramref name="path"/> ignoring the host
    /// editable flag.
    /// </summary>
    public bool IsDocumentContentEditable(NodePath path)
    {
        return ContentEditablePolicy.IsContentEditable(State.Document, path, editorEditable: true);
    }

    /// <summary>
    /// True only when every node in the subtree at <paramref name="path"/> is effectively
    /// editable, including the host master switch.
    /// </summary>
    public bool IsSubtreeContentEditable(NodePath path)
    {
        return ContentEditablePolicy.IsSubtreeContentEditable(State.Document, path, IsEditable);
    }

    /// <summary>Document-level subtree editability ignoring the host flag.</summary>
    public bool IsDocumentSubtreeContentEditable(NodePath path)
    {
        return ContentEditablePolicy.IsSubtreeContentEditable(State.Document, path, editorEditable: true);
    }

    /// <summary>Returns whether the immediate parent of <paramref name="path"/> is editable.</summary>
    public bool IsParentContentEditable(NodePath path)
    {
        return ContentEditablePolicy.IsParentContentEditable(State.Document, path, IsEditable);
    }

    /// <summary>Document-level parent editability ignoring the host flag.</summary>
    public bool IsDocumentParentContentEditable(NodePath path)
    {
        return ContentEditablePolicy.IsParentContentEditable(State.Document, path, editorEditable: true);
    }

    /// <summary>
    /// True when a selection exists and every block it intersects is effectively editable.
    /// </summary>
    public bool IsSelectionContentEditable => _isSelectionContentEditable;

    /// <summary>
    /// True when the editor is editable and has a selection whose content and structural
    /// containers can be edited.
    /// </summary>
    public bool CanEditSelection => _canEditSelection;

    /// <summary>Sets the block at <paramref name="path"/> editable or non-editable.</summary>
    public bool SetBlockContentEditable(NodePath path, bool contentEditable)
    {
        if (!IsEditable)
        {
            return false;
        }

        return BlockCommands.SetBlockContentEditable(State, path, contentEditable);
    }

    /// <summary>Flips the effective editability of the block at <paramref name="path"/>.</summary>
    public bool ToggleBlockContentEditable(NodePath path)
    {
        if (!IsEditable)
        {
            return false;
        }

        return BlockCommands.ToggleBlockContentEditable(State, path);
    }

    /// <summary>Sets the page root to editable or non-editable.</summary>
    public bool SetPageContentEditable(bool contentEditable)
    {
        if (!IsEditable)
        {
            return false;
        }

        return BlockCommands.SetPageContentEditable(State, contentEditable);
    }

    private void RefreshContentEditableDerivedState()
    {
        var isPageContentEditable = IsEditable &&
            ContentEditablePolicy.IsPageContentEditable(State.Document, editorEditable: true);
        var isSelectionContentEditable = State.Selection is not null &&
            ContentEditablePolicy.IsSelectionContentEditable(
                State.Document,
                State.Selection,
                IsEditable);
        var canEditSelection = IsEditable &&
            State.Selection is not null &&
            ContentEditablePolicy.IsSelectionContentEditable(
                State.Document,
                State.Selection,
                editorEditable: true);

        if (_isPageContentEditable != isPageContentEditable)
        {
            _isPageContentEditable = isPageContentEditable;
            OnPropertyChanged(nameof(IsPageContentEditable));
        }

        if (_isSelectionContentEditable != isSelectionContentEditable)
        {
            _isSelectionContentEditable = isSelectionContentEditable;
            OnPropertyChanged(nameof(IsSelectionContentEditable));
        }

        if (_canEditSelection != canEditSelection)
        {
            _canEditSelection = canEditSelection;
            OnPropertyChanged(nameof(CanEditSelection));
        }
    }

    private void RefreshBlockContentEditableState()
    {
        foreach (var block in EnumerateBlocks())
        {
            block.RefreshContentEditableState();
        }
    }
}
