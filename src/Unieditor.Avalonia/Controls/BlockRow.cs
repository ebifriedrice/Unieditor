using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Layout wrapper for a single block view. A leading controls lane sits immediately before
/// the block content and the row bleeds left by the lane width through a negative margin so
/// the content view keeps the exact page column geometry it had before the lanes existed.
/// Both the lane width and the content slot are arranged in row-local coordinates; the lane's
/// top edge is aligned to the first realized text line of the content (falling back to the
/// content top for non-text blocks) without any global Canvas coordinates. The lane stays
/// reserved while its controls are hidden by row state classes, so hover and menus never
/// shift the page. A custom Panel is kept here rather than a built-in Grid or FlexPanel: the
/// lane bleeds outside the row bounds, must align to the first realized RichTextLine of the
/// arbitrary block content, and shares the row with drag indicator/highlight overlays, all of
/// which require one row-local measure/arrange pass; the lane controls themselves use a
/// built-in FlexPanel.
/// </summary>
public class BlockRow : Panel
{
    private const double FallbackLaneWidth = 52d;
    private const double FallbackTrailingGap = 4d;
    private const double FallbackButtonSize = 24d;
    private const double FallbackFirstLineOffset = 0d;
    private const double FallbackDropIndicatorThickness = 2d;

    public static readonly StyledProperty<BlockViewModel?> BlockProperty =
        AvaloniaProperty.Register<BlockRow, BlockViewModel?>(nameof(Block));

    public static readonly StyledProperty<Control?> BlockContentProperty =
        AvaloniaProperty.Register<BlockRow, Control?>(nameof(BlockContent));

    public static readonly StyledProperty<bool> IsLaneEnabledProperty =
        AvaloniaProperty.Register<BlockRow, bool>(nameof(IsLaneEnabled), defaultValue: true);

    public static readonly StyledProperty<bool> IsLaneCollapsedProperty =
        AvaloniaProperty.Register<BlockRow, bool>(nameof(IsLaneCollapsed));

    /// <summary>Raised when this row's leading plus button is clicked.</summary>
    public static readonly RoutedEvent<RoutedEventArgs> PlusClickedEvent =
        RoutedEvent.Register<BlockRow, RoutedEventArgs>("PlusClicked", RoutingStrategies.Bubble);

    /// <summary>Raised when this row's content-editable affordance is clicked.</summary>
    public static readonly RoutedEvent<RoutedEventArgs> ContentEditableClickedEvent =
        RoutedEvent.Register<BlockRow, RoutedEventArgs>(
            "ContentEditableClicked",
            RoutingStrategies.Bubble);

    private readonly Border _lane;
    private readonly FlexPanel _laneControls;
    private readonly Button _plusButton;
    private readonly Button _contentEditableButton;
    private readonly Button _dragHandle;
    private readonly Border _dropIndicator;
    private readonly Border _dropHighlight;
    private readonly Border _dropPlaceholder;
    private readonly Border _dropGuide;
    private readonly Border _rowSelectionHighlight;
    private double _effectiveLaneWidth;
    private bool _dropIndicatorBefore;
    private bool _rowSelected;
    private BlockDropIntent _dropIntent = BlockDropIntent.None;
    private double _dropIndentOffset;
    private double _dropPlaceholderHeight;
    private double _dropIndentX;
    private double _dropWidth;
    private bool _subscribedToBlock;

    static BlockRow()
    {
        BackgroundProperty.OverrideDefaultValue<BlockRow>(Brushes.Transparent);
        AffectsMeasure<BlockRow>(IsLaneEnabledProperty, IsLaneCollapsedProperty);
    }

    public BlockRow()
    {
        Classes.Add("block-row");
        ClipToBounds = false;

        var plusIcon = new Icon
        {
            IconKey = "plus",
        };
        plusIcon.Classes.Add("gutter-icon");
        plusIcon.Classes.Add("plus-icon");
        _plusButton = CreateLaneButton("PART_PlusButton", "plus-button", "block-row-plus", plusIcon);

        var editableIcon = new Icon
        {
            IconKey = "pencil-off",
        };
        editableIcon.Classes.Add("gutter-icon");
        editableIcon.Classes.Add("contenteditable-off-icon");
        _contentEditableButton = CreateLaneButton(
            "PART_ContentEditableButton",
            "contenteditable-button",
            "block-row-editable",
            editableIcon);
        _contentEditableButton.IsVisible = false;

        var dragIcon = new Icon
        {
            IconKey = "drag-handle",
        };
        dragIcon.Classes.Add("gutter-icon");
        dragIcon.Classes.Add("drag-handle-icon");
        _dragHandle = CreateLaneButton(
            "PART_DragHandle",
            "drag-handle",
            "block-row-drag-handle",
            dragIcon);
        _dragHandle.Cursor = EditorCursors.Grab;
        _plusButton.Click += (_, e) =>
        {
            e.Handled = true;
            RaiseEvent(new RoutedEventArgs(PlusClickedEvent, this));
        };
        _contentEditableButton.Click += (_, e) =>
        {
            e.Handled = true;
            RaiseEvent(new RoutedEventArgs(ContentEditableClickedEvent, this));
        };

        _laneControls = new FlexPanel
        {
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.FlexStart,
            JustifyContent = FlexJustifyContent.FlexStart,
            Wrap = FlexWrap.NoWrap,
            ColumnSpacing = 0d,
            RowSpacing = 0d,
        };
        _laneControls.Classes.Add("block-row-lane-controls");
        _laneControls.Children.Add(_plusButton);
        _laneControls.Children.Add(_contentEditableButton);
        _laneControls.Children.Add(_dragHandle);

        _lane = new Border
        {
            Child = _laneControls,
        };
        _lane.Classes.Add("block-row-lane");
        _lane.IsVisible = false;

        _dropIndicator = new Border
        {
            IsVisible = false,
            IsHitTestVisible = false,
        };
        _dropIndicator.Classes.Add("drop-indicator");
        _dropIndicator.Classes.Add("block-row-drop-indicator");

        _dropHighlight = new Border
        {
            IsVisible = false,
            IsHitTestVisible = false,
        };
        _dropHighlight.Classes.Add("drop-highlight");
        _dropHighlight.Classes.Add("block-row-drop-highlight");

        _dropPlaceholder = new Border
        {
            IsVisible = false,
            IsHitTestVisible = false,
        };
        _dropPlaceholder.Classes.Add("drop-placeholder");
        _dropPlaceholder.Classes.Add("block-row-drop-placeholder");

        _dropGuide = new Border
        {
            IsVisible = false,
            IsHitTestVisible = false,
        };
        _dropGuide.Classes.Add("drop-guide");
        _dropGuide.Classes.Add("block-row-drop-guide");

        _rowSelectionHighlight = new Border
        {
            IsVisible = false,
            IsHitTestVisible = false,
        };
        _rowSelectionHighlight.Classes.Add("row-selection-highlight");
        _rowSelectionHighlight.Classes.Add("block-row-selection-highlight");

        Children.Add(_lane);
        Children.Add(_dropIndicator);
        Children.Add(_dropHighlight);
        Children.Add(_dropPlaceholder);
        Children.Add(_dropGuide);
        Children.Add(_rowSelectionHighlight);
        _lane.ZIndex = 10;
        _rowSelectionHighlight.ZIndex = 5;
        _dropHighlight.ZIndex = 20;
        _dropPlaceholder.ZIndex = 25;
        _dropGuide.ZIndex = 28;
        _dropIndicator.ZIndex = 30;

        ResourcesChanged += (_, _) =>
        {
            UpdateLaneMetrics();
            UpdateState();
        };
        ActualThemeVariantChanged += (_, _) => UpdateState();

        ApplyState();
        UpdateLaneMetrics();
    }

    /// <summary>The block rendered by this row, or null for a standalone row.</summary>
    public BlockViewModel? Block
    {
        get => GetValue(BlockProperty);
        set => SetValue(BlockProperty, value);
    }

    /// <summary>The registry-created block view hosted in the content slot.</summary>
    public Control? BlockContent
    {
        get => GetValue(BlockContentProperty);
        set => SetValue(BlockContentProperty, value);
    }

    /// <summary>
    /// Whether this row is allowed to reserve a leading controls lane. Structural containers
    /// and table-internal blocks clear this to preserve the original handle hide rules.
    /// </summary>
    public bool IsLaneEnabled
    {
        get => GetValue(IsLaneEnabledProperty);
        set => SetValue(IsLaneEnabledProperty, value);
    }

    /// <summary>Whether responsive page layout has collapsed the leading lane.</summary>
    public bool IsLaneCollapsed
    {
        get => GetValue(IsLaneCollapsedProperty);
        set => SetValue(IsLaneCollapsedProperty, value);
    }

    /// <summary>The controls lane hosting insert, editability and drag-handle buttons.</summary>
    public Border Lane => _lane;

    /// <summary>The built-in FlexPanel laying out the lane controls.</summary>
    public FlexPanel LaneControls => _laneControls;

    public Button PlusButton => _plusButton;

    public Button ContentEditableButton => _contentEditableButton;

    public Button DragHandle => _dragHandle;

    /// <summary>Row-local insertion indicator shown above, below or at the child end during a drag.</summary>
    public Border DropIndicator => _dropIndicator;

    /// <summary>Row-local translucent placeholder box marking the region the dragged block will occupy.</summary>
    public Border DropPlaceholder => _dropPlaceholder;

    /// <summary>Row-local vertical nesting guide shown while targeting a child append.</summary>
    public Border DropGuide => _dropGuide;

    /// <summary>Row-local post-drop highlight overlay covering the content bounds.</summary>
    public Border DropHighlight => _dropHighlight;

    /// <summary>Row-local selected-block highlight overlay covering the content and child rows.</summary>
    public Border RowSelectionHighlight => _rowSelectionHighlight;

    /// <summary>True while this row is the dragged/menu-pinned selected block.</summary>
    public bool IsRowSelected => _rowSelected;

    /// <summary>True while the selected-block highlight overlay is visible.</summary>
    public bool IsRowSelectionHighlightVisible => _rowSelectionHighlight.IsVisible;

    /// <summary>The lane width currently reserved for controls in this row.</summary>
    public double EffectiveLaneWidth => _effectiveLaneWidth;

    /// <summary>True when this row currently reserves a non-zero leading lane.</summary>
    public bool HasLane => _effectiveLaneWidth > 0d;

    public bool IsDropIndicatorVisible => _dropIndicator.IsVisible;

    public bool IsDropPlaceholderVisible => _dropPlaceholder.IsVisible;

    public bool IsDropGuideVisible => _dropGuide.IsVisible;

    public bool DropIndicatorBefore => _dropIndicatorBefore;

    /// <summary>Active drop placement intent rendered by this row.</summary>
    public BlockDropIntent DropIntent => _dropIntent;

    /// <summary>Row-local left edge of the resolved drop region (content left plus indent).</summary>
    public double DropIndentX => _dropIndentX;

    /// <summary>Row-local width of the resolved drop region.</summary>
    public double DropWidth => _dropWidth;

    /// <summary>Row-local indent offset applied relative to the content slot left.</summary>
    public double DropIndentOffset => _dropIndentOffset;

    /// <summary>Shows the row-local insertion indicator above or below the content.</summary>
    public void SetDropIndicator(bool visible, bool before)
    {
        if (!visible)
        {
            SetDropPlacement(BlockDropIntent.None, indentOffset: 0d, placeholderHeight: 0d);
            return;
        }

        SetDropPlacement(
            before ? BlockDropIntent.Before : BlockDropIntent.After,
            indentOffset: 0d,
            placeholderHeight: 0d);
    }

    /// <summary>
    /// Shows the resolved drop placement as a compact horizontal insertion line kept inside
    /// this row's content bounds, shifted by <paramref name="indentOffset"/> and narrowed to
    /// the destination content width. Before lines sit at the row top edge; After and Into
    /// lines sit inside the row bottom edge (Into at the child indentation), with no outlined
    /// placeholder or vertical bar extending above the destination row.
    /// </summary>
    public void SetDropPlacement(
        BlockDropIntent intent,
        double indentOffset,
        double placeholderHeight)
    {
        var visible = intent != BlockDropIntent.None;
        var offset = Math.Max(0d, indentOffset);
        var height = Math.Max(0d, placeholderHeight);
        if (_dropIntent == intent &&
            Math.Abs(_dropIndentOffset - offset) <= 0.001d &&
            Math.Abs(_dropPlaceholderHeight - height) <= 0.001d &&
            _dropIndicator.IsVisible == visible &&
            !_dropPlaceholder.IsVisible &&
            !_dropGuide.IsVisible)
        {
            return;
        }

        _dropIntent = intent;
        _dropIndentOffset = offset;
        _dropPlaceholderHeight = height;
        _dropIndicatorBefore = intent == BlockDropIntent.Before;
        if (_dropIndicator.IsVisible != visible)
        {
            _dropIndicator.IsVisible = visible;
        }

        if (_dropPlaceholder.IsVisible)
        {
            _dropPlaceholder.IsVisible = false;
        }

        if (_dropGuide.IsVisible)
        {
            _dropGuide.IsVisible = false;
        }

        SetClass("row-drop-before", visible && intent == BlockDropIntent.Before);
        SetClass("row-drop-after", visible && intent == BlockDropIntent.After);
        SetClass("row-drop-into", visible && intent == BlockDropIntent.Into);
        SetClass("row-drop-target", visible);
        InvalidateMeasure();
        InvalidateArrange();
    }

    /// <summary>Shows or hides the row-local post-drop highlight overlay.</summary>
    public void SetDropHighlight(bool visible)
    {
        if (_dropHighlight.IsVisible != visible)
        {
            _dropHighlight.IsVisible = visible;
        }

        SetClass("row-drop-highlight", visible);
    }

    /// <summary>
    /// Shows or hides the selected-block highlight covering this row's full content bounds,
    /// including nested child rows, while the actions menu is open or the row is pinned.
    /// </summary>
    public void SetRowSelected(bool selected)
    {
        if (_rowSelected == selected &&
            _rowSelectionHighlight.IsVisible == selected)
        {
            return;
        }

        _rowSelected = selected;
        if (_rowSelectionHighlight.IsVisible != selected)
        {
            _rowSelectionHighlight.IsVisible = selected;
        }

        SetClass("row-selected", selected);
        InvalidateArrange();
    }

    /// <summary>Updates the drag handle cursor for all rows' drag feedback.</summary>
    public void SetDraggingCursor(bool grabbing)
    {
        var cursor = grabbing ? EditorCursors.Grabbing : EditorCursors.Grab;
        if (cursor is not null)
        {
            _dragHandle.Cursor = cursor;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        for (Visual? ancestor = this.GetVisualParent(); ancestor is not null; ancestor = ancestor.GetVisualParent())
        {
            if (ancestor is EditorSurface surface)
            {
                IsLaneCollapsed = surface.AreBlockControlLanesCollapsed;
                break;
            }
        }

        UpdateLaneMetrics();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var content = BlockContent;
        var contentWidth = double.IsInfinity(availableSize.Width)
            ? double.PositiveInfinity
            : Math.Max(0d, availableSize.Width - _effectiveLaneWidth);
        var contentSize = default(Size);
        if (content is not null)
        {
            content.Measure(new Size(contentWidth, availableSize.Height));
            contentSize = content.DesiredSize;
        }

        if (_effectiveLaneWidth > 0d && _lane.IsVisible)
        {
            _lane.Measure(new Size(_effectiveLaneWidth, double.PositiveInfinity));
        }
        else
        {
            _lane.Measure(new Size(0d, 0d));
        }

        var dropWidth = double.IsFinite(contentSize.Width)
            ? Math.Max(0d, contentSize.Width - _dropIndentOffset)
            : contentSize.Width;
        _dropIndicator.Measure(new Size(dropWidth, double.PositiveInfinity));
        _dropHighlight.Measure(new Size(contentSize.Width, contentSize.Height));
        _rowSelectionHighlight.Measure(new Size(contentSize.Width, contentSize.Height));
        return new Size(
            content is null ? 0d : contentSize.Width + _effectiveLaneWidth,
            contentSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var contentWidth = Math.Max(0d, finalSize.Width - _effectiveLaneWidth);
        var contentRect = new Rect(_effectiveLaneWidth, 0d, contentWidth, finalSize.Height);
        var content = BlockContent;
        if (content is not null)
        {
            content.Arrange(contentRect);
        }

        if (_effectiveLaneWidth > 0d && _lane.IsVisible)
        {
            var laneHeight = _lane.DesiredSize.Height > 0d
                ? _lane.DesiredSize.Height
                : ResolveDouble("UnieditorGutterButtonSize", FallbackButtonSize);
            var lineTop = content is not null
                ? FindFirstLineTop(content, contentRect)
                : contentRect.Top;
            var maxTop = Math.Max(0d, finalSize.Height - laneHeight);
            var top = Math.Clamp(lineTop, 0d, maxTop);
            _lane.Arrange(new Rect(0d, top, _effectiveLaneWidth, laneHeight));
        }
        else
        {
            _lane.Arrange(new Rect(0d, 0d, 0d, 0d));
        }

        var indentOffset = Math.Min(_dropIndentOffset, contentRect.Width);
        var dropLeft = contentRect.X + indentOffset;
        var dropWidth = Math.Max(0d, contentRect.Width - indentOffset);
        _dropIndentX = dropLeft;
        _dropWidth = dropWidth;
        var indicatorHeight = _dropIndicator.DesiredSize.Height > 0d
            ? _dropIndicator.DesiredSize.Height
            : ResolveDouble("UnieditorDropIndicatorThickness", FallbackDropIndicatorThickness);
        var indicatorTop = _dropIntent == BlockDropIntent.Before
            ? contentRect.Top
            : Math.Max(contentRect.Top, contentRect.Bottom - indicatorHeight);
        _dropIndicator.Arrange(new Rect(dropLeft, indicatorTop, dropWidth, indicatorHeight));
        _dropPlaceholder.Arrange(default);
        _dropGuide.Arrange(default);
        _dropHighlight.Arrange(contentRect);
        _rowSelectionHighlight.Arrange(contentRect);
        return finalSize;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BlockProperty)
        {
            OnBlockChanged(
                change.GetOldValue<BlockViewModel?>(),
                change.GetNewValue<BlockViewModel?>());
        }
        else if (change.Property == BlockContentProperty)
        {
            OnBlockContentChanged(
                change.GetOldValue<Control?>(),
                change.GetNewValue<Control?>());
        }
        else if (change.Property == IsLaneEnabledProperty ||
                 change.Property == IsLaneCollapsedProperty)
        {
            UpdateLaneMetrics();
        }
        else if (change.Property == IsKeyboardFocusWithinProperty)
        {
            SetClass("focus-within", change.GetNewValue<bool>());
        }
    }

    private void OnBlockChanged(BlockViewModel? oldBlock, BlockViewModel? newBlock)
    {
        if (_subscribedToBlock && oldBlock is not null)
        {
            oldBlock.PropertyChanged -= OnBlockPropertyChanged;
        }

        _subscribedToBlock = false;
        if (newBlock is not null)
        {
            newBlock.PropertyChanged += OnBlockPropertyChanged;
            _subscribedToBlock = true;
        }

        IsLaneEnabled = newBlock is null || EditorSurface.IsHandleEligible(newBlock);
        ApplyState();
        UpdateLaneMetrics();
    }

    private void OnBlockPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or ""
            or nameof(BlockViewModel.IsContentEditable)
            or nameof(BlockViewModel.IsDocumentContentEditable)
            or nameof(BlockViewModel.Path))
        {
            if (Block is { } block)
            {
                IsLaneEnabled = EditorSurface.IsHandleEligible(block);
            }

            ApplyState();
        }
    }

    private void OnBlockContentChanged(Control? oldContent, Control? newContent)
    {
        if (oldContent is not null)
        {
            Children.Remove(oldContent);
        }

        if (newContent is not null && !Children.Contains(newContent))
        {
            newContent.ZIndex = 0;
            Children.Add(newContent);
        }

        InvalidateMeasure();
    }

    private void UpdateLaneMetrics()
    {
        var laneWidthToken = ResolveDouble("UnieditorBlockRowControlsLaneWidth", FallbackLaneWidth);
        var trailingGap = ResolveDouble("UnieditorBlockRowControlsTrailingGap", FallbackTrailingGap);
        var buttonSize = ResolveDouble("UnieditorGutterButtonSize", FallbackButtonSize);
        var controlsWidth = buttonSize * 2d + trailingGap;
        var requestedWidth = Math.Max(laneWidthToken, controlsWidth);
        var effectiveWidth = IsLaneEnabled && !IsLaneCollapsed ? requestedWidth : 0d;
        _lane.Padding = new Thickness(0d, 0d, trailingGap, 0d);
        _lane.IsVisible = effectiveWidth > 0d;
        if (Math.Abs(_effectiveLaneWidth - effectiveWidth) > 0.001d)
        {
            _effectiveLaneWidth = effectiveWidth;
        }

        var margin = effectiveWidth > 0d
            ? new Thickness(-effectiveWidth, 0d, 0d, 0d)
            : new Thickness(0d);
        if (Margin != margin)
        {
            Margin = margin;
        }

        InvalidateMeasure();
    }

    private void ApplyState()
    {
        var nonEditable = Block is { IsContentEditable: false };
        _plusButton.IsVisible = !nonEditable;
        _contentEditableButton.IsVisible = nonEditable;
        SetClassOn(_lane, "contenteditable-off", nonEditable);
        SetClassOn(this, "contenteditable-off", nonEditable);

        var plusHint = TooltipHint.CreateGutterPlus();
        ToolTip.SetTip(_plusButton, plusHint);
        AutomationProperties.SetName(_plusButton, TooltipHint.AccessibleNameOf(plusHint));

        var dragHint = nonEditable
            ? TooltipHint.CreateGutterContentEditableOff()
            : TooltipHint.CreateGutterDragHandle();
        ToolTip.SetTip(_dragHandle, dragHint);
        AutomationProperties.SetName(_dragHandle, TooltipHint.AccessibleNameOf(dragHint));

        var editableHint = TooltipHint.CreateGutterContentEditableOff();
        ToolTip.SetTip(_contentEditableButton, editableHint);
        AutomationProperties.SetName(
            _contentEditableButton,
            TooltipHint.AccessibleNameOf(editableHint));
    }

    private void UpdateState()
    {
        ApplyState();
    }

    private double FindFirstLineTop(Control content, Rect contentRect)
    {
        var bestTop = double.PositiveInfinity;
        if (content is RichTextLine selfLine && IsRealizedLine(selfLine))
        {
            bestTop = 0d;
        }

        foreach (var line in content.GetVisualDescendants().OfType<RichTextLine>())
        {
            if (!IsRealizedLine(line))
            {
                continue;
            }

            var origin = line.TranslatePoint(default, content);
            if (origin is null)
            {
                continue;
            }

            if (origin.Value.Y < bestTop)
            {
                bestTop = origin.Value.Y;
            }
        }

        var offset = ResolveDouble("UnieditorBlockRowControlsFirstLineOffset", FallbackFirstLineOffset);
        return contentRect.Top + (double.IsFinite(bestTop) ? bestTop : 0d) + offset;
    }

    private static bool IsRealizedLine(RichTextLine line)
    {
        return line.IsEffectivelyVisible && line.Bounds.Width > 0d && line.Bounds.Height > 0d;
    }

    private double ResolveDouble(string key, double fallback)
    {
        return this.TryFindResource(key, out var value) &&
            value is double number &&
            double.IsFinite(number) &&
            number >= 0d
                ? number
                : fallback;
    }

    private static Button CreateLaneButton(
        string name,
        string firstClass,
        string secondClass,
        Control content)
    {
        var button = new Button
        {
            Name = name,
            Content = content,
            Focusable = false,
            IsTabStop = false,
        };
        button.Classes.Add("gutter-button");
        button.Classes.Add(firstClass);
        button.Classes.Add(secondClass);
        return button;
    }

    private void SetClass(string className, bool enabled)
    {
        SetClassOn(this, className, enabled);
    }

    private static void SetClassOn(Control control, string className, bool enabled)
    {
        if (enabled)
        {
            if (!control.Classes.Contains(className))
            {
                control.Classes.Add(className);
            }
        }
        else
        {
            control.Classes.Remove(className);
        }
    }
}
