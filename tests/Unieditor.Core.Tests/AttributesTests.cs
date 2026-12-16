using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class AttributesTests
{
    [Fact]
    public void JsonObjectRoundTripPreservesUntypedAndNestedValues()
    {
        var source = JsonNode.Parse(
            """
            {
              "bold": true,
              "level": 2,
              "font_color": "#ff0000",
              "meta": { "tags": ["a", "b"], "nested": { "ok": true } },
              "items": [1, 2, { "x": null }]
            }
            """)!.AsObject();

        var attributes = Attributes.FromJsonObject(source);

        Assert.True(attributes.GetBool("bold"));
        Assert.Equal(2, attributes.GetInt("level"));
        Assert.Equal("#ff0000", attributes.GetString("font_color"));
        Assert.Null(attributes.GetString("missing"));
        Assert.Equal("fallback", attributes.GetString("missing", "fallback"));
        Assert.True(attributes.GetBool("missing", true));
        Assert.Equal(7, attributes.GetInt("missing", 7));

        var serialized = attributes.ToJsonObject();
        Assert.True(JsonNode.DeepEquals(source, serialized));
    }

    [Fact]
    public void ValuesAreClonedOnInputAndOutput()
    {
        var source = JsonNode.Parse("""{"meta":{"count":1},"bold":true}""")!.AsObject();
        var attributes = Attributes.FromJsonObject(source);

        source["meta"]!.AsObject()["count"] = 99;
        source["bold"] = false;
        source["extra"] = "changed";

        Assert.Equal(1, attributes.Get("meta")!["count"]!.GetValue<int>());
        Assert.True(attributes.GetBool("bold"));
        Assert.False(attributes.ContainsKey("extra"));

        var fetched = attributes.Get("meta")!.AsObject();
        fetched["count"] = 42;
        Assert.Equal(1, attributes.Get("meta")!["count"]!.GetValue<int>());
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
                new KeyValuePair<string, JsonNode?>("bold", JsonValue.Create(false)),
                new KeyValuePair<string, JsonNode?>("italic", null),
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
        var source = JsonNode.Parse("""{"present":1,"removed":null}""")!.AsObject();

        var stripped = Attributes.FromJsonObject(source);
        Assert.False(stripped.ContainsKey("removed"));
        Assert.Equal(1, stripped.GetInt("present"));

        var kept = Attributes.FromJsonObject(source, includeNulls: true);
        Assert.True(kept.ContainsKey("removed"));
        Assert.Null(kept.Get("removed"));
        Assert.Equal(2, kept.Count);
    }

    [Fact]
    public void EqualityAndHashCodeUseDeepJsonEquality()
    {
        var left = Attributes.FromJsonObject(
            JsonNode.Parse("""{"a":{"x":1,"y":2},"b":[1,2]}""")!.AsObject());
        var right = Attributes.FromJsonObject(
            JsonNode.Parse("""{"b":[1,2],"a":{"y":2,"x":1}}""")!.AsObject());

        Assert.Equal(left, right);
        Assert.True(left == right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());

        var different = left.Set("a", JsonNode.Parse("""{"x":1,"y":3}"""));
        Assert.NotEqual(left, different);
        Assert.True(left != different);
        Assert.NotEqual(left.GetHashCode(), different.GetHashCode());

        var nullLeft = Attributes.From(
            [new KeyValuePair<string, JsonNode?>("k", null)],
            includeNulls: true);
        var nullRight = Attributes.From(
            [new KeyValuePair<string, JsonNode?>("k", null)],
            includeNulls: true);
        Assert.Equal(nullLeft, nullRight);
        Assert.Equal(nullLeft.GetHashCode(), nullRight.GetHashCode());
    }

    [Fact]
    public void KeysAccessorsReturnDefaultsForWrongTypes()
    {
        var attributes = Attributes.Empty
            .Set("text", "hello")
            .Set("flag", true)
            .Set("number", 42)
            .Set("object", new JsonObject { ["nested"] = true });

        Assert.Equal("hello", attributes.GetString("text"));
        Assert.Null(attributes.GetString("flag"));
        Assert.Null(attributes.GetString("number"));
        Assert.False(attributes.GetBool("text"));
        Assert.True(attributes.GetBool("flag"));
        Assert.Equal(42, attributes.GetInt("number"));
        Assert.Equal(-1, attributes.GetInt("text", -1));
        Assert.True(attributes.TryGetValue("object", out var value));
        Assert.True(value!.AsObject()["nested"]!.GetValue<bool>());
        Assert.False(attributes.TryGetValue("missing", out _));
    }

    [Fact]
    public void GetLongReadsIntegralJsonNumbersWithinRange()
    {
        var attributes = Attributes.Empty
            .Set("long", JsonValue.Create(5_000_000_000L))
            .Set("int", JsonValue.Create(42))
            .Set("double", JsonValue.Create(12.0))
            .Set("fraction", JsonValue.Create(1.5))
            .Set("text", JsonValue.Create("100"));

        Assert.Equal(5_000_000_000L, attributes.GetLong("long"));
        Assert.Equal(42L, attributes.GetLong("int"));
        Assert.Equal(12L, attributes.GetLong("double"));
        Assert.Equal(7L, attributes.GetLong("fraction", 7));
        Assert.Equal(8L, attributes.GetLong("text", 8));
        Assert.Equal(9L, attributes.GetLong("missing", 9));
    }
}
