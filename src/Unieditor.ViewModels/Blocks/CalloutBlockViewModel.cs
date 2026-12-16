using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a callout block. Icon falls back to a light bulb when the attribute is
/// missing or empty, and BackgroundColor surfaces the optional bg_color attribute.
/// </summary>
public sealed partial class CalloutBlockViewModel : TextBlockViewModel
{
    public const string DefaultIcon = "💡";

    [ObservableProperty]
    private string _icon = DefaultIcon;

    [ObservableProperty]
    private string? _backgroundColor;

    public CalloutBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        Icon = ReadIcon(node);
        BackgroundColor = ReadBackgroundColor(node);
    }

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        Icon = ReadIcon(node);
        BackgroundColor = ReadBackgroundColor(node);
    }

    private static string ReadIcon(Node node)
    {
        var icon = node.Attributes.GetString(AttributeKeys.Icon);
        return string.IsNullOrEmpty(icon) ? DefaultIcon : icon;
    }

    private static string? ReadBackgroundColor(Node node)
    {
        var color = node.Attributes.GetString(AttributeKeys.BackgroundColor);
        return string.IsNullOrEmpty(color) ? null : color;
    }
}
