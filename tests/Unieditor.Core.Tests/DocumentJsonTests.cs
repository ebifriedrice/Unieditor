using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DocumentJsonTests
{
    [Fact]
    public void FixtureRoundTripsSemanticallyAndOmitsRuntimeIds()
    {
        var fixtureJson = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "appflowy-sample.json"));
        var originalNode = JsonNode.Parse(fixtureJson)!;

        var document = DocumentJson.Deserialize(fixtureJson);

        Assert.Equal(BlockTypes.Page, document.Root.Type);
        Assert.Equal(12, document.Root.Children.Count);

        var entries = document.Enumerate().ToArray();
        Assert.Equal(16, entries.Length);
        var ids = entries.Select(entry => entry.Node.Id).ToArray();
        Assert.All(ids, id => Assert.False(string.IsNullOrWhiteSpace(id)));
        Assert.Equal(ids.Length, ids.Distinct().Count());

        var paragraph = document.Root.Children[0];
        Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
        Assert.Equal("left", paragraph.Attributes.GetString(AttributeKeys.Align));
        Assert.False(paragraph.Attributes.ContainsKey(AttributeKeys.Delta));
        Assert.Equal("welcome", paragraph.Attributes.Get("customBlockMeta")!["tags"]![1]!.GetValue<string>());
        Assert.True(paragraph.Attributes.Get("extraArray")![2]!["nested"]!.GetValue<bool>());
        Assert.Equal(
            "Welcome to Unieditor — italic and code() with a link and 你好",
            paragraph.Delta!.PlainText);
        Assert.Equal(9, paragraph.Delta.Runs.Count);

        var runs = paragraph.Delta.Runs;
        var boldRun = runs[1];
        Assert.Equal("Unieditor", boldRun.Text);
        Assert.True(boldRun.Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("#2F80ED", boldRun.Attributes.GetString(InlineKeys.FontColor));

        var italicRun = runs[3];
        Assert.Equal("italic", italicRun.Text);
        Assert.True(italicRun.Attributes.GetBool(InlineKeys.Italic));
        Assert.Equal("#FFF2CC", italicRun.Attributes.GetString(InlineKeys.BgColor));

        var codeRun = runs[5];
        Assert.Equal("code()", codeRun.Text);
        Assert.True(codeRun.Attributes.GetBool(InlineKeys.Code));
        Assert.Equal("JetBrains Mono", codeRun.Attributes.GetString(InlineKeys.FontFamily));

        var linkRun = runs[7];
        Assert.Equal("a link", linkRun.Text);
        Assert.Equal("https://example.com/docs", linkRun.Attributes.GetString(InlineKeys.Href));
        Assert.True(linkRun.Attributes.GetBool(InlineKeys.Underline));
        Assert.False(linkRun.Attributes.GetBool(InlineKeys.Strikethrough));

        var customInlineRun = runs[8];
        Assert.Contains("你好", customInlineRun.Text, StringComparison.Ordinal);
        Assert.Equal(1, customInlineRun.Attributes.Get("custom_inline")!["weight"]!.GetValue<int>());

        var heading1 = document.Root.Children[1];
        Assert.Equal(BlockTypes.Heading, heading1.Type);
        Assert.Equal(1, heading1.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("Getting Started", heading1.Delta!.PlainText);
        Assert.Equal(3, document.Root.Children[2].Attributes.GetInt(AttributeKeys.Level));

        Assert.True(document.Root.Children[3].Attributes.GetBool(AttributeKeys.Checked));
        Assert.False(document.Root.Children[4].Attributes.GetBool(AttributeKeys.Checked));

        var bulleted = document.Root.Children[5];
        Assert.Equal(BlockTypes.BulletedList, bulleted.Type);
        Assert.Single(bulleted.Children);
        Assert.Equal(BlockTypes.BulletedList, bulleted.Children[0].Type);
        Assert.Equal("Nested bullet", bulleted.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.NumberedList, document.Root.Children[6].Type);
        Assert.Equal(BlockTypes.NumberedList, document.Root.Children[7].Type);

        var quote = document.Root.Children[8];
        Assert.Equal(BlockTypes.Quote, quote.Type);
        Assert.Equal("#F5F5F5", quote.Attributes.GetString(AttributeKeys.BgColor));
        Assert.Equal("Quoted text", quote.Delta!.PlainText);

        var divider = document.Root.Children[9];
        Assert.Equal(BlockTypes.Divider, divider.Type);
        Assert.Null(divider.Delta);
        Assert.True(divider.Attributes.IsEmpty);
        Assert.Empty(divider.Children);

        var image = document.Root.Children[10];
        Assert.Equal(BlockTypes.Image, image.Type);
        Assert.Equal("https://example.com/image.png", image.Attributes.GetString("url"));
        Assert.Equal(640, image.Attributes.GetInt("width"));
        Assert.Equal("upload", image.Attributes.Get("customMeta")!["source"]!.GetValue<string>());
        Assert.Equal(-3.5, image.Attributes.Get("coordinates")![1]!.GetValue<double>());
        Assert.Equal("kept", image.ExtraFields["extraNodeField"]!["note"]!.GetValue<string>());

        var table = document.Root.Children[11];
        Assert.Equal(BlockTypes.Table, table.Type);
        Assert.Equal(2, table.Children.Count);
        Assert.Equal(BlockTypes.TableCell, table.Children[0].Type);
        Assert.Equal("Cell A", table.Children[0].Delta!.PlainText);
        Assert.True(table.Children[0].Delta!.Runs[0].Attributes.GetBool(InlineKeys.Code));
        Assert.Equal("Cell B", table.Children[1].Delta!.PlainText);

        var serialized = DocumentJson.Serialize(document);
        var serializedNode = JsonNode.Parse(serialized)!;
        AssertNoIdProperty(serializedNode);
        Assert.DoesNotContain("\"id\"", serialized);
        Assert.True(JsonNode.DeepEquals(originalNode, serializedNode));
        AssertAllNodesHaveIds(document.Root);

        var reloaded = DocumentJson.Deserialize(serialized);
        var reloadedEntries = reloaded.Enumerate().ToArray();
        Assert.Equal(16, reloadedEntries.Length);
        var reloadedIds = reloadedEntries.Select(entry => entry.Node.Id).ToHashSet();
        Assert.Equal(16, reloadedIds.Count);
        Assert.Empty(ids.Intersect(reloadedIds));

        var indented = DocumentJson.Serialize(document, indented: true);
        Assert.Contains('\n', indented);
        Assert.True(JsonNode.DeepEquals(originalNode, JsonNode.Parse(indented)));
    }

    [Fact]
    public void DeserializeAcceptsBareRootNode()
    {
        const string json = """{"type":"paragraph","data":{"delta":[{"insert":"hello"}]}}""";
        var document = DocumentJson.Deserialize(json);

        Assert.Equal(BlockTypes.Paragraph, document.Root.Type);
        Assert.Equal("hello", document.Root.Delta!.PlainText);
        Assert.Empty(document.Root.Children);

        var wrapped = JsonNode.Parse(DocumentJson.Serialize(document))!.AsObject();
        Assert.True(wrapped.ContainsKey("document"));
        Assert.Equal(BlockTypes.Paragraph, wrapped["document"]!["type"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), wrapped["document"]));
    }

    [Fact]
    public void BlankDocumentRoundTripsWithEmptyDeltaSemantics()
    {
        var withText = Document.Blank();
        var serialized = DocumentJson.Serialize(withText);
        var expected = JsonNode.Parse("""{"document":{"type":"page","children":[{"type":"paragraph"}]}}""")!;

        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(serialized)));

        var loaded = DocumentJson.Deserialize(serialized);
        Assert.Equal(BlockTypes.Page, loaded.Root.Type);
        Assert.Single(loaded.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, loaded.Root.Children[0].Type);
        Assert.True(loaded.Root.Children[0].IsTextBlock);
        Assert.Equal(TextDelta.Empty, loaded.Root.Children[0].Delta);
        Assert.Equal(serialized, DocumentJson.Serialize(loaded));

        var withoutTextSerialized = DocumentJson.Serialize(Document.Blank(withInitialText: false));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""{"document":{"type":"page"}}""")!,
                JsonNode.Parse(withoutTextSerialized)!));
    }

    [Fact]
    public void NullDataValuesAreOmittedAtTopLevelButKeptInsideUnknownObjects()
    {
        const string json = """
            {"document":{"type":"paragraph","data":{"align":null,"level":2,"meta":{"nullable":null},"delta":[{"insert":"x"}]}}}
            """;

        var document = DocumentJson.Deserialize(json);
        var node = document.Root;

        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Align));
        Assert.Equal(2, node.Attributes.GetInt(AttributeKeys.Level));
        Assert.True(node.Attributes.Get("meta")!.AsObject().ContainsKey("nullable"));
        Assert.Null(node.Attributes.Get("meta")!["nullable"]);

        var serialized = JsonNode.Parse(DocumentJson.Serialize(document))!;
        var data = serialized["document"]!["data"]!.AsObject();
        Assert.False(data.ContainsKey(AttributeKeys.Align));
        Assert.Equal(2, data[AttributeKeys.Level]!.GetValue<int>());
        Assert.True(data["meta"]!.AsObject().ContainsKey("nullable"));
        Assert.Null(data["meta"]!["nullable"]);
        Assert.Equal("x", data[AttributeKeys.Delta]![0]!["insert"]!.GetValue<string>());
    }

    [Fact]
    public void NodeIdsInInputAreIgnoredAndNeverSerialized()
    {
        const string json = """
            {"document":{"type":"page","id":"root-id","children":[{"type":"paragraph","id":"node-id","data":{"delta":[{"insert":"x"}]}}]}}
            """;

        var document = DocumentJson.Deserialize(json);

        Assert.NotEqual("root-id", document.Root.Id);
        Assert.NotEqual("node-id", document.Root.Children[0].Id);

        var serialized = DocumentJson.Serialize(document);
        Assert.DoesNotContain("root-id", serialized);
        Assert.DoesNotContain("node-id", serialized);
        AssertNoIdProperty(JsonNode.Parse(serialized));
    }

    [Fact]
    public void SerializeNodeOmitsEmptyDataAndChildrenAndLiftsDeltaOutOfAttributes()
    {
        var divider = new Node(BlockTypes.Divider);
        var dividerJson = DocumentJson.SerializeNode(divider);
        Assert.Equal(BlockTypes.Divider, dividerJson["type"]!.GetValue<string>());
        Assert.False(dividerJson.ContainsKey("data"));
        Assert.False(dividerJson.ContainsKey("children"));

        var paragraph = new Node(
            BlockTypes.Paragraph,
            Attributes.Empty.Set(AttributeKeys.Align, "center"),
            TextDelta.Empty);
        var paragraphJson = DocumentJson.SerializeNode(paragraph);
        var paragraphData = paragraphJson["data"]!.AsObject();
        Assert.Equal("center", paragraphData[AttributeKeys.Align]!.GetValue<string>());
        Assert.False(paragraphData.ContainsKey(AttributeKeys.Delta));
        Assert.False(paragraph.Attributes.ContainsKey(AttributeKeys.Delta));

        var withText = new Node(
            BlockTypes.Paragraph,
            Attributes.Empty.Set(AttributeKeys.Align, "right"),
            TextDelta.FromPlainText("hello"));
        var withTextJson = DocumentJson.SerializeNode(withText);
        var textData = withTextJson["data"]!.AsObject();
        Assert.Equal("right", textData[AttributeKeys.Align]!.GetValue<string>());
        Assert.Equal("hello", textData[AttributeKeys.Delta]![0]!["insert"]!.GetValue<string>());

        var page = new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("one")),
                new Node(BlockTypes.Divider),
            ]);
        var pageJson = DocumentJson.SerializeNode(page);
        Assert.Equal(2, pageJson["children"]!.AsArray().Count);
    }

    [Fact]
    public void MalformedInputThrowsDocumentFormatException()
    {
        string[] malformed =
        [
            "",
            "   ",
            "{bad",
            "[]",
            "null",
            "\"text\"",
            """{"document":[]}""",
            """{"document":null}""",
            """{"data":{}}""",
            """{"type":""}""",
            """{"type":123}""",
            """{"type":"paragraph","data":[]}""",
            """{"type":"paragraph","data":null}""",
            """{"type":"page","children":{}}""",
            """{"type":"page","children":[1]}""",
            """{"type":"paragraph","data":{"delta":{}}}""",
            """{"type":"paragraph","data":{"delta":[{"insert":5}]}}""",
            """{"type":"paragraph","data":{"delta":[{"delete":1,"attributes":{"bold":true}}]}}""",
        ];

        foreach (var json in malformed)
        {
            var exception = Assert.Throws<DocumentFormatException>(() => DocumentJson.Deserialize(json));
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.IsAssignableFrom<FormatException>(exception);
        }

        Assert.Throws<DocumentFormatException>(() => DocumentJson.Deserialize(null!));
        Assert.Throws<ArgumentNullException>(() => DocumentJson.Serialize(null!));
        Assert.Throws<ArgumentNullException>(() => DocumentJson.SerializeNode(null!));
        Assert.Throws<ArgumentNullException>(() => DocumentJson.DeserializeNode(null!));
    }

    private static void AssertNoIdProperty(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                Assert.False(obj.ContainsKey("id"));
                foreach (var pair in obj)
                {
                    AssertNoIdProperty(pair.Value);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    AssertNoIdProperty(item);
                }

                break;
        }
    }

    private static void AssertAllNodesHaveIds(Node node)
    {
        Assert.False(string.IsNullOrWhiteSpace(node.Id));
        foreach (var child in node.Children)
        {
            AssertAllNodesHaveIds(child);
        }
    }
}
