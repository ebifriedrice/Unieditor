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
            Type = "callout",
            IsTextBlock = true,
            AllowsChildren = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = "callout",
        });
        registry.Register(new BlockDefinition
        {
            Type = "columns",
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
            {"document":{"type":"page","children":[{"type":"callout","data":{"color":"amber","custom":{"nested":true}}}]}}
            """;

        var document = DocumentJson.Deserialize(json, registry);

        var callout = document.Root.Children[0];
        Assert.Equal("callout", callout.Type);
        Assert.True(callout.IsTextBlock);
        Assert.Equal(TextDelta.Empty, callout.Delta);
        Assert.Equal("amber", callout.Attributes.GetString("color"));
        Assert.True(callout.Attributes.Get("custom")!["nested"]!.GetValue<bool>());

        var serialized = DocumentJson.Serialize(document, registry);
        var node = JsonNode.Parse(serialized)!["document"]!["children"]![0]!;
        Assert.Equal("callout", node["type"]!.GetValue<string>());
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
            {"document":{"type":"page","children":[{"type":"callout","data":{"delta":[{"insert":"Note "},{"insert":"bold","attributes":{"bold":true}}],"emoji":"note"}}]}}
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
            {"document":{"type":"page","children":[{"type":"columns","data":{"gap":12},"children":[{"type":"callout"},{"type":"mystery","data":{"payload":{"a":1}},"extraTop":"kept"}]}]}}
            """;

        var document = DocumentJson.Deserialize(json, registry);

        var columns = document.Root.Children[0];
        Assert.Equal("columns", columns.Type);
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
    public void NodeOverloadsUseRegistryAndRejectNullRegistry()
    {
        var registry = CreateCustomRegistry();
        var calloutObject = JsonNode.Parse("""{"type":"callout","data":{"delta":[{"insert":"hi"}]}}""")!.AsObject();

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
