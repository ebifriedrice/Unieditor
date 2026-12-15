using Unieditor.Core.Documents;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class NodePathTests
{
    [Fact]
    public void RootIsEmptyAndAppendBuildsSegments()
    {
        var root = NodePath.Root;

        Assert.True(root.IsRoot);
        Assert.Equal(0, root.Count);
        Assert.Empty(root.Segments);
        Assert.Null(root.Parent);
        Assert.Equal("/", root.ToString());

        var path = root.Append(2).Append(0).Append(5);
        Assert.False(path.IsRoot);
        Assert.Equal(3, path.Count);
        Assert.Equal([2, 0, 5], path.Segments);
        Assert.Equal("/2/0/5", path.ToString());
        Assert.Equal([2, 0], path.Parent!.Value.Segments);
        Assert.Equal([2], path.Parent!.Value.Parent!.Value.Segments);
        Assert.True(path.Parent!.Value.Parent!.Value.Parent!.Value.IsRoot);
    }

    [Fact]
    public void SegmentsCannotBeNegativeAndInputArrayIsCopied()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NodePath(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => NodePath.Root.Append(-2));

        var source = new[] { 1, 2 };
        var path = new NodePath(source);
        source[0] = 9;
        Assert.Equal([1, 2], path.Segments);
    }

    [Fact]
    public void EqualityIsStructural()
    {
        var left = new NodePath(1, 2, 3);
        var right = NodePath.Root.Append(1).Append(2).Append(3);

        Assert.Equal(left, right);
        Assert.True(left == right);
        Assert.False(left != right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.NotEqual(left, new NodePath(1, 2));
        Assert.Equal(NodePath.Root, new NodePath());
    }

    [Fact]
    public void ComparisonFollowsDocumentOrderWithPrefixesFirst()
    {
        var paths = new[]
        {
            new NodePath(1),
            new NodePath(0, 2),
            NodePath.Root,
            new NodePath(0),
            new NodePath(0, 1),
            new NodePath(0, 1, 0),
            new NodePath(2),
        };

        Array.Sort(paths);

        Assert.Equal(
            [
                NodePath.Root,
                new NodePath(0),
                new NodePath(0, 1),
                new NodePath(0, 1, 0),
                new NodePath(0, 2),
                new NodePath(1),
                new NodePath(2),
            ],
            paths);

        Assert.True(new NodePath(0) < new NodePath(0, 1));
        Assert.True(new NodePath(0, 1) < new NodePath(0, 2));
        Assert.True(new NodePath(0, 2) < new NodePath(1));
        Assert.True(new NodePath(2) > new NodePath(1, 9));
    }

    [Fact]
    public void IsAncestorOfIsStrictAndPrefixBased()
    {
        var root = NodePath.Root;
        var path = new NodePath(1, 2);
        var child = new NodePath(1, 2, 3);
        var sibling = new NodePath(1, 3);

        Assert.True(root.IsAncestorOf(path));
        Assert.True(path.IsAncestorOf(child));
        Assert.False(path.IsAncestorOf(path));
        Assert.False(root.IsAncestorOf(root));
        Assert.False(sibling.IsAncestorOf(child));
        Assert.False(child.IsAncestorOf(path));
    }
}
