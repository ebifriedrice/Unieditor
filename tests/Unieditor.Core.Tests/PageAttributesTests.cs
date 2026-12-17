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
        Assert.Equal("full_width", AttributeKeys.FullWidth);
        Assert.Equal(AttributeKeys.Title, AttributeKeys.PageTitle);
        Assert.Equal(AttributeKeys.Icon, AttributeKeys.PageIcon);
        Assert.Equal(AttributeKeys.FullWidth, AttributeKeys.PageFullWidth);
    }

    [Fact]
    public void PageFullWidthRoundTripsThroughDocumentXmlAndPreservesUnknownAttributes()
    {
        var root = new Node(
            BlockTypes.Page,
            attributes: Attributes.Empty
                .Set(AttributeKeys.PageTitle, "Wide page")
                .Set(AttributeKeys.FullWidth, XmlValue.From(true))
                .Set("custom", "keep"),
            children:
            [
                new Node(BlockTypes.Paragraph, delta: Unieditor.Core.Text.TextDelta.FromPlainText("Hello")),
            ]);
        var document = new Document(root);

        var xml = DocumentXml.Serialize(document);
        var parsed = DocumentXml.Deserialize(xml);

        Assert.Contains("full_width=\"true\"", xml);
        Assert.True(parsed.Root.Attributes.GetBool(AttributeKeys.FullWidth));
        Assert.Equal(XmlValue.From(true), parsed.Root.Attributes.Get(AttributeKeys.FullWidth));
        Assert.Equal("keep", parsed.Root.Attributes.GetString("custom"));
        Assert.Equal("Wide page", parsed.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal(BlockTypes.Paragraph, Assert.Single(parsed.Root.Children).Type);
    }

    [Fact]
    public void PageTitleIconAndCoverRoundTripThroughDocumentXml()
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

        var xml = DocumentXml.Serialize(document);
        var parsed = DocumentXml.Deserialize(xml);

        Assert.Equal("My page", parsed.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal("📝", parsed.Root.Attributes.GetString(AttributeKeys.PageIcon));
        Assert.Equal("violet", parsed.Root.Attributes.GetString(AttributeKeys.PageCover));
        Assert.Equal(BlockTypes.Paragraph, Assert.Single(parsed.Root.Children).Type);
    }

    [Fact]
    public void OldDocumentsWithoutPageAttributesYieldEmptyDefaults()
    {
        var document = DocumentXml.Deserialize(
            """<uneditor version="1"><document><page><paragraph><text>Hi</text></paragraph></page></document></uneditor>""");

        Assert.Equal(string.Empty, document.Root.Attributes.GetString(AttributeKeys.PageTitle, string.Empty));
        Assert.Equal(string.Empty, document.Root.Attributes.GetString(AttributeKeys.PageIcon, string.Empty));
        Assert.Equal(string.Empty, document.Root.Attributes.GetString(AttributeKeys.PageCover, string.Empty));
        Assert.False(document.Root.Attributes.GetBool(AttributeKeys.FullWidth));
        Assert.False(document.Root.Attributes.ContainsKey(AttributeKeys.FullWidth));
    }
}
