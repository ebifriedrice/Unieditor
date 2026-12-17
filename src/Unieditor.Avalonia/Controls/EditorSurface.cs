using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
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
public partial class EditorSurface : TemplatedControl
{
    private const double CaretScrollMargin = 4d;
    private const double FallbackFullWidthBreakpoint = 960d;
    private const double FallbackCompactBreakpoint = 640d;
    private ScrollViewer? _scrollViewer;
    private Border? _pageColumn;
    BlockListView? _blockList;
    private PageHeaderView? _pageHeader;
    private EditorViewModel? _pageLayoutEditor;
    private bool _blockControlLanesCollapsed;
    private bool _pageResourcesHooked;

    public static readonly StyledProperty<EditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<EditorSurface, EditorViewModel?>(nameof(Editor));

    public static readonly StyledProperty<BlockViewRegistry?> ViewRegistryProperty =
        AvaloniaProperty.Register<EditorSurface, BlockViewRegistry?>(nameof(ViewRegistry));

    static EditorSurface()
    {
        FocusableProperty.OverrideDefaultValue<EditorSurface>(true);
        InitializeIme();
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

    partial void OnApplyTemplateCursorPartial();

    partial void OnEditorChangedCursorPartial();

    public BlockListView? RootBlockList => _blockList;

    public PageHeaderView? PageHeader => _pageHeader;

    /// <summary>True when responsive page layout has collapsed block-row leading lanes.</summary>
    public bool AreBlockControlLanesCollapsed => _blockControlLanesCollapsed;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _scrollViewer = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer");
        _pageColumn = e.NameScope.Find<Border>("PART_Page");
        _blockList = e.NameScope.Find<BlockListView>("PART_BlockList");
        _pageHeader = e.NameScope.Find<PageHeaderView>("PART_PageHeader");
        if (_blockList is not null)
        {
            _blockList.Registry = ViewRegistry;
            _blockList.Blocks = Editor?.Blocks;
        }

        if (_pageHeader is not null)
        {
            _pageHeader.Editor = Editor;
        }

        SizeChanged -= OnPageLayoutSizeChanged;
        SizeChanged += OnPageLayoutSizeChanged;
        if (!_pageResourcesHooked)
        {
            _pageResourcesHooked = true;
            ResourcesChanged += (_, _) => UpdatePageLayout();
        }

        AttachPageLayoutEditor(Editor);
        UpdatePageLayout();
        OnApplyTemplateImePartial();
        OnApplyTemplateCursorPartial();
        ConnectSelectionHandles(e.NameScope.Find<SelectionHandleOverlay>("PART_SelectionHandles"));
        HookSelectionHandleScrollViewer(ScrollViewer);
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

            if (_pageHeader is not null)
            {
                _pageHeader.Editor = Editor;
            }

            OnEditorChanged(
                change.OldValue as EditorViewModel,
                change.NewValue as EditorViewModel);
            OnEditorChangedCursorPartial();
            if (_isAttached)
            {
                AttachPageLayoutEditor(Editor);
                UpdatePageLayout();
            }
        }
        else if (change.Property == ViewRegistryProperty)
        {
            if (_blockList is not null)
            {
                _blockList.Registry = ViewRegistry;
            }
        }
        else if (change.Property == IsFocusedProperty)
        {
            OnCaretFocusChanged(change.GetNewValue<bool>());
        }
        else if (change.Property == IsVisibleProperty)
        {
            UpdateCaretBlinkState(reset: true);
        }
    }

    private void AttachPageLayoutEditor(EditorViewModel? editor)
    {
        if (ReferenceEquals(_pageLayoutEditor, editor))
        {
            return;
        }

        if (_pageLayoutEditor is not null)
        {
            _pageLayoutEditor.PropertyChanged -= OnPageLayoutEditorPropertyChanged;
        }

        _pageLayoutEditor = editor;
        if (_pageLayoutEditor is not null)
        {
            _pageLayoutEditor.PropertyChanged += OnPageLayoutEditorPropertyChanged;
        }
    }

    private void OnPageLayoutEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EditorViewModel.IsFullWidth) or null or "")
        {
            UpdatePageLayout();
        }
    }

    private void OnPageLayoutSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdatePageLayout();
    }

    private void UpdatePageLayout()
    {
        if (_pageColumn is null)
        {
            return;
        }

        var fullWidth = Editor?.IsFullWidth == true;
        var width = Bounds.Width;
        var compact = width > 0d && width < ResolveCompactBreakpoint();
        var fullWidthCompact = fullWidth && width < ResolveFullWidthBreakpoint();
        SetPageColumnClass("full-width", fullWidth);
        SetPageColumnClass("full-width-compact", fullWidthCompact);
        SetPageColumnClass("compact", compact);
        var collapseLanes = width > 0d &&
            ShouldCollapseBlockControlLanes(width, compact, fullWidth, fullWidthCompact);
        _blockControlLanesCollapsed = collapseLanes;
        SetPageColumnClass("block-controls-collapsed", collapseLanes);
        foreach (var row in this.GetVisualDescendants().OfType<BlockRow>())
        {
            row.IsLaneCollapsed = collapseLanes;
        }
    }

    private bool ShouldCollapseBlockControlLanes(
        double width,
        bool compact,
        bool fullWidth,
        bool fullWidthCompact)
    {
        if (compact)
        {
            return true;
        }

        var laneWidth = ResolveBlockRowLaneWidth();
        if (laneWidth <= 0d)
        {
            return false;
        }

        if (fullWidth)
        {
            var margin = fullWidthCompact
                ? ResolveThickness("UnieditorPageFullWidthCompactMargin", new Thickness(24d, 0d, 24d, 0d))
                : ResolveThickness("UnieditorPageFullWidthMargin", new Thickness(96d, 0d, 96d, 0d));
            return margin.Left + 0.5d < laneWidth;
        }

        var maxWidth = ResolveDouble("UnieditorPageMaxWidth", 720d);
        var pageWidth = Math.Min(maxWidth, width);
        var leftMargin = Math.Max(0d, (width - pageWidth) / 2d);
        return leftMargin + 0.5d < laneWidth;
    }

    private double ResolveBlockRowLaneWidth()
    {
        var laneWidth = ResolveDouble("UnieditorBlockRowControlsLaneWidth", 52d);
        var trailingGap = ResolveDouble("UnieditorBlockRowControlsTrailingGap", 4d);
        var buttonSize = ResolveDouble("UnieditorGutterButtonSize", 24d);
        return Math.Max(laneWidth, buttonSize * 2d + trailingGap);
    }

    private double ResolveDouble(string key, double fallback)
    {
        return this.TryFindResource(key, out var resource) &&
            resource is double value &&
            double.IsFinite(value) &&
            value >= 0d
                ? value
                : fallback;
    }

    private Thickness ResolveThickness(string key, Thickness fallback)
    {
        return this.TryFindResource(key, out var resource) && resource is Thickness thickness
            ? thickness
            : fallback;
    }

    private double ResolveFullWidthBreakpoint()
    {
        return this.TryFindResource("UnieditorPageFullWidthBreakpoint", out var resource) &&
            resource is double breakpoint &&
            double.IsFinite(breakpoint) &&
            breakpoint > 0d
                ? breakpoint
                : FallbackFullWidthBreakpoint;
    }

    private double ResolveCompactBreakpoint()
    {
        return this.TryFindResource("UnieditorPageCompactBreakpoint", out var resource) &&
            resource is double breakpoint &&
            double.IsFinite(breakpoint) &&
            breakpoint > 0d
                ? breakpoint
                : FallbackCompactBreakpoint;
    }

    private void SetPageColumnClass(string className, bool enabled)
    {
        if (_pageColumn is null)
        {
            return;
        }

        if (enabled)
        {
            if (!_pageColumn.Classes.Contains(className))
            {
                _pageColumn.Classes.Add(className);
            }
        }
        else
        {
            _pageColumn.Classes.Remove(className);
        }
    }

    public IEnumerable<(RichTextLine Line, TextBlockViewModel Block)> EnumerateRealizedLines()
    {
        foreach (var line in this.GetVisualDescendants().OfType<RichTextLine>())
        {
            if (line.DataContext is TextBlockViewModel block)
            {
                yield return (line, block);
            }
        }
    }

    public RichTextLine? FindLine(TextBlockViewModel block)
    {
        ArgumentNullException.ThrowIfNull(block);
        foreach (var (line, candidate) in EnumerateRealizedLines())
        {
            if (ReferenceEquals(candidate, block))
            {
                return line;
            }
        }

        return null;
    }

    public Control? FindBlockView(BlockViewModel block)
    {
        ArgumentNullException.ThrowIfNull(block);
        foreach (var control in this.GetVisualDescendants().OfType<Control>())
        {
            if (ReferenceEquals(control.DataContext, block) && control.Classes.Contains("block-view"))
            {
                return control;
            }
        }

        return null;
    }

    public BlockViewModel? FindBlock(NodePath path)
    {
        return Editor is not null && Editor.TryFindBlock(path, out var block) ? block : null;
    }

    /// <summary>Enumerates all realized block rows in visual order.</summary>
    public IEnumerable<BlockRow> EnumerateBlockRows()
    {
        return this.GetVisualDescendants().OfType<BlockRow>();
    }

    /// <summary>Returns the realized row wrapping <paramref name="block"/>, or null.</summary>
    public BlockRow? FindBlockRow(BlockViewModel block)
    {
        ArgumentNullException.ThrowIfNull(block);
        foreach (var row in this.GetVisualDescendants().OfType<BlockRow>())
        {
            if (ReferenceEquals(row.Block, block))
            {
                return row;
            }
        }

        return null;
    }

    /// <summary>Returns the row bounds (lane and content together) in surface coordinates.</summary>
    public bool TryGetBlockRowBounds(BlockViewModel block, out Rect boundsInSurface)
    {
        ArgumentNullException.ThrowIfNull(block);
        EnsureLayoutPass();
        boundsInSurface = default;
        var row = FindBlockRow(block);
        if (row is null ||
            !row.IsEffectivelyVisible ||
            row.Bounds.Width <= 0d ||
            row.Bounds.Height <= 0d)
        {
            return false;
        }

        return TryTransformRect(new Rect(row.Bounds.Size), row, out boundsInSurface);
    }

    /// <summary>Returns the leading controls lane bounds in surface coordinates.</summary>
    public bool TryGetBlockLaneBounds(BlockViewModel block, out Rect boundsInSurface)
    {
        ArgumentNullException.ThrowIfNull(block);
        EnsureLayoutPass();
        boundsInSurface = default;
        var row = FindBlockRow(block);
        if (row is null ||
            !row.Lane.IsVisible ||
            !row.Lane.IsEffectivelyVisible ||
            row.Lane.Bounds.Width <= 0d ||
            row.Lane.Bounds.Height <= 0d)
        {
            return false;
        }

        return TryTransformRect(new Rect(row.Lane.Bounds.Size), row.Lane, out boundsInSurface);
    }

    /// <summary>
    /// Moves focus from the page header into the first text block at offset zero, applying
    /// the same caret scrolling used by keyboard navigation. Returns the focus result.
    /// </summary>
    public bool FocusFirstBlock()
    {
        var editor = Editor;
        if (editor is null)
        {
            return false;
        }

        var first = editor.EnumerateBlocks().OfType<TextBlockViewModel>().FirstOrDefault();
        if (first is not null)
        {
            ResetVerticalGoalPartial();
            editor.SetCaret(new DocumentPosition(first.Path, 0));
            BringCaretIntoView();
        }

        return Focus();
    }

    public bool TryGetCaretRect(TextBlockViewModel block, int offset, out Rect rectInSurface)
    {
        return TryGetCaretRect(block, offset, out rectInSurface, ensureLayout: true);
    }

    /// <summary>
    /// Returns the caret rectangle for <paramref name="offset"/> in surface coordinates. Pass
    /// <paramref name="ensureLayout"/> as false when called from a layout or overlay update
    /// pass that must not trigger a nested layout pass; the caller is expected to reposition
    /// again once layout settles.
    /// </summary>
    public bool TryGetCaretRect(
        TextBlockViewModel block,
        int offset,
        out Rect rectInSurface,
        bool ensureLayout)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (ensureLayout)
        {
            EnsureLayoutPass();
        }

        var line = FindLine(block);
        if (line is null)
        {
            rectInSurface = default;
            return false;
        }

        return TryTransformRect(line.GetCaretRect(offset), line, out rectInSurface);
    }

    public bool TryGetSelectionBounds(out Rect bounds)
    {
        return TryGetSelectionBounds(out bounds, ensureLayout: true);
    }

    /// <summary>
    /// Returns the union of the realized selection rectangles in surface coordinates. Pass
    /// <paramref name="ensureLayout"/> as false when called from a layout or overlay update
    /// pass that must not trigger a nested layout pass; the caller is expected to reposition
    /// again once layout settles.
    /// </summary>
    public bool TryGetSelectionBounds(out Rect bounds, bool ensureLayout)
    {
        if (ensureLayout)
        {
            EnsureLayoutPass();
        }

        bounds = default;
        var hasBounds = false;
        foreach (var (line, block) in EnumerateRealizedLines())
        {
            int start = block.SelectionStart;
            int end = block.SelectionEnd;
            if (start < 0 || end <= start)
            {
                continue;
            }

            var local = line.GetRangeBounds(start, end - start);
            if (!TryTransformRect(local, line, out var rect))
            {
                continue;
            }

            bounds = hasBounds ? bounds.Union(rect) : rect;
            hasBounds = true;
        }

        return hasBounds;
    }

    private bool TryTransformRect(Rect localRect, Visual source, out Rect surfaceRect)
    {
        var topLeft = source.TranslatePoint(localRect.TopLeft, this);
        var bottomRight = source.TranslatePoint(localRect.BottomRight, this);
        if (topLeft is null || bottomRight is null)
        {
            surfaceRect = default;
            return false;
        }

        surfaceRect = NormalizeRect(topLeft.Value, bottomRight.Value);
        return true;
    }

    private static Rect NormalizeRect(Point first, Point second)
    {
        double x = Math.Min(first.X, second.X);
        double y = Math.Min(first.Y, second.Y);
        double width = Math.Abs(second.X - first.X);
        double height = Math.Abs(second.Y - first.Y);
        return new Rect(x, y, width, height);
    }

    private void EnsureLayoutPass()
    {
        if (this.IsAttachedToVisualTree())
        {
            UpdateLayout();
        }
    }

    internal void RefreshImeLayout()
    {
        EnsureLayoutPass();
    }

    public bool TryHitTest(Point pointInSurface, out DocumentPosition position)
    {
        EnsureLayoutPass();
        var bounds = new Rect(0, 0, Bounds.Width, Bounds.Height);
        if (Bounds.Width <= 0 || Bounds.Height <= 0 || !bounds.Contains(pointInSurface))
        {
            position = default;
            return false;
        }

        var line = FindLineAt(pointInSurface);
        if (line is null || line.DataContext is not TextBlockViewModel block)
        {
            position = default;
            return false;
        }

        var localPoint = this.TranslatePoint(pointInSurface, line);
        if (localPoint is null)
        {
            position = default;
            return false;
        }

        position = new DocumentPosition(block.Path, line.GetOffsetFromPoint(localPoint.Value));
        return true;
    }

    private RichTextLine? FindLineAt(Point pointInSurface)
    {
        if (_scrollViewer is not null)
        {
            var viewportTopLeft = _scrollViewer.TranslatePoint(default, this);
            var viewportBottomRight = _scrollViewer.TranslatePoint(
                new Point(_scrollViewer.Bounds.Width, _scrollViewer.Bounds.Height),
                this);
            if (viewportTopLeft is null ||
                viewportBottomRight is null ||
                !NormalizeRect(viewportTopLeft.Value, viewportBottomRight.Value).Contains(pointInSurface))
            {
                return null;
            }
        }

        RichTextLine? found = null;
        foreach (var (line, _) in EnumerateRealizedLines())
        {
            if (!TryTransformRect(new Rect(line.Bounds.Size), line, out var bounds))
            {
                continue;
            }

            if (bounds.Contains(pointInSurface))
            {
                found = line;
            }
        }

        return found;
    }

    public void BringCaretIntoView()
    {
        EnsureLayoutPass();
        var scrollViewer = ScrollViewer;
        if (scrollViewer is null)
        {
            return;
        }

        var caret = FindCaretLine();
        if (caret is null)
        {
            return;
        }

        var (line, offset) = caret.Value;
        var localCaret = line.GetCaretRect(offset);
        var topLeft = line.TranslatePoint(localCaret.TopLeft, scrollViewer);
        var bottomRight = line.TranslatePoint(localCaret.BottomRight, scrollViewer);
        if (topLeft is null || bottomRight is null)
        {
            return;
        }

        var rect = NormalizeRect(topLeft.Value, bottomRight.Value);
        var viewport = scrollViewer.Viewport;
        if (viewport.Height <= 0)
        {
            return;
        }

        var currentOffset = scrollViewer.Offset;
        double newY = currentOffset.Y;
        if (rect.Top < 0)
        {
            newY = Math.Max(0, currentOffset.Y + rect.Top - CaretScrollMargin);
        }
        else if (rect.Bottom > viewport.Height)
        {
            newY = currentOffset.Y + rect.Bottom - viewport.Height + CaretScrollMargin;
        }

        double maxY = Math.Max(0, scrollViewer.Extent.Height - viewport.Height);
        newY = Math.Clamp(newY, 0, maxY);
        if (Math.Abs(newY - currentOffset.Y) > 0.01)
        {
            scrollViewer.Offset = new Vector(currentOffset.X, newY);
        }
    }

    private (RichTextLine Line, int Offset)? FindCaretLine()
    {
        foreach (var (line, block) in EnumerateRealizedLines())
        {
            if (block.HasCaret && block.CaretOffset >= 0)
            {
                return (line, block.CaretOffset);
            }
        }

        if (Editor?.Selection is { } selection)
        {
            var position = selection.IsCollapsed ? selection.Start : selection.End;
            if (Editor.TryFindBlock(position.Path, out var block) &&
                block is TextBlockViewModel textBlock)
            {
                var line = FindLine(textBlock);
                if (line is not null)
                {
                    return (line, position.Offset);
                }
            }
        }

        return null;
    }
}
