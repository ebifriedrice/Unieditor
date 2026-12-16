using System.Diagnostics.CodeAnalysis;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// Creates a block view model for a node. Extensions provide additional factories to the
/// registry instead of modifying the editor.
/// </summary>
public delegate BlockViewModel BlockViewModelFactory(
    EditorViewModel editor,
    Node node,
    NodePath path,
    int depth);

/// <summary>
/// Mutable mapping from node type strings to block view model factories.
/// </summary>
public interface IBlockViewModelRegistry
{
    BlockViewModel Create(EditorViewModel editor, Node node, NodePath path, int depth);

    IBlockViewModelRegistry Register(string type, BlockViewModelFactory factory);

    bool TryGetFactory(string type, [NotNullWhen(true)] out BlockViewModelFactory? factory);
}

/// <summary>
/// Maps document node type strings to block view model factories. Unknown types fall back to
/// <see cref="UnsupportedBlockViewModel"/> so arbitrary or future extension nodes still render
/// without crashing and keep their children.
/// </summary>
public sealed class BlockViewModelRegistry : IBlockViewModelRegistry
{
    private readonly Dictionary<string, BlockViewModelFactory> _factories = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, BlockViewModelFactory> Factories => _factories;

    public int Count => _factories.Count;

    public static BlockViewModelRegistry CreateDefault()
    {
        var registry = new BlockViewModelRegistry();
        registry.Register(BlockTypes.Paragraph, (editor, node, path, depth) => new ParagraphBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Heading, (editor, node, path, depth) => new HeadingBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.BulletedList, (editor, node, path, depth) => new BulletedListBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.NumberedList, (editor, node, path, depth) => new NumberedListBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.TodoList, (editor, node, path, depth) => new TodoBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Quote, (editor, node, path, depth) => new QuoteBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Divider, (editor, node, path, depth) => new DividerBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Image, (editor, node, path, depth) => new ImageBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.File, (editor, node, path, depth) => new FileBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Code, (editor, node, path, depth) => new CodeBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Math, (editor, node, path, depth) => new MathBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Callout, (editor, node, path, depth) => new CalloutBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.ColumnList, (editor, node, path, depth) => new ColumnListBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Column, (editor, node, path, depth) => new ColumnBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Table, (editor, node, path, depth) => new TableBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.TableCell, (editor, node, path, depth) => new TableCellBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Bookmark, (editor, node, path, depth) => new LinkCardBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Video, (editor, node, path, depth) => new LinkCardBlockViewModel(editor, node, path, depth));
        registry.Register(BlockTypes.Pdf, (editor, node, path, depth) => new LinkCardBlockViewModel(editor, node, path, depth));
        return registry;
    }

    public BlockViewModelRegistry Register(string type, BlockViewModelFactory factory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentNullException.ThrowIfNull(factory);
        if (!_factories.TryAdd(type, factory))
        {
            throw new ArgumentException(
                $"A block view model for type '{type}' is already registered.",
                nameof(type));
        }

        return this;
    }

    IBlockViewModelRegistry IBlockViewModelRegistry.Register(string type, BlockViewModelFactory factory)
    {
        return Register(type, factory);
    }

    public bool TryGetFactory(string type, [NotNullWhen(true)] out BlockViewModelFactory? factory)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _factories.TryGetValue(type, out factory);
    }

    public BlockViewModel Create(EditorViewModel editor, Node node, NodePath path, int depth)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(node);
        if (_factories.TryGetValue(node.Type, out var factory))
        {
            return factory(editor, node, path, depth)
                ?? throw new InvalidOperationException(
                    $"The block view model factory for type '{node.Type}' returned null.");
        }

        return new UnsupportedBlockViewModel(editor, node, path, depth);
    }
}
