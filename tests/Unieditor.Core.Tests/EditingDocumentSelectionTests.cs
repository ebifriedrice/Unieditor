using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingDocumentSelectionTests
{
    [Fact]
    public void ReversedEndpointsNormalizeDeterministically()
    {
        var path = new NodePath(0);
        var start = new DocumentPosition(path, 5);
        var end = new DocumentPosition(path, 2);

        var selection = new DocumentSelection(start, end);
        Assert.Equal(end, selection.Start);
        Assert.Equal(start, selection.End);

        var fromOffsets = new DocumentSelection(path, 5, 2);
        Assert.Equal(end, fromOffsets.Start);
        Assert.Equal(start, fromOffsets.End);

        var created = DocumentSelection.Create(path, 5, 2);
        Assert.Equal(fromOffsets, created);
        Assert.Equal(fromOffsets.GetHashCode(), created.GetHashCode());
    }

    [Fact]
    public void CrossPathEndpointsNormalizeByDocumentOrder()
    {
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(1), 2),
            new DocumentPosition(new NodePath(0), 4));

        Assert.Equal(new NodePath(0), selection.Start.Path);
        Assert.Equal(4, selection.Start.Offset);
        Assert.Equal(new NodePath(1), selection.End.Path);
        Assert.Equal(2, selection.End.Offset);
        Assert.False(selection.IsCollapsed);
    }

    [Fact]
    public void CollapsedSelectionReportsZeroLengthAndContainsItsPosition()
    {
        var position = new DocumentPosition(new NodePath(1), 3);
        var selection = DocumentSelection.Collapsed(position);

        Assert.True(selection.IsCollapsed);
        Assert.Equal(0, selection.Length);
        Assert.Equal(position, selection.Start);
        Assert.Equal(position, selection.End);
        Assert.True(selection.Contains(position));
        Assert.False(selection.Contains(new DocumentPosition(new NodePath(1), 4)));
    }

    [Fact]
    public void SamePathLengthAndContainsCoverInclusiveEndpoints()
    {
        var path = new NodePath(0);
        var selection = new DocumentSelection(path, 2, 6);

        Assert.False(selection.IsCollapsed);
        Assert.Equal(4, selection.Length);
        Assert.True(selection.Contains(new DocumentPosition(path, 2)));
        Assert.True(selection.Contains(new DocumentPosition(path, 6)));
        Assert.True(selection.Contains(new DocumentPosition(path, 4)));
        Assert.False(selection.Contains(new DocumentPosition(path, 1)));
        Assert.False(selection.Contains(new DocumentPosition(path, 7)));
        Assert.True(selection.Contains(new DocumentSelection(path, 3, 5)));
        Assert.False(selection.Contains(new DocumentSelection(path, 1, 3)));
    }

    [Fact]
    public void LengthIsNotDefinedAcrossPaths()
    {
        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 0),
            new DocumentPosition(new NodePath(1), 2));

        Assert.Throws<InvalidOperationException>(() => _ = selection.Length);
        Assert.Throws<ArgumentNullException>(() => selection.Contains((DocumentSelection)null!));
    }

    [Fact]
    public void InvalidOffsetsAreRejectedDuringCreation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DocumentSelection.Create(new NodePath(0), -1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new DocumentSelection(new NodePath(0), 0, -1));
    }

    [Fact]
    public void EqualityAndToStringReflectNormalizedRange()
    {
        var path = new NodePath(0);
        var first = new DocumentSelection(path, 4, 1);
        var second = new DocumentSelection(path, 1, 4);

        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.False(first != second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Equal("/0:1-/0:4", first.ToString());
        Assert.Equal("/0:1", DocumentSelection.Collapsed(new DocumentPosition(path, 1)).ToString());
    }
}
