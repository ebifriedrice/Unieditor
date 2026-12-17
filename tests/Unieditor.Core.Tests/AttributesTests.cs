using Unieditor.Core.Documents;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class AttributesTests
{
    private static Attributes ParseAttributes(string literal)
    {
        var parsed = XmlValue.Parse(literal);
        Assert.NotNull(parsed);
        Assert.True(parsed!.IsObject);
        return Attributes.From(parsed.Members);
    }

    [Fact]
    public void TypedValuesRoundTripAndRemainStructured()
    {
        var attributes = ParseAttributes(
            """{bold: true, level: 2, ratio: 0.25, font_color: "#ff0000", meta: {tags: [a, b], nested: {ok: true}}, items: [1, 2, {x: null}]}""");

        Assert.True(attributes.GetBool("bold"));
        Assert.Equal(2, attributes.GetInt("level"));
        Assert.Equal(2L, attributes.GetLong("level"));
        Assert.Equal(0.25d, attributes.GetDouble("ratio"));
        Assert.Equal("#ff0000", attributes.GetString("font_color"));
        Assert.Null(attributes.GetString("missing"));
        Assert.Equal("fallback", attributes.GetString("missing", "fallback"));
        Assert.True(attributes.GetBool("missing", true));
        Assert.Equal(7, attributes.GetInt("missing", 7));
        Assert.Equal(3.5d, attributes.GetDouble("missing", 3.5d));

        Assert.Equal("b", attributes["meta"]!["tags"]![1]!.GetValue<string>());
        Assert.True(attributes.Get("meta")!["nested"]!["ok"]!.GetValue<bool>());
        Assert.Null(attributes["items"]![2]!["x"]);
        Assert.True(attributes["items"]![2]!.Members.ContainsKey("x"));

        var serialized = attributes.ToXmlString();
        Assert.Equal(
            """{bold: true, font_color: #ff0000, items: [1, 2, {x: null}], level: 2, meta: {nested: {ok: true}, tags: [a, b]}, ratio: 0.25}""",
            serialized);
        var reparsed = ParseAttributes(serialized);
        Assert.Equal(attributes, reparsed);
    }

    [Fact]
    public void ValuesAreImmutableAndCopiedOnInput()
    {
        var sourceList = new List<XmlValue?> { XmlValue.Integer(1) };
        var list = XmlValue.List(sourceList);
        sourceList.Add(XmlValue.Integer(99));
        Assert.Single(list.Items);

        var entries = new List<KeyValuePair<string, XmlValue?>>
        {
            new("meta", XmlValue.Object(("count", 1))),
            new("bold", true),
        };
        var attributes = Attributes.From(entries);
        entries.Add(new KeyValuePair<string, XmlValue?>("extra", "changed"));
        entries[0] = new KeyValuePair<string, XmlValue?>("meta", XmlValue.Object(("count", 99)));

        Assert.Equal(1, attributes["meta"]!["count"]!.GetValue<int>());
        Assert.True(attributes.GetBool("bold"));
        Assert.False(attributes.ContainsKey("extra"));
    }

    [Fact]
    public void SetRemoveWithoutNullsAndMergeFollowMapSemantics()
    {
        var attributes = Attributes.Empty
            .Set("bold", true)
            .Set("level", 2);

        Assert.Equal(2, attributes.Count);
        Assert.False(attributes.IsEmpty);

        var removed = attributes.Remove("bold");
        Assert.False(removed.ContainsKey("bold"));
        Assert.True(attributes.GetBool("bold"));
        Assert.Same(attributes, attributes.Remove("absent"));

        var withNull = attributes.Set("bold", null);
        Assert.True(withNull.ContainsKey("bold"));
        Assert.Null(withNull.Get("bold"));
        Assert.Equal(2, withNull.Count);

        var cleaned = withNull.WithoutNulls();
        Assert.False(cleaned.ContainsKey("bold"));
        Assert.Equal(2, cleaned.GetInt("level"));
        Assert.Same(attributes, attributes.WithoutNulls());

        var patch = Attributes.From(
            [
                new KeyValuePair<string, XmlValue?>("bold", false),
                new KeyValuePair<string, XmlValue?>("italic", null),
            ],
            includeNulls: true);

        var merged = attributes.Merge(patch);
        Assert.False(merged.GetBool("bold"));
        Assert.True(merged.ContainsKey("italic"));
        Assert.Null(merged.Get("italic"));
        Assert.Equal(2, merged.GetInt("level"));
        Assert.True(attributes.GetBool("bold"));
    }

    [Fact]
    public void NullEntriesAreOmittedByDefaultAndCanBeKeptForPatches()
    {
        var source = new[]
        {
            new KeyValuePair<string, XmlValue?>("present", 1),
            new KeyValuePair<string, XmlValue?>("removed", null),
        };

        var stripped = Attributes.From(source);
        Assert.False(stripped.ContainsKey("removed"));
        Assert.Equal(1, stripped.GetInt("present"));

        var kept = Attributes.From(source, includeNulls: true);
        Assert.True(kept.ContainsKey("removed"));
        Assert.Null(kept.Get("removed"));
        Assert.Equal(2, kept.Count);
    }

    [Fact]
    public void EqualityAndHashCodeUseDeepValueEquality()
    {
        var left = ParseAttributes("""{a: {x: 1, y: 2}, b: [1, 2]}""");
        var right = ParseAttributes("""{b: [1, 2], a: {y: 2, x: 1}}""");

        Assert.Equal(left, right);
        Assert.True(left == right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());

        var different = left.Set("a", XmlValue.Object(("x", 1), ("y", 3)));
        Assert.NotEqual(left, different);
        Assert.True(left != different);
        Assert.NotEqual(left.GetHashCode(), different.GetHashCode());
        Assert.False(XmlValue.AreEqual(XmlValue.Integer(1), XmlValue.Number(1d)));

        var nullLeft = Attributes.From(
            [new KeyValuePair<string, XmlValue?>("k", null)],
            includeNulls: true);
        var nullRight = Attributes.From(
            [new KeyValuePair<string, XmlValue?>("k", null)],
            includeNulls: true);
        Assert.Equal(nullLeft, nullRight);
        Assert.Equal(nullLeft.GetHashCode(), nullRight.GetHashCode());
        Assert.True(Attributes.ValueEquals(null, null));
        Assert.False(Attributes.ValueEquals(null, XmlValue.Text("x")));
    }

    [Fact]
    public void KeysAccessorsReturnDefaultsForWrongTypes()
    {
        var attributes = Attributes.Empty
            .Set("text", "hello")
            .Set("flag", true)
            .Set("number", 42)
            .Set("object", XmlValue.Object(("nested", true)));

        Assert.Equal("hello", attributes.GetString("text"));
        Assert.Null(attributes.GetString("flag"));
        Assert.Null(attributes.GetString("number"));
        Assert.False(attributes.GetBool("text"));
        Assert.True(attributes.GetBool("flag"));
        Assert.Equal(42, attributes.GetInt("number"));
        Assert.Equal(-1, attributes.GetInt("text", -1));
        Assert.Equal(-1d, attributes.GetDouble("text", -1d));
        Assert.True(attributes.TryGetValue("object", out var value));
        Assert.True(value!["nested"]!.GetValue<bool>());
        Assert.False(attributes.TryGetValue("missing", out _));
        Assert.Equal(["text", "flag", "number", "object"], attributes.Keys.ToArray());
    }

    [Fact]
    public void GetLongReadsIntegralNumbersWithinRange()
    {
        var attributes = Attributes.Empty
            .Set("long", 5_000_000_000L)
            .Set("int", 42)
            .Set("double", 12.0)
            .Set("fraction", 1.5)
            .Set("text", "100");

        Assert.Equal(5_000_000_000L, attributes.GetLong("long"));
        Assert.Equal(42L, attributes.GetLong("int"));
        Assert.Equal(12L, attributes.GetLong("double"));
        Assert.Equal(7L, attributes.GetLong("fraction", 7));
        Assert.Equal(8L, attributes.GetLong("text", 8));
        Assert.Equal(9L, attributes.GetLong("missing", 9));
    }
}
