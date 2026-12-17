using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// The kind of placement a block drag is currently proposing relative to its resolved target.
/// </summary>
public enum BlockDropIntent
{
    /// <summary>No valid placement is available.</summary>
    None,

    /// <summary>Insert the dragged subtree immediately before the target sibling.</summary>
    Before,

    /// <summary>Insert the dragged subtree immediately after the target sibling.</summary>
    After,

    /// <summary>Append the dragged subtree as the last child of the target parent.</summary>
    Into,
}

/// <summary>
/// Pure geometry and editability snapshot for one realized block row, expressed in the same
/// coordinate space as the pointer used by <see cref="BlockDropResolver"/>. Content bounds
/// describe the row's content slot (including descendants); <see cref="OwnBottom"/> marks the
/// bottom of the block's own line/region so vertical midpoint decisions ignore child rows.
/// </summary>
public readonly record struct BlockDropRow(
    NodePath Path,
    NodePath ParentPath,
    int Index,
    int Depth,
    int ChildCount,
    double RowLeft,
    double RowRight,
    double ContentLeft,
    double ContentWidth,
    double Top,
    double Bottom,
    double OwnBottom,
    bool IsHandleEligible,
    bool IsEditableTarget,
    bool CanAcceptChildren);

/// <summary>
/// Result of resolving a pointer position into a concrete drop placement. <see cref="TargetPath"/>
/// is the block used for Before/After moves or the destination parent for Into moves, and also
/// identifies the row that should render the placement visuals. <see cref="IndentOffset"/> is the
/// offset from the attached row's content left for the resulting destination region (zero for
/// Before/After, one indent step for Into).
/// </summary>
public readonly record struct BlockDropResolution(
    BlockDropIntent Intent,
    NodePath TargetPath,
    NodePath ParentPath,
    int Depth,
    double ContentLeft,
    double ContentWidth,
    double IndentOffset,
    bool HasGuide);

/// <summary>
/// Resolves a drag pointer against realized block rows into a Before, After or Into placement.
/// Drag starts from different grab points (mouse drag handle in the gutter, touch center of the
/// block), so horizontal intent is judged from the dragged block's displacement rather than the
/// raw pointer X. The pointer is normalized to where the dragged content edge would sit using
/// <c>normalizedX = pointerX - (dragStartX - sourceContentLeft)</c>; when the source row is not
/// realized the raw pointer X is used as a fallback. The row is then selected by vertical
/// position plus horizontal content containment of the normalized edge (row bounds include the
/// leading gutter so dragging from a row margin still resolves), preferring the deepest row
/// whose content slot contains the normalized edge. Offset within one indent step stays at the
/// target's own level, offset of at least one full step right requests nesting Into, and offset
/// of at least one full step left outdents to the nearest valid ancestor. Vertical position
/// above or below the selected row's own midpoint chooses Before or After. Invalid placements,
/// self/descendant targets and no-op moves resolve to null so callers can clear the indication
/// instead of performing a surprising move.
/// </summary>
public static class BlockDropResolver
{
    private const double VerticalGapTolerance = 12d;
    private const double Epsilon = 0.5d;

    /// <param name="dragStartX">
    /// Pointer X where the drag began, in the same coordinate space as <paramref name="pointerX"/>
    /// and the row bounds. Combined with the source row's realized content left to remove the
    /// grab offset so a vertical drag from the gutter handle or touch center keeps the dragged
    /// content edge at its original indentation.
    /// </param>
    public static BlockDropResolution? Resolve(
        IReadOnlyList<BlockDropRow> rows,
        NodePath sourcePath,
        double pointerX,
        double pointerY,
        double indentStep,
        double dragStartX)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (sourcePath.IsRoot ||
            rows.Count == 0 ||
            !double.IsFinite(indentStep) ||
            indentStep <= 0d ||
            !double.IsFinite(pointerX) ||
            !double.IsFinite(pointerY))
        {
            return null;
        }

        var normalizedX = pointerX;
        if (double.IsFinite(dragStartX) && FindRow(rows, sourcePath) is { } sourceRow)
        {
            var startOffset = dragStartX - sourceRow.ContentLeft;
            normalizedX = pointerX - startOffset;
        }

        if (!TryFindTargetRow(rows, normalizedX, pointerX, pointerY, out var target))
        {
            return null;
        }

        if (!target.IsEditableTarget)
        {
            return null;
        }

        var offset = normalizedX - target.ContentLeft;
        if (offset >= indentStep)
        {
            return ResolveInto(rows, sourcePath, target, indentStep);
        }

        if (offset <= -indentStep)
        {
            var requestedDepth = ResolveOutdentDepth(rows, target, normalizedX, offset, indentStep);
            return ResolveOutdent(rows, sourcePath, target, requestedDepth, pointerY);
        }

        return ResolveSibling(sourcePath, target, pointerY);
    }

    private static int ResolveOutdentDepth(
        IReadOnlyList<BlockDropRow> rows,
        BlockDropRow target,
        double normalizedX,
        double offset,
        double indentStep)
    {
        var levels = Math.Max(
            1,
            (int)Math.Round(-offset / indentStep, MidpointRounding.AwayFromZero));
        var requestedDepth = Math.Max(0, target.Depth - levels);

        // Real layouts add block padding and marker columns on top of the nominal indent
        // token, so snap to the realized ancestor content left when one is available. This
        // keeps deeply nested lists and paragraphs intuitive while the token still decides
        // whether the normalized edge crossed into outdent territory.
        var bestDepth = -1;
        var bestDistance = double.PositiveInfinity;
        for (var depth = 0; depth < target.Depth; depth++)
        {
            var ancestor = FindRow(rows, TruncatePath(target.Path, depth + 1));
            if (ancestor is null)
            {
                continue;
            }

            var distance = Math.Abs(normalizedX - ancestor.Value.ContentLeft);
            if (distance < bestDistance - Epsilon ||
                (Math.Abs(distance - bestDistance) <= Epsilon && depth > bestDepth))
            {
                bestDepth = depth;
                bestDistance = distance;
            }
        }

        return bestDepth >= 0 ? bestDepth : requestedDepth;
    }

    private static bool TryFindTargetRow(
        IReadOnlyList<BlockDropRow> rows,
        double normalizedX,
        double pointerX,
        double pointerY,
        out BlockDropRow target)
    {
        if (TryFindTargetRowCore(rows, normalizedX, pointerY, out target))
        {
            return true;
        }

        return Math.Abs(pointerX - normalizedX) > Epsilon &&
            TryFindTargetRowCore(rows, pointerX, pointerY, out target);
    }

    private static bool TryFindTargetRowCore(
        IReadOnlyList<BlockDropRow> rows,
        double candidateX,
        double pointerY,
        out BlockDropRow target)
    {
        target = default;
        var found = false;
        var bestContaining = false;
        var bestVerticalDistance = double.PositiveInfinity;
        var bestContentContains = false;
        var bestDepth = -1;
        var bestContentDistance = double.PositiveInfinity;
        var bestArea = double.PositiveInfinity;

        foreach (var row in rows)
        {
            if (!row.IsHandleEligible ||
                candidateX < row.RowLeft - Epsilon ||
                candidateX > row.RowRight + Epsilon)
            {
                continue;
            }

            double verticalDistance;
            if (pointerY < row.Top)
            {
                verticalDistance = row.Top - pointerY;
            }
            else if (pointerY > row.Bottom)
            {
                verticalDistance = pointerY - row.Bottom;
            }
            else
            {
                verticalDistance = 0d;
            }

            var containing = verticalDistance <= Epsilon;
            if (!containing && verticalDistance > VerticalGapTolerance)
            {
                continue;
            }

            var contentContains =
                candidateX >= row.ContentLeft - Epsilon &&
                candidateX <= row.ContentLeft + row.ContentWidth + Epsilon;
            var contentDistance = candidateX < row.ContentLeft
                ? row.ContentLeft - candidateX
                : candidateX > row.ContentLeft + row.ContentWidth
                    ? candidateX - (row.ContentLeft + row.ContentWidth)
                    : 0d;
            var area = Math.Max(0d, row.ContentWidth) * Math.Max(0d, row.Bottom - row.Top);

            var better = !found ||
                (containing && !bestContaining) ||
                (containing == bestContaining &&
                    (verticalDistance < bestVerticalDistance - Epsilon ||
                     (Math.Abs(verticalDistance - bestVerticalDistance) <= Epsilon &&
                      ((contentContains && !bestContentContains) ||
                       (contentContains == bestContentContains &&
                        (row.Depth > bestDepth ||
                         (row.Depth == bestDepth &&
                          (contentDistance < bestContentDistance - Epsilon ||
                           (Math.Abs(contentDistance - bestContentDistance) <= Epsilon &&
                            area < bestArea)))))))));
            if (!better)
            {
                continue;
            }

            found = true;
            bestContaining = containing;
            bestVerticalDistance = verticalDistance;
            bestContentContains = contentContains;
            bestDepth = row.Depth;
            bestContentDistance = contentDistance;
            bestArea = area;
            target = row;
        }

        return found;
    }

    private static BlockDropResolution? ResolveSibling(
        NodePath sourcePath,
        BlockDropRow target,
        double pointerY)
    {
        if (IsInvalidTarget(sourcePath, target.Path))
        {
            return null;
        }

        var before = IsBeforeOwnMidpoint(pointerY, target);
        if (IsNoOpSiblingMove(sourcePath, target.Path, before))
        {
            return null;
        }

        return new BlockDropResolution(
            before ? BlockDropIntent.Before : BlockDropIntent.After,
            target.Path,
            target.ParentPath,
            target.Depth,
            target.ContentLeft,
            target.ContentWidth,
            IndentOffset: 0d,
            HasGuide: false);
    }

    private static BlockDropResolution? ResolveInto(
        IReadOnlyList<BlockDropRow> rows,
        NodePath sourcePath,
        BlockDropRow target,
        double indentStep)
    {
        if (IsInvalidTarget(sourcePath, target.Path) || !target.CanAcceptChildren)
        {
            return null;
        }

        if (sourcePath.Parent is { } sourceParent &&
            sourceParent == target.Path &&
            sourcePath.Segments[^1] == target.ChildCount - 1)
        {
            return null;
        }

        var childIndent = indentStep;
        foreach (var row in rows)
        {
            if (row.ParentPath == target.Path && row.Depth == target.Depth + 1)
            {
                var realizedIndent = row.ContentLeft - target.ContentLeft;
                if (realizedIndent > Epsilon)
                {
                    childIndent = realizedIndent;
                    break;
                }
            }
        }

        return new BlockDropResolution(
            BlockDropIntent.Into,
            target.Path,
            target.Path,
            target.Depth + 1,
            target.ContentLeft + childIndent,
            Math.Max(0d, target.ContentWidth - childIndent),
            childIndent,
            HasGuide: true);
    }

    private static BlockDropResolution? ResolveOutdent(
        IReadOnlyList<BlockDropRow> rows,
        NodePath sourcePath,
        BlockDropRow target,
        int requestedDepth,
        double pointerY)
    {
        for (var depth = requestedDepth; depth >= 0; depth--)
        {
            var ancestorPath = TruncatePath(target.Path, depth + 1);
            if (ancestorPath == sourcePath || sourcePath.IsAncestorOf(ancestorPath))
            {
                return null;
            }

            var ancestor = FindRow(rows, ancestorPath);
            if (ancestor is null ||
                !ancestor.Value.IsHandleEligible ||
                !ancestor.Value.IsEditableTarget)
            {
                continue;
            }

            var chosen = ancestor.Value;
            var before = IsBeforeOwnMidpoint(pointerY, chosen);
            if (IsNoOpSiblingMove(sourcePath, chosen.Path, before))
            {
                return null;
            }

            return new BlockDropResolution(
                before ? BlockDropIntent.Before : BlockDropIntent.After,
                chosen.Path,
                chosen.ParentPath,
                chosen.Depth,
                chosen.ContentLeft,
                chosen.ContentWidth,
                IndentOffset: 0d,
                HasGuide: false);
        }

        return null;
    }

    private static bool IsBeforeOwnMidpoint(double pointerY, BlockDropRow row)
    {
        var ownBottom = row.OwnBottom > row.Top ? row.OwnBottom : row.Bottom;
        return pointerY < (row.Top + ownBottom) / 2d;
    }

    private static bool IsInvalidTarget(NodePath sourcePath, NodePath targetPath)
    {
        return targetPath.IsRoot ||
            targetPath == sourcePath ||
            sourcePath.IsAncestorOf(targetPath);
    }

    private static bool IsNoOpSiblingMove(NodePath sourcePath, NodePath targetPath, bool before)
    {
        var sourceParent = sourcePath.Parent;
        var targetParent = targetPath.Parent;
        if (!sourceParent.HasValue ||
            !targetParent.HasValue ||
            sourceParent.Value != targetParent.Value)
        {
            return false;
        }

        var sourceIndex = sourcePath.Segments[^1];
        var targetIndex = targetPath.Segments[^1];
        return before
            ? sourceIndex + 1 == targetIndex
            : sourceIndex == targetIndex + 1;
    }

    private static BlockDropRow? FindRow(IReadOnlyList<BlockDropRow> rows, NodePath path)
    {
        foreach (var row in rows)
        {
            if (row.Path == path)
            {
                return row;
            }
        }

        return null;
    }

    private static NodePath TruncatePath(NodePath path, int segmentCount)
    {
        if (segmentCount <= 0)
        {
            return NodePath.Root;
        }

        if (path.Count <= segmentCount)
        {
            return path;
        }

        var segments = new int[segmentCount];
        for (var i = 0; i < segmentCount; i++)
        {
            segments[i] = path.Segments[i];
        }

        return new NodePath(segments);
    }
}
