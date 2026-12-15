using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingCompositionRangeTests
{
    [Fact]
    public void ConstructorRejectsNegativeStartAndLength()
    {
        var startException = Assert.Throws<ArgumentOutOfRangeException>(
            () => new CompositionRange(new NodePath(0), -1, 2));
        Assert.Equal("Start", startException.ParamName);

        var lengthException = Assert.Throws<ArgumentOutOfRangeException>(
            () => new CompositionRange(new NodePath(0), 0, -1));
        Assert.Equal("Length", lengthException.ParamName);
    }

    [Fact]
    public void PropertiesEndDeconstructionAndEqualityAreConsistent()
    {
        var range = new CompositionRange(new NodePath(0, 1), 2, 3);
        var equal = new CompositionRange(new NodePath(0, 1), 2, 3);

        Assert.Equal(new NodePath(0, 1), range.Path);
        Assert.Equal(2, range.Start);
        Assert.Equal(3, range.Length);
        Assert.Equal(5, range.End);
        Assert.Equal(equal, range);
        Assert.Equal(range.GetHashCode(), equal.GetHashCode());
        Assert.NotEqual(range, new CompositionRange(new NodePath(0, 1), 2, 4));

        var (path, start, length) = range;
        Assert.Equal(new NodePath(0, 1), path);
        Assert.Equal(2, start);
        Assert.Equal(3, length);
        Assert.Contains("/0/1", range.ToString());
    }
}
