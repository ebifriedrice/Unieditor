using Unieditor.Core.Documents;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class BlockDropResolverTests
{
    private const double Indent = 32d;

    private static BlockDropRow Row(
        int[] path,
        double contentLeft,
        double top,
        double height,
        double ownHeight = -1d,
        int childCount = 0,
        double width = 700d,
        bool handleEligible = true,
        bool editable = true,
        bool canAcceptChildren = true)
    {
        var nodePath = new NodePath(path);
        return new BlockDropRow(
            nodePath,
            nodePath.Parent ?? NodePath.Root,
            path[^1],
            path.Length - 1,
            childCount,
            contentLeft - 52d,
            contentLeft + width,
            contentLeft,
            width,
            top,
            top + height,
            top + (ownHeight < 0d ? height : ownHeight),
            handleEligible,
            editable,
            canAcceptChildren);
    }

    private static List<BlockDropRow> NestedRows()
    {
        return
        [
            Row([0], 100d, 0d, 100d, ownHeight: 32d, childCount: 1),
            Row([0, 0], 132d, 32d, 68d, ownHeight: 32d, childCount: 1, width: 668d),
            Row([0, 0, 0], 164d, 64d, 32d, width: 636d),
            Row([1], 100d, 100d, 32d),
            Row([2], 100d, 132d, 32d),
        ];
    }

    private static NodePath Path(params int[] segments) => new(segments);

    [Fact]
    public void SameLevelPointerResolvesBeforeAndAfterByOwnMidpoint()
    {
        var rows = NestedRows();
        var source = Path(0, 0, 0);

        var before = BlockDropResolver.Resolve(rows, source, pointerX: 104d, pointerY: 108d, Indent);
        Assert.NotNull(before);
        Assert.Equal(BlockDropIntent.Before, before.Value.Intent);
        Assert.Equal(Path(1), before.Value.TargetPath);
        Assert.Equal(NodePath.Root, before.Value.ParentPath);
        Assert.Equal(0, before.Value.Depth);
        Assert.Equal(100d, before.Value.ContentLeft);
        Assert.Equal(700d, before.Value.ContentWidth);
        Assert.Equal(0d, before.Value.IndentOffset);
        Assert.False(before.Value.HasGuide);

        var after = BlockDropResolver.Resolve(rows, source, pointerX: 104d, pointerY: 126d, Indent);
        Assert.NotNull(after);
        Assert.Equal(BlockDropIntent.After, after.Value.Intent);
        Assert.Equal(Path(1), after.Value.TargetPath);
    }

    [Fact]
    public void DraggingRightOfHalfIndentRequestsIntoAndChildGeometry()
    {
        var rows = NestedRows();
        var source = Path(1);

        var exactHalf = BlockDropResolver.Resolve(rows, source, 116d, 10d, Indent);
        Assert.NotNull(exactHalf);
        Assert.Equal(BlockDropIntent.Into, exactHalf.Value.Intent);
        Assert.Equal(Path(0), exactHalf.Value.TargetPath);
        Assert.Equal(Path(0), exactHalf.Value.ParentPath);
        Assert.Equal(1, exactHalf.Value.Depth);
        Assert.Equal(132d, exactHalf.Value.ContentLeft);
        Assert.Equal(668d, exactHalf.Value.ContentWidth);
        Assert.Equal(Indent, exactHalf.Value.IndentOffset);
        Assert.True(exactHalf.Value.HasGuide);

        var customStep = BlockDropResolver.Resolve(rows, Path(0, 0, 0), 120d, 112d, 20d);
        Assert.NotNull(customStep);
        Assert.Equal(BlockDropIntent.Into, customStep.Value.Intent);
        Assert.Equal(Path(1), customStep.Value.TargetPath);
        Assert.Equal(120d, customStep.Value.ContentLeft);
        Assert.Equal(680d, customStep.Value.ContentWidth);
        Assert.Equal(20d, customStep.Value.IndentOffset);

        var justInsideBand = BlockDropResolver.Resolve(rows, source, 115.9d, 10d, Indent);
        Assert.NotNull(justInsideBand);
        Assert.NotEqual(BlockDropIntent.Into, justInsideBand.Value.Intent);
    }

    [Fact]
    public void IntoRequiresTargetThatAcceptsChildrenAndNoOpIsRejected()
    {
        var rows = NestedRows();
        var leafRows = new List<BlockDropRow>
        {
            Row([0], 100d, 0d, 32d, canAcceptChildren: false),
            Row([1], 100d, 32d, 32d),
        };

        Assert.Null(BlockDropResolver.Resolve(leafRows, Path(1), 116d, 10d, Indent));
        Assert.Null(BlockDropResolver.Resolve(rows, Path(0, 0, 0), 164d, 40d, Indent));
    }

    [Fact]
    public void IntoAppendsWhenSourceIsNotAlreadyLastChild()
    {
        var rows = new List<BlockDropRow>
        {
            Row([0], 100d, 0d, 80d, ownHeight: 32d, childCount: 2),
            Row([0, 0], 132d, 32d, 32d),
            Row([0, 1], 132d, 64d, 16d),
        };

        var resolution = BlockDropResolver.Resolve(rows, Path(0, 0), 140d, 10d, Indent);
        Assert.NotNull(resolution);
        Assert.Equal(BlockDropIntent.Into, resolution.Value.Intent);
        Assert.Equal(Path(0), resolution.Value.TargetPath);
        Assert.Equal(1, resolution.Value.Depth);
    }

    [Fact]
    public void DraggingLeftOutdentsToAncestorLevelAndClampsAtTop()
    {
        var rows = NestedRows();
        var source = Path(2);

        var oneLevel = BlockDropResolver.Resolve(rows, source, 132d, 70d, Indent);
        Assert.NotNull(oneLevel);
        Assert.Equal(BlockDropIntent.After, oneLevel.Value.Intent);
        Assert.Equal(Path(0, 0), oneLevel.Value.TargetPath);
        Assert.Equal(Path(0), oneLevel.Value.ParentPath);
        Assert.Equal(1, oneLevel.Value.Depth);
        Assert.Equal(132d, oneLevel.Value.ContentLeft);
        Assert.Equal(668d, oneLevel.Value.ContentWidth);
        Assert.Equal(0d, oneLevel.Value.IndentOffset);
        Assert.False(oneLevel.Value.HasGuide);

        var twoLevels = BlockDropResolver.Resolve(rows, source, 100d, 70d, Indent);
        Assert.NotNull(twoLevels);
        Assert.Equal(BlockDropIntent.After, twoLevels.Value.Intent);
        Assert.Equal(Path(0), twoLevels.Value.TargetPath);
        Assert.Equal(NodePath.Root, twoLevels.Value.ParentPath);
        Assert.Equal(0, twoLevels.Value.Depth);
        Assert.Equal(100d, twoLevels.Value.ContentLeft);

        var clamped = BlockDropResolver.Resolve(rows, source, 48d, 112d, Indent);
        Assert.NotNull(clamped);
        Assert.Equal(BlockDropIntent.Before, clamped.Value.Intent);
        Assert.Equal(Path(1), clamped.Value.TargetPath);
        Assert.Equal(0, clamped.Value.Depth);
    }

    [Fact]
    public void OutdentSkipsStructuralAncestorsToNearestValidLevel()
    {
        var rows = new List<BlockDropRow>
        {
            Row([0], 100d, 0d, 100d, ownHeight: 32d, childCount: 1),
            Row([0, 0], 132d, 32d, 68d, ownHeight: 32d, childCount: 1, handleEligible: false),
            Row([0, 0, 0], 164d, 64d, 32d),
        };

        var resolution = BlockDropResolver.Resolve(rows, Path(2), 132d, 70d, Indent);
        Assert.NotNull(resolution);
        Assert.Equal(BlockDropIntent.After, resolution.Value.Intent);
        Assert.Equal(Path(0), resolution.Value.TargetPath);
        Assert.Equal(0, resolution.Value.Depth);
    }

    [Fact]
    public void SelfDescendantAndNoOpPlacementsResolveToNull()
    {
        var rows = NestedRows();

        Assert.Null(BlockDropResolver.Resolve(rows, Path(0, 0, 0), 168d, 70d, Indent));
        Assert.Null(BlockDropResolver.Resolve(rows, Path(0, 0), 168d, 70d, Indent));
        Assert.Null(BlockDropResolver.Resolve(rows, Path(0, 0), 132d, 70d, Indent));
        Assert.Null(BlockDropResolver.Resolve(rows, Path(0), 168d, 70d, Indent));

        var siblings = new List<BlockDropRow>
        {
            Row([2], 100d, 0d, 32d),
            Row([3], 100d, 32d, 32d),
        };
        Assert.Null(BlockDropResolver.Resolve(siblings, Path(3), 104d, 26d, Indent));
        Assert.Null(BlockDropResolver.Resolve(siblings, Path(2), 104d, 40d, Indent));
        Assert.NotNull(BlockDropResolver.Resolve(siblings, Path(3), 104d, 8d, Indent));
    }

    [Fact]
    public void PointerOutsideRowsOrNonEditableTargetsClearsResolution()
    {
        var rows = NestedRows();

        Assert.Null(BlockDropResolver.Resolve(rows, Path(1), 900d, 10d, Indent));
        Assert.Null(BlockDropResolver.Resolve(rows, Path(1), 104d, 200d, Indent));
        Assert.Null(BlockDropResolver.Resolve(rows, Path(1), 104d, 10d, 0d));
        Assert.Null(BlockDropResolver.Resolve(rows, NodePath.Root, 104d, 10d, Indent));
        Assert.Null(BlockDropResolver.Resolve(Array.Empty<BlockDropRow>(), Path(1), 104d, 10d, Indent));

        var nonEditable = new List<BlockDropRow>
        {
            Row([0], 100d, 0d, 32d, editable: false),
            Row([1], 100d, 32d, 32d),
        };
        Assert.Null(BlockDropResolver.Resolve(nonEditable, Path(1), 104d, 10d, Indent));
    }

    [Fact]
    public void IntoUsesRealizedChildIndentWhenChildrenExist()
    {
        var rows = new List<BlockDropRow>
        {
            Row([0], 100d, 0d, 72d, ownHeight: 32d, childCount: 1),
            Row([0, 0], 138d, 32d, 40d, width: 662d),
            Row([1], 100d, 72d, 32d),
        };

        var resolution = BlockDropResolver.Resolve(rows, Path(1), 140d, 10d, Indent);
        Assert.NotNull(resolution);
        Assert.Equal(BlockDropIntent.Into, resolution.Value.Intent);
        Assert.Equal(138d, resolution.Value.ContentLeft);
        Assert.Equal(662d, resolution.Value.ContentWidth);
        Assert.Equal(38d, resolution.Value.IndentOffset);
        Assert.True(resolution.Value.HasGuide);
    }

    [Fact]
    public void OutdentSnapsToNearestRealizedAncestorContentLeft()
    {
        var rows = new List<BlockDropRow>
        {
            Row([0], 0d, 0d, 120d, ownHeight: 32d, childCount: 1, width: 700d),
            Row([0, 0], 64d, 32d, 60d, ownHeight: 32d, childCount: 1, width: 636d),
            Row([0, 0, 0], 128d, 64d, 32d, width: 572d),
            Row([1], 0d, 120d, 32d),
        };

        var intermediate = BlockDropResolver.Resolve(rows, Path(5), 76d, 70d, Indent);
        Assert.NotNull(intermediate);
        Assert.Equal(BlockDropIntent.After, intermediate.Value.Intent);
        Assert.Equal(Path(0, 0), intermediate.Value.TargetPath);
        Assert.Equal(1, intermediate.Value.Depth);
        Assert.Equal(64d, intermediate.Value.ContentLeft);

        var outer = BlockDropResolver.Resolve(rows, Path(5), 4d, 70d, Indent);
        Assert.NotNull(outer);
        Assert.Equal(BlockDropIntent.After, outer.Value.Intent);
        Assert.Equal(Path(0), outer.Value.TargetPath);
        Assert.Equal(0, outer.Value.Depth);
        Assert.Equal(0d, outer.Value.ContentLeft);
    }

    [Fact]
    public void PointerInLeadingGutterOrGapBetweenRowsStillTargetsRow()
    {
        var rows = NestedRows();

        var gutter = BlockDropResolver.Resolve(rows, Path(1), 60d, 10d, Indent);
        Assert.NotNull(gutter);
        Assert.Equal(Path(0), gutter.Value.TargetPath);
        Assert.Equal(BlockDropIntent.Before, gutter.Value.Intent);

        var spacedRows = new List<BlockDropRow>
        {
            Row([0], 100d, 0d, 20d),
            Row([1], 100d, 32d, 20d),
        };
        var gap = BlockDropResolver.Resolve(spacedRows, Path(2), 104d, 29d, Indent);
        Assert.NotNull(gap);
        Assert.Equal(Path(1), gap.Value.TargetPath);
    }
}
