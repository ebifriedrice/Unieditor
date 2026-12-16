using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Composes an <see cref="EditorSurface"/> with a floating <see cref="SelectionToolbarView"/>
/// overlay. The view owns the positioning and subscription choreography for the toolbar but
/// never owns the editor view model: assigning <see cref="Editor"/> wires both the surface
/// and toolbar, and detaching or replacing the editor tears those subscriptions down cleanly.
/// </summary>
public partial class UnieditorView : UserControl
{
    private const double ToolbarGap = 8d;
    private const double ViewInset = 4d;
    private const double PositionEpsilon = 0.01d;

    public static readonly StyledProperty<EditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<UnieditorView, EditorViewModel?>(nameof(Editor));

    public static readonly StyledProperty<BlockViewRegistry?> ViewRegistryProperty =
        AvaloniaProperty.Register<UnieditorView, BlockViewRegistry?>(nameof(ViewRegistry));

    private EditorViewModel? _subscribedEditor;
    private SelectionToolbarViewModel? _subscribedToolbar;
    private ScrollViewer? _subscribedScrollViewer;
    private bool _isAttached;
    private bool _isUpdatingToolbarPosition;

    public UnieditorView()
    {
        InitializeComponent();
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

    public EditorSurface Surface => PART_Surface;

    public SelectionToolbarView ToolbarView => PART_Toolbar;

    public Canvas ToolbarOverlay => PART_ToolbarOverlay;

    public void FocusEditor()
    {
        Surface.Focus();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EditorProperty)
        {
            var editor = change.GetNewValue<EditorViewModel?>();
            PART_Surface.Editor = editor;
            PART_Toolbar.Toolbar = editor?.Toolbar;
            UpdateSubscriptions();
            RequestToolbarPositionUpdate();
        }
        else if (change.Property == ViewRegistryProperty)
        {
            PART_Surface.ViewRegistry = change.GetNewValue<BlockViewRegistry?>();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        PART_Surface.LayoutUpdated += OnSurfaceLayoutUpdated;
        PART_Surface.SizeChanged += OnSurfaceSizeChanged;
        PART_Toolbar.SizeChanged += OnToolbarSizeChanged;
        PART_Toolbar.LayoutUpdated += OnToolbarLayoutUpdated;
        UpdateSubscriptions();
        RequestToolbarPositionUpdate();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        PART_Surface.LayoutUpdated -= OnSurfaceLayoutUpdated;
        PART_Surface.SizeChanged -= OnSurfaceSizeChanged;
        PART_Toolbar.SizeChanged -= OnToolbarSizeChanged;
        PART_Toolbar.LayoutUpdated -= OnToolbarLayoutUpdated;
        UpdateSubscriptions();
        base.OnDetachedFromVisualTree(e);
    }

    private void UpdateSubscriptions()
    {
        var desiredEditor = _isAttached ? Editor : null;
        if (!ReferenceEquals(_subscribedEditor, desiredEditor))
        {
            if (_subscribedEditor is not null)
            {
                _subscribedEditor.State.Changed -= OnEditorStateChanged;
            }

            _subscribedEditor = desiredEditor;
            if (_subscribedEditor is not null)
            {
                _subscribedEditor.State.Changed += OnEditorStateChanged;
            }
        }

        var desiredToolbar = _isAttached ? Editor?.Toolbar : null;
        if (!ReferenceEquals(_subscribedToolbar, desiredToolbar))
        {
            if (_subscribedToolbar is not null)
            {
                _subscribedToolbar.PropertyChanged -= OnToolbarPropertyChanged;
            }

            _subscribedToolbar = desiredToolbar;
            if (_subscribedToolbar is not null)
            {
                _subscribedToolbar.PropertyChanged += OnToolbarPropertyChanged;
            }
        }

        HookScrollViewer();
    }

    private void HookScrollViewer()
    {
        var desired = _isAttached ? PART_Surface.ScrollViewer : null;
        if (ReferenceEquals(_subscribedScrollViewer, desired))
        {
            return;
        }

        if (_subscribedScrollViewer is not null)
        {
            _subscribedScrollViewer.ScrollChanged -= OnScrollViewerScrollChanged;
        }

        _subscribedScrollViewer = desired;
        if (_subscribedScrollViewer is not null)
        {
            _subscribedScrollViewer.ScrollChanged += OnScrollViewerScrollChanged;
        }
    }

    private void OnEditorStateChanged(object? sender, EditorStateChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void OnToolbarPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void OnSurfaceLayoutUpdated(object? sender, EventArgs e)
    {
        HookScrollViewer();
        RequestToolbarPositionUpdate();
    }

    private void OnSurfaceSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void OnToolbarSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void OnToolbarLayoutUpdated(object? sender, EventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void OnScrollViewerScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void RequestToolbarPositionUpdate()
    {
        if (!_isAttached)
        {
            return;
        }

        if (_isUpdatingToolbarPosition)
        {
            return;
        }

        _isUpdatingToolbarPosition = true;
        try
        {
            UpdateToolbarPosition();
        }
        finally
        {
            _isUpdatingToolbarPosition = false;
        }
    }

    private void UpdateToolbarPosition()
    {
        var editor = Editor;
        var toolbar = PART_Toolbar;
        var overlay = PART_ToolbarOverlay;
        if (editor is null || !editor.Toolbar.IsVisible)
        {
            overlay.IsVisible = false;
            return;
        }

        if (!PART_Surface.TryGetSelectionBounds(out var selectionInSurface, ensureLayout: false) ||
            !TryTranslateSelectionBounds(selectionInSurface, out var selection))
        {
            overlay.IsVisible = false;
            return;
        }

        double viewWidth = Bounds.Width;
        double viewHeight = Bounds.Height;
        if (viewWidth <= 0d || viewHeight <= 0d)
        {
            overlay.IsVisible = false;
            return;
        }

        overlay.IsVisible = true;
        double maxWidth = Math.Max(0d, viewWidth - ViewInset * 2d);
        if (Math.Abs(toolbar.MaxWidth - maxWidth) > PositionEpsilon && !double.IsNaN(toolbar.MaxWidth))
        {
            toolbar.MaxWidth = maxWidth;
        }

        toolbar.Measure(Size.Infinity);
        double toolbarWidth = Math.Max(0d, toolbar.DesiredSize.Width);
        double toolbarHeight = Math.Max(0d, toolbar.DesiredSize.Height);
        if ((toolbarWidth <= 0d || toolbarHeight <= 0d) &&
            toolbar.Bounds.Width > 0d &&
            toolbar.Bounds.Height > 0d)
        {
            toolbarWidth = toolbar.Bounds.Width;
            toolbarHeight = toolbar.Bounds.Height;
        }

        double x = selection.Center.X - toolbarWidth / 2d;
        double y = selection.Top - ToolbarGap - toolbarHeight;
        if (y < ViewInset)
        {
            y = selection.Bottom + ToolbarGap;
        }

        double maxX = Math.Max(ViewInset, viewWidth - ViewInset - toolbarWidth);
        double maxY = Math.Max(ViewInset, viewHeight - ViewInset - toolbarHeight);
        x = Math.Clamp(x, ViewInset, maxX);
        y = Math.Clamp(y, ViewInset, maxY);

        if (double.IsNaN(Canvas.GetLeft(toolbar)) || Math.Abs(Canvas.GetLeft(toolbar) - x) > PositionEpsilon)
        {
            Canvas.SetLeft(toolbar, x);
        }

        if (double.IsNaN(Canvas.GetTop(toolbar)) || Math.Abs(Canvas.GetTop(toolbar) - y) > PositionEpsilon)
        {
            Canvas.SetTop(toolbar, y);
        }
    }

    private bool TryTranslateSelectionBounds(Rect boundsInSurface, out Rect boundsInView)
    {
        var topLeft = PART_Surface.TranslatePoint(boundsInSurface.TopLeft, this);
        var bottomRight = PART_Surface.TranslatePoint(boundsInSurface.BottomRight, this);
        if (topLeft is null || bottomRight is null)
        {
            boundsInView = default;
            return false;
        }

        double x = Math.Min(topLeft.Value.X, bottomRight.Value.X);
        double y = Math.Min(topLeft.Value.Y, bottomRight.Value.Y);
        double width = Math.Abs(bottomRight.Value.X - topLeft.Value.X);
        double height = Math.Abs(bottomRight.Value.Y - topLeft.Value.Y);
        boundsInView = new Rect(x, y, width, height);
        return true;
    }
}
