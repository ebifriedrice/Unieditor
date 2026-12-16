using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a numbered list item. Ordinal is recomputed by the editor whenever a
/// sibling list changes, counting consecutive numbered_list siblings under the same parent.
/// </summary>
public sealed partial class NumberedListBlockViewModel : TextBlockViewModel
{
    [ObservableProperty]
    private int _ordinal = 1;

    public NumberedListBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }
}
