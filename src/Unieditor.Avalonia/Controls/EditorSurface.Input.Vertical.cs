using Avalonia;
using Avalonia.VisualTree;
using Unieditor.Core.Input;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private const int PageStepCount = 8;

    private double _verticalGoalX = double.NaN;

    partial void ResetVerticalGoalPartial()
    {
        _verticalGoalX = double.NaN;
    }

    partial void TryHandleVerticalCommandPartial(EditorViewModel editor, string commandId, ref bool handled)
    {
        if (!IsVerticalCommand(commandId))
        {
            return;
        }

        handled = true;
        HandleVerticalCommand(editor, commandId);
    }

    private static bool IsVerticalCommand(string commandId)
    {
        return commandId == EditorCommandIds.MoveUp
            || commandId == EditorCommandIds.MoveDown
            || commandId == EditorCommandIds.MovePageUp
            || commandId == EditorCommandIds.MovePageDown
            || commandId == EditorCommandIds.ExtendUp
            || commandId == EditorCommandIds.ExtendDown
            || commandId == EditorCommandIds.ExtendPageUp
            || commandId == EditorCommandIds.ExtendPageDown;
    }

    private static bool IsVerticalExtendCommand(string commandId)
    {
        return commandId == EditorCommandIds.ExtendUp
            || commandId == EditorCommandIds.ExtendDown
            || commandId == EditorCommandIds.ExtendPageUp
            || commandId == EditorCommandIds.ExtendPageDown;
    }

    private static bool IsVerticalPageCommand(string commandId)
    {
        return commandId == EditorCommandIds.MovePageUp
            || commandId == EditorCommandIds.MovePageDown
            || commandId == EditorCommandIds.ExtendPageUp
            || commandId == EditorCommandIds.ExtendPageDown;
    }

    private static int GetVerticalDirection(string commandId)
    {
        return commandId == EditorCommandIds.MoveUp
            || commandId == EditorCommandIds.ExtendUp
            || commandId == EditorCommandIds.MovePageUp
            || commandId == EditorCommandIds.ExtendPageUp
            ? -1
            : 1;
    }

    private void HandleVerticalCommand(EditorViewModel editor, string commandId)
    {
        var selection = editor.Selection;
        if (selection is null)
        {
            return;
        }

        bool extend = IsVerticalExtendCommand(commandId);
        int direction = GetVerticalDirection(commandId);

        if (!selection.IsCollapsed && !extend)
        {
            var target = direction < 0 ? selection.Start : selection.End;
            _verticalGoalX = double.NaN;
            editor.SetCaret(target);
            BringCaretIntoView();
            return;
        }

        DocumentPosition focus;
        if (extend)
        {
            var anchor = editor.State.SelectionAnchor ?? selection.Start;
            focus = selection.IsCollapsed
                ? selection.Start
                : anchor == selection.Start ? selection.End : selection.Start;
        }
        else
        {
            focus = selection.Start;
        }

        EnsureLayoutPass();
        if (!TryGetLineForPosition(editor, focus, out var line))
        {
            return;
        }

        if (double.IsNaN(_verticalGoalX) &&
            !TryGetCaretSurfaceX(line, focus.Offset, out _verticalGoalX))
        {
            return;
        }

        int steps = IsVerticalPageCommand(commandId) ? PageStepCount : 1;
        var current = focus;
        bool moved = false;
        for (int i = 0; i < steps; i++)
        {
            if (!TryMoveVerticalStep(editor, current, direction, _verticalGoalX, out var next) ||
                next == current)
            {
                break;
            }

            current = next;
            moved = true;
        }

        if (!moved)
        {
            return;
        }

        if (extend)
        {
            editor.ExtendSelectionTo(current);
        }
        else
        {
            editor.SetCaret(current);
        }

        BringCaretIntoView();
    }

    private bool TryGetLineForPosition(
        EditorViewModel editor,
        DocumentPosition position,
        out RichTextLine line)
    {
        if (editor.TryFindBlock(position.Path, out var block) &&
            block is TextBlockViewModel textBlock &&
            FindLine(textBlock) is { } found)
        {
            line = found;
            return true;
        }

        line = null!;
        return false;
    }

    private bool TryGetCaretSurfaceX(RichTextLine line, int offset, out double x)
    {
        x = 0d;
        var origin = line.TranslatePoint(default, this);
        if (origin is null)
        {
            return false;
        }

        x = origin.Value.X + line.GetCaretRect(offset).X;
        return true;
    }

    private bool TryMoveVerticalStep(
        EditorViewModel editor,
        DocumentPosition position,
        int direction,
        double goalX,
        out DocumentPosition next)
    {
        next = position;
        if (!TryGetLineForPosition(editor, position, out var line))
        {
            return false;
        }

        var origin = line.TranslatePoint(default, this);
        if (origin is null)
        {
            return false;
        }

        double localGoal = goalX - origin.Value.X;
        if (line.TryMoveVertically(position.Offset, direction, ref localGoal, out int newOffset))
        {
            next = new DocumentPosition(position.Path, newOffset);
            return next != position;
        }

        var textBlocks = editor.EnumerateBlocks().OfType<TextBlockViewModel>().ToList();
        int index = -1;
        for (int i = 0; i < textBlocks.Count; i++)
        {
            if (textBlocks[i].Path == position.Path)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return false;
        }

        for (int candidateIndex = index + direction;
             candidateIndex >= 0 && candidateIndex < textBlocks.Count;
             candidateIndex += direction)
        {
            var candidate = textBlocks[candidateIndex];
            var candidateLine = FindLine(candidate);
            if (candidateLine is null)
            {
                continue;
            }

            var candidateOrigin = candidateLine.TranslatePoint(default, this);
            if (candidateOrigin is null)
            {
                continue;
            }

            double localX = goalX - candidateOrigin.Value.X;
            double width = candidateLine.Bounds.Width;
            localX = width > 0d ? Math.Clamp(localX, 0d, width) : Math.Max(0d, localX);
            double height = candidateLine.Bounds.Height;
            double y = direction < 0
                ? (height > 0.5d ? height - 0.5d : Math.Max(0d, height))
                : 0d;
            int offset = candidateLine.GetOffsetFromPoint(new Point(localX, y));
            int length = candidate.Node.Delta?.Length ?? candidateLine.LogicalLength;
            next = new DocumentPosition(candidate.Path, Math.Clamp(offset, 0, length));
            return next != position;
        }

        return false;
    }
}
