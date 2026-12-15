using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class NodeTests
{
    [Fact]
    public void IdIsGeneratedWhenAbsentAndPreservedByWithCopies()
    {
        var original = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("hello"));
        Assert.False(string.IsNullOrWhiteSpace(original.Id));

        var explicitId = new Node(BlockTypes.Paragraph, id: "fixed-id");
        Assert.Equal("fixed-id", explicitId.Id);

        var withType = original.WithType(BlockTypes.Quote);
        var withAttributes = original.WithAttributes(Attributes.Empty.Set("align", "center"));
        var withDelta = original.WithDelta(TextDelta.FromPlainText("changed"));
        var withChildren = original.WithChildren([new Node(BlockTypes.Divider)]);
        var withoutDelta = original.WithoutDelta();

        Assert.Equal(original.Id, withType.Id);
        Assert.Equal(original.Id, withAttributes.Id);
        Assert.Equal(original.Id, withDelta.Id);
        Assert.Equal(original.Id, withChildren.Id);
        Assert.Equal(original.Id, withoutDelta.Id);

        Assert.Equal(BlockTypes.Paragraph, original.Type);
        Assert.Null(original.Attributes.GetString("align"));
        Assert.Equal("hello", original.Delta!.PlainText);
        Assert.Empty(original.Children);
        Assert.True(original.IsTextBlock);
        Assert.False(withoutDelta.IsTextBlock);
        Assert.Equal(BlockTypes.Quote, withType.Type);
        Assert.Equal("center", withAttributes.Attributes.GetString("align"));
        Assert.Equal("changed", withDelta.Delta!.PlainText);
        Assert.Single(withChildren.Children);
    }

    [Fact]
    public void AttributesExcludeNullsAndDeltaKey()
    {
        var attributes = Attributes.From(
            [
                new KeyValuePair<string, JsonNode?>("level", JsonValue.Create(2)),
                new KeyValuePair<string, JsonNode?>("checked", null),
                new KeyValuePair<string, JsonNode?>("delta", new JsonArray()),
                new KeyValuePair<string, JsonNode?>("custom", JsonValue.Create("kept")),
            ],
            includeNulls: true);

        var node = new Node(BlockTypes.Heading, attributes, TextDelta.FromPlainText("Title"));

        Assert.Equal(2, node.Attributes.Count);
        Assert.Equal(2, node.Attributes.GetInt("level"));
        Assert.Equal("kept", node.Attributes.GetString("custom"));
        Assert.False(node.Attributes.ContainsKey("checked"));
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Delta));
        Assert.Equal("Title", node.Delta!.PlainText);

        var replaced = new Node(BlockTypes.Heading, attributes, delta: null);
        Assert.True(replaced.Delta is null);
        Assert.False(replaced.Attributes.ContainsKey(AttributeKeys.Delta));
    }

    [Fact]
    public void ValidationRejectsBadTypeAndNullChildren()
    {
        Assert.Throws<ArgumentException>(() => new Node(""));
        Assert.Throws<ArgumentException>(() => new Node("   "));
        Assert.Throws<ArgumentException>(() => new Node(BlockTypes.Page, children: new Node[] { null! }));

        var node = new Node(BlockTypes.Page, children: [new Node(BlockTypes.Paragraph)]);
        Assert.Single(node.Children);
        Assert.Throws<ArgumentException>(() => node.WithChildren([null!]));
    }

    [Fact]
    public void CloneWithNewIdsRecursivelyRegeneratesIdsWithoutMutatingOriginal()
    {
        var nested = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("nested"));
        var child = new Node(BlockTypes.BulletedList, children: [nested]);
        var root = new Node(
            BlockTypes.Page,
            Attributes.Empty.Set("align", "left"),
            children: [child, new Node(BlockTypes.Divider)],
            extraFields: new Dictionary<string, JsonNode?> { ["customField"] = JsonValue.Create(1) });

        var clone = root.CloneWithNewIds();

        Assert.NotEqual(root.Id, clone.Id);

        var originalIds = root.EnumerateNodes().Select(n => n.Id).ToHashSet();
        var cloneIds = clone.EnumerateNodes().Select(n => n.Id).ToHashSet();
        Assert.Equal(4, originalIds.Count);
        Assert.Equal(4, cloneIds.Count);
        Assert.Empty(originalIds.Intersect(cloneIds));
        Assert.All(cloneIds, id => Assert.False(string.IsNullOrWhiteSpace(id)));

        Assert.Equal("left", clone.Attributes.GetString("align"));
        Assert.Equal(1, clone.ExtraFields["customField"]!.GetValue<int>());
        Assert.Equal("nested", clone.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal("nested", nested.Delta!.PlainText);
    }
}

internal static class NodeTestExtensions
{
    public static IEnumerable<Node> EnumerateNodes(this Node node)
    {
        yield return node;
        foreach (var child in node.Children)
        {
            foreach (var descendant in child.EnumerateNodes())
            {
                yield return descendant;
            }
        }
    }
}
