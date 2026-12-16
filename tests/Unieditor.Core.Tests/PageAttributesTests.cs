using Unieditor.Core.Documents;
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
        Assert.Equal(AttributeKeys.Title, AttributeKeys.PageTitle);
        Assert.Equal(AttributeKeys.Icon, AttributeKeys.PageIcon);
    }

    [Fact]
    public void PageTitleIconAndCoverRoundTripThroughDocumentJson()
    {
        var root = new Node(
            BlockTypes.Page,
            attributes: Attributes.Empty
                .Set(AttributeKeys.PageTitle, "My page")
                .Set(AttributeKeys.PageIcon, "📝")
                .Set(AttributeKeys.PageCover, "violet"),
            children:
            [
                new Node(BlockTypes.Paragraph, delta: Unieditor.Core.Text.TextDelta.FromPlainText("Hello")),
            ]);
        var document = new Document(root);

        var json = DocumentJson.Serialize(document);
        var parsed = DocumentJson.Deserialize(json);

        Assert.Equal("My page", parsed.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal("📝", parsed.Root.Attributes.GetString(AttributeKeys.PageIcon));
        Assert.Equal("violet", parsed.Root.Attributes.GetString(AttributeKeys.PageCover));
        Assert.Equal(BlockTypes.Paragraph, Assert.Single(parsed.Root.Children).Type);
    }

    [Fact]
    public void OldDocumentsWithoutPageAttributesYieldEmptyDefaults()
    {
        var document = DocumentJson.Deserialize(
            """{"document":{"type":"page","children":[{"type":"paragraph","data":{"delta":[{"insert":"Hi"}]}}]}}""");

        Assert.Equal(string.Empty, document.Root.Attributes.GetString(AttributeKeys.PageTitle, string.Empty));
        Assert.Equal(string.Empty, document.Root.Attributes.GetString(AttributeKeys.PageIcon, string.Empty));
        Assert.Equal(string.Empty, document.Root.Attributes.GetString(AttributeKeys.PageCover, string.Empty));
    }
}
