using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a code block. Language mirrors the node's language attribute and is empty
/// when missing. Text content stays on the shared text block projection without highlighting.
/// </summary>
public sealed partial class CodeBlockViewModel : TextBlockViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLanguage))]
    private string _language = string.Empty;

    public CodeBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        Language = ReadLanguage(node);
    }

    public bool HasLanguage => !string.IsNullOrEmpty(Language);

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        Language = ReadLanguage(node);
    }

    private static string ReadLanguage(Node node)
    {
        return node.Attributes.GetString(AttributeKeys.Language) ?? string.Empty;
    }
}
