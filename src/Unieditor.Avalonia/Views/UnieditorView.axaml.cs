using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Services;
using Unieditor.Core.Documents;
using Unieditor.Core.Files;
using Unieditor.Avalonia.Input;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Unieditor.ViewModels.Toolbar;

namespace Unieditor.Avalonia.Views;

/// <summary>Identifies which full-screen mobile sheet is currently hosted.</summary>
public enum MobileSheetKind
{
    None,
    InsertBlock,
    TurnInto,
    Actions,
}

/// <summary>
/// Composes an <see cref="EditorSurface"/> with a floating <see cref="SelectionToolbarView"/>
/// overlay, a reusable block insert menu overlay and the touch-first mobile editing toolbar
/// with its full-screen sheets and compact link/color popovers. The view owns the positioning
/// and subscription choreography for every overlay but never owns the editor view model:
/// assigning <see cref="Editor"/> wires the surface, toolbars and slash command menu, and
/// detaching or replacing the editor tears those subscriptions down cleanly. The menu
/// overlay can also be driven directly through <see cref="ShowBlockInsertMenu"/> for future
/// gutter plus-menu hosts, and the mobile sheets can be opened directly for tests and host
/// integrations.
/// </summary>
public partial class UnieditorView : UserControl
{
    private const double ToolbarGap = 8d;
    private const double ViewInset = 4d;
    private const double PositionEpsilon = 0.01d;
    private const double BlockInsertMenuGap = 6d;
    private const double BlockInsertMenuViewportInset = 8d;
    private const double BlockDragThreshold = 4d;
    private const double DragAutoScrollEdge = 28d;
    private const double DragAutoScrollStep = 24d;
    private const double DragGhostViewportInset = 8d;
    private const double DragGhostPointerOffset = 14d;
    private const double ActionsMenuGap = 4d;
    private const double ActionsMenuViewportInset = 8d;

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
    private BlockViewModel? _hoveredBlock;
    private BlockRow? _activeRow;
    private bool _gutterVisible;
    private Control? _insertMenuAnchorControl;
    private BlockViewModel? _insertMenuGutterBlock;
    private BlockViewModel? _actionsBlock;
    private Control? _actionsAnchorControl;
    private Rect? _actionsAnchorOverride;
    private bool _actionsMenuOpen;
    private bool _isUpdatingActionsMenuPosition;
    private bool _actionsMenuWidthConstrained;
    private bool _actionsMenuHeightConstrained;
    private IPointer? _dragPointer;
    private BlockViewModel? _dragSource;
    private BlockRow? _dragSourceRow;
    private Point _dragPressPoint;
    private bool _dragActive;
    private KeyModifiers _rowPlusPressedModifiers = KeyModifiers.None;
    private BlockViewModel? _dragTarget;
    private BlockRow? _dragTargetRow;
    private bool _dragTargetBefore;
    private BlockDropResolution? _dragResolution;
    private BlockDropIntent _dropIntent = BlockDropIntent.None;
    private double _dropIndentX;
    private double _dropWidth;
    private BlockRow? _dropHighlightRow;
    private bool _dragIsTouch;
    private bool _acquiringDragCapture;
    private Point _lastPointerPoint;
    private PointerType _lastPointerType = PointerType.Mouse;
    private bool _hasPointerPoint;
    private bool _touchEditing;
    private bool _mobileToolbarVisible;
    private bool _mobileSheetOpen;
    private MobileSheetKind _mobileSheetKind;
    private bool _mobileColorOpen;
    private DocumentSelection? _mobileColorSelection;
    private MobileToolbarViewModel? _subscribedMobileToolbar;
    private readonly Func<bool> _backHandler;
    private bool _fileDragActive;
    private BlockViewModel? _fileDragBlock;
    private Control? _fileDragHighlightView;
    private int _fileDropNoticeVersion;
    private DispatcherTimer? _dropHighlightTimer;

    public UnieditorView()
    {
        InitializeComponent();
        _backHandler = HandleBackRequest;
        ApplyDragCursorState();
        PART_InsertMenu.ItemChosen += OnInsertMenuItemChosen;
        PART_InsertMenu.DismissRequested += OnInsertMenuDismissRequested;
        PART_ActionsMenu.ActionApplied += OnActionsMenuActionApplied;
        PART_ActionsMenu.DismissRequested += OnActionsMenuDismissRequested;
        PART_Surface.TouchBlockDragRequested += OnSurfaceTouchBlockDragRequested;
        AddHandler(BlockRow.PlusClickedEvent, OnRowPlusClicked);
        AddHandler(BlockRow.ContentEditableClickedEvent, OnRowContentEditableClicked);
        PART_Surface.AddHandler(
            PointerPressedEvent,
            OnSurfacePointerPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        AddHandler(
            PointerPressedEvent,
            OnRootPointerPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        AddHandler(
            PointerMovedEvent,
            OnRootPointerMoved,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        AddHandler(
            PointerReleasedEvent,
            OnRootPointerReleased,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        AddHandler(
            KeyDownEvent,
            OnRootKeyDown,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        PointerExited += OnViewPointerExited;
        PART_MobileToolbar.InsertRequested += OnMobileInsertRequested;
        PART_MobileToolbar.TurnIntoRequested += OnMobileTurnIntoRequested;
        PART_MobileToolbar.ColorRequested += OnMobileColorRequested;
        PART_MobileToolbar.MoreRequested += OnMobileMoreRequested;
        PART_MobileToolbar.HideKeyboardRequested += OnMobileHideKeyboardRequested;
        PART_MobileSheet.ItemChosen += OnMobileSheetItemChosen;
        PART_MobileSheet.DismissRequested += OnMobileSheetDismissRequested;
        PART_MobileColorSheet.DismissRequested += OnMobileColorDismissRequested;
        PART_Surface.GotFocus += OnSurfaceFocusChanged;
        PART_Surface.LostFocus += OnSurfaceFocusChanged;
        DragDrop.SetAllowDrop(this, true);
        DragDrop.AddDragEnterHandler(this, OnFileDragEnter);
        DragDrop.AddDragOverHandler(this, OnFileDragOver);
        DragDrop.AddDragLeaveHandler(this, OnFileDragLeave);
        DragDrop.AddDropHandler(this, OnFileDrop);
    }

    private void ApplyDragCursorState()
    {
        bool grabbing = _dragActive && _dragPointer is not null;
        foreach (var row in PART_Surface.EnumerateBlockRows())
        {
            row.SetDraggingCursor(grabbing);
        }

        if (grabbing)
        {
            var grabbingCursor = EditorCursors.Grabbing;
            if (grabbingCursor is not null)
            {
                Cursor = grabbingCursor;
            }
        }
        else if (EditorCursors.UseCustomCursors)
        {
            Cursor = EditorCursors.Arrow;
        }
        else
        {
            ClearValue(CursorProperty);
        }

        PART_Surface.SetBlockDragCursor(grabbing);
    }

    private void OnCursorModeChanged(object? sender, EventArgs e)
    {
        ApplyDragCursorState();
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

    /// <summary>The row whose leading lane currently owns the block controls, or null.</summary>
    public BlockRow? ActiveRow => _activeRow;

    /// <summary>The pinned row currently showing the selected-block highlight, or null.</summary>
    public BlockRow? SelectedRow => _activeRow is { IsRowSelected: true } row ? row : null;

    /// <summary>True while the active pinned row shows its selected-block highlight.</summary>
    public bool IsRowSelectionHighlightVisible => _activeRow is { IsRowSelected: true };

    public Border GutterPanel =>
        _activeRow?.Lane ?? throw new InvalidOperationException("No active block row.");

    public Button GutterPlusButton =>
        _activeRow?.PlusButton ?? throw new InvalidOperationException("No active block row.");

    public Button GutterContentEditableButton =>
        _activeRow?.ContentEditableButton ?? throw new InvalidOperationException("No active block row.");

    public Button GutterDragHandle =>
        _activeRow?.DragHandle ?? throw new InvalidOperationException("No active block row.");

    internal IFileAttachmentStore? FileAttachmentStoreOverride { get; set; }

    internal bool IsFileDragActive => _fileDragActive;

    internal bool IsFileDropOverlayVisible => PART_FileDropOverlay.IsVisible;

    internal string FileDropOverlayText => PART_FileDropOverlayText.Text ?? string.Empty;

    internal BlockViewModel? FileDragTargetBlock => _fileDragBlock;

    /// <summary>The row currently showing the resolved drop placement visuals, or null.</summary>
    public BlockRow? DropTargetRow => _dragTargetRow;

    /// <summary>The block addressed by the resolved drop placement, or null.</summary>
    public BlockViewModel? DropTargetBlock => _dragTarget;

    /// <summary>True while the drop target row's insertion indicator is visible.</summary>
    public bool IsDropIndicatorVisible => _dragTargetRow?.IsDropIndicatorVisible == true;

    /// <summary>Active drop placement intent (Before, After, Into or None).</summary>
    public BlockDropIntent DropIntent => _dropIntent;

    /// <summary>True when the insertion line sits before the target and false when after/into.</summary>
    public bool DropIndicatorBefore => _dragTargetBefore;

    /// <summary>View-coordinate left edge of the resolved drop region.</summary>
    public double DropIndentX => _dropIndentX;

    /// <summary>View-coordinate width of the resolved drop region.</summary>
    public double DropPlaceholderWidth => _dropWidth;

    public bool IsDropPlaceholderVisible => _dragTargetRow?.IsDropPlaceholderVisible == true;

    public bool IsDropGuideVisible => _dragTargetRow?.IsDropGuideVisible == true;

    public Border? DropPlaceholder => _dragTargetRow?.DropPlaceholder;

    public Border? DropGuide => _dragTargetRow?.DropGuide;

    /// <summary>The row showing the tempoary post-drop highlight, or null.</summary>
    public BlockRow? DropHighlightRow => _dropHighlightRow;

    public Canvas DragGhostOverlay => PART_DragGhostOverlay;

    public Border DragGhost => PART_DragGhost;

    public TextBlock DragGhostText => PART_DragGhostText;

    public RichTextLine DragGhostLine => PART_DragGhostLine;

    public bool IsDragGhostVisible => PART_DragGhostOverlay.IsVisible;

    public bool IsDropHighlightVisible => _dropHighlightRow is { DropHighlight.IsVisible: true };

    public BlockActionsMenuView ActionsMenuView => PART_ActionsMenu;

    public Canvas ActionsMenuOverlay => PART_ActionsMenuOverlay;

    public MobileToolbarView MobileToolbarView => PART_MobileToolbar;

    public MobileSheetView MobileSheetView => PART_MobileSheet;

    public Panel MobileSheetOverlay => PART_MobileSheetOverlay;

    public MobileColorSheetView MobileColorSheetView => PART_MobileColorSheet;

    public MobileLinkSheetView MobileLinkEditorView => PART_MobileLinkSheet;

    public Panel MobilePopoverOverlay => PART_MobilePopoverOverlay;

    /// <summary>True while the persistent touch toolbar is shown and docked in its grid row.</summary>
    public bool IsMobileToolbarVisible => _mobileToolbarVisible && PART_MobileToolbar.IsVisible;

    /// <summary>True while touch editing has activated the mobile toolbar session.</summary>
    public bool IsMobileToolbarActive => _touchEditing && Editor is { IsEditable: true };

    /// <summary>True while a full-screen mobile sheet is open.</summary>
    public bool IsMobileSheetOpen => _mobileSheetOpen && PART_MobileSheetOverlay.IsVisible;

    /// <summary>The currently hosted full-screen mobile sheet, or None when closed.</summary>
    public MobileSheetKind ActiveMobileSheet =>
        _mobileSheetOpen ? _mobileSheetKind : MobileSheetKind.None;

    /// <summary>True while the compact mobile color picker is open.</summary>
    public bool IsMobileColorPickerOpen =>
        _mobileColorOpen && PART_MobilePopoverOverlay.IsVisible && PART_MobileColorSheet.IsVisible;

    /// <summary>True while the compact mobile link editor is open.</summary>
    public bool IsMobileLinkEditorOpen =>
        Editor?.MobileToolbar.IsLinkEditorOpen == true && PART_MobileLinkSheet.IsVisible;

    /// <summary>True while the active row is showing its leading controls lane.</summary>
    public bool IsGutterVisible =>
        _gutterVisible && _activeRow is { HasLane: true } row && row.Lane.IsVisible;

    /// <summary>True while a gutter block drag has crossed its movement threshold.</summary>
    public bool IsBlockDragActive => _dragActive && _dragPointer is not null;

    /// <summary>Semantic cursor state currently applied to the editor surface.</summary>
    public EditorCursorKind SurfaceCursorKind => PART_Surface.CurrentCursorKind;

    /// <summary>The block currently owning the gutter handles, or null when hidden.</summary>
    public BlockViewModel? GutterBlock => _hoveredBlock;

    public BlockViewModel? HoveredBlock => _hoveredBlock;

    public BlockViewModel? CurrentHoveredBlock => _hoveredBlock;

    public bool GutterVisible => IsGutterVisible;

    /// <summary>True while the block actions menu overlay is hosted and visible.</summary>
    public bool IsBlockActionsMenuOpen => _actionsMenuOpen;

    /// <summary>True while the block insert menu overlay is hosted and visible logically.</summary>
    public bool IsBlockInsertMenuOpen => _menuOpen;

    private void OnFileDragEnter(object? sender, DragEventArgs e)
    {
        OnFileDragOver(sender, e);
    }

    private void OnFileDragOver(object? sender, DragEventArgs e)
    {
        var editor = Editor;
        var files = GetDraggedStorageFiles(e);
        if (editor is null || !editor.IsEditable || files.Count == 0)
        {
            e.DragEffects = DragDropEffects.None;
            ClearFileDragState();
            return;
        }

        var dragPoint = e.GetPosition(this);
        if (!IsFileDropTargetAllowed(editor, dragPoint))
        {
            e.DragEffects = DragDropEffects.None;
            ClearFileDragState();
            return;
        }

        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
        UpdateFileDragVisuals(files.Count, dragPoint);
    }

    private void OnFileDragLeave(object? sender, DragEventArgs e)
    {
        var point = e.GetPosition(this);
        if (new Rect(Bounds.Size).Contains(point))
        {
            return;
        }

        ClearFileDragState();
    }

    private void OnFileDrop(object? sender, DragEventArgs e)
    {
        var editor = Editor;
        var storageFiles = GetDraggedStorageFiles(e);
        if (editor is null || !editor.IsEditable || storageFiles.Count == 0)
        {
            e.DragEffects = DragDropEffects.None;
            ClearFileDragState();
            return;
        }

        var point = e.GetPosition(this);
        if (!IsFileDropTargetAllowed(editor, point))
        {
            e.DragEffects = DragDropEffects.None;
            ClearFileDragState();
            return;
        }

        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
        ClearFileDragState();
        _ = ImportDroppedStorageFilesAsync(storageFiles, point);
    }

    private static IReadOnlyList<IStorageFile> GetDraggedStorageFiles(DragEventArgs e)
    {
        try
        {
            var items = e.DataTransfer?.TryGetFiles();
            if (items is null || items.Length == 0)
            {
                return Array.Empty<IStorageFile>();
            }

            return items.OfType<IStorageFile>().ToList();
        }
        catch
        {
            return Array.Empty<IStorageFile>();
        }
    }

    private async Task ImportDroppedStorageFilesAsync(
        IReadOnlyList<IStorageFile> storageFiles,
        Point pointInView)
    {
        IReadOnlyList<FileImportSource> sources;
        try
        {
            sources = await FileImportSource.FromStorageItemsAsync(storageFiles.Cast<IStorageItem>());
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch
        {
            ShowFileDropNotice("Couldn't upload dropped file.");
            return;
        }

        if (sources.Count == 0)
        {
            ShowFileDropNotice("No supported files were dropped.");
            return;
        }

        try
        {
            await HandleFileDropAsync(sources, pointInView);
        }
        catch
        {
            ShowFileDropNotice("Couldn't upload dropped file.");
        }
    }

    internal void UpdateFileDragVisuals(int fileCount, Point pointInView)
    {
        var editor = Editor;
        if (editor is null || !editor.IsEditable || fileCount <= 0)
        {
            ClearFileDragState();
            return;
        }

        ClearFileDragHighlight();
        PART_FileDropOverlay.IsVisible = false;
        _fileDragActive = true;
        _fileDragBlock = null;

        BlockViewModel? hit = null;
        if (TryTranslatePointToSurface(pointInView, out var pointInSurface))
        {
            hit = PART_Surface.HitTestBlock(pointInSurface);
        }

        if (hit is not null && !IsFileHitEditable(editor, hit))
        {
            ClearFileDragState();
            return;
        }

        if (hit is FileAttachmentBlockViewModel attachment)
        {
            _fileDragBlock = attachment;
            var view = PART_Surface.FindBlockView(attachment);
            if (view is ImageBlockView imageView)
            {
                imageView.SetFileDragOver(true);
                _fileDragHighlightView = imageView;
            }
            else if (view is FileBlockView fileView)
            {
                fileView.SetFileDragOver(true);
                _fileDragHighlightView = fileView;
            }

            return;
        }

        PART_FileDropOverlayText.Text = "Drop files to upload";
        PART_FileDropOverlay.IsVisible = true;
    }

    private bool IsFileDropTargetAllowed(EditorViewModel editor, Point pointInView)
    {
        if (!editor.IsEditable)
        {
            return false;
        }

        BlockViewModel? hit = null;
        if (TryTranslatePointToSurface(pointInView, out var pointInSurface))
        {
            hit = PART_Surface.HitTestBlock(pointInSurface);
        }

        if (hit is not null)
        {
            return IsFileHitEditable(editor, hit);
        }

        if (!editor.IsPageContentEditable)
        {
            return false;
        }

        var children = editor.State.Document.Root.Children;
        if (children.Count == 0)
        {
            return true;
        }

        var lastPath = new NodePath(children.Count - 1);
        return editor.IsContentEditable(lastPath) && editor.IsParentContentEditable(lastPath);
    }

    private static bool IsFileHitEditable(EditorViewModel editor, BlockViewModel hit)
    {
        if (!hit.IsContentEditable)
        {
            return false;
        }

        if (hit is FileAttachmentBlockViewModel)
        {
            return true;
        }

        return editor.IsParentContentEditable(hit.Path);
    }

    internal async Task<FileImportResult> HandleFileDropAsync(
        IReadOnlyList<FileImportSource> files,
        Point pointInView)
    {
        ArgumentNullException.ThrowIfNull(files);
        var editor = Editor;
        if (editor is null || files.Count == 0)
        {
            return FileImportResult.Empty;
        }

        if (!editor.IsEditable)
        {
            return new FileImportResult(
                files.Select(file => new FileImportItemResult(file.FileName, false, false, null, null, "The editor is read-only.")).ToList());
        }

        var store = FileAttachmentStoreOverride ?? FileAttachmentRuntime.Store;
        var service = new FileImportService(store);
        BlockViewModel? hit = null;
        var pointInSurface = default(Point);
        var hasSurfacePoint = TryTranslatePointToSurface(pointInView, out pointInSurface);
        if (hasSurfacePoint)
        {
            hit = PART_Surface.HitTestBlock(pointInSurface);
        }

        FileImportResult result;
        if (hit is not null && !IsFileHitEditable(editor, hit))
        {
            return new FileImportResult(
                files.Select(file => new FileImportItemResult(
                    file.FileName,
                    false,
                    false,
                    null,
                    null,
                    "The block is not editable.")).ToList());
        }

        if (hit is FileAttachmentBlockViewModel attachment)
        {
            result = await service.ImportIntoBlockAsync(editor, attachment.Path, files);
        }
        else
        {
            NodePath? anchor = null;
            var before = false;
            if (hit is not null)
            {
                anchor = hit.Path;
                if (hasSurfacePoint &&
                    PART_Surface.TryGetBlockBounds(hit, out var blockBounds) &&
                    !IsEmptyPlainParagraph(editor, hit.Path))
                {
                    before = pointInSurface.Y < blockBounds.Center.Y;
                }
            }
            else if (editor.State.Document.Root.Children.Count > 0)
            {
                anchor = new NodePath(editor.State.Document.Root.Children.Count - 1);
            }

            result = await service.ImportAtAsync(editor, anchor, before, files);
            if (result.HasFailures)
            {
                ShowFileDropNotice("Couldn't upload dropped file.");
            }
        }

        if (result.SucceededCount > 0)
        {
            FocusEditor();
        }

        return result;
    }

    private static bool IsEmptyPlainParagraph(EditorViewModel editor, NodePath path)
    {
        if (!editor.State.Document.TryGetNode(path, out var node) || node is null)
        {
            return false;
        }

        return string.Equals(node.Type, BlockTypes.Paragraph, StringComparison.Ordinal) &&
            node.Delta is { Length: 0 } &&
            node.Children.Count == 0 &&
            node.Attributes.IsEmpty;
    }

    internal void ClearFileDragState()
    {
        ClearFileDragHighlight();
        _fileDragActive = false;
        _fileDragBlock = null;
        if (PART_FileDropOverlay is not null)
        {
            PART_FileDropOverlay.IsVisible = false;
        }
    }

    private void ClearFileDragHighlight()
    {
        var view = _fileDragHighlightView;
        _fileDragHighlightView = null;
        if (view is ImageBlockView imageView)
        {
            imageView.SetFileDragOver(false);
        }
        else if (view is FileBlockView fileView)
        {
            fileView.SetFileDragOver(false);
        }
    }

    private void ShowFileDropNotice(string message)
    {
        if (PART_FileDropOverlay is null)
        {
            return;
        }

        var version = ++_fileDropNoticeVersion;
        PART_FileDropOverlayText.Text = message;
        PART_FileDropOverlay.IsVisible = true;
        DispatcherTimer.RunOnce(
            () =>
            {
                if (_fileDropNoticeVersion == version && !_fileDragActive && PART_FileDropOverlay is not null)
                {
                    PART_FileDropOverlay.IsVisible = false;
                    PART_FileDropOverlayText.Text = "Drop files to upload";
                }
            },
            TimeSpan.FromSeconds(3));
    }

    public void FocusEditor()
    {
        Surface.Focus();
    }

    /// <summary>
    /// Handles a platform Back request (Android's system back button or gesture) by
    /// dismissing the topmost editor overlay or ending the touch editing session before the
    /// host is allowed to exit. Mirrors <see cref="OnRootKeyDown"/> Escape handling as closely
    /// as possible: drags cancel, mobile sheets and popovers close, the insert/slash menu
    /// dismisses without touching the slash query text, and finally the mobile toolbar and
    /// keyboard are hidden. Returns true when the request was consumed; false lets the host
    /// perform its default back navigation. Never mutates the document or selection.
    /// </summary>
    public bool HandleBackRequest()
    {
        if (_dragPointer is not null)
        {
            CancelDrag(releaseCapture: true, hideGutter: true);
            if (Editor is not null)
            {
                FocusEditor();
            }

            return true;
        }

        bool hasOverlayOrMobileSession =
            _mobileSheetOpen ||
            _mobileColorOpen ||
            Editor?.MobileToolbar.IsLinkEditorOpen == true ||
            _actionsMenuOpen ||
            _menuOpen ||
            IsMobileToolbarVisible ||
            _mobileToolbarVisible ||
            _touchEditing;
        if (!hasOverlayOrMobileSession)
        {
            return false;
        }

        if (_mobileSheetOpen)
        {
            HideMobileSheetCore(focusEditor: true);
            PART_Surface.BringCaretIntoView();
            return true;
        }

        if (_mobileColorOpen)
        {
            HideMobileColorPickerCore(focusEditor: true);
            return true;
        }

        if (Editor?.MobileToolbar.IsLinkEditorOpen == true)
        {
            Editor.MobileToolbar.CancelLinkEditorCommand.Execute(null);
            return true;
        }

        if (_actionsMenuOpen)
        {
            HideActionsMenuCore();
            if (Editor is not null)
            {
                FocusEditor();
            }

            RefreshGutterFromLastPointer();
            return true;
        }

        if (_menuOpen)
        {
            DismissActiveBlockInsertMenu();
            return true;
        }

        HideKeyboardCore();
        return true;
    }

    /// <summary>
    /// Shows a block insert menu anchored at <paramref name="anchorRectInView"/> in view
    /// coordinates using the shared overlay placement rules (below with a small gap, flipping
    /// above near the bottom edge and clamping inside the viewport). Choosing a row hides the
    /// menu, invokes <paramref name="onChosen"/> and refocuses the editor unless
    /// <paramref name="onRefocus"/> overrides it. An outside click, the footer Close button or
    /// Escape hides the menu and invokes <paramref name="onDismiss"/> without calling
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

        if (_actionsMenuOpen)
        {
            HideActionsMenuCore();
        }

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
        _insertMenuAnchorControl = null;
        _insertMenuGutterBlock = null;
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
            CancelDrag(releaseCapture: true, hideGutter: false);
            ClearFileDragState();
            HideActionsMenuCore();
            HideGutterCore();
            HideBlockInsertMenuCore();
            if (wasSlashMenu)
            {
                oldEditor?.Slash.Dismiss();
            }

            ResetMobileState();
            PART_Surface.Editor = editor;
            PART_Toolbar.Toolbar = editor?.Toolbar;
            PART_MobileToolbar.Toolbar = editor?.MobileToolbar;
            PART_MobileColorSheet.Toolbar = editor?.Toolbar;
            PART_MobileLinkSheet.Toolbar = editor?.MobileToolbar;
            UpdateSubscriptions();
            if (oldEditor is not null && oldEditor.MobileToolbar.IsLinkEditorOpen)
            {
                oldEditor.MobileToolbar.CancelLinkEditorCommand.Execute(null);
            }

            SyncSlashMenuState();
            UpdateMobileToolbarVisibility();
            RequestToolbarPositionUpdate();
            RequestBlockInsertMenuPositionUpdate();
            RequestActionsMenuPositionUpdate();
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
        PlatformBackDispatcher.Register(_backHandler);
        EditorCursors.UseCustomCursorsChanged += OnCursorModeChanged;
        PART_Surface.LayoutUpdated += OnSurfaceLayoutUpdated;
        PART_Surface.SizeChanged += OnSurfaceSizeChanged;
        PART_Toolbar.SizeChanged += OnToolbarSizeChanged;
        PART_Toolbar.LayoutUpdated += OnToolbarLayoutUpdated;
        PART_InsertMenu.SizeChanged += OnInsertMenuSizeChanged;
        PART_InsertMenu.LayoutUpdated += OnInsertMenuLayoutUpdated;
        SizeChanged += OnViewSizeChanged;
        UpdateSubscriptions();
        SyncSlashMenuState();
        UpdateMobileToolbarVisibility();
        RequestToolbarPositionUpdate();
        RequestBlockInsertMenuPositionUpdate();
        RequestActionsMenuPositionUpdate();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        PlatformBackDispatcher.Unregister(_backHandler);
        EditorCursors.UseCustomCursorsChanged -= OnCursorModeChanged;
        PART_Surface.LayoutUpdated -= OnSurfaceLayoutUpdated;
        PART_Surface.SizeChanged -= OnSurfaceSizeChanged;
        PART_Toolbar.SizeChanged -= OnToolbarSizeChanged;
        PART_Toolbar.LayoutUpdated -= OnToolbarLayoutUpdated;
        PART_InsertMenu.SizeChanged -= OnInsertMenuSizeChanged;
        PART_InsertMenu.LayoutUpdated -= OnInsertMenuLayoutUpdated;
        SizeChanged -= OnViewSizeChanged;
        CancelDrag(releaseCapture: true, hideGutter: false);
        HideDropHighlight();
        ClearFileDragState();
        HideActionsMenuCore();
        HideGutterCore();
        HideBlockInsertMenuCore();
        ResetMobileState();
        UpdateSubscriptions();
        if (Editor is not null && Editor.MobileToolbar.IsLinkEditorOpen)
        {
            Editor.MobileToolbar.CancelLinkEditorCommand.Execute(null);
        }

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

        var desiredMobileToolbar = _isAttached ? Editor?.MobileToolbar : null;
        if (!ReferenceEquals(_subscribedMobileToolbar, desiredMobileToolbar))
        {
            if (_subscribedMobileToolbar is not null)
            {
                _subscribedMobileToolbar.PropertyChanged -= OnMobileToolbarPropertyChanged;
            }

            _subscribedMobileToolbar = desiredMobileToolbar;
            if (_subscribedMobileToolbar is not null)
            {
                _subscribedMobileToolbar.PropertyChanged += OnMobileToolbarPropertyChanged;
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
        HandleEditorStateChangedForGutterAndActions();
        RequestActionsMenuPositionUpdate();
        HandleMobileEditorStateChanged();
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EditorViewModel.IsEditable))
        {
            return;
        }

        if (Editor is { IsEditable: false })
        {
            if (_menuOpen)
            {
                HideBlockInsertMenuCore();
            }

            if (_actionsMenuOpen)
            {
                HideActionsMenuCore();
            }

            CancelDrag(releaseCapture: true, hideGutter: false);
            HideGutterCore();
            CloseMobileOverlaysForHostReadOnly();
        }

        UpdateMobileToolbarVisibility();
    }

    private void OnToolbarPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
    }

    private void OnMobileToolbarPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MobileToolbarViewModel.IsLinkEditorOpen))
        {
            if (Editor?.MobileToolbar.IsLinkEditorOpen == true)
            {
                ShowMobileLinkOverlayCore();
            }
            else
            {
                HideMobileLinkOverlayCore(focusEditor: true);
            }

            UpdateMobileToolbarVisibility();
        }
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
            else
            {
                if (_menuFromSlash)
                {
                    HideBlockInsertMenuCore();
                    RefreshGutterFromLastPointer();
                }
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
        RequestActionsMenuPositionUpdate();
    }

    private void OnSurfaceSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        RequestToolbarPositionUpdate();
        RequestBlockInsertMenuPositionUpdate();
        ValidateActiveRow();
        RequestActionsMenuPositionUpdate();
    }

    private void OnViewSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        RequestBlockInsertMenuPositionUpdate();
        ValidateActiveRow();
        RequestActionsMenuPositionUpdate();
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
        ValidateActiveRow();
        RequestActionsMenuPositionUpdate();
        if (_dragActive && _hasPointerPoint && _dragPointer is not null)
        {
            UpdateDragTarget(_lastPointerPoint);
            UpdateDragGhost(_lastPointerPoint);
        }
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
        RefreshGutterFromLastPointer();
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
        RefreshGutterFromLastPointer();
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

        if (_actionsMenuOpen)
        {
            HideActionsMenuCore();
        }

        HideGutterCore();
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
        if (_insertMenuGutterBlock is not null)
        {
            var row = PART_Surface.FindBlockRow(_insertMenuGutterBlock);
            if (row is not null)
            {
                row.Classes.Remove("row-pinned");
                row.SetRowSelected(false);
            }
        }

        _insertMenuAnchorControl = null;
        _insertMenuGutterBlock = null;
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
            if (_insertMenuAnchorControl is { } anchorControl &&
                TryGetControlRectInView(anchorControl, out anchor))
            {
                return true;
            }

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

    private void OnRowPlusClicked(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not BlockRow row)
        {
            return;
        }

        e.Handled = true;
        var modifiers = _rowPlusPressedModifiers;
        _rowPlusPressedModifiers = KeyModifiers.None;
        HandleRowPlusClick(row, modifiers);
        if (Editor is not null)
        {
            FocusEditor();
        }
    }

    private void OnRowContentEditableClicked(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not BlockRow row)
        {
            return;
        }

        e.Handled = true;
        HandleRowContentEditableClick(row);
    }

    private void HandleRowPlusClick(BlockRow row, KeyModifiers modifiers)
    {
        var editor = Editor;
        var block = row.Block;
        if (editor is null ||
            block is null ||
            !editor.IsEditable ||
            !block.IsContentEditable ||
            !editor.IsParentContentEditable(block.Path) ||
            editor.Slash.IsOpen)
        {
            return;
        }

        if ((modifiers & KeyModifiers.Alt) != 0)
        {
            InsertParagraphAbove(editor, block);
            return;
        }

        OpenGutterInsertMenu(editor, row, block);
    }

    private void HandleRowContentEditableClick(BlockRow row)
    {
        var editor = Editor;
        var block = row.Block;
        if (editor is null || block is null || !IsBlockStillPresent(block, editor))
        {
            return;
        }

        OpenActionsMenu(block, anchorControl: row.ContentEditableButton);
    }

    private void InsertParagraphAbove(EditorViewModel editor, BlockViewModel block)
    {
        if (!IsBlockStillPresent(block, editor) ||
            !editor.InsertBlockBefore(block.Path, BlockTypes.Paragraph))
        {
            return;
        }

        HideGutterCore();
        FocusEditor();
        PART_Surface.BringCaretIntoView();
    }

    private void OpenGutterInsertMenu(EditorViewModel editor, BlockRow row, BlockViewModel block)
    {
        if (_actionsMenuOpen)
        {
            HideActionsMenuCore();
        }

        if (!TryGetControlRectInView(row.PlusButton, out var anchorRect))
        {
            return;
        }

        var targetPath = block.Path;
        var menu = new BlockInsertMenuViewModel(BlockMenuCatalog.CreateDefault());
        var shown = ShowBlockInsertMenu(
            menu,
            anchorRect,
            item => editor.InsertBlockKind(item.Kind, afterPath: targetPath),
            onDismiss: static () => { },
            onRefocus: FocusEditor);
        if (!shown)
        {
            return;
        }

        _insertMenuAnchorControl = row.PlusButton;
        _insertMenuGutterBlock = block;
        ShowGutterFor(row, pinned: true, hovered: false);
        RequestBlockInsertMenuPositionUpdate();
    }

    private void TryBeginBlockDragFromHandle(PointerPressedEventArgs e, BlockRow row)
    {
        HideDropHighlight();
        if (_dragPointer is not null)
        {
            return;
        }

        var editor = Editor;
        var block = row.Block;
        if (editor is null || block is null || !editor.IsEditable || editor.Slash.IsOpen)
        {
            return;
        }

        var current = e.GetCurrentPoint(this);
        if (!current.Properties.IsLeftButtonPressed ||
            !e.Pointer.IsPrimary ||
            e.Pointer.Type == PointerType.Touch)
        {
            return;
        }

        e.Handled = true;
        ClearRowSelectionHighlight();
        PART_Surface.Focus();
        _dragPointer = e.Pointer;
        _dragSource = block;
        _dragPressPoint = current.Position;
        _dragActive = false;
        _dragTarget = null;
        _dragTargetBefore = false;
        _dragIsTouch = false;
        e.Pointer.Capture(this);
    }

    private static bool TryGetBlockRowButton(Visual? source, out BlockRow row, out Button button)
    {
        row = null!;
        button = null!;
        if (source is null)
        {
            return false;
        }

        Button? candidate = null;
        for (Visual? current = source; current is not null; current = current.GetVisualParent())
        {
            if (candidate is null && current is Button foundButton)
            {
                candidate = foundButton;
            }

            if (current is BlockRow foundRow)
            {
                if (candidate is not null &&
                    (ReferenceEquals(candidate, foundRow.PlusButton) ||
                     ReferenceEquals(candidate, foundRow.ContentEditableButton) ||
                     ReferenceEquals(candidate, foundRow.DragHandle)))
                {
                    row = foundRow;
                    button = candidate;
                    return true;
                }

                return false;
            }
        }

        return false;
    }

    private bool TryGetControlRectInView(Control control, out Rect rectInView)
    {
        rectInView = default;
        if (!control.IsEffectivelyVisible ||
            control.Bounds.Width <= 0d ||
            control.Bounds.Height <= 0d)
        {
            return false;
        }

        return TryTranslateRect(new Rect(control.Bounds.Size), control, out rectInView);
    }

    private void OnSurfaceTouchBlockDragRequested(object? sender, TouchBlockDragRequestedEventArgs e)
    {
        HideDropHighlight();
        if (_dragPointer is not null)
        {
            return;
        }

        var editor = Editor;
        if (editor is null ||
            !editor.IsEditable ||
            IsBlockDragDisabled(e.Block) ||
            editor.Slash.IsOpen ||
            _menuOpen ||
            _actionsMenuOpen ||
            !IsBlockStillPresent(e.Block, editor) ||
            !EditorSurface.IsHandleEligible(e.Block))
        {
            return;
        }

        var pressInView = PART_Surface.TranslatePoint(e.PressPointInSurface, this);
        var currentInView = PART_Surface.TranslatePoint(e.CurrentPointInSurface, this);
        if (pressInView is null || currentInView is null)
        {
            return;
        }

        e.Handled = true;
        HideGutterCore();
        PART_Surface.Focus();
        _lastPointerPoint = currentInView.Value;
        _lastPointerType = PointerType.Touch;
        _hasPointerPoint = true;
        _dragPointer = e.Pointer;
        _dragSource = e.Block;
        _dragPressPoint = pressInView.Value;
        _dragActive = true;
        _dragTarget = null;
        _dragTargetBefore = false;
        _dragIsTouch = true;
        _acquiringDragCapture = true;
        try
        {
            e.Pointer.Capture(this);
        }
        finally
        {
            _acquiringDragCapture = false;
        }

        BeginDragVisuals();
        if (_dragPointer is null)
        {
            return;
        }

        ApplyDragCursorState();
        PerformDragAutoScroll(currentInView.Value);
        UpdateDragTarget(currentInView.Value);
        UpdateDragGhost(currentInView.Value);
    }

    private void OnSurfacePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        HideDropHighlight();
        var editor = Editor;
        if (editor is null)
        {
            return;
        }

        if (e.Pointer.Type == PointerType.Touch)
        {
            if (editor.IsEditable)
            {
                _touchEditing = true;
                UpdateMobileToolbarVisibility();
            }

            return;
        }

        if (_touchEditing)
        {
            _touchEditing = false;
            UpdateMobileToolbarVisibility();
        }

        var current = e.GetCurrentPoint(PART_Surface);
        if (current.Properties.PointerUpdateKind != PointerUpdateKind.RightButtonPressed &&
            !current.Properties.IsRightButtonPressed)
        {
            return;
        }

        var hitSource = e.Source as Visual ?? PART_Surface.InputHitTest(current.Position) as Visual;
        if (hitSource is not null &&
            hitSource.GetSelfAndVisualAncestors().Any(visual => visual is TableCellView))
        {
            return;
        }

        var block = PART_Surface.HitTestBlock(current.Position);
        if (block is null)
        {
            return;
        }

        e.Handled = true;
        PART_Surface.Focus();
        OpenActionsMenu(block, new Rect(e.GetPosition(this), new Size(1d, 1d)));
    }

    private void OnRootPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var pointInView = e.GetPosition(this);
        _lastPointerPoint = pointInView;
        _lastPointerType = e.Pointer.Type;
        _hasPointerPoint = true;

        if (e.Source is Visual source && TryGetBlockRowButton(source, out var row, out var button))
        {
            if (e.Pointer.Type != PointerType.Touch)
            {
                PART_Surface.NotifyNonTouchInput();
                PART_Surface.Focus();
            }

            if (ReferenceEquals(button, row.DragHandle))
            {
                TryBeginBlockDragFromHandle(e, row);
                return;
            }

            if (ReferenceEquals(button, row.PlusButton))
            {
                var current = e.GetCurrentPoint(row.PlusButton);
                _rowPlusPressedModifiers = current.Properties.IsLeftButtonPressed && e.Pointer.IsPrimary
                    ? e.KeyModifiers
                    : KeyModifiers.None;
            }
            else if (ReferenceEquals(button, row.ContentEditableButton))
            {
                _rowPlusPressedModifiers = KeyModifiers.None;
            }
        }

        if (e.Pointer.Type != PointerType.Touch)
        {
            PART_Surface.NotifyNonTouchInput();
            return;
        }

        if (_dragPointer is not null)
        {
            return;
        }
    }

    private void OnRootPointerMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch)
        {
            PART_Surface.NotifyNonTouchInput();
        }

        var pointInView = e.GetPosition(this);
        _lastPointerPoint = pointInView;
        _lastPointerType = e.Pointer.Type;
        _hasPointerPoint = true;

        if (!IsPointerOverSurface(e.Source))
        {
            PART_Surface.ClearHoverCursor();
        }

        if (_dragPointer is not null && ReferenceEquals(e.Pointer, _dragPointer))
        {
            if (_dragIsTouch)
            {
                e.PreventGestureRecognition();
            }

            HandleDragPointerMoved(e, pointInView);
            return;
        }

        if (_dragPointer is not null)
        {
            return;
        }

        UpdateGutterHover(pointInView, e.Pointer.Type, allowPinnedMenus: true);
    }

    private void OnRootPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragPointer is not null && ReferenceEquals(e.Pointer, _dragPointer))
        {
            if (_dragIsTouch)
            {
                e.PreventGestureRecognition();
            }

            HandleDragPointerReleased(e);
        }
    }

    private void OnRootKeyDown(object? sender, KeyEventArgs e)
    {
        if (IsActionsMenuShortcut(e.Key, e.KeyModifiers))
        {
            TryOpenActionsMenuFromShortcut(e);
            return;
        }

        PART_Surface.NotifyNonTouchInput();
        if (e.Key != Key.Escape)
        {
            return;
        }

        if (_dragPointer is not null)
        {
            e.Handled = true;
            CancelDrag(releaseCapture: true, hideGutter: true);
            if (Editor is not null)
            {
                FocusEditor();
            }

            return;
        }

        if (_mobileSheetOpen)
        {
            e.Handled = true;
            HideMobileSheetCore(focusEditor: true);
            return;
        }

        if (_mobileColorOpen)
        {
            e.Handled = true;
            HideMobileColorPickerCore(focusEditor: true);
            return;
        }

        if (Editor?.MobileToolbar.IsLinkEditorOpen == true)
        {
            e.Handled = true;
            Editor.MobileToolbar.CancelLinkEditorCommand.Execute(null);
            return;
        }

        if (_actionsMenuOpen)
        {
            e.Handled = true;
            HideActionsMenuCore();
            if (Editor is not null)
            {
                FocusEditor();
            }

            RefreshGutterFromLastPointer();
            return;
        }

        if (_menuOpen)
        {
            e.Handled = true;
            DismissActiveBlockInsertMenu();
        }
    }

    private static bool IsActionsMenuShortcut(Key key, KeyModifiers modifiers)
    {
        return IsActionsMenuShortcut(key, modifiers, OperatingSystem.IsMacOS());
    }

    internal static bool IsActionsMenuShortcut(Key key, KeyModifiers modifiers, bool isMacOS)
    {
        // Key.OemQuestion is an alias of Key.Oem2 (same numeric value) on standard
        // keyboards, so Oem2 covers both names; Oem5 is accepted for layouts that report
        // the slash key there.
        if (key is not (Key.Oem2 or Key.Oem5))
        {
            return false;
        }

        var primary = isMacOS ? KeyModifiers.Meta : KeyModifiers.Control;
        return (modifiers & primary) != 0;
    }

    private void TryOpenActionsMenuFromShortcut(KeyEventArgs e)
    {
        var editor = Editor;
        if (editor is null ||
            !editor.IsEditable ||
            editor.Slash.IsOpen ||
            _actionsMenuOpen)
        {
            return;
        }

        var block = ResolveShortcutActionsBlock(editor);
        if (block is null)
        {
            return;
        }

        e.Handled = true;
        OpenActionsMenu(block);
    }

    private BlockViewModel? ResolveShortcutActionsBlock(EditorViewModel editor)
    {
        if (_gutterVisible &&
            _hoveredBlock is not null &&
            IsBlockStillPresent(_hoveredBlock, editor) &&
            EditorSurface.IsHandleEligible(_hoveredBlock))
        {
            return _hoveredBlock;
        }

        var selection = editor.Selection;
        if (selection is null)
        {
            return null;
        }

        if (!editor.TryFindBlock(selection.Start.Path, out var block) || block is null)
        {
            return null;
        }

        return EditorSurface.IsHandleEligible(block) ? block : null;
    }

    private void OnViewPointerExited(object? sender, PointerEventArgs e)
    {
        PART_Surface.ClearHoverCursor();
        if (_dragPointer is not null ||
            _actionsMenuOpen ||
            (_menuOpen && _insertMenuGutterBlock is not null))
        {
            return;
        }

        // PointerOver invalidation raises PointerExited on the view when the element
        // under the pointer disappears, notably when dismiss menus are hidden while
        // the pointer rests in the gutter beside the menu anchor. The pointer has
        // not left the view in that case, so preserve the gutter state that was
        // just resolved from the same pointer position.
        if (new Rect(Bounds.Size).Contains(e.GetPosition(this)))
        {
            return;
        }

        HideGutterCore();
    }

    private bool IsPointerOverSurface(object? source)
    {
        if (source is not Visual visual)
        {
            return false;
        }

        for (Visual? current = visual; current is not null; current = current.GetVisualParent())
        {
            if (ReferenceEquals(current, PART_Surface))
            {
                return true;
            }
        }

        return false;
    }

    private void OnMobileInsertRequested(object? sender, EventArgs e)
    {
        ShowMobileInsertBlockSheet();
    }

    private void OnMobileTurnIntoRequested(object? sender, EventArgs e)
    {
        ShowMobileTurnIntoSheet();
    }

    private void OnMobileColorRequested(object? sender, EventArgs e)
    {
        ShowMobileColorPicker();
    }

    private void OnMobileMoreRequested(object? sender, EventArgs e)
    {
        ShowMobileActionsSheet();
    }

    private void OnMobileHideKeyboardRequested(object? sender, EventArgs e)
    {
        HideKeyboardCore();
    }

    private void OnMobileSheetItemChosen(object? sender, MobileSheetItem item)
    {
        var editor = Editor;
        if (editor is null || !_mobileSheetOpen)
        {
            return;
        }

        switch (_mobileSheetKind)
        {
            case MobileSheetKind.InsertBlock:
                if (item.BlockItem is not null)
                {
                    editor.MobileToolbar.InsertBlockItem(item.BlockItem);
                }

                CloseMobileSheetAndFocus();
                break;

            case MobileSheetKind.TurnInto:
                if (item.BlockItem is not null)
                {
                    editor.MobileToolbar.ConvertBlock(item.BlockItem);
                }

                CloseMobileSheetAndFocus();
                break;

            case MobileSheetKind.Actions:
                HandleMobileActionChosen(editor, item);
                break;
        }
    }

    private void OnMobileSheetDismissRequested(object? sender, EventArgs e)
    {
        if (_mobileSheetOpen)
        {
            HideMobileSheetCore(focusEditor: true);
        }
    }

    private void OnMobileColorDismissRequested(object? sender, EventArgs e)
    {
        HideMobileColorPickerCore(focusEditor: true);
    }

    private void OnMobilePopoverDismissPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Editor?.MobileToolbar.IsLinkEditorOpen == true)
        {
            e.Handled = true;
            Editor.MobileToolbar.CancelLinkEditorCommand.Execute(null);
            return;
        }

        if (_mobileColorOpen)
        {
            e.Handled = true;
            HideMobileColorPickerCore(focusEditor: true);
        }
    }

    private void OnSurfaceFocusChanged(object? sender, FocusChangedEventArgs e)
    {
        UpdateMobileToolbarVisibility();
    }

    /// <summary>
    /// Opens the full-screen Insert block sheet populated from the shared catalog and
    /// projection in <see cref="MobileToolbarViewModel.GetInsertSheetItems"/>.
    /// </summary>
    public void ShowMobileInsertBlockSheet()
    {
        if (Editor is not { IsEditable: true } editor)
        {
            return;
        }

        DismissMobilePopoversForOverlay();
        PART_MobileSheet.Open(
            "Insert block",
            editor.MobileToolbar.GetInsertSheetItems(),
            showCancelButton: true);
        ShowMobileSheetCore(MobileSheetKind.InsertBlock);
    }

    /// <summary>
    /// Opens the full-screen Turn into sheet populated from the shared conversion catalog,
    /// marking the current block type with a check icon.
    /// </summary>
    public void ShowMobileTurnIntoSheet()
    {
        if (Editor is not { IsEditable: true } editor)
        {
            return;
        }

        DismissMobilePopoversForOverlay();
        PART_MobileSheet.Open(
            "Turn into",
            editor.MobileToolbar.GetTurnIntoSheetItems(),
            showCancelButton: true);
        ShowMobileSheetCore(MobileSheetKind.TurnInto);
    }

    /// <summary>
    /// Opens the full-screen Actions sheet with the supported block actions and block count
    /// footer. Exposed for hosts and tests that drive the drawer directly.
    /// </summary>
    public void ShowMobileActionsSheet()
    {
        if (Editor is not { IsEditable: true } editor)
        {
            return;
        }

        DismissMobilePopoversForOverlay();
        PART_MobileSheet.Open(
            "Actions",
            editor.MobileToolbar.GetActionSheetItems(),
            showCancelButton: false,
            footerText: editor.MobileToolbar.GetCurrentBlockCountText());
        ShowMobileSheetCore(MobileSheetKind.Actions);
    }

    /// <summary>Opens the compact mobile color picker above the toolbar.</summary>
    public void ShowMobileColorPicker()
    {
        if (Editor is not { IsEditable: true } editor || !editor.CanEditSelection)
        {
            return;
        }

        HideMobileSheetCore(focusEditor: false);
        if (editor.MobileToolbar.IsLinkEditorOpen)
        {
            editor.MobileToolbar.CancelLinkEditorCommand.Execute(null);
        }

        _mobileColorOpen = true;
        _mobileColorSelection = editor.Selection;
        PART_MobileColorSheet.Toolbar = editor.Toolbar;
        PART_MobileLinkSheet.IsVisible = false;
        PART_MobileColorSheet.IsVisible = true;
        PART_MobilePopoverOverlay.IsVisible = true;
        UpdateMobileToolbarVisibility();
    }

    /// <summary>Opens the compact mobile link editor above the toolbar.</summary>
    public void ShowMobileLinkEditor()
    {
        if (Editor is not { IsEditable: true } editor || !editor.CanEditSelection)
        {
            return;
        }

        HideMobileSheetCore(focusEditor: false);
        HideMobileColorPickerCore(focusEditor: false);
        editor.MobileToolbar.OpenLinkEditorCommand.Execute(null);
        if (editor.MobileToolbar.IsLinkEditorOpen && !PART_MobileLinkSheet.IsVisible)
        {
            ShowMobileLinkOverlayCore();
        }
    }

    /// <summary>
    /// Clears editor focus, dismisses any mobile overlays and asks the platform to hide the
    /// soft keyboard. The next touch on the surface focuses it again and restores the toolbar.
    /// </summary>
    public void HideKeyboard()
    {
        HideKeyboardCore();
    }

    private void ShowMobileSheetCore(MobileSheetKind kind)
    {
        _mobileSheetOpen = true;
        _mobileSheetKind = kind;
        PART_MobileSheet.IsVisible = true;
        PART_MobileSheetOverlay.IsVisible = true;
        UpdateMobileToolbarVisibility();
    }

    private void HideMobileSheetCore(bool focusEditor)
    {
        bool wasOpen = _mobileSheetOpen || PART_MobileSheetOverlay.IsVisible;
        _mobileSheetOpen = false;
        _mobileSheetKind = MobileSheetKind.None;
        PART_MobileSheetOverlay.IsVisible = false;
        PART_MobileSheet.IsVisible = false;
        if (focusEditor && wasOpen && Editor is not null)
        {
            FocusEditor();
        }

        UpdateMobileToolbarVisibility();
    }

    private void CloseMobileSheetAndFocus()
    {
        HideMobileSheetCore(focusEditor: true);
        PART_Surface.BringCaretIntoView();
    }

    private void HandleMobileActionChosen(EditorViewModel editor, MobileSheetItem item)
    {
        switch (item.ActionKey)
        {
            case "turn-into":
                ShowMobileTurnIntoSheet();
                break;

            case "color":
                HideMobileSheetCore(focusEditor: false);
                ShowMobileColorPicker();
                break;

            default:
                editor.MobileToolbar.ExecuteAction(item.ActionKey);
                CloseMobileSheetAndFocus();
                break;
        }
    }

    private void ShowMobileLinkOverlayCore()
    {
        if (Editor is not { } editor)
        {
            return;
        }

        HideMobileColorPickerCore(focusEditor: false);
        PART_MobileLinkSheet.Toolbar = editor.MobileToolbar;
        PART_MobileLinkSheet.IsVisible = true;
        PART_MobilePopoverOverlay.IsVisible = true;
        PART_MobileLinkSheet.FocusInput();
        UpdateMobileToolbarVisibility();
    }

    private void HideMobileLinkOverlayCore(bool focusEditor)
    {
        bool wasVisible = PART_MobileLinkSheet.IsVisible;
        PART_MobileLinkSheet.IsVisible = false;
        if (!PART_MobileColorSheet.IsVisible)
        {
            PART_MobilePopoverOverlay.IsVisible = false;
        }

        if (focusEditor && wasVisible && Editor is not null)
        {
            FocusEditor();
        }

        UpdateMobileToolbarVisibility();
    }

    private void HideMobileColorPickerCore(bool focusEditor)
    {
        bool wasOpen = _mobileColorOpen || PART_MobileColorSheet.IsVisible;
        _mobileColorOpen = false;
        _mobileColorSelection = null;
        PART_MobileColorSheet.IsVisible = false;
        if (!PART_MobileLinkSheet.IsVisible)
        {
            PART_MobilePopoverOverlay.IsVisible = false;
        }

        if (focusEditor && wasOpen && Editor is not null)
        {
            FocusEditor();
        }

        UpdateMobileToolbarVisibility();
    }

    private void DismissMobilePopoversForOverlay()
    {
        if (Editor?.MobileToolbar.IsLinkEditorOpen == true)
        {
            Editor.MobileToolbar.CancelLinkEditorCommand.Execute(null);
        }

        HideMobileColorPickerCore(focusEditor: false);
    }

    private void CloseMobileOverlaysForHostReadOnly()
    {
        if (Editor?.MobileToolbar.IsLinkEditorOpen == true)
        {
            Editor.MobileToolbar.CancelLinkEditorCommand.Execute(null);
        }

        HideMobileSheetCore(focusEditor: false);
        HideMobileColorPickerCore(focusEditor: false);
        _touchEditing = false;
        UpdateMobileToolbarVisibility();
    }

    private void ResetMobileState()
    {
        _touchEditing = false;
        _mobileToolbarVisible = false;
        _mobileSheetOpen = false;
        _mobileSheetKind = MobileSheetKind.None;
        _mobileColorOpen = false;
        _mobileColorSelection = null;
        if (PART_MobileToolbar is not null)
        {
            PART_MobileToolbar.IsVisible = false;
        }

        if (PART_MobileSheetOverlay is not null)
        {
            PART_MobileSheetOverlay.IsVisible = false;
            PART_MobileSheet.IsVisible = false;
        }

        if (PART_MobilePopoverOverlay is not null)
        {
            PART_MobilePopoverOverlay.IsVisible = false;
            PART_MobileColorSheet.IsVisible = false;
            PART_MobileLinkSheet.IsVisible = false;
        }
    }

    private void HandleMobileEditorStateChanged()
    {
        if (_mobileColorOpen && !Equals(Editor?.Selection, _mobileColorSelection))
        {
            HideMobileColorPickerCore(focusEditor: false);
        }

        if (Editor is { IsEditable: false })
        {
            CloseMobileOverlaysForHostReadOnly();
        }
        else
        {
            UpdateMobileToolbarVisibility();
        }
    }

    private void HideKeyboardCore()
    {
        if (Editor?.MobileToolbar.IsLinkEditorOpen == true)
        {
            Editor.MobileToolbar.CancelLinkEditorCommand.Execute(null);
        }

        HideMobileSheetCore(focusEditor: false);
        HideMobileColorPickerCore(focusEditor: false);
        _touchEditing = false;
        var focusManager = TopLevel.GetTopLevel(this)?.FocusManager;
        focusManager?.Focus(null, NavigationMethod.Unspecified, KeyModifiers.None);
        KeyboardDismissal.Hide();
        UpdateMobileToolbarVisibility();
    }

    private void UpdateMobileToolbarVisibility()
    {
        var editor = Editor;
        bool visible = editor is { IsEditable: true } &&
            _touchEditing &&
            (PART_Surface.IsFocused ||
                _mobileSheetOpen ||
                _mobileColorOpen ||
                editor.MobileToolbar.IsLinkEditorOpen);
        if (_mobileToolbarVisible == visible && PART_MobileToolbar.IsVisible == visible)
        {
            return;
        }

        _mobileToolbarVisible = visible;
        PART_MobileToolbar.IsVisible = visible;
        if (!_isAttached)
        {
            return;
        }

        if (visible &&
            Editor is { Selection: { IsCollapsed: true } })
        {
            PART_Surface.BringCaretIntoView();
        }

        RequestToolbarPositionUpdate();
        RequestBlockInsertMenuPositionUpdate();
        RequestActionsMenuPositionUpdate();
    }

    private void UpdateGutterHover(Point pointInView, PointerType pointerType, bool allowPinnedMenus)
    {
        var editor = Editor;
        if (editor is null)
        {
            if (!allowPinnedMenus || GetPinnedGutterRow() is null)
            {
                HideGutterCore();
            }

            return;
        }

        var pinnedRow = allowPinnedMenus ? GetPinnedGutterRow() : null;
        if (pinnedRow is not null)
        {
            if (IsBlockStillPresent(pinnedRow.Block, editor) && pinnedRow.HasLane)
            {
                ShowGutterFor(pinnedRow, pinned: true, hovered: false);
            }
            else
            {
                HideGutterCore();
            }

            return;
        }

        if (pointerType == PointerType.Touch ||
            !editor.IsEditable ||
            editor.Slash.IsOpen ||
            (_menuOpen && _insertMenuGutterBlock is null))
        {
            HideGutterCore();
            return;
        }

        if (IsPointOverBlockingOverlay(pointInView))
        {
            HideGutterCore();
            return;
        }

        var row = FindBlockRowAtPoint(pointInView);
        if (row is not null &&
            row.HasLane &&
            row.Block is { } block &&
            IsBlockStillPresent(block, editor) &&
            EditorSurface.IsHandleEligible(block))
        {
            ShowGutterFor(row, pinned: false, hovered: true);
            return;
        }

        HideGutterCore();
    }

    private BlockRow? FindBlockRowAtPoint(Point pointInView, bool requireLane = true)
    {
        if (this.InputHitTest(pointInView) is not Visual hit)
        {
            return null;
        }

        for (Visual? current = hit; current is not null; current = current.GetVisualParent())
        {
            if (current is BlockRow row &&
                (!requireLane || row.HasLane) &&
                row.Block is { } block &&
                EditorSurface.IsHandleEligible(block))
            {
                return row;
            }
        }

        return null;
    }

    private bool IsPointOverBlockingOverlay(Point pointInView)
    {
        if (PART_ToolbarOverlay.IsVisible &&
            PART_Toolbar.IsVisible &&
            TryTranslateRect(new Rect(PART_Toolbar.Bounds.Size), PART_Toolbar, out var toolbarRect) &&
            toolbarRect.Contains(pointInView))
        {
            return true;
        }

        if (PART_MenuOverlay.IsVisible || PART_ActionsMenuOverlay.IsVisible)
        {
            return true;
        }

        if (PART_MobilePopoverOverlay.IsVisible &&
            TryTranslateRect(
                new Rect(PART_MobilePopoverOverlay.Bounds.Size),
                PART_MobilePopoverOverlay,
                out var popoverRect) &&
            popoverRect.Contains(pointInView))
        {
            return true;
        }

        return PART_MobileSheetOverlay.IsVisible &&
            TryTranslateRect(
                new Rect(PART_MobileSheetOverlay.Bounds.Size),
                PART_MobileSheetOverlay,
                out var sheetRect) &&
            sheetRect.Contains(pointInView);
    }

    private BlockRow? GetPinnedGutterRow()
    {
        if (_actionsMenuOpen && _actionsBlock is not null)
        {
            return PART_Surface.FindBlockRow(_actionsBlock);
        }

        if (_menuOpen && _insertMenuGutterBlock is not null)
        {
            return PART_Surface.FindBlockRow(_insertMenuGutterBlock);
        }

        return null;
    }

    private void ShowGutterFor(BlockRow row, bool pinned, bool hovered)
    {
        var block = row.Block;
        if (block is null || !row.HasLane || !IsRowLaneWithinViewport(row))
        {
            HideGutterCore();
            return;
        }

        if (_activeRow is not null && !ReferenceEquals(_activeRow, row))
        {
            ClearRowState(_activeRow);
        }

        _activeRow = row;
        _hoveredBlock = block;
        _gutterVisible = true;
        SetRowClass(row, "row-active", true);
        SetRowClass(row, "row-pinned", pinned);
        SetRowClass(row, "row-hover", hovered);
        row.SetRowSelected(pinned);
    }

    private void ClearRowSelectionHighlight()
    {
        foreach (var row in PART_Surface.EnumerateBlockRows())
        {
            if (row.IsRowSelected)
            {
                row.SetRowSelected(false);
            }
        }
    }

    private static void SetRowClass(BlockRow row, string className, bool enabled)
    {
        if (enabled)
        {
            if (!row.Classes.Contains(className))
            {
                row.Classes.Add(className);
            }
        }
        else
        {
            row.Classes.Remove(className);
        }
    }

    private static void ClearRowState(BlockRow row)
    {
        row.Classes.Remove("row-active");
        row.Classes.Remove("row-hover");
        row.Classes.Remove("row-pinned");
        row.SetRowSelected(false);
    }

    private void HideGutterCore()
    {
        _gutterVisible = false;
        _hoveredBlock = null;
        if (_activeRow is not null)
        {
            ClearRowState(_activeRow);
            _activeRow = null;
        }
    }

    private bool IsRowLaneWithinViewport(BlockRow row)
    {
        if (!row.Lane.IsVisible ||
            !TryTranslateRect(new Rect(row.Lane.Bounds.Size), row.Lane, out var laneRect))
        {
            return false;
        }

        if (!TryGetSurfaceViewportInView(out var viewport))
        {
            return true;
        }

        return laneRect.Top >= viewport.Top - 0.5d &&
            laneRect.Bottom <= viewport.Bottom + 0.5d;
    }

    private void ValidateActiveRow()
    {
        if (!_gutterVisible || _activeRow is not { } row)
        {
            return;
        }

        var editor = Editor;
        if (editor is null ||
            !editor.IsEditable ||
            editor.Slash.IsOpen ||
            !IsBlockStillPresent(row.Block, editor) ||
            !row.HasLane ||
            !row.Lane.IsVisible ||
            !IsRowLaneWithinViewport(row))
        {
            HideGutterCore();
        }
    }

    private bool TryTranslatePointToSurface(Point pointInView, out Point pointInSurface)
    {
        var translated = this.TranslatePoint(pointInView, PART_Surface);
        if (translated is null)
        {
            pointInSurface = default;
            return false;
        }

        pointInSurface = translated.Value;
        return true;
    }

    private bool TryGetSurfaceViewportInView(out Rect viewport)
    {
        viewport = default;
        var scrollViewer = PART_Surface.ScrollViewer;
        if (scrollViewer is null)
        {
            return false;
        }

        var topLeft = scrollViewer.TranslatePoint(default, this);
        var bottomRight = scrollViewer.TranslatePoint(
            new Point(scrollViewer.Bounds.Width, scrollViewer.Bounds.Height),
            this);
        if (topLeft is null || bottomRight is null)
        {
            return false;
        }

        double x = Math.Min(topLeft.Value.X, bottomRight.Value.X);
        double y = Math.Min(topLeft.Value.Y, bottomRight.Value.Y);
        double width = Math.Abs(bottomRight.Value.X - topLeft.Value.X);
        double height = Math.Abs(bottomRight.Value.Y - topLeft.Value.Y);
        viewport = new Rect(x, y, width, height);
        return true;
    }

    private bool IsBlockStillPresent(BlockViewModel? block, EditorViewModel? editor)
    {
        if (block is null || editor is null)
        {
            return false;
        }

        return editor.TryFindBlock(block.Path, out var current) && ReferenceEquals(current, block);
    }

    private void HandleEditorStateChangedForGutterAndActions()
    {
        var editor = Editor;
        if (_actionsMenuOpen)
        {
            if (!IsBlockStillPresent(_actionsBlock, editor))
            {
                HideActionsMenuCore();
                if (editor is not null)
                {
                    FocusEditor();
                }
            }
            else
            {
                PART_ActionsMenu.Refresh();
            }
        }

        if (_dragSource is not null &&
            (_dragActive || _dragIsTouch) &&
            !IsBlockStillPresent(_dragSource, editor))
        {
            CancelDrag(releaseCapture: true, hideGutter: true);
        }

        if (_activeRow is not null)
        {
            if (!IsBlockStillPresent(_activeRow.Block, editor))
            {
                HideGutterCore();
            }
            else
            {
                ValidateActiveRow();
            }
        }
    }

    private void RefreshGutterFromLastPointer()
    {
        if (!_hasPointerPoint)
        {
            if (!_menuOpen && !_actionsMenuOpen)
            {
                if (_activeRow is not null)
                {
                    ValidateActiveRow();
                }
                else
                {
                    HideGutterCore();
                }
            }

            return;
        }

        UpdateGutterHover(_lastPointerPoint, _lastPointerType, allowPinnedMenus: false);
    }

    private void OpenActionsMenu(
        BlockViewModel block,
        Rect? pointerAnchorInView = null,
        Control? anchorControl = null)
    {
        var editor = Editor ?? block.Editor;
        if (editor is null)
        {
            return;
        }

        if (_menuOpen)
        {
            HideBlockInsertMenu();
        }

        if (_actionsMenuOpen)
        {
            HideActionsMenuCore();
        }

        var row = PART_Surface.FindBlockRow(block);
        PART_Surface.Focus();
        _actionsBlock = block;
        _actionsAnchorOverride = pointerAnchorInView;
        _actionsAnchorControl = pointerAnchorInView is null
            ? anchorControl ?? row?.DragHandle
            : null;
        _actionsMenuOpen = true;
        PART_ActionsMenuOverlay.IsVisible = true;
        PART_ActionsMenu.Open(editor, block);
        RequestActionsMenuPositionUpdate();
        PART_ActionsMenu.SearchBox.Focus();
        if (row is not null &&
            row.HasLane &&
            EditorSurface.IsHandleEligible(block) &&
            IsBlockStillPresent(block, editor))
        {
            ShowGutterFor(row, pinned: true, hovered: false);
        }
    }

    private void HideActionsMenuCore()
    {
        ClearActionsMenuSizeConstraints();
        if (_actionsBlock is not null)
        {
            var row = PART_Surface.FindBlockRow(_actionsBlock);
            if (row is not null)
            {
                row.Classes.Remove("row-pinned");
                row.SetRowSelected(false);
            }
        }

        _actionsBlock = null;
        _actionsAnchorControl = null;
        _actionsAnchorOverride = null;
        _actionsMenuOpen = false;
        if (PART_ActionsMenuOverlay is not null)
        {
            PART_ActionsMenuOverlay.IsVisible = false;
        }

        PART_ActionsMenu?.Close();
    }

    private bool TryGetActionsMenuAnchor(out Rect anchor)
    {
        anchor = default;
        if (_actionsBlock is null)
        {
            return false;
        }

        if (_actionsAnchorOverride is { } overrideRect)
        {
            anchor = overrideRect;
            return true;
        }

        if (_actionsAnchorControl is { } control &&
            TryGetControlRectInView(control, out anchor))
        {
            return true;
        }

        var row = PART_Surface.FindBlockRow(_actionsBlock);
        return row is not null && TryGetControlRectInView(row.DragHandle, out anchor);
    }

    private void RequestActionsMenuPositionUpdate()
    {
        if (!_isAttached || _isUpdatingActionsMenuPosition)
        {
            return;
        }

        _isUpdatingActionsMenuPosition = true;
        try
        {
            UpdateActionsMenuPosition();
        }
        finally
        {
            _isUpdatingActionsMenuPosition = false;
        }
    }

    private void UpdateActionsMenuPosition()
    {
        var view = PART_ActionsMenu;
        var overlay = PART_ActionsMenuOverlay;
        if (!_actionsMenuOpen)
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

        if (!IsBlockStillPresent(_actionsBlock, Editor) ||
            !TryGetActionsMenuAnchor(out var anchor))
        {
            overlay.IsVisible = false;
            return;
        }

        overlay.IsVisible = true;
        UpdateActionsMenuDismissSurface(viewWidth, viewHeight);

        ClearActionsMenuSizeConstraints();
        view.Measure(Size.Infinity);
        var desired = view.DesiredSize;
        double maxWidth = Math.Max(0d, viewWidth - ActionsMenuViewportInset * 2d);
        double maxHeight = Math.Max(0d, viewHeight - ActionsMenuViewportInset * 2d);
        bool constrainWidth = maxWidth > 0d && desired.Width > maxWidth + PositionEpsilon;
        bool constrainHeight = maxHeight > 0d && desired.Height > maxHeight + PositionEpsilon;
        if (constrainWidth || constrainHeight)
        {
            if (constrainWidth)
            {
                view.MaxWidth = maxWidth;
                view.MenuSurface.MaxWidth = maxWidth;
                _actionsMenuWidthConstrained = true;
            }

            if (constrainHeight)
            {
                view.MaxHeight = maxHeight;
                view.MenuSurface.MaxHeight = maxHeight;
                _actionsMenuHeightConstrained = true;
            }

            view.Measure(Size.Infinity);
            desired = view.DesiredSize;
        }

        double menuWidth = desired.Width > 0d ? desired.Width : view.Bounds.Width;
        double menuHeight = desired.Height > 0d ? desired.Height : view.Bounds.Height;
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
                Gap = ActionsMenuGap,
                ViewportInset = ActionsMenuViewportInset,
            });

        if (double.IsNaN(Canvas.GetLeft(view)) ||
            Math.Abs(Canvas.GetLeft(view) - placement.Position.X) > PositionEpsilon)
        {
            Canvas.SetLeft(view, placement.Position.X);
        }

        if (double.IsNaN(Canvas.GetTop(view)) ||
            Math.Abs(Canvas.GetTop(view) - placement.Position.Y) > PositionEpsilon)
        {
            Canvas.SetTop(view, placement.Position.Y);
        }
    }

    private void UpdateActionsMenuDismissSurface(double viewWidth, double viewHeight)
    {
        var dismiss = PART_ActionsMenuDismissSurface;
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

    private void ClearActionsMenuSizeConstraints()
    {
        if (_actionsMenuWidthConstrained)
        {
            PART_ActionsMenu.ClearValue(Layoutable.MaxWidthProperty);
            PART_ActionsMenu.MenuSurface.ClearValue(Layoutable.MaxWidthProperty);
            _actionsMenuWidthConstrained = false;
        }

        if (_actionsMenuHeightConstrained)
        {
            PART_ActionsMenu.ClearValue(Layoutable.MaxHeightProperty);
            PART_ActionsMenu.MenuSurface.ClearValue(Layoutable.MaxHeightProperty);
            _actionsMenuHeightConstrained = false;
        }
    }

    private void OnActionsMenuActionApplied(object? sender, EventArgs e)
    {
        if (_actionsMenuOpen)
        {
            HideActionsMenuCore();
        }

        if (Editor is not null)
        {
            FocusEditor();
        }

        RefreshGutterFromLastPointer();
    }

    private void OnActionsMenuDismissRequested(object? sender, EventArgs e)
    {
        if (_actionsMenuOpen)
        {
            HideActionsMenuCore();
        }

        if (Editor is not null)
        {
            FocusEditor();
        }

        RefreshGutterFromLastPointer();
    }

    private void OnActionsMenuDismissSurfacePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_actionsMenuOpen)
        {
            return;
        }

        e.Handled = true;
        HideActionsMenuCore();
        if (Editor is not null)
        {
            FocusEditor();
        }

        RefreshGutterFromLastPointer();
    }

    private bool IsBlockDragDisabled(BlockViewModel block)
    {
        var editor = Editor;
        if (!block.IsContentEditable)
        {
            return true;
        }

        return editor is null ||
            !editor.IsSubtreeContentEditable(block.Path) ||
            !editor.IsParentContentEditable(block.Path);
    }

    private void HandleDragPointerMoved(PointerEventArgs e, Point pointInView)
    {
        if (_dragSource is null || IsBlockDragDisabled(_dragSource))
        {
            CancelDrag(releaseCapture: true, hideGutter: false);
            return;
        }

        if (!_dragActive)
        {
            double dx = pointInView.X - _dragPressPoint.X;
            double dy = pointInView.Y - _dragPressPoint.Y;
            if (Math.Sqrt(dx * dx + dy * dy) < BlockDragThreshold)
            {
                return;
            }

            _dragActive = true;
            BeginDragVisuals();
            ApplyDragCursorState();
            if (_dragPointer is null)
            {
                return;
            }
        }

        e.Handled = true;
        PerformDragAutoScroll(pointInView);
        UpdateDragTarget(pointInView);
        UpdateDragGhost(pointInView);
    }

    private void BeginDragVisuals()
    {
        var editor = Editor;
        var source = _dragSource;
        if (editor is null ||
            source is null ||
            !editor.IsEditable ||
            IsBlockDragDisabled(source) ||
            !EditorSurface.IsHandleEligible(source) ||
            !IsBlockStillPresent(source, editor))
        {
            CancelDrag(releaseCapture: true, hideGutter: true);
            return;
        }

        PART_Surface.Focus();
        ClearRowSelectionHighlight();
        var view = PART_Surface.FindBlockView(source);
        if (view is not null && !view.Classes.Contains("drag-source"))
        {
            view.Classes.Add("drag-source");
        }

        _dragSourceRow = PART_Surface.FindBlockRow(source);
        if (_dragSourceRow is not null && !_dragSourceRow.Classes.Contains("row-drag-source"))
        {
            _dragSourceRow.Classes.Add("row-drag-source");
        }

        ClearDropIndicator();
        HideGutterCore();
        PrepareDragGhost(source);
    }

    private void PerformDragAutoScroll(Point pointInView)
    {
        var scrollViewer = PART_Surface.ScrollViewer;
        if (scrollViewer is null || !TryGetSurfaceViewportInView(out var viewport))
        {
            return;
        }

        if (pointInView.X < viewport.Left || pointInView.X > viewport.Right)
        {
            return;
        }

        double delta = 0d;
        if (pointInView.Y >= viewport.Top - DragAutoScrollEdge &&
            pointInView.Y <= viewport.Top + DragAutoScrollEdge)
        {
            delta = -DragAutoScrollStep;
        }
        else if (pointInView.Y >= viewport.Bottom - DragAutoScrollEdge &&
            pointInView.Y <= viewport.Bottom + DragAutoScrollEdge)
        {
            delta = DragAutoScrollStep;
        }

        if (delta == 0d)
        {
            return;
        }

        double maxY = Math.Max(0d, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        double newY = Math.Clamp(scrollViewer.Offset.Y + delta, 0d, maxY);
        if (Math.Abs(newY - scrollViewer.Offset.Y) <= PositionEpsilon)
        {
            return;
        }

        scrollViewer.Offset = new Vector(scrollViewer.Offset.X, newY);
    }

    private void UpdateDragTarget(Point pointInView)
    {
        var source = _dragSource;
        var editor = Editor;
        if (source is null || editor is null || !_dragActive)
        {
            ClearDropIndicator();
            return;
        }

        var rowsByPath = new Dictionary<NodePath, BlockRow>();
        var rows = CollectDropRows(editor, rowsByPath);
        var indentStep = ResolveDropIndentStep();
        var resolution = BlockDropResolver.Resolve(
            rows,
            source.Path,
            pointInView.X,
            pointInView.Y,
            indentStep,
            _dragPressPoint.X);
        if (!resolution.HasValue ||
            !rowsByPath.TryGetValue(resolution.Value.TargetPath, out var targetRow) ||
            targetRow.Block is not { } targetBlock)
        {
            ClearDropIndicator();
            return;
        }

        var drop = resolution.Value;
        var placeholderHeight = ResolveDragPlaceholderHeight(source);
        if (_dragTargetRow is not null && !ReferenceEquals(_dragTargetRow, targetRow))
        {
            _dragTargetRow.SetDropPlacement(BlockDropIntent.None, indentOffset: 0d, placeholderHeight: 0d);
        }

        _dragTarget = targetBlock;
        _dragTargetRow = targetRow;
        _dragTargetBefore = drop.Intent == BlockDropIntent.Before;
        _dragResolution = drop;
        _dropIntent = drop.Intent;
        _dropIndentX = drop.ContentLeft;
        _dropWidth = drop.ContentWidth;
        targetRow.SetDropPlacement(drop.Intent, drop.IndentOffset, placeholderHeight);
    }

    private List<BlockDropRow> CollectDropRows(
        EditorViewModel editor,
        Dictionary<NodePath, BlockRow> rowsByPath)
    {
        var entries = new List<(BlockRow Row, BlockViewModel Block, Rect RowRect, Rect ContentRect)>();
        var contentRects = new Dictionary<BlockViewModel, Rect>();
        foreach (var row in PART_Surface.EnumerateBlockRows())
        {
            if (row.Block is not { } block ||
                !TryGetControlRectInView(row, out var rowRect) ||
                !PART_Surface.TryGetBlockBoundsCurrent(block, out var contentInSurface) ||
                !TryTranslateRect(contentInSurface, PART_Surface, out var contentRect))
            {
                continue;
            }

            entries.Add((row, block, rowRect, contentRect));
            contentRects[block] = contentRect;
        }

        var rows = new List<BlockDropRow>(entries.Count);
        foreach (var entry in entries)
        {
            var block = entry.Block;
            var ownBottom = entry.ContentRect.Bottom;
            if (block.Children.Count > 0)
            {
                double? firstChildTop = null;
                foreach (var child in block.Children)
                {
                    if (contentRects.TryGetValue(child, out var childRect))
                    {
                        firstChildTop = firstChildTop.HasValue
                            ? Math.Min(firstChildTop.Value, childRect.Top)
                            : childRect.Top;
                    }
                }

                if (firstChildTop.HasValue)
                {
                    ownBottom = Math.Clamp(
                        firstChildTop.Value,
                        entry.ContentRect.Top,
                        entry.ContentRect.Bottom);
                }
            }

            var editableTarget = block.IsContentEditable &&
                editor.IsContentEditable(block.Path) &&
                editor.IsParentContentEditable(block.Path);
            var definition = editor.State.BlockRegistry.Get(block.Type);
            var canAcceptChildren = editableTarget &&
                definition.AllowsChildren &&
                !definition.IsVoid &&
                !definition.IsContainer;
            rows.Add(new BlockDropRow(
                block.Path,
                block.Path.Parent ?? NodePath.Root,
                block.Path.Segments[^1],
                block.Depth,
                block.Children.Count,
                entry.RowRect.Left,
                entry.RowRect.Right,
                entry.ContentRect.Left,
                entry.ContentRect.Width,
                entry.ContentRect.Top,
                entry.ContentRect.Bottom,
                ownBottom,
                EditorSurface.IsHandleEligible(block),
                editableTarget,
                canAcceptChildren));
            rowsByPath[block.Path] = entry.Row;
        }

        return rows;
    }

    private double ResolveDropIndentStep()
    {
        if (this.TryFindResource("UnieditorListIndent", out var value) &&
            value is Thickness thickness &&
            double.IsFinite(thickness.Left) &&
            thickness.Left > 0d)
        {
            return thickness.Left;
        }

        var blockIndent = ResolveDoubleToken("UnieditorBlockIndent", 32d);
        return blockIndent > 0d ? blockIndent : 32d;
    }

    private double ResolveDragPlaceholderHeight(BlockViewModel source)
    {
        if (PART_Surface.TryGetBlockBoundsCurrent(source, out var bounds) && bounds.Height > 0d)
        {
            return bounds.Height;
        }

        return 32d;
    }

    private void ClearDropIndicator()
    {
        if (_dragTargetRow is not null)
        {
            _dragTargetRow.SetDropPlacement(BlockDropIntent.None, indentOffset: 0d, placeholderHeight: 0d);
            _dragTargetRow = null;
        }

        _dragTarget = null;
        _dragTargetBefore = false;
        _dragResolution = null;
        _dropIntent = BlockDropIntent.None;
        _dropIndentX = 0d;
        _dropWidth = 0d;
    }

    private void HandleDragPointerReleased(PointerReleasedEventArgs e)
    {
        if (_dragPointer is null || !ReferenceEquals(e.Pointer, _dragPointer))
        {
            return;
        }

        e.Handled = true;
        var source = _dragSource;
        var wasActive = _dragActive;
        var wasTouch = _dragIsTouch;
        var pointInView = e.GetPosition(this);
        if (wasActive && source is not null)
        {
            UpdateDragTarget(pointInView);
        }

        var resolution = _dragResolution;
        ClearDragState(releaseCapture: true);
        if (!wasActive)
        {
            if (!wasTouch && source is not null && Editor is not null)
            {
                OpenActionsMenu(source);
            }

            return;
        }

        HideGutterCore();
        var editor = Editor;
        var moved = false;
        if (source is not null &&
            resolution is { } drop &&
            editor is not null &&
            editor.IsEditable &&
            !IsBlockDragDisabled(source) &&
            IsBlockStillPresent(source, editor))
        {
            moved = drop.Intent switch
            {
                BlockDropIntent.Into => editor.MoveBlockInto(source.Path, drop.TargetPath),
                BlockDropIntent.Before => editor.MoveBlock(source.Path, drop.TargetPath, before: true),
                BlockDropIntent.After => editor.MoveBlock(source.Path, drop.TargetPath, before: false),
                _ => false,
            };
        }

        if (editor is not null)
        {
            FocusEditor();
            if (moved &&
                editor.Selection is { } selection &&
                editor.TryFindBlock(selection.Start.Path, out var movedBlock) &&
                movedBlock is not null)
            {
                ShowDropHighlight(movedBlock);
            }
        }
    }

    private void CancelDrag(bool releaseCapture, bool hideGutter)
    {
        if (_dragPointer is null && _dragSource is null && !_dragActive)
        {
            if (hideGutter)
            {
                HideGutterCore();
            }

            return;
        }

        ClearDragState(releaseCapture);
        if (hideGutter)
        {
            HideGutterCore();
        }
    }

    private void ClearDragState(bool releaseCapture)
    {
        var pointer = _dragPointer;
        var source = _dragSource;
        _dragPointer = null;
        _dragSource = null;
        _dragActive = false;
        _dragIsTouch = false;
        ClearRowSelectionHighlight();
        ClearDropIndicator();
        HideDragGhost();
        HideDropHighlight();
        if (source is not null)
        {
            var view = PART_Surface.FindBlockView(source);
            if (view is not null && view.Classes.Contains("drag-source"))
            {
                view.Classes.Remove("drag-source");
            }
        }

        if (_dragSourceRow is not null)
        {
            _dragSourceRow.Classes.Remove("row-drag-source");
            _dragSourceRow = null;
        }

        if (releaseCapture &&
            pointer is not null &&
            ReferenceEquals(pointer.Captured, this))
        {
            pointer.Capture(null);
        }

        ApplyDragCursorState();
    }

    private void PrepareDragGhost(BlockViewModel block)
    {
        foreach (var className in DragGhostStyleClasses)
        {
            PART_DragGhost.Classes.Remove(className);
        }

        var (iconKey, text, blockClass) = DescribeDragGhost(block);
        PART_DragGhostIcon.IconKey = iconKey;
        PART_DragGhostText.Text = text;
        if (blockClass is not null)
        {
            PART_DragGhost.Classes.Add(blockClass);
        }

        var line = PART_DragGhostLine;
        if (line is not null)
        {
            line.Classes.Remove("code-line");
            line.Content = null;
            line.SyntaxLanguage = null;
            line.ShowPlaceholder = false;
            line.HasCaret = false;
            line.IsVisible = false;
        }

        if (block is TextBlockViewModel textBlock &&
            !string.IsNullOrEmpty(textBlock.Content.Text) &&
            line is not null)
        {
            line.Content = textBlock.Content;
            if (block is CodeBlockViewModel codeBlock)
            {
                line.Classes.Add("code-line");
                line.SyntaxLanguage = codeBlock.Language;
            }

            line.IsVisible = true;
            PART_DragGhostText.IsVisible = false;
        }
        else
        {
            PART_DragGhostText.IsVisible = true;
        }

        if (PART_DragGhostOverlay is not null)
        {
            PART_DragGhostOverlay.IsVisible = true;
        }
    }

    private void ShowDropHighlight(BlockViewModel block)
    {
        HideDropHighlight();
        var row = PART_Surface.FindBlockRow(block);
        if (row is null || !row.IsEffectivelyVisible)
        {
            return;
        }

        row.SetDropHighlight(true);
        _dropHighlightRow = row;
        var duration = ResolveDoubleToken("UnieditorBlockRowDropHighlightDuration", 420d);
        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(Math.Max(0d, duration)),
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (ReferenceEquals(_dropHighlightTimer, timer))
            {
                _dropHighlightTimer = null;
                HideDropHighlight();
            }
        };
        _dropHighlightTimer = timer;
        timer.Start();
    }

    private void HideDropHighlight()
    {
        if (_dropHighlightTimer is not null)
        {
            _dropHighlightTimer.Stop();
            _dropHighlightTimer = null;
        }

        if (_dropHighlightRow is not null)
        {
            _dropHighlightRow.SetDropHighlight(false);
            _dropHighlightRow = null;
        }
    }

    private double ResolveDoubleToken(string key, double fallback)
    {
        return this.TryFindResource(key, out var value) &&
            value is double number &&
            double.IsFinite(number) &&
            number >= 0d
                ? number
                : fallback;
    }

    private static readonly string[] DragGhostStyleClasses =
    [
        "drag-ghost-heading-1",
        "drag-ghost-heading-2",
        "drag-ghost-heading-3",
        "drag-ghost-heading-4",
        "drag-ghost-heading-5",
        "drag-ghost-heading-6",
        "drag-ghost-code",
    ];

    private static (string IconKey, string Text, string? BlockClass) DescribeDragGhost(BlockViewModel block)
    {
        if (block is TextBlockViewModel textBlock)
        {
            string plain = textBlock.Content.Text;
            if (string.IsNullOrEmpty(plain))
            {
                plain = "Empty block";
            }

            string? blockClass = block switch
            {
                HeadingBlockViewModel => $"drag-ghost-heading-{HeadingLevel(block)}",
                CodeBlockViewModel => "drag-ghost-code",
                _ => null,
            };
            string iconKey = block switch
            {
                HeadingBlockViewModel => HeadingIconKey(block),
                BulletedListBlockViewModel => "bulleted",
                NumberedListBlockViewModel => "numbered",
                TodoBlockViewModel => "todo",
                QuoteBlockViewModel => "quote",
                CalloutBlockViewModel => "callout",
                CodeBlockViewModel => "code",
                _ => "text",
            };
            return (iconKey, plain, blockClass);
        }

        return block switch
        {
            DividerBlockViewModel => ("divider", "Divider", null),
            MathBlockViewModel => ("math", "Math block", null),
            LinkCardBlockViewModel card => (
                "link",
                card.IsPdf ? "PDF" : card.IsVideo ? "Video" : "Bookmark",
                null),
            ColumnListBlockViewModel => ("columns2", "Columns", null),
            ColumnBlockViewModel => ("columns2", "Column", null),
            _ => ("text", string.IsNullOrWhiteSpace(block.Type) ? "Block" : block.Type, null),
        };
    }

    private static int HeadingLevel(BlockViewModel block)
    {
        return block is HeadingBlockViewModel heading
            ? Math.Clamp(heading.Level, 1, 6)
            : 1;
    }

    private static string HeadingIconKey(BlockViewModel block)
    {
        return HeadingLevel(block) switch
        {
            1 => "heading1",
            2 => "heading2",
            _ => "heading3",
        };
    }

    private void UpdateDragGhost(Point pointInView)
    {
        if (!_dragActive || _dragSource is null)
        {
            HideDragGhost();
            return;
        }

        if (Bounds.Width <= 0d || Bounds.Height <= 0d)
        {
            HideDragGhost();
            return;
        }

        var overlay = PART_DragGhostOverlay;
        var ghost = PART_DragGhost;
        if (overlay is null || ghost is null)
        {
            return;
        }

        double areaWidth = overlay.Bounds.Width;
        double areaHeight = overlay.Bounds.Height;
        if (areaWidth <= 0d || areaHeight <= 0d)
        {
            areaWidth = PART_Surface.Bounds.Width;
            areaHeight = PART_Surface.Bounds.Height;
        }

        if (areaWidth <= 0d || areaHeight <= 0d)
        {
            areaWidth = Bounds.Width;
            areaHeight = Bounds.Height;
        }

        if (areaWidth <= 0d || areaHeight <= 0d)
        {
            HideDragGhost();
            return;
        }

        var origin = overlay.TranslatePoint(default, this)
            ?? PART_Surface.TranslatePoint(default, this)
            ?? default;
        var pointInOverlay = new Point(pointInView.X - origin.X, pointInView.Y - origin.Y);
        double maxWidth = Math.Max(0d, areaWidth - DragGhostViewportInset * 2d);
        double maxHeight = Math.Max(0d, areaHeight - DragGhostViewportInset * 2d);
        if (Math.Abs(ghost.MaxWidth - maxWidth) > PositionEpsilon)
        {
            ghost.MaxWidth = maxWidth;
        }

        if (Math.Abs(ghost.MaxHeight - maxHeight) > PositionEpsilon)
        {
            ghost.MaxHeight = maxHeight;
        }

        if (!overlay.IsVisible)
        {
            overlay.IsVisible = true;
        }

        ghost.Measure(Size.Infinity);
        double width = ghost.DesiredSize.Width;
        double height = ghost.DesiredSize.Height;
        if (!double.IsFinite(width) || width <= 0d)
        {
            width = Math.Min(maxWidth, ghost.Bounds.Width > 0d ? ghost.Bounds.Width : 160d);
        }

        if (!double.IsFinite(height) || height <= 0d)
        {
            height = Math.Min(maxHeight, ghost.Bounds.Height > 0d ? ghost.Bounds.Height : 36d);
        }

        double minX = DragGhostViewportInset;
        double minY = DragGhostViewportInset;
        double maxX = Math.Max(minX, areaWidth - DragGhostViewportInset - width);
        double maxY = Math.Max(minY, areaHeight - DragGhostViewportInset - height);
        // Keep the card off the pointer; flip to the other side before clamping at edges.
        double x = pointInOverlay.X + DragGhostPointerOffset;
        if (x > maxX)
        {
            x = pointInOverlay.X - DragGhostPointerOffset - width;
        }

        double y = pointInOverlay.Y + DragGhostPointerOffset;
        if (y > maxY)
        {
            y = pointInOverlay.Y - DragGhostPointerOffset - height;
        }

        x = Math.Clamp(x, minX, maxX);
        y = Math.Clamp(y, minY, maxY);
        if (double.IsNaN(Canvas.GetLeft(ghost)) ||
            Math.Abs(Canvas.GetLeft(ghost) - x) > PositionEpsilon)
        {
            Canvas.SetLeft(ghost, x);
        }

        if (double.IsNaN(Canvas.GetTop(ghost)) ||
            Math.Abs(Canvas.GetTop(ghost) - y) > PositionEpsilon)
        {
            Canvas.SetTop(ghost, y);
        }
    }

    private void HideDragGhost()
    {
        if (PART_DragGhostOverlay is not null && PART_DragGhostOverlay.IsVisible)
        {
            PART_DragGhostOverlay.IsVisible = false;
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_acquiringDragCapture ||
            _dragPointer is null ||
            !ReferenceEquals(e.Pointer, _dragPointer))
        {
            return;
        }

        if (e.Source is Visual source && !ReferenceEquals(source, this))
        {
            return;
        }

        CancelDrag(releaseCapture: false, hideGutter: true);
    }
}
