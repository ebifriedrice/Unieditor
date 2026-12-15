using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingDocumentPositionTests
{
    [Fact]
    public void ConstructorRejectsNegativeOffsets()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => new DocumentPosition(new NodePath(0), -1));
        Assert.Equal("Offset", exception.ParamName);
    }

    [Fact]
    public void PositionsCompareByPathThenOffset()
    {
        var positions = new[]
        {
            new DocumentPosition(new NodePath(1), 0),
            new DocumentPosition(new NodePath(0), 3),
            new DocumentPosition(NodePath.Root, 0),
            new DocumentPosition(new NodePath(0, 0), 0),
            new DocumentPosition(new NodePath(0), 1),
        };

        Array.Sort(positions);

        Assert.Equal(
            [
                new DocumentPosition(NodePath.Root, 0),
                new DocumentPosition(new NodePath(0), 1),
                new DocumentPosition(new NodePath(0), 3),
                new DocumentPosition(new NodePath(0, 0), 0),
                new DocumentPosition(new NodePath(1), 0),
            ],
            positions);
    }

    [Fact]
    public void ComparisonOperatorsFollowCompareTo()
    {
        var earlier = new DocumentPosition(new NodePath(0), 2);
        var later = new DocumentPosition(new NodePath(0), 4);
        var nextBlock = new DocumentPosition(new NodePath(1), 0);

        Assert.True(earlier < later);
        Assert.True(earlier <= later);
        Assert.True(later > earlier);
        Assert.True(later >= earlier);
        Assert.True(earlier <= new DocumentPosition(new NodePath(0), 2));
        Assert.True(later < nextBlock);
        Assert.Equal(-1, earlier.CompareTo(later));
        Assert.Equal(0, earlier.CompareTo(new DocumentPosition(new NodePath(0), 2)));
        Assert.Equal(1, later.CompareTo(earlier));
    }

    [Fact]
    public void EqualityDeconstructionAndToStringAreReadable()
    {
        var position = new DocumentPosition(new NodePath(0, 2), 5);
        var equal = new DocumentPosition(new NodePath(0, 2), 5);

        Assert.Equal(equal, position);
        Assert.True(position == equal);
        Assert.False(position != equal);
        Assert.Equal(position.GetHashCode(), equal.GetHashCode());

        var (path, offset) = position;
        Assert.Equal(new NodePath(0, 2), path);
        Assert.Equal(5, offset);

        Assert.Contains("/0/2", position.ToString());
        Assert.Contains("5", position.ToString());
        Assert.Equal("/", NodePath.Root.ToString());
    }
}
