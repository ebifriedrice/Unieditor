using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Composes an <see cref="EditorSurface"/> with a floating <see cref="SelectionToolbarView"/>
/// overlay and a reusable block insert menu overlay. The view owns the positioning and
/// subscription choreography for both overlays but never owns the editor view model:
/// assigning <see cref="Editor"/> wires the surface, toolbar and slash command menu, and
/// detaching or replacing the editor tears those subscriptions down cleanly. The menu
/// overlay can also be driven directly through <see cref="ShowBlockInsertMenu"/> for future
/// gutter plus-menu hosts.
/// </summary>
public partial class UnieditorView : UserControl
{
    private const double ToolbarGap = 8d;
    private const double ViewInset = 4d;
    private const double PositionEpsilon = 0.01d;
    private const double BlockInsertMenuGap = 6d;
    private const double BlockInsertMenuViewportInset = 8d;

    public static readonly StyledProperty<EditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<UnieditorView, EditorViewModel?>(nameof(Editor));

    public static readonly StyledProperty<BlockViewRegistry?> ViewRegistryProperty =
        AvaloniaProperty.Register<UnieditorView, BlockViewRegistry?>(nameof(ViewRegistry));

    private EditorViewModel? _subscribedEditor;
    private SelectionToolbarViewModel? _subscribedToolbar;
    private SlashCommandSession? _subscribedSlash;
    private ScrollViewer? _subscribedScrollViewer;
    private BlockInsertMenuViewModel? _activeMenu;
    private Action<BlockMenuItem>? _menuOnChosen;
    private Action? _menuOnDismiss;
    private Action? _menuOnRefocus;
    private Rect _menuAnchorRectInView;
    private bool _isAttached;
    private bool _isUpdatingToolbarPosition;
    private bool _isUpdatingMenuPosition;
    private bool _menuOpen;
    private bool _menuFromSlash;
    private bool _menuWidthConstrained;
    private bool _menuHeightConstrained;

    public UnieditorView()
    {
        InitializeComponent();
        PART_InsertMenu.ItemChosen += OnInsertMenuItemChosen;
        PART_InsertMenu.DismissRequested += OnInsertMenuDismissRequested;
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

    public BlockInsertMenuView BlockInsertMenuView => PART_InsertMenu;

    public Canvas BlockInsertMenuOverlay => PART_MenuOverlay;

    /// <summary>True while the block insert menu overlay is hosted and visible logically.</summary>
    public bool IsBlockInsertMenuOpen => _menuOpen;

    public void FocusEditor()
    {
        Surface.Focus();
    }

    /// <summary>
    /// Shows a block insert menu anchored at <paramref name="anchorRectInView"/> in view
    /// coordinates using the shared overlay placement rules (below with a small gap, flipping
    /// above near the bottom edge and clamping inside the viewport). Choosing a row hides the
    /// menu, invokes <paramref name="onChosen"/> and refocuses the editor unless
    /// <paramref name="onRefocus"/> overrides it. An outside click or the footer Close button
    /// hides the menu and invokes <paramref name="onDismiss"/> without calling
    /// <paramref name="onChosen"/>.
    /// </summary>
    public bool ShowBlockInsertMenu(
        BlockInsertMenuViewModel menu,
        Rect anchorRectInView,
        Action<BlockMenuItem> onChosen,
        Action? onDismiss = null,
        Action? onRefocus = null)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(onChosen);

        if (_menuOpen)
        {
            var wasSlash = _menuFromSlash;
            HideBlockInsertMenuCore();
            if (wasSlash)
            {
                Editor?.Slash.Dismiss();
            }
        }

        _menuAnchorRectInView = anchorRectInView;
        OpenBlockInsertMenuCore(menu, fromSlash: false, onChosen, onDismiss, onRefocus);
        return true;
    }

    /// <summary>
    /// Hides any hosted block insert menu without invoking the chosen or dismiss callbacks.
    /// When the slash command menu is the active menu, its session is also dismissed so the
    /// overlay and the editor session never diverge.
    /// </summary>
    public void HideBlockInsertMenu()
    {
        var fromSlash = _menuFromSlash;
        var editor = Editor;
        HideBlockInsertMenuCore();
        if (fromSlash)
        {
            editor?.Slash.Dismiss();
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EditorProperty)
        {
            var oldEditor = change.GetOldValue<EditorViewModel?>();
            var editor = change.GetNewValue<EditorViewModel?>();
            var wasSlashMenu = _menuFromSlash;
            HideBlockInsertMenuCore();
            if (wasSlashMenu)
            {
                oldEditor?.Slash.Dismiss();
            }

            PART_Surface.Editor = editor;
            PART_Toolbar.Toolbar = editor?.Toolbar;
            UpdateSubscriptions();
            SyncSlashMenuState();
            RequestToolbarPositionUpdate();
            RequestBlockInsertMenuPositionUpdate();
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
        PART_InsertMenu.SizeChanged += OnInsertMenuSizeChanged;
        PART_InsertMenu.LayoutUpdated += OnInsertMenuLayoutUpdated;
        SizeChanged += OnViewSizeChanged;
        UpdateSubscriptions();
        SyncSlashMenuState();
        RequestToolbarPositionUpdate();
        RequestBlockInsertMenuPositionUpdate();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        PART_Surface.LayoutUpdated -= OnSurfaceLayoutUpdated;
        PART_Surface.SizeChanged -= OnSurfaceSizeChanged;
        PART_Toolbar.SizeChanged -= OnToolbarSizeChanged;
        PART_Toolbar.LayoutUpdated -= OnToolbarLayoutUpdated;
        PART_InsertMenu.SizeChanged -= OnInsertMenuSizeChanged;
        PART_InsertMenu.LayoutUpdated -= OnInsertMenuLayoutUpdated;
        SizeChanged -= OnViewSizeChanged;
        HideBlockInsertMenuCore();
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
                _subscribedEditor.PropertyChanged -= OnEditorPropertyChanged;
            }

            _subscribedEditor = desiredEditor;
            if (_subscribedEditor is not null)
            {
                _subscribedEditor.State.Changed += OnEditorStateChanged;
                _subscribedEditor.PropertyChanged += OnEditorPropertyChanged;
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

        var desiredSlash = _isAttached ? Editor?.Slash : null;
        if (!ReferenceEquals(_subscribedSlash, desiredSlash))
        {
            if (_subscribedSlash is not null)
            {
                _subscribedSlash.PropertyChanged -= OnSlashPropertyChanged;
            }

            _subscribedSlash = desiredSlash;
            if (_subscribedSlash is not null)
            {
                _subscribedSlash.PropertyChanged += OnSlashPropertyChanged;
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
        RequestBlockInsertMenuPositionUpdate();
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.IsEditable) &&
            Editor is { IsEditable: false } &&
            _menuOpen)
        {
            HideBlockInsertMenuCore();
        }
    }

    private void OnToolbarPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void OnSlashPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        var slash = _subscribedSlash;
        if (slash is null)
        {
            return;
        }

        if (e.PropertyName == nameof(SlashCommandSession.IsOpen))
        {
            if (slash.IsOpen)
            {
                ShowSlashMenu(slash);
            }
            else if (_menuFromSlash)
            {
                HideBlockInsertMenuCore();
            }

            return;
        }

        if (_menuFromSlash && _menuOpen)
        {
            RequestBlockInsertMenuPositionUpdate();
        }
    }

    private void OnActiveMenuPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_menuOpen)
        {
            return;
        }

        if (e.PropertyName is nameof(BlockInsertMenuViewModel.Items)
            or nameof(BlockInsertMenuViewModel.Query)
            or nameof(BlockInsertMenuViewModel.SelectedIndex)
            or nameof(BlockInsertMenuViewModel.HasItems))
        {
            RequestBlockInsertMenuPositionUpdate();
        }
    }

    private void OnSurfaceLayoutUpdated(object? sender, EventArgs e)
    {
        HookScrollViewer();
        RequestToolbarPositionUpdate();
        RequestBlockInsertMenuPositionUpdate();
    }

    private void OnSurfaceSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
        RequestBlockInsertMenuPositionUpdate();
    }

    private void OnViewSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        RequestBlockInsertMenuPositionUpdate();
    }

    private void OnToolbarSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void OnToolbarLayoutUpdated(object? sender, EventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void OnInsertMenuSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        RequestBlockInsertMenuPositionUpdate();
    }

    private void OnInsertMenuLayoutUpdated(object? sender, EventArgs e)
    {
        RequestBlockInsertMenuPositionUpdate();
    }

    private void OnScrollViewerScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
        RequestBlockInsertMenuPositionUpdate();
    }

    private void OnMenuDismissSurfacePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_menuOpen)
        {
            return;
        }

        e.Handled = true;
        DismissActiveBlockInsertMenu();
    }

    private void OnInsertMenuItemChosen(object? sender, BlockMenuItem item)
    {
        if (!_menuOpen)
        {
            return;
        }

        var onChosen = _menuOnChosen;
        var onRefocus = ResolveMenuRefocusAction();
        onChosen?.Invoke(item);
        HideBlockInsertMenuCore();
        onRefocus?.Invoke();
    }

    private void OnInsertMenuDismissRequested(object? sender, EventArgs e)
    {
        DismissActiveBlockInsertMenu();
    }

    private void DismissActiveBlockInsertMenu()
    {
        if (!_menuOpen)
        {
            return;
        }

        var onDismiss = _menuOnDismiss;
        var onRefocus = ResolveMenuRefocusAction();
        onDismiss?.Invoke();
        HideBlockInsertMenuCore();
        onRefocus?.Invoke();
    }

    private Action? ResolveMenuRefocusAction()
    {
        if (_menuOnRefocus is not null)
        {
            return _menuOnRefocus;
        }

        return Editor is not null ? () => FocusEditor() : null;
    }

    private void SyncSlashMenuState()
    {
        var slash = _isAttached ? Editor?.Slash : null;
        if (slash is { IsOpen: true })
        {
            ShowSlashMenu(slash);
        }
        else if (_menuFromSlash)
        {
            HideBlockInsertMenuCore();
        }
    }

    private void ShowSlashMenu(SlashCommandSession slash)
    {
        var editor = Editor;
        if (editor is null)
        {
            return;
        }

        if (_menuOpen && _menuFromSlash && ReferenceEquals(_activeMenu, slash.Menu))
        {
            _menuOnChosen = item => ExecuteSlashItem(editor, item);
            _menuOnDismiss = () => editor.Slash.Dismiss();
            _menuOnRefocus = () => FocusEditor();
            RequestBlockInsertMenuPositionUpdate();
            return;
        }

        if (_menuOpen)
        {
            HideBlockInsertMenuCore();
        }

        OpenBlockInsertMenuCore(
            slash.Menu,
            fromSlash: true,
            item => ExecuteSlashItem(editor, item),
            () => editor.Slash.Dismiss(),
            () => FocusEditor());
    }

    private void ExecuteSlashItem(EditorViewModel editor, BlockMenuItem item)
    {
        if (!editor.Slash.Execute(item))
        {
            editor.Slash.Dismiss();
        }

        PART_Surface.BringCaretIntoView();
    }

    private void OpenBlockInsertMenuCore(
        BlockInsertMenuViewModel menu,
        bool fromSlash,
        Action<BlockMenuItem> onChosen,
        Action? onDismiss,
        Action? onRefocus)
    {
        if (_menuOpen && ReferenceEquals(_activeMenu, menu))
        {
            _menuOnChosen = onChosen;
            _menuOnDismiss = onDismiss;
            _menuOnRefocus = onRefocus;
            _menuFromSlash = fromSlash;
            PART_MenuOverlay.IsVisible = true;
            RequestBlockInsertMenuPositionUpdate();
            return;
        }

        if (_menuOpen)
        {
            UnsubscribeActiveMenu();
        }

        _activeMenu = menu;
        _activeMenu.PropertyChanged += OnActiveMenuPropertyChanged;
        _menuOnChosen = onChosen;
        _menuOnDismiss = onDismiss;
        _menuOnRefocus = onRefocus;
        _menuFromSlash = fromSlash;
        _menuOpen = true;
        PART_InsertMenu.Menu = menu;
        PART_MenuOverlay.IsVisible = true;
        RequestBlockInsertMenuPositionUpdate();
    }

    private void HideBlockInsertMenuCore()
    {
        UnsubscribeActiveMenu();
        _activeMenu = null;
        _menuOnChosen = null;
        _menuOnDismiss = null;
        _menuOnRefocus = null;
        _menuOpen = false;
        _menuFromSlash = false;
        PART_MenuOverlay.IsVisible = false;
        PART_InsertMenu.Menu = null;
        ClearMenuSizeConstraints();
    }

    private void UnsubscribeActiveMenu()
    {
        if (_activeMenu is not null)
        {
            _activeMenu.PropertyChanged -= OnActiveMenuPropertyChanged;
        }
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

    private void RequestBlockInsertMenuPositionUpdate()
    {
        if (!_isAttached)
        {
            return;
        }

        if (_isUpdatingMenuPosition)
        {
            return;
        }

        _isUpdatingMenuPosition = true;
        try
        {
            UpdateBlockInsertMenuPosition();
        }
        finally
        {
            _isUpdatingMenuPosition = false;
        }
    }

    private void UpdateBlockInsertMenuPosition()
    {
        var menuView = PART_InsertMenu;
        var overlay = PART_MenuOverlay;
        if (!_menuOpen)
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

        if (!TryGetActiveMenuAnchor(out var anchor))
        {
            overlay.IsVisible = false;
            return;
        }

        overlay.IsVisible = true;
        UpdateBlockInsertMenuDismissSurface(viewWidth, viewHeight);

        ClearMenuSizeConstraints();
        menuView.Measure(Size.Infinity);
        var desired = menuView.DesiredSize;
        double maxWidth = Math.Max(0d, viewWidth - BlockInsertMenuViewportInset * 2d);
        double maxHeight = Math.Max(0d, viewHeight - BlockInsertMenuViewportInset * 2d);
        bool constrainWidth = maxWidth > 0d && desired.Width > maxWidth + PositionEpsilon;
        bool constrainHeight = maxHeight > 0d && desired.Height > maxHeight + PositionEpsilon;
        if (constrainWidth || constrainHeight)
        {
            if (constrainWidth)
            {
                menuView.MaxWidth = maxWidth;
                menuView.MenuSurface.MaxWidth = maxWidth;
                _menuWidthConstrained = true;
            }

            if (constrainHeight)
            {
                menuView.MaxHeight = maxHeight;
                menuView.MenuSurface.MaxHeight = maxHeight;
                _menuHeightConstrained = true;
            }

            menuView.Measure(Size.Infinity);
            desired = menuView.DesiredSize;
        }

        double menuWidth = desired.Width > 0d ? desired.Width : menuView.Bounds.Width;
        double menuHeight = desired.Height > 0d ? desired.Height : menuView.Bounds.Height;
        if (menuWidth <= 0d || menuHeight <= 0d)
        {
            return;
        }

        var placement = OverlayPlacement.Place(
            anchor,
            new Size(menuWidth, menuHeight),
            new Rect(0d, 0d, viewWidth, viewHeight),
            new OverlayPlacementOptions
            {
                PreferredSide = OverlaySide.Below,
                HorizontalAlignment = OverlayAlignment.Start,
                Gap = BlockInsertMenuGap,
                ViewportInset = BlockInsertMenuViewportInset,
            });

        if (double.IsNaN(Canvas.GetLeft(menuView)) ||
            Math.Abs(Canvas.GetLeft(menuView) - placement.Position.X) > PositionEpsilon)
        {
            Canvas.SetLeft(menuView, placement.Position.X);
        }

        if (double.IsNaN(Canvas.GetTop(menuView)) ||
            Math.Abs(Canvas.GetTop(menuView) - placement.Position.Y) > PositionEpsilon)
        {
            Canvas.SetTop(menuView, placement.Position.Y);
        }
    }

    private bool TryGetActiveMenuAnchor(out Rect anchor)
    {
        if (!_menuFromSlash)
        {
            anchor = _menuAnchorRectInView;
            return true;
        }

        var editor = Editor;
        var slash = editor?.Slash;
        if (editor is null || slash is null || !slash.IsOpen)
        {
            anchor = default;
            return false;
        }

        if (!editor.TryFindBlock(slash.BlockPath, out var block) ||
            block is not TextBlockViewModel textBlock)
        {
            anchor = default;
            return false;
        }

        var selection = editor.Selection;
        var offset = selection is not null &&
            selection.IsCollapsed &&
            selection.Start.Path == slash.BlockPath
            ? selection.Start.Offset
            : slash.StartOffset + 1 + slash.Query.Length;
        if (PART_Surface.TryGetCaretRect(textBlock, offset, out var caretInSurface, ensureLayout: false))
        {
            return TryTranslateRect(caretInSurface, PART_Surface, out anchor);
        }

        var line = PART_Surface.FindLine(textBlock);
        if (line is null)
        {
            anchor = default;
            return false;
        }

        return TryTranslateRect(new Rect(line.Bounds.Size), line, out anchor);
    }

    private void UpdateBlockInsertMenuDismissSurface(double viewWidth, double viewHeight)
    {
        var dismiss = PART_MenuDismissSurface;
        if (double.IsNaN(dismiss.Width) || Math.Abs(dismiss.Width - viewWidth) > PositionEpsilon)
        {
            dismiss.Width = viewWidth;
        }

        if (double.IsNaN(dismiss.Height) || Math.Abs(dismiss.Height - viewHeight) > PositionEpsilon)
        {
            dismiss.Height = viewHeight;
        }

        if (double.IsNaN(Canvas.GetLeft(dismiss)) || Math.Abs(Canvas.GetLeft(dismiss)) > PositionEpsilon)
        {
            Canvas.SetLeft(dismiss, 0d);
        }

        if (double.IsNaN(Canvas.GetTop(dismiss)) || Math.Abs(Canvas.GetTop(dismiss)) > PositionEpsilon)
        {
            Canvas.SetTop(dismiss, 0d);
        }
    }

    private void ClearMenuSizeConstraints()
    {
        if (_menuWidthConstrained)
        {
            PART_InsertMenu.ClearValue(Layoutable.MaxWidthProperty);
            PART_InsertMenu.MenuSurface.ClearValue(Layoutable.MaxWidthProperty);
            _menuWidthConstrained = false;
        }

        if (_menuHeightConstrained)
        {
            PART_InsertMenu.ClearValue(Layoutable.MaxHeightProperty);
            PART_InsertMenu.MenuSurface.ClearValue(Layoutable.MaxHeightProperty);
            _menuHeightConstrained = false;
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
        return TryTranslateRect(boundsInSurface, PART_Surface, out boundsInView);
    }

    private bool TryTranslateRect(Rect localRect, Visual source, out Rect rectInView)
    {
        var topLeft = source.TranslatePoint(localRect.TopLeft, this);
        var bottomRight = source.TranslatePoint(localRect.BottomRight, this);
        if (topLeft is null || bottomRight is null)
        {
            rectInView = default;
            return false;
        }

        double x = Math.Min(topLeft.Value.X, bottomRight.Value.X);
        double y = Math.Min(topLeft.Value.Y, bottomRight.Value.Y);
        double width = Math.Abs(bottomRight.Value.X - topLeft.Value.X);
        double height = Math.Abs(bottomRight.Value.Y - topLeft.Value.Y);
        rectInView = new Rect(x, y, width, height);
        return true;
    }
}
