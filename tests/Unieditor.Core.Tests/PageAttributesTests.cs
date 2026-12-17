using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class PageAttributesTests
{
    [Fact]
    public void PageAttributeKeysAliasExpectedDataKeys()
    {
        Assert.Equal("title", AttributeKeys.PageTitle);
        Assert.Equal("icon", AttributeKeys.PageIcon);
        Assert.Equal("cover", AttributeKeys.PageCover);
        Assert.Equal("full_width", AttributeKeys.FullWidth);
        Assert.Equal(AttributeKeys.Title, AttributeKeys.PageTitle);
        Assert.Equal(AttributeKeys.Icon, AttributeKeys.PageIcon);
        Assert.Equal(AttributeKeys.FullWidth, AttributeKeys.PageFullWidth);
    }

    [Fact]
    public void PageFullWidthAndUnknownAttributesRemainReadableAcrossUpdates()
    {
        var root = new Node(
            BlockTypes.Page,
            attributes: Attributes.Empty
                .Set(AttributeKeys.PageTitle, "Wide page")
                .Set(AttributeKeys.FullWidth, AttributeValue.From(true))
                .Set("custom", "keep"),
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hello")),
            ]);
        var document = new Document(root);

        var updated = document.UpdateNode(
            NodePath.Root,
            node => node.WithChildren([new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Updated"))]));

        Assert.True(updated.Root.Attributes.GetBool(AttributeKeys.FullWidth));
        Assert.Equal(AttributeValue.From(true), updated.Root.Attributes.Get(AttributeKeys.FullWidth));
        Assert.Equal("keep", updated.Root.Attributes.GetString("custom"));
        Assert.Equal("Wide page", updated.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal(BlockTypes.Paragraph, Assert.Single(updated.Root.Children).Type);
        Assert.Equal("Updated", updated.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Hello", document.Root.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void PageTitleIconAndCoverAttributesRemainReadable()
    {
        var root = new Node(
            BlockTypes.Page,
            attributes: Attributes.Empty
                .Set(AttributeKeys.PageTitle, "My page")
                .Set(AttributeKeys.PageIcon, "📝")
                .Set(AttributeKeys.PageCover, "violet"),
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hello")),
            ]);
        var document = new Document(root);

        Assert.Equal("My page", document.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal("📝", document.Root.Attributes.GetString(AttributeKeys.PageIcon));
        Assert.Equal("violet", document.Root.Attributes.GetString(AttributeKeys.PageCover));
        Assert.Equal(BlockTypes.Paragraph, Assert.Single(document.Root.Children).Type);
    }

    [Fact]
    public void DocumentsWithoutPageAttributesYieldEmptyDefaults()
    {
        var document = new Document(
            new Node(
                BlockTypes.Page,
                children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hi"))]));

        Assert.Equal(string.Empty, document.Root.Attributes.GetString(AttributeKeys.PageTitle, string.Empty));
        Assert.Equal(string.Empty, document.Root.Attributes.GetString(AttributeKeys.PageIcon, string.Empty));
        Assert.Equal(string.Empty, document.Root.Attributes.GetString(AttributeKeys.PageCover, string.Empty));
        Assert.False(document.Root.Attributes.GetBool(AttributeKeys.FullWidth));
        Assert.False(document.Root.Attributes.ContainsKey(AttributeKeys.FullWidth));
    }
}
