using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a non-text math block. Latex mirrors the node's latex attribute while
/// DraftLatex buffers edits entered in place; committing writes back through
/// BlockCommands.SetBlockAttributes as a single structural history step and cancelling drops
/// the draft. PreviewLatex exposes the draft buffer for views that render the formula while
/// it is being edited. When reconciliation updates the node while an edit is active, Latex
/// still follows the saved attribute but DraftLatex is preserved so external document changes
/// do not clobber the user's in-progress text.
/// </summary>
public sealed partial class MathBlockViewModel : BlockViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewLatex))]
    private string _latex = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewLatex))]
    private string _draftLatex = string.Empty;

    [ObservableProperty]
    private bool _isEditing;

    public MathBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        Latex = ReadLatex(node);
        DraftLatex = Latex;
    }

    /// <summary>
    /// Formula text shown by views: the active draft buffer, which mirrors Latex whenever no
    /// edit is in progress.
    /// </summary>
    public string PreviewLatex => DraftLatex;

    [RelayCommand]
    public void BeginEdit()
    {
        if (IsEditing || !IsContentEditable)
        {
            return;
        }

        DraftLatex = Latex;
        IsEditing = true;
        OnPropertyChanged(nameof(PreviewLatex));
    }

    [RelayCommand]
    public void CommitEdit()
    {
        if (!IsEditing || !Editor.IsEditable || !IsContentEditable)
        {
            return;
        }

        var draft = DraftLatex;
        if (!TryGetSavedLatex(out var saved) ||
            !string.Equals(saved, draft, StringComparison.Ordinal))
        {
            var patch = Attributes.Empty.Set(AttributeKeys.Latex, draft);
            if (!BlockCommands.SetBlockAttributes(Editor.State, Path, patch))
            {
                return;
            }
        }

        Latex = draft;
        IsEditing = false;
    }

    [RelayCommand]
    public void CancelEdit()
    {
        if (!IsEditing)
        {
            return;
        }

        DraftLatex = Latex;
        IsEditing = false;
    }

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        Latex = ReadLatex(node);
        if (!IsContentEditable && IsEditing)
        {
            DraftLatex = Latex;
            IsEditing = false;
            OnPropertyChanged(nameof(PreviewLatex));
            return;
        }

        if (!IsEditing)
        {
            DraftLatex = Latex;
        }
    }

    internal override void OnDocumentReplaced()
    {
        base.OnDocumentReplaced();
        DraftLatex = Latex;
        IsEditing = false;
        OnPropertyChanged(nameof(PreviewLatex));
    }

    private bool TryGetSavedLatex(out string latex)
    {
        latex = string.Empty;
        if (!Editor.State.Document.TryGetNode(Path, out var node) || node is null)
        {
            return false;
        }

        latex = ReadLatex(node);
        return true;
    }

    private static string ReadLatex(Node node)
    {
        return node.Attributes.GetString(AttributeKeys.Latex) ?? string.Empty;
    }
}
