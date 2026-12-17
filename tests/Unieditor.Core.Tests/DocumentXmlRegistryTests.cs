using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DocumentXmlRegistryTests
{
    private const string XmlDeclaration = "<?xml version=\"1.0\" encoding=\"utf-8\"?>";

    private static BlockRegistry CreateCustomRegistry()
    {
        var registry = BlockRegistry.CreateDefault();
        registry.Register(new BlockDefinition
        {
            Type = "card",
            IsTextBlock = true,
            AllowsChildren = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = "card",
        });
        registry.Register(new BlockDefinition
        {
            Type = "panel",
            IsContainer = true,
            AllowsChildren = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        return registry;
    }

    [Fact]
    public void CustomTextBlockWithoutDeltaGetsEmptyDeltaOnLoadAndRoundTrips()
    {
        var registry = CreateCustomRegistry();
        const string xml = """
            <uneditor version="1"><document><page><block type="card" color="amber" custom="{nested: true}"/></page></document></uneditor>
            """;

        var document = DocumentXml.Deserialize(xml, registry);

        var callout = document.Root.Children[0];
        Assert.Equal("card", callout.Type);
        Assert.True(callout.IsTextBlock);
        Assert.Equal(TextDelta.Empty, callout.Delta);
        Assert.Equal("amber", callout.Attributes.GetString("color"));
        Assert.True(callout.Attributes.Get("custom")!["nested"]!.GetValue<bool>());

        var serialized = DocumentXml.Serialize(document, registry, indented: false);
        Assert.Contains("<block type=\"card\" color=\"amber\" custom=\"{nested: true}\"/>", serialized);
        Assert.DoesNotContain("<text", serialized);

        var reloaded = DocumentXml.Deserialize(serialized, registry);
        Assert.Equal(TextDelta.Empty, reloaded.Root.Children[0].Delta);
        Assert.Equal("amber", reloaded.Root.Children[0].Attributes.GetString("color"));
        Assert.True(reloaded.Root.Children[0].IsTextBlock);
    }

    [Fact]
    public void CustomTextBlockWithRichDeltaRoundTripsInlineAttributes()
    {
        var registry = CreateCustomRegistry();
        const string xml = """
            <uneditor version="1"><document><page><block type="card" emoji="note"><text>Note </text><text bold="true">bold</text></block></page></document></uneditor>
            """;

        var document = DocumentXml.Deserialize(xml, registry);

        var callout = document.Root.Children[0];
        Assert.Equal("Note bold", callout.Delta!.PlainText);
        Assert.Equal(2, callout.Delta.Runs.Count);
        Assert.True(callout.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("note", callout.Attributes.GetString("emoji"));

        var serialized = DocumentXml.Serialize(document, registry, indented: false);
        Assert.Equal(XmlDeclaration + xml, serialized);
        var reloaded = DocumentXml.Deserialize(serialized, registry);
        var reloadedCallout = reloaded.Root.Children[0];
        Assert.Equal("Note bold", reloadedCallout.Delta!.PlainText);
        Assert.True(reloadedCallout.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("note", reloadedCallout.Attributes.GetString("emoji"));
    }

    [Fact]
    public void CustomContainerAndUnknownTypesRoundTripWithoutInventingDeltas()
    {
        var registry = CreateCustomRegistry();
        const string xml = """
            <uneditor version="1"><document><page><block type="panel" gap="12"><block type="card"/><block type="mystery" payload="{a: 1}"><extension name="extraTop" value="kept"/></block></block></page></document></uneditor>
            """;

        var document = DocumentXml.Deserialize(xml, registry);

        var columns = document.Root.Children[0];
        Assert.Equal("panel", columns.Type);
        Assert.Null(columns.Delta);
        Assert.Equal(12, columns.Attributes.GetInt("gap"));
        Assert.Equal(2, columns.Children.Count);
        Assert.Equal(TextDelta.Empty, columns.Children[0].Delta);

        var mystery = columns.Children[1];
        Assert.Equal("mystery", mystery.Type);
        Assert.Null(mystery.Delta);
        Assert.Equal(1, mystery.Attributes.Get("payload")!["a"]!.GetValue<int>());
        Assert.Equal("kept", mystery.ExtraFields["extraTop"]!.GetValue<string>());

        var serialized = DocumentXml.Serialize(document, registry, indented: false);
        Assert.Equal(XmlDeclaration + xml, serialized);

        var reloaded = DocumentXml.Deserialize(serialized, registry);
        Assert.Null(reloaded.Root.Children[0].Delta);
        Assert.Null(reloaded.Root.Children[0].Children[1].Delta);
        Assert.Equal("kept", reloaded.Root.Children[0].Children[1].ExtraFields["extraTop"]!.GetValue<string>());
    }

    [Fact]
    public void InlineMathDeltaAndMathBlockRoundTripThroughRegistry()
    {
        var registry = BlockRegistry.CreateDefault();
        var paragraphDelta = new TextDelta(
            new TextInsert("Before "),
            new TextInsert(
                InlineMathFormat.Placeholder,
                InlineMathFormat.CreateAttributes("\\frac{1}{2}")),
            new TextInsert(" after"));
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: paragraphDelta),
                new Node(
                    BlockTypes.Math,
                    Attributes.Empty.Set(AttributeKeys.Latex, "\\int_0^1 x^2 dx")),
            ]));

        var xml = DocumentXml.Serialize(document, registry, indented: false);

        Assert.Contains("<text>Before </text>", xml);
        Assert.Contains($"<text inline_math=\"\\frac{{1}}{{2}}\">{InlineMathFormat.Placeholder}</text>", xml);
        Assert.Contains("<math latex=\"\\int_0^1 x^2 dx\"/>", xml);
        Assert.Equal(new[] { BlockTypes.Paragraph, BlockTypes.Math }, document.Root.Children.Select(child => child.Type));

        var reloaded = DocumentXml.Deserialize(xml, registry);
        var paragraph = reloaded.Root.Children[0];
        Assert.Equal("Before \uFFFC after", paragraph.Delta!.PlainText);
        Assert.Equal("Before $\\frac{1}{2}$ after", InlineMathFormat.ToPlainText(paragraph.Delta));
        Assert.Equal(3, paragraph.Delta.Runs.Count);
        Assert.Equal(InlineMathFormat.Placeholder, paragraph.Delta.Runs[1].Text);
        Assert.Equal(
            "\\frac{1}{2}",
            paragraph.Delta.Runs[1].Attributes.GetString(InlineKeys.InlineMath));

        var math = reloaded.Root.Children[1];
        Assert.Equal(BlockTypes.Math, math.Type);
        Assert.Null(math.Delta);
        Assert.Equal("\\int_0^1 x^2 dx", math.Attributes.GetString(AttributeKeys.Latex));
        Assert.Equal(xml, DocumentXml.Serialize(reloaded, registry, indented: false));
    }

    [Fact]
    public void LinkCardBlocksAndMetadataRoundTripThroughRegistry()
    {
        var registry = BlockRegistry.CreateDefault();
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(
                    BlockTypes.Bookmark,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "https://avaloniaui.net")
                        .Set(AttributeKeys.Title, "Avalonia UI")
                        .Set(AttributeKeys.Description, "Cross-platform .NET UI framework")
                        .Set(AttributeKeys.SiteName, "Avalonia")),
                new Node(
                    BlockTypes.Video,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "https://www.youtube.com/watch?v=example")
                        .Set(AttributeKeys.Title, "Getting started")
                        .Set(AttributeKeys.Provider, "YouTube")
                        .Set(AttributeKeys.ThumbnailUrl, "https://i.ytimg.com/vi/example/hqdefault.jpg")),
                new Node(
                    BlockTypes.Pdf,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "https://example.com/files/guide.pdf")
                        .Set(AttributeKeys.FileName, "guide.pdf")),
            ]));

        var xml = DocumentXml.Serialize(document, registry, indented: false);
        Assert.Contains("<bookmark description=\"Cross-platform .NET UI framework\" site_name=\"Avalonia\" title=\"Avalonia UI\" url=\"https://avaloniaui.net\"/>", xml);
        Assert.Contains("<video provider=\"YouTube\" thumbnail_url=\"https://i.ytimg.com/vi/example/hqdefault.jpg\" title=\"Getting started\" url=\"https://www.youtube.com/watch?v=example\"/>", xml);
        Assert.Contains("<pdf file_name=\"guide.pdf\" url=\"https://example.com/files/guide.pdf\"/>", xml);

        var reloaded = DocumentXml.Deserialize(xml, registry);
        Assert.Equal(3, reloaded.Root.Children.Count);
        var bookmark = reloaded.Root.Children[0];
        Assert.Equal(BlockTypes.Bookmark, bookmark.Type);
        Assert.Null(bookmark.Delta);
        Assert.Equal("https://avaloniaui.net", bookmark.Attributes.GetString(AttributeKeys.Url));
        Assert.Equal("Avalonia UI", bookmark.Attributes.GetString(AttributeKeys.Title));
        Assert.Equal("Cross-platform .NET UI framework", bookmark.Attributes.GetString(AttributeKeys.Description));
        Assert.Equal("Avalonia", bookmark.Attributes.GetString(AttributeKeys.SiteName));
        var video = reloaded.Root.Children[1];
        Assert.Equal(BlockTypes.Video, video.Type);
        Assert.Null(video.Delta);
        Assert.Equal("YouTube", video.Attributes.GetString(AttributeKeys.Provider));
        Assert.Equal(
            "https://i.ytimg.com/vi/example/hqdefault.jpg",
            video.Attributes.GetString(AttributeKeys.ThumbnailUrl));
        var pdf = reloaded.Root.Children[2];
        Assert.Equal(BlockTypes.Pdf, pdf.Type);
        Assert.Null(pdf.Delta);
        Assert.Equal("guide.pdf", pdf.Attributes.GetString(AttributeKeys.FileName));

        Assert.Equal(xml, DocumentXml.Serialize(reloaded, registry, indented: false));
    }

    [Fact]
    public void NodeOverloadsUseRegistryAndRejectNullRegistry()
    {
        var registry = CreateCustomRegistry();
        const string nodeXml = """<block type="card"><text>hi</text></block>""";

        var node = DocumentXml.DeserializeNode(nodeXml, registry);
        Assert.Equal("hi", node.Delta!.PlainText);

        var serializedNode = DocumentXml.SerializeNode(node, registry, indented: false);
        Assert.Equal(nodeXml, serializedNode);

        var documentXml = "<uneditor version=\"1\"><document><page/></document></uneditor>";
        Assert.Throws<ArgumentNullException>(() => DocumentXml.Deserialize(documentXml, null!));
        Assert.Throws<ArgumentNullException>(() => DocumentXml.Serialize(Document.Blank(), null!));
        Assert.Throws<ArgumentNullException>(() => DocumentXml.DeserializeNode(nodeXml, null!));
        Assert.Throws<ArgumentNullException>(() => DocumentXml.SerializeNode(node, null!));
    }

    [Fact]
    public void DefaultOverloadsMatchRegistryOverloadsForBuiltInBlocks()
    {
        const string xml = "<uneditor version=\"1\"><document><page><paragraph align=\"left\"/><divider/><heading level=\"2\"><text italic=\"true\">Title</text></heading></page></document></uneditor>";

        var defaultDocument = DocumentXml.Deserialize(xml);
        var registryDocument = DocumentXml.Deserialize(xml, BlockRegistry.CreateDefault());

        Assert.Equal(TextDelta.Empty, defaultDocument.Root.Children[0].Delta);
        Assert.Null(defaultDocument.Root.Children[1].Delta);
        Assert.Equal(TextDelta.Empty, registryDocument.Root.Children[0].Delta);
        Assert.Null(registryDocument.Root.Children[1].Delta);
        Assert.True(defaultDocument.Root.Children[2].Delta!.Runs[0].Attributes.GetBool(InlineKeys.Italic));

        var defaultSerialized = DocumentXml.Serialize(defaultDocument);
        Assert.Equal(defaultSerialized, DocumentXml.Serialize(registryDocument));
        Assert.Equal(XmlDeclaration + xml, DocumentXml.Serialize(registryDocument, BlockRegistry.CreateDefault(), indented: false));
    }
}
