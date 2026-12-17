using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class RecordModelTests
{
    [Fact]
    public void NodeWithCopiesPreserveIdAndShareUnchangedValues()
    {
        var attributes = Attributes.Empty.Set("align", "center");
        var delta = TextDelta.FromPlainText("text");
        var child = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("child"));
        var node = new Node(BlockTypes.BulletedList, attributes, delta, [child]);

        var copy = node with { Delta = TextDelta.FromPlainText("changed") };

        Assert.NotSame(node, copy);
        Assert.Equal(node.Id, copy.Id);
        Assert.Same(node.Attributes, copy.Attributes);
        Assert.Same(node.Children, copy.Children);
        Assert.Same(child, copy.Children[0]);
        Assert.Equal("text", node.Delta!.PlainText);
        Assert.Equal("changed", copy.Delta!.PlainText);

        var withType = node with { Type = BlockTypes.Quote };
        Assert.NotSame(node, withType);
        Assert.Equal(node.Id, withType.Id);
        Assert.Equal(BlockTypes.Quote, withType.Type);
        Assert.Equal(BlockTypes.BulletedList, node.Type);
    }

    [Fact]
    public void NodeRecordEqualityComparesIdentityTypeValuesAndChildren()
    {
        var child = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("child"));
        var attributes = Attributes.Empty.Set("align", "center");
        var delta = TextDelta.FromPlainText("text");
        var first = new Node(BlockTypes.BulletedList, attributes, delta, [child], id: "node-id");
        var equalNode = new Node(BlockTypes.BulletedList, attributes, delta, [child], id: "node-id");
        var differentId = new Node(BlockTypes.BulletedList, attributes, delta, [child], id: "other-id");
        var differentChildrenList = first with { Children = [child] };

        Assert.Equal(first, equalNode);
        Assert.Equal(first.GetHashCode(), equalNode.GetHashCode());
        Assert.Equal(first, differentChildrenList);
        Assert.Equal(first.GetHashCode(), differentChildrenList.GetHashCode());
        Assert.NotEqual(first, differentId);
        Assert.NotEqual(first, first.WithType(BlockTypes.Quote));
        Assert.NotEqual(first, first.WithDelta(TextDelta.FromPlainText("other")));
        Assert.NotEqual(first, first.WithAttributes(attributes.Set("align", "left")));
        Assert.NotEqual(first, first.WithChildren([new Node(BlockTypes.Divider)]));
    }

    [Fact]
    public void NodeWithCopiesRevalidateAndNormalizeIncomingValues()
    {
        var node = new Node(BlockTypes.Paragraph, id: "fixed");

        Assert.Throws<ArgumentException>(() => node with { Type = "   " });
        Assert.Throws<ArgumentException>(() => node with { Children = new Node[] { null! } });

        var attributes = Attributes.From(
            [
                new KeyValuePair<string, AttributeValue?>("nullable", null),
                new KeyValuePair<string, AttributeValue?>("level", AttributeValue.From(2)),
                new KeyValuePair<string, AttributeValue?>("delta", AttributeValue.From("removed")),
            ],
            includeNulls: true);
        var withAttributes = node with { Attributes = attributes };

        Assert.Equal(1, withAttributes.Attributes.Count);
        Assert.Equal(2, withAttributes.Attributes.GetInt("level"));
        Assert.False(withAttributes.Attributes.ContainsKey(AttributeKeys.Delta));
        Assert.Equal("fixed", withAttributes.Id);

        var reassignedId = node.WithId("next");
        Assert.Equal("next", reassignedId.Id);
        Assert.NotEqual(node.Id, node.WithId(null).Id);
    }

    [Fact]
    public void DocumentWithCopiesPreserveRootOrMetadataAndKeepSnapshotsImmutable()
    {
        var root = new Node(
            BlockTypes.Page,
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("A"))],
            id: "root-id");
        var metadata = new DocumentMetadata([new("title", AttributeValue.Text("Doc"))]);
        var document = new Document(root, metadata);
        var replacementRoot = new Node(BlockTypes.Page, id: "root-id");
        var replacementMetadata = new DocumentMetadata([new("title", AttributeValue.Text("Other"))]);

        var withRoot = document with { Root = replacementRoot };
        Assert.Same(replacementRoot, withRoot.Root);
        Assert.Same(metadata, withRoot.Metadata);
        Assert.Same(root, document.Root);
        Assert.Same(metadata, document.Metadata);

        var withMetadata = document with { Metadata = replacementMetadata };
        Assert.Same(root, withMetadata.Root);
        Assert.Same(replacementMetadata, withMetadata.Metadata);
        Assert.Same(metadata, document.Metadata);

        Assert.Throws<ArgumentNullException>(() => document with { Root = null! });
        Assert.Throws<ArgumentNullException>(() => document with { Metadata = null! });
    }

    [Fact]
    public void DocumentRecordEqualityComparesRootsAndMetadataStructurally()
    {
        var root = new Node(
            BlockTypes.Page,
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("A"))],
            id: "root-id");
        var first = new Document(root, new DocumentMetadata([new("title", AttributeValue.Text("Doc"))]));
        var second = new Document(root, new DocumentMetadata([new("title", AttributeValue.Text("Doc"))]));
        var differentMetadata = first.SetMetadata("title", AttributeValue.Text("Other"));

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Equal(first, first.WithMetadata(new DocumentMetadata([new("title", AttributeValue.Text("Doc"))])));
        Assert.NotEqual(first, differentMetadata);
        Assert.NotEqual(first, first.SetRoot(root.WithChildren([])));
        Assert.Same(first, first.SetRoot(root));
    }
}
