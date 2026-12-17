using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ColumnLayoutTests
{
    private static Node Column(XmlValue? width = null, string? id = null)
    {
        var attributes = width is null
            ? Attributes.Empty
            : Attributes.Empty.Set(AttributeKeys.ColumnWidth, width);
        return new Node(
            BlockTypes.Column,
            attributes,
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.Empty)],
            id: id);
    }

    private static Node ColumnList(params Node[] columns)
    {
        return new Node(BlockTypes.ColumnList, children: columns);
    }

    [Fact]
    public void ResolveWidthsNormalizesStoredSharesToSumToOne()
    {
        var list = ColumnList(Column(XmlValue.From(1)), Column(XmlValue.From(3)));

        var widths = ColumnLayout.ResolveWidths(list);

        Assert.Equal(2, widths.Count);
        Assert.Equal(0.25d, widths[0], 10);
        Assert.Equal(0.75d, widths[1], 10);
        Assert.Equal(1d, widths.Sum(), 10);

        var three = ColumnLayout.ResolveWidths(ColumnList(
            Column(XmlValue.From(0.1d)),
            Column(XmlValue.From(0.2d)),
            Column(XmlValue.From(0.7d))));
        Assert.Equal(3, three.Count);
        Assert.Equal(0.1d, three[0], 10);
        Assert.Equal(0.2d, three[1], 10);
        Assert.Equal(0.7d, three[2], 10);
    }

    [Fact]
    public void ResolveWidthsAcceptsNumericXmlValueRepresentations()
    {
        var integer = ColumnList(Column(XmlValue.From(2)), Column(XmlValue.From(2)));
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(integer));

        var floating = ColumnList(Column(XmlValue.From(0.25f)), Column(XmlValue.From(0.75f)));
        Assert.Equal(0.25d, ColumnLayout.ResolveWidths(floating)[0], 6);
        Assert.Equal(0.75d, ColumnLayout.ResolveWidths(floating)[1], 6);

        var parsed = NodeFromXml("""<column-list><column width="1"/><column width="3"/></column-list>""");
        var parsedWidths = ColumnLayout.ResolveWidths(parsed);
        Assert.Equal(0.25d, parsedWidths[0], 10);
        Assert.Equal(0.75d, parsedWidths[1], 10);
    }

    [Fact]
    public void ResolveWidthsFallsBackToEqualSharesWhenWidthsAreMissingOrMalformed()
    {
        Assert.Empty(ColumnLayout.ResolveWidths(null));
        Assert.Empty(ColumnLayout.ResolveWidths(ColumnList()));
        Assert.Equal(new[] { 1d }, ColumnLayout.ResolveWidths(ColumnList(Column(XmlValue.From(2)))));

        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(ColumnList(Column(), Column())));
        Assert.Equal(
            new[] { 0.5d, 0.5d },
            ColumnLayout.ResolveWidths(ColumnList(Column(XmlValue.From(2)), Column())));
        Assert.Equal(
            new[] { 0.5d, 0.5d },
            ColumnLayout.ResolveWidths(ColumnList(Column(XmlValue.From("0.75")), Column(XmlValue.From(0.25d)))));
        Assert.Equal(
            new[] { 0.5d, 0.5d },
            ColumnLayout.ResolveWidths(ColumnList(Column(XmlValue.From(0)), Column(XmlValue.From(1)))));
        Assert.Equal(
            new[] { 0.5d, 0.5d },
            ColumnLayout.ResolveWidths(ColumnList(Column(XmlValue.From(-2)), Column(XmlValue.From(3)))));
        Assert.Equal(
            new[] { 0.5d, 0.5d },
            ColumnLayout.ResolveWidths(ColumnList(Column(XmlValue.From(true)), Column(XmlValue.From(1)))));
    }

    [Fact]
    public void ResolveWidthsFallsBackWhenNodeShapeOrColumnTypesAreInvalid()
    {
        var wrongType = new Node(
            BlockTypes.Page,
            children: [Column(XmlValue.From(1)), Column(XmlValue.From(3))]);
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(wrongType));

        var nonColumnChild = new Node(
            BlockTypes.ColumnList,
            children:
            [
                Column(XmlValue.From(1)),
                new Node(BlockTypes.Paragraph, Attributes.Empty.Set(AttributeKeys.ColumnWidth, XmlValue.From(3)), delta: TextDelta.Empty),
            ]);
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.ResolveWidths(nonColumnChild));

        var three = ColumnList(
            Column(XmlValue.From(1)),
            Column(XmlValue.From(1)),
            Column());
        Assert.Equal(new[] { 1d / 3d, 1d / 3d, 1d / 3d }, ColumnLayout.ResolveWidths(three));
    }

    [Fact]
    public void TryGetStoredWidthRequiresPositiveFiniteNumbers()
    {
        Assert.True(ColumnLayout.TryGetStoredWidth(Column(XmlValue.From(0.4d)), out var parsed));
        Assert.Equal(0.4d, parsed);
        Assert.True(ColumnLayout.TryGetStoredWidth(Column(XmlValue.From(3)), out parsed));
        Assert.Equal(3d, parsed);

        Assert.False(ColumnLayout.TryGetStoredWidth(null, out _));
        Assert.False(ColumnLayout.TryGetStoredWidth(Column(), out _));
        Assert.False(ColumnLayout.TryGetStoredWidth(Column(XmlValue.From("0.4")), out _));
        Assert.False(ColumnLayout.TryGetStoredWidth(Column(XmlValue.From(0)), out _));
        Assert.False(ColumnLayout.TryGetStoredWidth(Column(XmlValue.From(-1)), out _));
        Assert.False(ColumnLayout.TryGetStoredWidth(Column(XmlValue.From(false)), out _));
    }

    [Fact]
    public void TryNormalizeWidthsRejectsInvalidValuesAndNormalizesValidLists()
    {
        Assert.True(ColumnLayout.TryNormalizeWidths([2d, 6d], out var normalized));
        Assert.Equal(0.25d, normalized[0], 10);
        Assert.Equal(0.75d, normalized[1], 10);

        Assert.False(ColumnLayout.TryNormalizeWidths(null, out var empty));
        Assert.Empty(empty);
        Assert.False(ColumnLayout.TryNormalizeWidths([], out _));
        Assert.False(ColumnLayout.TryNormalizeWidths([0d, 1d], out _));
        Assert.False(ColumnLayout.TryNormalizeWidths([-1d, 1d], out _));
        Assert.False(ColumnLayout.TryNormalizeWidths([double.NaN, 1d], out _));
        Assert.False(ColumnLayout.TryNormalizeWidths([double.PositiveInfinity, 1d], out _));
        Assert.False(ColumnLayout.TryNormalizeWidths([1d, double.NegativeInfinity], out _));

        Assert.True(ColumnLayout.TryNormalizeWidths([double.MaxValue, double.MaxValue], out var huge));
        Assert.Equal(new[] { 0.5d, 0.5d }, huge);
    }

    [Fact]
    public void WidthsAreEquivalentComparesLengthAndTolerance()
    {
        Assert.True(ColumnLayout.WidthsAreEquivalent(null, null));
        Assert.False(ColumnLayout.WidthsAreEquivalent(null, [0.5d]));
        Assert.False(ColumnLayout.WidthsAreEquivalent([0.5d], [0.5d, 0.5d]));
        Assert.True(ColumnLayout.WidthsAreEquivalent([0.25d, 0.75d], [0.25d, 0.75d]));
        Assert.True(ColumnLayout.WidthsAreEquivalent([0.25d, 0.75d], [0.25d + 1e-12d, 0.75d - 1e-12d]));
        Assert.False(ColumnLayout.WidthsAreEquivalent([0.25d, 0.75d], [0.26d, 0.74d]));
        Assert.False(ColumnLayout.WidthsAreEquivalent([double.NaN], [double.NaN]));
    }

    [Fact]
    public void EqualWidthsReturnsSharesSummingToOne()
    {
        Assert.Empty(ColumnLayout.EqualWidths(0));
        Assert.Empty(ColumnLayout.EqualWidths(-1));
        Assert.Equal(new[] { 0.5d, 0.5d }, ColumnLayout.EqualWidths(2));
        var thirds = ColumnLayout.EqualWidths(3);
        Assert.Equal(3, thirds.Length);
        Assert.Equal(1d, thirds.Sum(), 10);
    }

    private static Node NodeFromXml(string xml)
    {
        return DocumentXml.DeserializeNode(xml);
    }
}
