using Avalonia;
using Avalonia.Input;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// Raised by <see cref="EditorSurface"/> once a long-pressed touch gesture crosses the touch
/// slop and should become a block drag. Coordinates are in surface space; the hosting view
/// translates them into its own coordinate space, captures the pointer and owns the drag
/// visuals and drop handling.
/// </summary>
public sealed class TouchBlockDragRequestedEventArgs : EventArgs
{
    public TouchBlockDragRequestedEventArgs(
        IPointer pointer,
        BlockViewModel block,
        Point pressPointInSurface,
        Point currentPointInSurface)
    {
        Pointer = pointer ?? throw new ArgumentNullException(nameof(pointer));
        Block = block ?? throw new ArgumentNullException(nameof(block));
        PressPointInSurface = pressPointInSurface;
        CurrentPointInSurface = currentPointInSurface;
    }

    /// <summary>The touch pointer that initiated the long press.</summary>
    public IPointer Pointer { get; }

    /// <summary>The block that was long-pressed and should be dragged.</summary>
    public BlockViewModel Block { get; }

    /// <summary>The initial press location in surface coordinates.</summary>
    public Point PressPointInSurface { get; }

    /// <summary>The current pointer location that crossed the touch slop, in surface coordinates.</summary>
    public Point CurrentPointInSurface { get; }

    /// <summary>Set to true by a handler that accepted the drag and took over pointer capture.</summary>
    public bool Handled { get; set; }
}
