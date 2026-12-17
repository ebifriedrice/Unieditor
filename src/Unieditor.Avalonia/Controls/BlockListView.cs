using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Renders a flat collection of <see cref="BlockViewModel"/> instances, choosing a view for
/// each item through a <see cref="BlockViewRegistry"/>. The default items panel is a vertical
/// StackPanel; child collections bind their own nested BlockListView and inherit the registry
/// from the nearest ancestor list or EditorSurface, falling back to
/// <see cref="BlockViewRegistry.Default"/> when no explicit registry is available.
/// </summary>
public class BlockListView : ItemsControl
{
    public static readonly StyledProperty<IEnumerable<BlockViewModel>?> BlocksProperty =
        AvaloniaProperty.Register<BlockListView, IEnumerable<BlockViewModel>?>(nameof(Blocks));

    public static readonly StyledProperty<BlockViewRegistry?> RegistryProperty =
        AvaloniaProperty.Register<BlockListView, BlockViewRegistry?>(nameof(Registry));

    public BlockListView()
    {
        ClipToBounds = false;
        ItemsPanel = new FuncTemplate<Panel?>(static () => new StackPanel
        {
            Orientation = Orientation.Vertical,
        });
        ItemTemplate = CreateItemTemplate();
    }

    public IEnumerable<BlockViewModel>? Blocks
    {
        get => GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value);
    }

    public BlockViewRegistry? Registry
    {
        get => GetValue(RegistryProperty);
        set => SetValue(RegistryProperty, value);
    }

    public BlockViewRegistry EffectiveRegistry
    {
        get
        {
            if (Registry is not null)
            {
                return Registry;
            }

            for (var ancestor = this.GetVisualParent(); ancestor is not null; ancestor = ancestor.GetVisualParent())
            {
                if (ancestor is BlockListView list && list.Registry is not null)
                {
                    return list.Registry;
                }

                if (ancestor is EditorSurface surface && surface.ViewRegistry is not null)
                {
                    return surface.ViewRegistry;
                }
            }

            return BlockViewRegistry.Default;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BlocksProperty)
        {
            ItemsSource = change.GetNewValue<IEnumerable<BlockViewModel>?>();
        }
        else if (change.Property == RegistryProperty)
        {
            ItemTemplate = CreateItemTemplate();
        }
    }

    private IDataTemplate CreateItemTemplate()
    {
        return new FuncDataTemplate<BlockViewModel>(
            (block, _) => CreateView(block),
            supportsRecycling: false);
    }

    private Control CreateView(BlockViewModel block)
    {
        var view = EffectiveRegistry.CreateView(block);
        view.DataContext = block;
        if (!view.Classes.Contains("block-view"))
        {
            view.Classes.Add("block-view");
        }

        ApplyContentEditableClass(view, block);
        PropertyChangedEventHandler handler = (_, args) =>
        {
            if (args.PropertyName is nameof(BlockViewModel.IsContentEditable) or null or "")
            {
                ApplyContentEditableClass(view, block);
            }
        };
        block.PropertyChanged += handler;
        var row = new BlockRow
        {
            Block = block,
            BlockContent = view,
            DataContext = block,
        };
        row.DetachedFromVisualTree += (_, _) => block.PropertyChanged -= handler;
        return row;
    }

    private static void ApplyContentEditableClass(Control view, BlockViewModel block)
    {
        if (!block.IsContentEditable)
        {
            if (!view.Classes.Contains("contenteditable-false"))
            {
                view.Classes.Add("contenteditable-false");
            }
        }
        else
        {
            view.Classes.Remove("contenteditable-false");
        }
    }
}
