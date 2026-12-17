using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a checklist item. IsChecked mirrors the node's checked attribute and
/// ToggleCommand flips it through the Core block command while the editor is editable.
/// </summary>
public sealed partial class TodoBlockViewModel : TextBlockViewModel
{
    [ObservableProperty]
    private bool _isChecked;

    public TodoBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        IsChecked = ReadChecked(node);
    }

    [RelayCommand]
    public void Toggle()
    {
        if (!Editor.IsEditable || !IsContentEditable)
        {
            return;
        }

        BlockCommands.ToggleTodo(Editor.State, Path);
    }

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        IsChecked = ReadChecked(node);
    }

    private static bool ReadChecked(Node node)
    {
        return node.Attributes.GetBool(AttributeKeys.Checked, false);
    }
}
