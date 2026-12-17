using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ExtensionBlockXmlTests
{
    private static Attributes Attrs(params (string Key, object Value)[] pairs)
    {
        var entries = new KeyValuePair<string, XmlValue?>[pairs.Length];
        for (var i = 0; i < pairs.Length; i++)
        {
            var (key, value) = pairs[i];
            entries[i] = new KeyValuePair<string, XmlValue?>(key, XmlValue.From(value));
        }

        return Attributes.From(entries);
    }

    [Fact]
    public void DefaultRegistryLoadsAndSavesExtensionBlocksWithEmptyAndRichDeltas()
    {
        const string xml = """
            <uneditor version="1">
              <document>
                <page>
                  <code language="rust"/>
                  <callout bg_color="#E0F2FE" icon="📌"><text>Remember</text><text bold="true"> this</text></callout>
                  <column-list>
                    <column>
                      <paragraph><text>Left</text></paragraph>
                    </column>
                    <column>
                      <paragraph/>
                    </column>
                  </column-list>
                </page>
              </document>
            </uneditor>
            """;

        var document = DocumentXml.Deserialize(xml);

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

        var serialized = DocumentXml.Serialize(document, indented: false);
        Assert.Contains("<code language=\"rust\"/>", serialized);
        Assert.Contains("<callout bg_color=\"#E0F2FE\" icon=\"📌\"><text>Remember</text><text bold=\"true\"> this</text></callout>", serialized);
        Assert.Contains("<column-list><column><paragraph><text>Left</text></paragraph></column><column><paragraph/></column></column-list>", serialized);
        Assert.Equal(serialized, DocumentXml.Serialize(DocumentXml.Deserialize(serialized), indented: false));

        var reloaded = DocumentXml.Deserialize(serialized);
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

        var xml = DocumentXml.Serialize(document, registry, indented: false);

        Assert.DoesNotContain("<block type=\"column\"", xml);
        Assert.Contains("<code language=\"csharp\"><text>var x = 1;\nConsole.WriteLine(x);</text></code>", xml);
        Assert.Contains("<callout bg_color=\"#FEF3C7\" icon=\"💡\"><text>Note </text><text bold=\"true\">bold</text></callout>", xml);
        Assert.Contains("<column-list>", xml);

        var reloaded = DocumentXml.Deserialize(xml, registry);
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

        Assert.Equal(xml, DocumentXml.Serialize(reloaded, registry, indented: false));
    }
}
