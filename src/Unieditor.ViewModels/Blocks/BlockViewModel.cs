using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// Base presentation object for a document node shown in the editor tree. Instances are
/// owned and reconciled by <see cref="EditorViewModel"/>: the same instance is reused while
/// the node keeps its runtime ID and type, with its snapshot, path and depth updated in place.
/// Children are exposed through a stable observable collection so item containers survive
/// edits that insert, remove or reorder siblings.
/// </summary>
public partial class BlockViewModel : ObservableObject
{
    [ObservableProperty]
    private Node _node = null!;

    [ObservableProperty]
    private string _type = string.Empty;

    [ObservableProperty]
    private NodePath _path;

    [ObservableProperty]
    private int _depth;

    public BlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(node);

        Id = node.Id;
        Editor = editor;
        Children = new ObservableCollection<BlockViewModel>();
        Children.CollectionChanged += OnChildrenChanged;

        Node = node;
        Type = node.Type;
        Path = path;
        Depth = depth;
    }

    public string Id { get; }

    public EditorViewModel Editor { get; }

    public ObservableCollection<BlockViewModel> Children { get; }

    public bool HasChildren => Children.Count > 0;

    public bool IsTextBlock => this is TextBlockViewModel;

    internal void UpdateFromNode(Node node, NodePath path, int depth)
    {
        ArgumentNullException.ThrowIfNull(node);
        Node = node;
        Type = node.Type;
        Path = path;
        Depth = depth;
        OnNodeUpdated(node);
    }

    /// <summary>
    /// Called after the snapshot, type, path and depth of this view model have been updated.
    /// Subclasses override this to refresh their specialized presentation properties from the
    /// node's attributes and text.
    /// </summary>
    protected virtual void OnNodeUpdated(Node node)
    {
    }

    protected void NotifyHasChildrenChanged()
    {
        OnPropertyChanged(nameof(HasChildren));
    }

    private void OnChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        NotifyHasChildrenChanged();
    }
}
