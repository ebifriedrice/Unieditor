using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a quote block.
/// </summary>
public sealed class QuoteBlockViewModel : TextBlockViewModel
{
    public QuoteBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }
}
