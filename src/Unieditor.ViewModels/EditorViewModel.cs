using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.ViewModels;

/// <summary>
/// Presentation-layer owner of an <see cref="EditorState"/>. It reconciles the observable
/// block tree against document snapshots by node identity, exposes the input, keymap and
/// shortcut helpers used by a UI adapter, and forwards editing operations to the Core
/// commands while keeping editable, undo and toolbar-facing state observable.
/// </summary>
public partial class EditorViewModel : ObservableObject, IDisposable
{
    private bool _disposed;

    [ObservableProperty]
    private bool _isEditable = true;

    [ObservableProperty]
    private IEditorClipboard? _clipboard;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    private bool _canUndo;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RedoCommand))]
    private bool _canRedo;

    [ObservableProperty]
    private bool _isBoldActive;

    [ObservableProperty]
    private bool _isItalicActive;

    [ObservableProperty]
    private bool _isUnderlineActive;

    [ObservableProperty]
    private bool _isStrikethroughActive;

    [ObservableProperty]
    private bool _isInlineCodeActive;

    public EditorViewModel(
        EditorState state,
        BlockViewModelRegistry? blockRegistry = null,
        StandardKeymap? keymap = null,
        CharacterShortcutPipeline? shortcuts = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state;
        BlockRegistry = blockRegistry ?? BlockViewModelRegistry.CreateDefault();
        Keymap = keymap ?? StandardKeymap.CreateDefault();
        Shortcuts = shortcuts ?? CharacterShortcutPipeline.CreateDefault();
        Blocks = new ObservableCollection<BlockViewModel>();
        Input = new InputSession(state);
        Slash = new SlashCommandSession(this);

        State.Changed += OnStateChanged;
        ReconcileDocument();
        RefreshDerivedState();
        Toolbar = new SelectionToolbarViewModel(this);
        MobileToolbar = new MobileToolbarViewModel(this);
    }

    public EditorViewModel(
        Document document,
        BlockViewModelRegistry? blockRegistry = null,
        StandardKeymap? keymap = null,
        CharacterShortcutPipeline? shortcuts = null)
        : this(new EditorState(document), blockRegistry, keymap, shortcuts)
    {
    }

    public EditorState State { get; }

    public BlockViewModelRegistry BlockRegistry { get; }

    public StandardKeymap Keymap { get; }

    public CharacterShortcutPipeline Shortcuts { get; }

    public InputSession Input { get; }

    public ObservableCollection<BlockViewModel> Blocks { get; }

    public SelectionToolbarViewModel Toolbar { get; }

    public MobileToolbarViewModel MobileToolbar { get; }

    public SlashCommandSession Slash { get; }

    public DocumentSelection? Selection => State.Selection;

    public IEnumerable<BlockViewModel> EnumerateBlocks()
    {
        return EnumerateBlocksRecursive(Blocks);
    }

    public bool TryFindBlock(NodePath path, [NotNullWhen(true)] out BlockViewModel? block)
    {
        foreach (var candidate in EnumerateBlocks())
        {
            if (candidate.Path == path)
            {
                block = candidate;
                return true;
            }
        }

        block = null;
        return false;
    }

    public void ReplaceDocument(Document document, bool clearHistory = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        var start = DocumentText.GetDocumentStartPosition(document);
        var selection = start.HasValue ? DocumentSelection.Collapsed(start.Value) : null;
        Slash.Dismiss();
        ResetBlockTransientState();
        State.ResetDocument(document, selection, clearHistory);
        Input.Refresh();
    }

    public void LoadDocumentXml(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        var document = DocumentXml.Deserialize(xml, State.BlockRegistry);
        ReplaceDocument(document);
    }

    public string SaveDocumentXml(bool indented = true)
    {
        return DocumentXml.Serialize(State.Document, State.BlockRegistry, indented);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        MobileToolbar.Dispose();
        Toolbar.Dispose();
        State.Changed -= OnStateChanged;
        GC.SuppressFinalize(this);
    }

    private void OnStateChanged(object? sender, EditorStateChangedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        if (e.DocumentChanged)
        {
            ReconcileDocument();
            if (e.Source == EditorChangeSource.Programmatic)
            {
                ResetBlockTransientState();
            }

            Input.Refresh();
        }

        RefreshDerivedState();
        Slash.SyncFromDocument();
    }

    private void ResetBlockTransientState()
    {
        foreach (var block in EnumerateBlocks())
        {
            block.OnDocumentReplaced();
        }
    }

    private void RefreshDerivedState()
    {
        CanUndo = State.CanUndo;
        CanRedo = State.CanRedo;
        IsBoldActive = FormattingCommands.IsBoldActive(State);
        IsItalicActive = FormattingCommands.IsItalicActive(State);
        IsUnderlineActive = FormattingCommands.IsUnderlineActive(State);
        IsStrikethroughActive = FormattingCommands.IsStrikethroughActive(State);
        IsInlineCodeActive = FormattingCommands.IsCodeActive(State);
        RefreshPageHeader();
        RefreshContentEditableDerivedState();
        OnPropertyChanged(nameof(DocumentMetadata));
        OnPropertyChanged(nameof(Selection));
        UpdateOverlays();
        NotifyClipboardCommands();
    }

    private void ReconcileDocument()
    {
        var existingById = CollectExistingBlocks();
        var desiredChildren = new Dictionary<BlockViewModel, List<BlockViewModel>>();
        var rootDesired = BuildDesiredBlocks(
            State.Document.Root.Children,
            NodePath.Root,
            parentDepth: -1,
            existingById,
            desiredChildren);

        var targets = new List<(ObservableCollection<BlockViewModel> Collection, List<BlockViewModel> Desired)>
        {
            (Blocks, rootDesired),
        };
        foreach (var pair in desiredChildren)
        {
            targets.Add((pair.Key.Children, pair.Value));
        }

        foreach (var (collection, desired) in targets)
        {
            var desiredSet = new HashSet<BlockViewModel>(desired);
            for (var i = collection.Count - 1; i >= 0; i--)
            {
                if (!desiredSet.Contains(collection[i]))
                {
                    collection.RemoveAt(i);
                }
            }
        }

        foreach (var (collection, desired) in targets)
        {
            SyncCollection(collection, desired);
        }

        foreach (var (collection, _) in targets)
        {
            RecomputeOrdinals(collection);
        }
    }

    private Dictionary<string, List<BlockViewModel>> CollectExistingBlocks()
    {
        var map = new Dictionary<string, List<BlockViewModel>>(StringComparer.Ordinal);
        var visited = new HashSet<BlockViewModel>();
        Collect(Blocks, map, visited);
        return map;

        static void Collect(
            ObservableCollection<BlockViewModel> collection,
            Dictionary<string, List<BlockViewModel>> map,
            HashSet<BlockViewModel> visited)
        {
            foreach (var block in collection)
            {
                if (!visited.Add(block))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(block.Id))
                {
                    if (!map.TryGetValue(block.Id, out var candidates))
                    {
                        candidates = new List<BlockViewModel>();
                        map.Add(block.Id, candidates);
                    }

                    candidates.Add(block);
                }

                Collect(block.Children, map, visited);
            }
        }
    }

    private List<BlockViewModel> BuildDesiredBlocks(
        IReadOnlyList<Node> nodes,
        NodePath parentPath,
        int parentDepth,
        Dictionary<string, List<BlockViewModel>> existingById,
        Dictionary<BlockViewModel, List<BlockViewModel>> desiredChildren)
    {
        var desired = new List<BlockViewModel>(nodes.Count);
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            var path = parentPath.Append(i);
            var depth = parentDepth + 1;
            var viewModel = TakeExistingViewModel(node, existingById);
            if (viewModel is null)
            {
                viewModel = BlockRegistry.Create(this, node, path, depth);
            }
            else
            {
                viewModel.UpdateFromNode(node, path, depth);
            }

            desired.Add(viewModel);
            var children = BuildDesiredBlocks(node.Children, path, depth, existingById, desiredChildren);
            desiredChildren[viewModel] = children;
        }

        return desired;
    }

    private static BlockViewModel? TakeExistingViewModel(
        Node node,
        Dictionary<string, List<BlockViewModel>> existingById)
    {
        if (string.IsNullOrEmpty(node.Id) || !existingById.TryGetValue(node.Id, out var candidates))
        {
            return null;
        }

        for (var i = 0; i < candidates.Count; i++)
        {
            if (string.Equals(candidates[i].Type, node.Type, StringComparison.Ordinal))
            {
                var viewModel = candidates[i];
                candidates.RemoveAt(i);
                return viewModel;
            }
        }

        return null;
    }

    private static void SyncCollection(
        ObservableCollection<BlockViewModel> collection,
        List<BlockViewModel> desired)
    {
        for (var i = 0; i < desired.Count; i++)
        {
            var item = desired[i];
            var currentIndex = collection.IndexOf(item);
            if (currentIndex < 0)
            {
                collection.Insert(i, item);
            }
            else if (currentIndex != i)
            {
                collection.Move(currentIndex, i);
            }
        }

        while (collection.Count > desired.Count)
        {
            collection.RemoveAt(collection.Count - 1);
        }
    }

    private static void RecomputeOrdinals(ObservableCollection<BlockViewModel> siblings)
    {
        var ordinal = 0;
        var previousWasNumbered = false;
        foreach (var sibling in siblings)
        {
            if (string.Equals(sibling.Type, BlockTypes.NumberedList, StringComparison.Ordinal))
            {
                ordinal = previousWasNumbered ? ordinal + 1 : 1;
                if (sibling is NumberedListBlockViewModel numbered)
                {
                    numbered.Ordinal = ordinal;
                }

                previousWasNumbered = true;
            }
            else
            {
                ordinal = 0;
                previousWasNumbered = false;
            }
        }
    }

    private static IEnumerable<BlockViewModel> EnumerateBlocksRecursive(IEnumerable<BlockViewModel> blocks)
    {
        foreach (var block in blocks)
        {
            yield return block;
            foreach (var child in EnumerateBlocksRecursive(block.Children))
            {
                yield return child;
            }
        }
    }
}
