using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a heading block. Level defaults to 1 when the node has no level attribute.
/// </summary>
public sealed partial class HeadingBlockViewModel : TextBlockViewModel
{
    [ObservableProperty]
    private int _level = 1;

    public HeadingBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        Level = ReadLevel(node);
    }

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        Level = ReadLevel(node);
    }

    private static int ReadLevel(Node node)
    {
        return node.Attributes.GetInt(AttributeKeys.Level, 1);
    }
}
