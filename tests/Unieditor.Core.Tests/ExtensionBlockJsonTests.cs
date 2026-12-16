using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ExtensionBlockJsonTests
{
    private static Attributes Attrs(params (string Key, object Value)[] pairs)
    {
        var entries = new KeyValuePair<string, JsonNode?>[pairs.Length];
        for (var i = 0; i < pairs.Length; i++)
        {
            var (key, value) = pairs[i];
            JsonNode? node = value switch
            {
                bool boolean => JsonValue.Create(boolean),
                int number => JsonValue.Create(number),
                string text => JsonValue.Create(text),
                _ => throw new ArgumentException("Unsupported test attribute value."),
            };
            entries[i] = new KeyValuePair<string, JsonNode?>(key, node);
        }

        return Attributes.From(entries);
    }

    [Fact]
    public void DefaultRegistryLoadsAndSavesExtensionBlocksWithEmptyAndRichDeltas()
    {
        const string json = """
            {"document":{"type":"page","children":[{"type":"code","data":{"language":"rust"}},{"type":"callout","data":{"icon":"📌","bg_color":"#E0F2FE","delta":[{"insert":"Remember"},{"insert":" this","attributes":{"bold":true}}]}},{"type":"column_list","children":[{"type":"column","children":[{"type":"paragraph","data":{"delta":[{"insert":"Left"}]}}]},{"type":"column","children":[{"type":"paragraph"}]}]}]}}
            """;

        var document = DocumentJson.Deserialize(json);

        var code = document.Root.Children[0];
        Assert.Equal(BlockTypes.Code, code.Type);
        Assert.True(code.IsTextBlock);
        Assert.Equal(TextDelta.Empty, code.Delta);
        Assert.Equal("rust", code.Attributes.GetString(AttributeKeys.Language));

        var callout = document.Root.Children[1];
        Assert.Equal(BlockTypes.Callout, callout.Type);
        Assert.Equal("📌", callout.Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal("#E0F2FE", callout.Attributes.GetString(AttributeKeys.BackgroundColor));
        Assert.Equal("Remember this", callout.Delta!.PlainText);
        Assert.True(callout.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));

        var columns = document.Root.Children[2];
        Assert.Equal(BlockTypes.ColumnList, columns.Type);
        Assert.Null(columns.Delta);
        Assert.Equal(2, columns.Children.Count);
        Assert.All(columns.Children, column =>
        {
            Assert.Equal(BlockTypes.Column, column.Type);
            Assert.Null(column.Delta);
            Assert.Single(column.Children);
        });
        Assert.Equal("Left", columns.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal(TextDelta.Empty, columns.Children[1].Children[0].Delta);

        var serialized = DocumentJson.Serialize(document);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(serialized)));

        var reloaded = DocumentJson.Deserialize(serialized);
        Assert.Equal(TextDelta.Empty, reloaded.Root.Children[0].Delta);
        Assert.Equal("Remember this", reloaded.Root.Children[1].Delta!.PlainText);
        Assert.Equal(2, reloaded.Root.Children[2].Children.Count);
    }

    [Fact]
    public void DocumentWithCodeCalloutAndColumnsRoundTripsThroughRegistry()
    {
        var registry = BlockRegistry.CreateDefault();
        var calloutDelta = new TextDelta(
            new TextInsert("Note "),
            new TextInsert("bold", Attrs((InlineKeys.Bold, true))));
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(
                    BlockTypes.Code,
                    Attrs((AttributeKeys.Language, "csharp")),
                    TextDelta.FromPlainText("var x = 1;\nConsole.WriteLine(x);")),
                new Node(
                    BlockTypes.Callout,
                    Attrs((AttributeKeys.Icon, "💡"), (AttributeKeys.BackgroundColor, "#FEF3C7")),
                    calloutDelta),
                new Node(
                    BlockTypes.ColumnList,
                    children:
                    [
                        new Node(
                            BlockTypes.Column,
                            children:
                            [
                                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("First column")),
                                new Node(
                                    BlockTypes.BulletedList,
                                    delta: TextDelta.FromPlainText("First item")),
                            ]),
                        new Node(
                            BlockTypes.Column,
                            children:
                            [
                                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Second column")),
                                new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
                            ]),
                    ]),
            ]));

        var json = DocumentJson.Serialize(document, registry);

        Assert.DoesNotContain("\"type\":\"column\",\"data\"", json);
        var parsed = JsonNode.Parse(json)!["document"]!["children"]!.AsArray();
        Assert.Equal(BlockTypes.Code, parsed[0]!["type"]!.GetValue<string>());
        Assert.Equal(BlockTypes.Callout, parsed[1]!["type"]!.GetValue<string>());
        Assert.Equal(BlockTypes.ColumnList, parsed[2]!["type"]!.GetValue<string>());

        var reloaded = DocumentJson.Deserialize(json, registry);
        var code = reloaded.Root.Children[0];
        Assert.Equal("csharp", code.Attributes.GetString(AttributeKeys.Language));
        Assert.Equal("var x = 1;\nConsole.WriteLine(x);", code.Delta!.PlainText);

        var callout = reloaded.Root.Children[1];
        Assert.Equal("💡", callout.Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal("#FEF3C7", callout.Attributes.GetString(AttributeKeys.BackgroundColor));
        Assert.Equal("Note bold", callout.Delta!.PlainText);
        Assert.True(callout.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));

        var columns = reloaded.Root.Children[2];
        Assert.All(columns.Children, column => Assert.Null(column.Delta));
        Assert.Equal("First column", columns.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal("First item", columns.Children[0].Children[1].Delta!.PlainText);
        Assert.Equal("Second column", columns.Children[1].Children[0].Delta!.PlainText);
        Assert.Equal(TextDelta.Empty, columns.Children[1].Children[1].Delta);

        Assert.Equal(json, DocumentJson.Serialize(reloaded, registry));
    }
}
