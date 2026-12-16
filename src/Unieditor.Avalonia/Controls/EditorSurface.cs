using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Display surface for an <see cref="EditorViewModel"/>. The template hosts a ScrollViewer
/// around a root <see cref="BlockListView"/> bound to the editor's block collection through
/// the surface's Editor property. The surface is focusable and exposes geometry and hit-test
/// helpers for the input adapter and toolbar that will be layered on next, while remaining
/// free of input handling itself.
/// </summary>
public class EditorSurface : TemplatedControl
{
    private ScrollViewer? _scrollViewer;
    BlockListView? _blockList;

    public static readonly StyledProperty<EditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<EditorSurface, EditorViewModel?>(nameof(Editor));

    public static readonly StyledProperty<BlockViewRegistry?> ViewRegistryProperty =
        AvaloniaProperty.Register<EditorSurface, BlockViewRegistry?>(nameof(ViewRegistry));

    static EditorSurface()
    {
        FocusableProperty.OverrideDefaultValue<EditorSurface>(true);
    }

    public EditorViewModel? Editor
    {
        get => GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    public BlockViewRegistry? ViewRegistry
    {
        get => GetValue(ViewRegistryProperty);
        set => SetValue(ViewRegistryProperty, value);
    }

    public ScrollViewer? ScrollViewer => _scrollViewer;

    public BlockListView? RootBlockList => _blockList;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _scrollViewer = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer");
        _blockList = e.NameScope.Find<BlockListView>("PART_BlockList");
        if (_blockList is not null)
        {
            _blockList.Registry = ViewRegistry;
            _blockList.Blocks = Editor?.Blocks;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EditorProperty)
        {
            if (_blockList is not null)
            {
                _blockList.Blocks = Editor?.Blocks;
            }
        }
        else if (change.Property == ViewRegistryProperty)
        {
            if (_blockList is not null)
            {
                _blockList.Registry = ViewRegistry;
            }
        }
    }
}
