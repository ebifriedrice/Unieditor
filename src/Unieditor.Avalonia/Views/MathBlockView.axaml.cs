using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Renders a display math block as a static, centered CSharpMath surface that enters in-place
/// editing on click. A single <see cref="CSharpMath.Avalonia.MathView"/> serves both the
/// read-only card and the live edit preview; panning and nested scrolling are disabled and the
/// formula host clips overflow so pointer drags and wheel events never move the rendered math
/// or consume scrolling from the surrounding editor surface. The card handles pointer clicks
/// itself and marks non-interactive pointer presses handled so the surrounding editor surface
/// never moves its caret for a math block.
/// </summary>
public partial class MathBlockView : UserControl
{
    private const double ClickMovementThreshold = 4d;
    private const string MathFontSizeToken = "UnieditorMathFontSize";

    private MathBlockViewModel? _subscribed;
    private IPointer? _pressedPointer;
    private Point _pressedPoint;
    private bool _pointerMoved;
    private TopLevel? _hookedTopLevel;
    private int _focusRequestVersion;

    public MathBlockView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += (_, _) =>
        {
            Subscribe();
            ApplyMathFontSize();
            HookTopLevel();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            UnhookTopLevel();
            Unsubscribe();
        };
        ResourcesChanged += (_, _) => ApplyMathFontSize();
        MathCard.AddHandler(
            PointerPressedEvent,
            OnCardPointerPressed,
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        MathCard.AddHandler(
            PointerMovedEvent,
            OnCardPointerMoved,
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        MathCard.AddHandler(
            PointerReleasedEvent,
            OnCardPointerReleased,
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        ApplyEditingState();
        ApplyMathFontSize();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        Unsubscribe();
        ResetPointer();
        ApplyEditingState();
        Subscribe();
    }

    private void Subscribe()
    {
        if (_subscribed is not null)
        {
            return;
        }

        _subscribed = DataContext as MathBlockViewModel;
        if (_subscribed is not null)
        {
            _subscribed.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void Unsubscribe()
    {
        if (_subscribed is null)
        {
            return;
        }

        _subscribed.PropertyChanged -= OnViewModelPropertyChanged;
        _subscribed = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MathBlockViewModel.IsEditing))
        {
            return;
        }

        _focusRequestVersion++;
        bool hadFocus = IsKeyboardFocusWithin;
        ApplyEditingState();
        if (DataContext is MathBlockViewModel { IsEditing: true })
        {
            FocusInput();
        }
        else if (hadFocus)
        {
            FocusEditorSurface();
        }
    }

    private void HookTopLevel()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (ReferenceEquals(_hookedTopLevel, topLevel))
        {
            return;
        }

        UnhookTopLevel();
        _hookedTopLevel = topLevel;
        _hookedTopLevel?.AddHandler(
            PointerPressedEvent,
            OnTopLevelPointerPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    private void UnhookTopLevel()
    {
        if (_hookedTopLevel is null)
        {
            return;
        }

        _hookedTopLevel.RemoveHandler(PointerPressedEvent, OnTopLevelPointerPressed);
        _hookedTopLevel = null;
    }

    private void OnTopLevelPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Touch)
        {
            return;
        }

        if (e.Source is Visual source && IsWithinLatexTextBox(source))
        {
            return;
        }

        _focusRequestVersion++;
    }

    private bool IsWithinLatexTextBox(Visual source)
    {
        for (Visual? current = source; current is not null; current = current.GetVisualParent())
        {
            if (ReferenceEquals(current, LatexTextBox))
            {
                return true;
            }

            if (current is TopLevel)
            {
                return false;
            }
        }

        return false;
    }

    private void ApplyEditingState()
    {
        bool editing = DataContext is MathBlockViewModel { IsEditing: true };
        if (editing)
        {
            MathCard.Classes.Remove("math-display");
            if (!MathCard.Classes.Contains("math-editing"))
            {
                MathCard.Classes.Add("math-editing");
            }
        }
        else
        {
            MathCard.Classes.Remove("math-editing");
            if (!MathCard.Classes.Contains("math-display"))
            {
                MathCard.Classes.Add("math-display");
            }
        }
    }

    private void ApplyMathFontSize()
    {
        if (!this.TryFindResource(MathFontSizeToken, out var resource) || resource is null)
        {
            return;
        }

        float? size = resource switch
        {
            float single => single,
            double number => (float)number,
            int integer => integer,
            long longValue when longValue is >= int.MinValue and <= int.MaxValue => (int)longValue,
            decimal decimalValue => (float)decimalValue,
            string text when float.TryParse(
                text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsed) => parsed,
            _ => null,
        };
        if (size is { } value && value > 0f)
        {
            FormulaMathView.FontSize = value;
        }
    }

    private void FocusInput()
    {
        if (!this.IsAttachedToVisualTree())
        {
            return;
        }

        var version = _focusRequestVersion;
        if (TryFocusInput())
        {
            return;
        }

        Dispatcher.UIThread.Post(
            () =>
            {
                if (version == _focusRequestVersion && TryFocusInput())
                {
                    return;
                }
            },
            DispatcherPriority.Input);
    }

    private bool TryFocusInput()
    {
        return DataContext is MathBlockViewModel { IsEditing: true } &&
            LatexTextBox.IsAttachedToVisualTree() &&
            LatexTextBox.IsEffectivelyVisible &&
            LatexTextBox.Focus();
    }

    private void FocusEditorSurface()
    {
        if (!this.IsAttachedToVisualTree())
        {
            return;
        }

        var surface = this.GetVisualAncestors().OfType<EditorSurface>().FirstOrDefault();
        if (surface is not null && surface.IsAttachedToVisualTree() && !surface.IsFocused)
        {
            surface.Focus();
        }
    }

    private void OnCardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MathBlockViewModel viewModel)
        {
            return;
        }

        var point = e.GetCurrentPoint(MathCard);
        if (!point.Properties.IsLeftButtonPressed || !e.Pointer.IsPrimary || IsInteractiveSource(e.Source))
        {
            return;
        }

        // Prevent the surrounding EditorSurface from moving the text caret for a math block.
        e.Handled = true;
        if (viewModel.IsEditing)
        {
            return;
        }

        _pressedPointer = e.Pointer;
        _pressedPoint = point.Position;
        _pointerMoved = false;
    }

    private void OnCardPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressedPointer is null || !ReferenceEquals(e.Pointer, _pressedPointer))
        {
            return;
        }

        if (_pointerMoved)
        {
            return;
        }

        var position = e.GetCurrentPoint(MathCard).Position;
        if (Distance(position, _pressedPoint) > ClickMovementThreshold)
        {
            _pointerMoved = true;
        }
    }

    private void OnCardPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pressedPointer is null || !ReferenceEquals(e.Pointer, _pressedPointer))
        {
            return;
        }

        bool wasClick = !_pointerMoved &&
            new Rect(MathCard.Bounds.Size).Contains(e.GetCurrentPoint(MathCard).Position);
        ResetPointer();
        if (!wasClick || DataContext is not MathBlockViewModel { IsEditing: false, IsContentEditable: true } viewModel)
        {
            return;
        }

        e.Handled = true;
        if (viewModel.BeginEditCommand.CanExecute(null))
        {
            viewModel.BeginEditCommand.Execute(null);
        }
    }

    private bool IsInteractiveSource(object? source)
    {
        if (source is not Visual visual)
        {
            return false;
        }

        for (Visual? current = visual;
             current is not null && !ReferenceEquals(current, MathCard);
             current = current.GetVisualParent())
        {
            if (current is Button
                || current is TextBox
                || current is ScrollBar
                || current is Thumb
                || current is SelectingItemsControl
                || current is RangeBase)
            {
                return true;
            }
        }

        return false;
    }

    private void ResetPointer()
    {
        _pressedPointer = null;
        _pointerMoved = false;
    }

    private static double Distance(Point left, Point right)
    {
        double dx = left.X - right.X;
        double dy = left.Y - right.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
