using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Hosts the column items control and keeps its <see cref="ColumnListPanel"/> in sync with
/// the <see cref="ColumnListBlockViewModel"/>: effective column widths flow into the panel,
/// splitter commits call the editor resize wrapper as one undo step and double clicks request
/// an undoable reset. Wiring is re-established when the view attaches or the items panel is
/// realized and torn down on detach so the panel stays decoupled from view models.
/// </summary>
public partial class ColumnListBlockView : UserControl
{
    private ColumnListBlockViewModel? _viewModel;
    private ColumnListPanel? _panel;
    private bool _isAttached;

    public ColumnListBlockView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        ColumnItems.LayoutUpdated += OnItemsLayoutUpdated;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        UnsubscribeViewModel();
        UnwirePanel();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        UpdateViewModelSubscription();
        EnsurePanelWired();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_isAttached)
        {
            UpdateViewModelSubscription();
        }
    }

    private void OnItemsLayoutUpdated(object? sender, EventArgs e)
    {
        if (_isAttached)
        {
            EnsurePanelWired();
        }
    }

    private void UpdateViewModelSubscription()
    {
        var viewModel = DataContext as ColumnListBlockViewModel;
        if (!ReferenceEquals(_viewModel, viewModel))
        {
            if (_viewModel is not null)
            {
                _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            }

            _viewModel = viewModel;
            if (_viewModel is not null)
            {
                _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            }
        }

        if (_panel is not null)
        {
            _panel.ColumnWidths = _viewModel?.ColumnWidths;
            _panel.IsResizeEnabled = _viewModel is not null && _viewModel.IsDocumentSubtreeContentEditable;
        }
    }

    private void UnsubscribeViewModel()
    {
        if (_viewModel is null)
        {
            return;
        }

        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(ColumnListBlockViewModel.ColumnWidths)
            or nameof(BlockViewModel.IsContentEditable)
            or nameof(BlockViewModel.IsDocumentContentEditable)
            or nameof(BlockViewModel.IsSubtreeContentEditable)
            or nameof(BlockViewModel.IsDocumentSubtreeContentEditable)
            or "" or null))
        {
            return;
        }

        if (_panel is not null && _viewModel is not null)
        {
            _panel.ColumnWidths = _viewModel.ColumnWidths;
            _panel.IsResizeEnabled = _viewModel.IsDocumentSubtreeContentEditable;
        }
    }

    private void EnsurePanelWired()
    {
        var panel = ColumnItems.ItemsPanelRoot as ColumnListPanel
            ?? ColumnItems.GetVisualDescendants().OfType<ColumnListPanel>().FirstOrDefault();
        if (ReferenceEquals(_panel, panel))
        {
            return;
        }

        UnwirePanel();
        if (panel is null)
        {
            return;
        }

        _panel = panel;
        _panel.ResizeCommitted += OnPanelResizeCommitted;
        _panel.ResetRequested += OnPanelResetRequested;
        _panel.ColumnWidths = _viewModel?.ColumnWidths;
        _panel.IsResizeEnabled = _viewModel is not null && _viewModel.IsDocumentSubtreeContentEditable;
    }

    private void UnwirePanel()
    {
        if (_panel is null)
        {
            return;
        }

        _panel.ResizeCommitted -= OnPanelResizeCommitted;
        _panel.ResetRequested -= OnPanelResetRequested;
        _panel = null;
    }

    private void OnPanelResizeCommitted(object? sender, ColumnResizeEventArgs e)
    {
        var viewModel = _viewModel ?? DataContext as ColumnListBlockViewModel;
        if (viewModel is null || !viewModel.Editor.ResizeColumns(viewModel.Path, e.Widths))
        {
            _panel?.RevertPreview();
        }
    }

    private void OnPanelResetRequested(object? sender, EventArgs e)
    {
        var viewModel = _viewModel ?? DataContext as ColumnListBlockViewModel;
        viewModel?.Editor.ResetColumnWidths(viewModel.Path);
    }
}
