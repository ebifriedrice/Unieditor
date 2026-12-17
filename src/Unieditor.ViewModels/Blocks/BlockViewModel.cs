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

    private bool _isContentEditable = true;
    private bool _isDocumentContentEditable = true;
    private bool _isSubtreeContentEditable = true;
    private bool _isDocumentSubtreeContentEditable = true;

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
        RefreshContentEditableState();
    }

    public string Id { get; }

    public EditorViewModel Editor { get; }

    public ObservableCollection<BlockViewModel> Children { get; }

    public bool HasChildren => Children.Count > 0;

    public bool IsTextBlock => this is TextBlockViewModel;

    /// <summary>
    /// Effective editability for this block, resolving nearest-explicit
    /// <c>contenteditable</c> inheritance and the host-level <see cref="EditorViewModel.IsEditable"/>
    /// master switch.
    /// </summary>
    public bool IsContentEditable => _isContentEditable;

    /// <summary>
    /// Document-level editability for this block ignoring the host editable flag. Views use
    /// it when they preserve host read-only interaction semantics separately.
    /// </summary>
    public bool IsDocumentContentEditable => _isDocumentContentEditable;

    /// <summary>
    /// True only when this block and every descendant are effectively editable. Container
    /// views use this to disable structure controls when a nested child is non-editable.
    /// </summary>
    public bool IsSubtreeContentEditable => _isSubtreeContentEditable;

    /// <summary>Document-level subtree editability ignoring the host flag.</summary>
    public bool IsDocumentSubtreeContentEditable => _isDocumentSubtreeContentEditable;

    internal void UpdateFromNode(Node node, NodePath path, int depth)
    {
        ArgumentNullException.ThrowIfNull(node);
        Node = node;
        Type = node.Type;
        Path = path;
        Depth = depth;
        RefreshContentEditableState();
        OnNodeUpdated(node);
    }

    internal void RefreshContentEditableState()
    {
        var isContentEditable = Editor.IsContentEditable(Path);
        var isDocumentContentEditable = Editor.IsDocumentContentEditable(Path);
        var isSubtreeContentEditable = Editor.IsSubtreeContentEditable(Path);
        var isDocumentSubtreeContentEditable = Editor.IsDocumentSubtreeContentEditable(Path);
        if (_isContentEditable != isContentEditable)
        {
            _isContentEditable = isContentEditable;
            OnPropertyChanged(nameof(IsContentEditable));
        }

        if (_isDocumentContentEditable != isDocumentContentEditable)
        {
            _isDocumentContentEditable = isDocumentContentEditable;
            OnPropertyChanged(nameof(IsDocumentContentEditable));
        }

        if (_isSubtreeContentEditable != isSubtreeContentEditable)
        {
            _isSubtreeContentEditable = isSubtreeContentEditable;
            OnPropertyChanged(nameof(IsSubtreeContentEditable));
        }

        if (_isDocumentSubtreeContentEditable != isDocumentSubtreeContentEditable)
        {
            _isDocumentSubtreeContentEditable = isDocumentSubtreeContentEditable;
            OnPropertyChanged(nameof(IsDocumentSubtreeContentEditable));
        }
    }

    /// <summary>
    /// Called after the snapshot, type, path and depth of this view model have been updated.
    /// Subclasses override this to refresh their specialized presentation properties from the
    /// node's attributes and text.
    /// </summary>
    protected virtual void OnNodeUpdated(Node node)
    {
    }

    /// <summary>
    /// Called when the editor replaces its whole document so subclasses can drop transient
    /// interaction state that does not belong to the document snapshot. The node itself has
    /// already been reconciled when this runs during a state change, or is about to be
    /// replaced when the editor resets existing view models before swapping documents.
    /// </summary>
    internal virtual void OnDocumentReplaced()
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
