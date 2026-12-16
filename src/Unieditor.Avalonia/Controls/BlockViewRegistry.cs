using Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Maps block view-model types to Avalonia view controls. Views are intentionally created by
/// factories rather than XAML data templates so extensions can register their own block types
/// without changing core controls or resource dictionaries. Lookups walk the view-model type
/// hierarchy and fall back to <see cref="UnsupportedBlockView"/> for unknown block types.
/// </summary>
public sealed class BlockViewRegistry
{
    private readonly Dictionary<Type, Func<BlockViewModel, Control>> _factories = new();

    public static BlockViewRegistry Default { get; } = CreateDefault();

    public int Count => _factories.Count;

    public static BlockViewRegistry CreateDefault()
    {
        var registry = new BlockViewRegistry();
        registry.Register<ParagraphBlockViewModel, ParagraphBlockView>();
        registry.Register<HeadingBlockViewModel, HeadingBlockView>();
        registry.Register<BulletedListBlockViewModel, BulletedListBlockView>();
        registry.Register<NumberedListBlockViewModel, NumberedListBlockView>();
        registry.Register<TodoBlockViewModel, TodoBlockView>();
        registry.Register<QuoteBlockViewModel, QuoteBlockView>();
        registry.Register<DividerBlockViewModel, DividerBlockView>();
        registry.Register<ImageBlockViewModel, ImageBlockView>();
        registry.Register<FileBlockViewModel, FileBlockView>();
        registry.Register<CodeBlockViewModel, CodeBlockView>();
        registry.Register<MathBlockViewModel, MathBlockView>();
        registry.Register<CalloutBlockViewModel, CalloutBlockView>();
        registry.Register<ColumnListBlockViewModel, ColumnListBlockView>();
        registry.Register<ColumnBlockViewModel, ColumnBlockView>();
        registry.Register<TableBlockViewModel, TableBlockView>();
        registry.Register<TableCellBlockViewModel, TableCellView>();
        registry.Register<LinkCardBlockViewModel, LinkCardBlockView>();
        registry.Register<UnsupportedBlockViewModel, UnsupportedBlockView>();
        return registry;
    }

    public BlockViewRegistry Register<TViewModel, TView>()
        where TViewModel : BlockViewModel
        where TView : Control, new()
    {
        return Register(typeof(TViewModel), static _ => new TView());
    }

    public BlockViewRegistry Register<TViewModel>(Func<TViewModel, Control> factory)
        where TViewModel : BlockViewModel
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Register(typeof(TViewModel), block => factory((TViewModel)block));
    }

    public BlockViewRegistry Register<TViewModel>(Func<Control> factory)
        where TViewModel : BlockViewModel
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Register(typeof(TViewModel), _ => factory());
    }

    public BlockViewRegistry Register(Type viewModelType, Func<BlockViewModel, Control> factory)
    {
        ArgumentNullException.ThrowIfNull(viewModelType);
        ArgumentNullException.ThrowIfNull(factory);
        if (!typeof(BlockViewModel).IsAssignableFrom(viewModelType))
        {
            throw new ArgumentException(
                $"Type '{viewModelType.FullName}' does not derive from {nameof(BlockViewModel)}.",
                nameof(viewModelType));
        }

        _factories[viewModelType] = factory;
        return this;
    }

    public bool TryGetFactory(Type viewModelType, out Func<BlockViewModel, Control>? factory)
    {
        ArgumentNullException.ThrowIfNull(viewModelType);
        return _factories.TryGetValue(viewModelType, out factory);
    }

    public Control CreateView(BlockViewModel block)
    {
        ArgumentNullException.ThrowIfNull(block);
        for (var type = block.GetType(); type is not null && typeof(BlockViewModel).IsAssignableFrom(type); type = type.BaseType)
        {
            if (!_factories.TryGetValue(type, out var factory))
            {
                continue;
            }

            return factory(block)
                ?? throw new InvalidOperationException(
                    $"The block view factory for type '{block.GetType().FullName}' returned null.");
        }

        return new UnsupportedBlockView();
    }
}
