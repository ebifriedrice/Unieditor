using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DocumentJsonRegistryTests
{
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
        const string json = """
            {"document":{"type":"page","children":[{"type":"card","data":{"color":"amber","custom":{"nested":true}}}]}}
            """;

        var document = DocumentJson.Deserialize(json, registry);

        var callout = document.Root.Children[0];
        Assert.Equal("card", callout.Type);
        Assert.True(callout.IsTextBlock);
        Assert.Equal(TextDelta.Empty, callout.Delta);
        Assert.Equal("amber", callout.Attributes.GetString("color"));
        Assert.True(callout.Attributes.Get("custom")!["nested"]!.GetValue<bool>());

        var serialized = DocumentJson.Serialize(document, registry);
        var node = JsonNode.Parse(serialized)!["document"]!["children"]![0]!;
        Assert.Equal("card", node["type"]!.GetValue<string>());
        Assert.False(node["data"]!.AsObject().ContainsKey(AttributeKeys.Delta));

        var reloaded = DocumentJson.Deserialize(serialized, registry);
        Assert.Equal(TextDelta.Empty, reloaded.Root.Children[0].Delta);
        Assert.Equal("amber", reloaded.Root.Children[0].Attributes.GetString("color"));
        Assert.True(reloaded.Root.Children[0].IsTextBlock);
    }

    [Fact]
    public void CustomTextBlockWithRichDeltaRoundTripsInlineAttributes()
    {
        var registry = CreateCustomRegistry();
        const string json = """
            {"document":{"type":"page","children":[{"type":"card","data":{"delta":[{"insert":"Note "},{"insert":"bold","attributes":{"bold":true}}],"emoji":"note"}}]}}
            """;

        var document = DocumentJson.Deserialize(json, registry);

        var callout = document.Root.Children[0];
        Assert.Equal("Note bold", callout.Delta!.PlainText);
        Assert.Equal(2, callout.Delta.Runs.Count);
        Assert.True(callout.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("note", callout.Attributes.GetString("emoji"));

        var serialized = DocumentJson.Serialize(document, registry);
        var reloaded = DocumentJson.Deserialize(serialized, registry);
        var reloadedCallout = reloaded.Root.Children[0];
        Assert.Equal("Note bold", reloadedCallout.Delta!.PlainText);
        Assert.True(reloadedCallout.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("note", reloadedCallout.Attributes.GetString("emoji"));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(serialized)));
    }

    [Fact]
    public void CustomContainerAndUnknownTypesRoundTripWithoutInventingDeltas()
    {
        var registry = CreateCustomRegistry();
        const string json = """
            {"document":{"type":"page","children":[{"type":"panel","data":{"gap":12},"children":[{"type":"card"},{"type":"mystery","data":{"payload":{"a":1}},"extraTop":"kept"}]}]}}
            """;

        var document = DocumentJson.Deserialize(json, registry);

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

        var serialized = DocumentJson.Serialize(document, registry);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(serialized)));

        var reloaded = DocumentJson.Deserialize(serialized, registry);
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

        var json = DocumentJson.Serialize(document, registry);

        var parsedChildren = JsonNode.Parse(json)!["document"]!["children"]!;
        var mathInsert = parsedChildren[0]!["data"]![AttributeKeys.Delta]![1]!;
        Assert.Equal(InlineMathFormat.Placeholder, mathInsert!["insert"]!.GetValue<string>());
        Assert.Equal(
            "\\frac{1}{2}",
            mathInsert["attributes"]![InlineKeys.InlineMath]!.GetValue<string>());
        Assert.Equal(BlockTypes.Math, parsedChildren[1]!["type"]!.GetValue<string>());
        Assert.Equal(
            "\\int_0^1 x^2 dx",
            parsedChildren[1]!["data"]![AttributeKeys.Latex]!.GetValue<string>());

        var reloaded = DocumentJson.Deserialize(json, registry);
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
        Assert.Equal(json, DocumentJson.Serialize(reloaded, registry));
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

        var json = DocumentJson.Serialize(document, registry);
        var parsed = JsonNode.Parse(json)!["document"]!["children"]!.AsArray();
        Assert.Equal(3, parsed.Count);
        Assert.Equal(BlockTypes.Bookmark, parsed[0]!["type"]!.GetValue<string>());
        Assert.Equal(
            "https://avaloniaui.net",
            parsed[0]!["data"]![AttributeKeys.Url]!.GetValue<string>());
        Assert.Equal(
            "Avalonia UI",
            parsed[0]!["data"]![AttributeKeys.Title]!.GetValue<string>());
        Assert.Equal(
            "Cross-platform .NET UI framework",
            parsed[0]!["data"]![AttributeKeys.Description]!.GetValue<string>());
        Assert.Equal(
            "Avalonia",
            parsed[0]!["data"]![AttributeKeys.SiteName]!.GetValue<string>());
        Assert.Equal(
            "YouTube",
            parsed[1]!["data"]![AttributeKeys.Provider]!.GetValue<string>());
        Assert.Equal(
            "https://i.ytimg.com/vi/example/hqdefault.jpg",
            parsed[1]!["data"]![AttributeKeys.ThumbnailUrl]!.GetValue<string>());
        Assert.Equal(
            "guide.pdf",
            parsed[2]!["data"]![AttributeKeys.FileName]!.GetValue<string>());

        var reloaded = DocumentJson.Deserialize(json, registry);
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

        Assert.Equal(json, DocumentJson.Serialize(reloaded, registry));
    }

    [Fact]
    public void NodeOverloadsUseRegistryAndRejectNullRegistry()
    {
        var registry = CreateCustomRegistry();
        var calloutObject = JsonNode.Parse("""{"type":"card","data":{"delta":[{"insert":"hi"}]}}""")!.AsObject();

        var node = DocumentJson.DeserializeNode(calloutObject, registry);
        Assert.Equal("hi", node.Delta!.PlainText);

        var serializedNode = DocumentJson.SerializeNode(node, registry);
        Assert.Equal("hi", serializedNode["data"]![AttributeKeys.Delta]![0]!["insert"]!.GetValue<string>());

        Assert.Throws<ArgumentNullException>(() => DocumentJson.Deserialize("{}", null!));
        Assert.Throws<ArgumentNullException>(() => DocumentJson.Serialize(Document.Blank(), null!));
        Assert.Throws<ArgumentNullException>(() => DocumentJson.DeserializeNode(calloutObject, null!));
        Assert.Throws<ArgumentNullException>(() => DocumentJson.SerializeNode(node, null!));
    }

    [Fact]
    public void DefaultOverloadsMatchRegistryOverloadsForBuiltInBlocks()
    {
        const string json = """
            {"document":{"type":"page","children":[{"type":"paragraph","data":{"align":"left"}},{"type":"divider"},{"type":"heading","data":{"delta":[{"insert":"Title","attributes":{"italic":true}}],"level":2}}]}}
            """;

        var defaultDocument = DocumentJson.Deserialize(json);
        var registryDocument = DocumentJson.Deserialize(json, BlockRegistry.CreateDefault());

        Assert.Equal(TextDelta.Empty, defaultDocument.Root.Children[0].Delta);
        Assert.Null(defaultDocument.Root.Children[1].Delta);
        Assert.Equal(TextDelta.Empty, registryDocument.Root.Children[0].Delta);
        Assert.Null(registryDocument.Root.Children[1].Delta);
        Assert.True(defaultDocument.Root.Children[2].Delta!.Runs[0].Attributes.GetBool(InlineKeys.Italic));

        Assert.Equal(DocumentJson.Serialize(defaultDocument), DocumentJson.Serialize(registryDocument));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse(json),
                JsonNode.Parse(DocumentJson.Serialize(registryDocument, BlockRegistry.CreateDefault()))));
    }
}
