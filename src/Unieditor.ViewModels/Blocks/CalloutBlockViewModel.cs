using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Commands;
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

    /// <summary>
    /// Sets or clears the callout's <c>icon</c> attribute. Null or empty removes the key so
    /// <see cref="DefaultIcon"/> takes over again. The update merges through
    /// <see cref="BlockCommands.SetBlockAttributes"/> as one structural undo step, preserving
    /// the node's delta, children and other attributes. Returns false when the editor is
    /// read-only or the value is unchanged.
    /// </summary>
    public bool SetIcon(string? icon)
    {
        if (!Editor.IsEditable || !IsContentEditable)
        {
            return false;
        }

        var value = string.IsNullOrEmpty(icon) ? null : JsonValue.Create(icon);
        var patch = Attributes.Empty.Set(AttributeKeys.Icon, value);
        return BlockCommands.SetBlockAttributes(Editor.State, Path, patch);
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
