using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Unieditor.Core.Documents;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    /// <summary>
    /// Returns the realized, visible bounds of <paramref name="block"/> in surface
    /// coordinates. Layout is updated first when the surface is attached so freshly realized
    /// blocks report arranged bounds; detached or unrealized blocks return false.
    /// </summary>
    public bool TryGetBlockBounds(BlockViewModel block, out Rect boundsInSurface)
    {
        return TryGetBlockBoundsCore(block, ensureLayoutPass: true, out boundsInSurface);
    }

    /// <summary>
    /// Returns the current arranged bounds of <paramref name="block"/> without forcing a
    /// layout pass. Used by drag targeting while scroll or layout notifications are in flight
    /// so querying geometry cannot re-enter layout.
    /// </summary>
    internal bool TryGetBlockBoundsCurrent(BlockViewModel block, out Rect boundsInSurface)
    {
        return TryGetBlockBoundsCore(block, ensureLayoutPass: false, out boundsInSurface);
    }

    private bool TryGetBlockBoundsCore(
        BlockViewModel block,
        bool ensureLayoutPass,
        out Rect boundsInSurface)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (ensureLayoutPass)
        {
            EnsureLayoutPass();
        }

        boundsInSurface = default;
        var view = FindBlockView(block);
        if (view is null ||
            !view.IsEffectivelyVisible ||
            view.Bounds.Width <= 0d ||
            view.Bounds.Height <= 0d)
        {
            return false;
        }

        return TryTransformRect(new Rect(view.Bounds.Size), view, out boundsInSurface);
    }

    /// <summary>
    /// Returns the realized bounds of the first text line belonging to <paramref name="block"/>
    /// (its own line for text blocks, or the first descendant line for containers such as
    /// tables). The top edge excludes heading/list wrapper spacing so gutter handles can align
    /// with the first text line like Notion. Blocks without any realized text line return false.
    /// </summary>
    public bool TryGetBlockFirstLineBounds(BlockViewModel block, out Rect boundsInSurface)
    {
        ArgumentNullException.ThrowIfNull(block);
        EnsureLayoutPass();
        boundsInSurface = default;
        var found = false;
        foreach (var (line, candidate) in EnumerateRealizedLines())
        {
            if (candidate.Path != block.Path && !block.Path.IsAncestorOf(candidate.Path))
            {
                continue;
            }

            if (!line.IsEffectivelyVisible ||
                line.Bounds.Width <= 0d ||
                line.Bounds.Height <= 0d ||
                !TryTransformRect(new Rect(line.Bounds.Size), line, out var candidateBounds))
            {
                continue;
            }

            if (!found ||
                candidateBounds.Top < boundsInSurface.Top - 0.5d ||
                (Math.Abs(candidateBounds.Top - boundsInSurface.Top) <= 0.5d &&
                 candidateBounds.Left < boundsInSurface.Left))
            {
                boundsInSurface = candidateBounds;
                found = true;
            }
        }

        return found;
    }

    /// <summary>
    /// Returns the innermost handle-eligible block under <paramref name="pointInSurface"/>.
    /// Nested child blocks have greater depth and win over their parents; structural column
    /// containers are skipped so their child blocks answer for the pointer instead. Returns
    /// null outside the surface, between blocks, or when only container views are hit.
    /// </summary>
    public BlockViewModel? HitTestBlock(Point pointInSurface)
    {
        EnsureLayoutPass();
        if (Bounds.Width <= 0d ||
            Bounds.Height <= 0d ||
            !new Rect(Bounds.Size).Contains(pointInSurface))
        {
            return null;
        }

        BlockViewModel? best = null;
        var bestDepth = -1;
        var bestArea = double.PositiveInfinity;
        foreach (var view in EnumerateRealizedBlockViews())
        {
            if (view.DataContext is not BlockViewModel block ||
                !IsHandleEligible(block) ||
                !TryGetViewBounds(view, out var bounds) ||
                !bounds.Contains(pointInSurface))
            {
                continue;
            }

            var area = bounds.Width * bounds.Height;
            if (block.Depth > bestDepth ||
                (block.Depth == bestDepth && area < bestArea))
            {
                best = block;
                bestDepth = block.Depth;
                bestArea = area;
            }
        }

        return best;
    }

    /// <summary>
    /// Returns the innermost realized block under <paramref name="pointInSurface"/> for touch
    /// long-press and word selection, including blocks nested inside table cells even though
    /// those blocks are not handle-eligible for gutter actions or block dragging. Structural
    /// column and cell containers are skipped; an area with no deeper block resolves to its
    /// enclosing table block.
    /// </summary>
    internal BlockViewModel? HitTestTouchBlock(Point pointInSurface)
    {
        EnsureLayoutPass();
        if (Bounds.Width <= 0d ||
            Bounds.Height <= 0d ||
            !new Rect(Bounds.Size).Contains(pointInSurface))
        {
            return null;
        }

        BlockViewModel? best = null;
        var bestDepth = -1;
        var bestArea = double.PositiveInfinity;
        foreach (var view in EnumerateRealizedBlockViews())
        {
            if (view.DataContext is not BlockViewModel block ||
                block is ColumnBlockViewModel or ColumnListBlockViewModel or TableCellBlockViewModel ||
                !TryGetViewBounds(view, out var bounds) ||
                !bounds.Contains(pointInSurface))
            {
                continue;
            }

            var area = bounds.Width * bounds.Height;
            if (block.Depth > bestDepth ||
                (block.Depth == bestDepth && area < bestArea))
            {
                best = block;
                bestDepth = block.Depth;
                bestArea = area;
            }
        }

        return best;
    }

    /// <summary>
    /// Enumerates every realized, visible block view with its bounds transformed into surface
    /// coordinates. The list includes structural containers and is refreshed from the current
    /// arranged visual tree on each call; drag targeting filters containers and resolves
    /// innermost blocks with <see cref="HitTestBlock"/> semantics.
    /// </summary>
    public IEnumerable<(BlockViewModel Block, Rect BoundsInSurface)> EnumerateRealizedBlockBounds()
    {
        EnsureLayoutPass();
        var results = new List<(BlockViewModel, Rect)>();
        foreach (var view in EnumerateRealizedBlockViews())
        {
            if (view.DataContext is BlockViewModel block &&
                TryGetViewBounds(view, out var bounds))
            {
                results.Add((block, bounds));
            }
        }

        return results;
    }

    private IEnumerable<Control> EnumerateRealizedBlockViews()
    {
        foreach (var descendant in this.GetVisualDescendants())
        {
            if (descendant is Control control &&
                control.Classes.Contains("block-view") &&
                control.DataContext is BlockViewModel)
            {
                yield return control;
            }
        }
    }

    private bool TryGetViewBounds(Control view, out Rect boundsInSurface)
    {
        boundsInSurface = default;
        if (!view.IsEffectivelyVisible ||
            view.Bounds.Width <= 0d ||
            view.Bounds.Height <= 0d)
        {
            return false;
        }

        return TryTransformRect(new Rect(view.Bounds.Size), view, out boundsInSurface);
    }

    internal static bool IsHandleEligible(BlockViewModel block)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (block is ColumnBlockViewModel or ColumnListBlockViewModel or TableCellBlockViewModel)
        {
            return false;
        }

        if (!block.Path.IsRoot &&
            TableLayout.TryGetTablePosition(block.Editor.State.Document, block.Path, out _))
        {
            return false;
        }

        return true;
    }
}
