using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DocumentXmlTests
{
    private static string ReadFixture(string name)
    {
        return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name))
            .TrimEnd('\r', '\n');
    }

    [Fact]
    public void FixtureRoundTripsSemanticallyAndOmitsRuntimeIds()
    {
        var fixtureXml = ReadFixture("document-sample.xml");

        var document = DocumentXml.Deserialize(fixtureXml);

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
        Assert.Equal("14", quote.Delta.Runs[1].Attributes.GetString(InlineKeys.FontSize));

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

        var serialized = DocumentXml.Serialize(document, indented: false);
        Assert.DoesNotContain(" id=", serialized);
        Assert.DoesNotContain(" id>", serialized);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?><uneditor version=\"1\">", serialized);
        Assert.DoesNotContain('\n', serialized);
        AssertAllNodesHaveIds(document.Root);

        var reloaded = DocumentXml.Deserialize(serialized);
        var reloadedEntries = reloaded.Enumerate().ToArray();
        Assert.Equal(16, reloadedEntries.Length);
        var reloadedIds = reloadedEntries.Select(entry => entry.Node.Id).ToHashSet();
        Assert.Equal(16, reloadedIds.Count);
        Assert.Empty(ids.Intersect(reloadedIds));

        var indented = DocumentXml.Serialize(document, indented: true);
        Assert.Contains('\n', indented);
        Assert.Equal(fixtureXml, indented);
    }

    [Fact]
    public void CompactAndIndentedOutputDescribeTheSameDocument()
    {
        var fixtureXml = ReadFixture("document-sample.xml");
        var document = DocumentXml.Deserialize(fixtureXml);
        var compact = DocumentXml.Serialize(document, indented: false);
        var indented = DocumentXml.Serialize(document, indented: true);

        Assert.DoesNotContain('\n', compact);
        Assert.Contains('\n', indented);
        Assert.Equal(fixtureXml, indented);
        Assert.Equal(compact, DocumentXml.Serialize(DocumentXml.Deserialize(compact), indented: false));
        Assert.Equal(indented, DocumentXml.Serialize(DocumentXml.Deserialize(indented), indented: true));
    }

    [Fact]
    public void DeserializeAcceptsWrappedNonPageRootBlock()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <uneditor version="1">
              <document>
                <paragraph><text>hello</text></paragraph>
              </document>
            </uneditor>
            """;
        var document = DocumentXml.Deserialize(xml);

        Assert.Equal(BlockTypes.Paragraph, document.Root.Type);
        Assert.Equal("hello", document.Root.Delta!.PlainText);
        Assert.Empty(document.Root.Children);

        var serialized = DocumentXml.Serialize(document, indented: false);
        Assert.Contains("<document><paragraph><text>hello</text></paragraph></document>", serialized);
    }

    [Fact]
    public void BlankDocumentRoundTripsWithEmptyDeltaSemantics()
    {
        var withText = Document.Blank();
        var serialized = DocumentXml.Serialize(withText, indented: false);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><uneditor version=\"1\"><document><page><paragraph/></page></document></uneditor>",
            serialized);

        var loaded = DocumentXml.Deserialize(serialized);
        Assert.Equal(BlockTypes.Page, loaded.Root.Type);
        Assert.Single(loaded.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, loaded.Root.Children[0].Type);
        Assert.True(loaded.Root.Children[0].IsTextBlock);
        Assert.Equal(TextDelta.Empty, loaded.Root.Children[0].Delta);
        Assert.Equal(serialized, DocumentXml.Serialize(loaded, indented: false));

        var withoutTextSerialized = DocumentXml.Serialize(Document.Blank(withInitialText: false), indented: false);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><uneditor version=\"1\"><document><page/></document></uneditor>",
            withoutTextSerialized);
    }

    [Fact]
    public void NullDataValuesAreOmittedAtTopLevelButKeptInsideUnknownObjects()
    {
        var node = new Node(
            BlockTypes.Heading,
            Attributes.Empty
                .Set("meta", XmlValue.Object(("nullable", null)))
                .Set(AttributeKeys.Level, 2),
            TextDelta.FromPlainText("x"));
        var document = new Document(new Node(BlockTypes.Page, children: [node]));

        Assert.False(node.Attributes.ContainsKey("align"));
        Assert.Equal(2, node.Attributes.GetInt(AttributeKeys.Level));
        Assert.True(node.Attributes["meta"]!.Members.ContainsKey("nullable"));
        Assert.Null(node.Attributes["meta"]!["nullable"]);

        var serialized = DocumentXml.Serialize(document, indented: false);
        Assert.Contains("level=\"2\"", serialized);
        Assert.Contains("meta=\"{nullable: null}\"", serialized);
        Assert.Contains("<text>x</text>", serialized);

        var reloaded = DocumentXml.Deserialize(serialized);
        Assert.False(reloaded.Root.Children[0].Attributes.ContainsKey("align"));
        Assert.Equal(2, reloaded.Root.Children[0].Attributes.GetInt(AttributeKeys.Level));
        Assert.True(reloaded.Root.Children[0].Attributes["meta"]!.Members.ContainsKey("nullable"));
        Assert.Null(reloaded.Root.Children[0].Attributes["meta"]!["nullable"]);
    }

    [Fact]
    public void NodeIdsInInputAreIgnoredAndNeverSerialized()
    {
        var document = DocumentXml.Deserialize(ReadFixture("document-sample.xml"));
        var originalRootId = document.Root.Id;
        var originalChildId = document.Root.Children[0].Id;

        var serialized = DocumentXml.Serialize(document);
        Assert.DoesNotContain("root-id", serialized);
        Assert.DoesNotContain("node-id", serialized);
        Assert.DoesNotContain(originalRootId, serialized);
        Assert.DoesNotContain(originalChildId, serialized);

        const string xmlWithIds = """
            <uneditor version="1">
              <document>
                <page id="root-id">
                  <paragraph id="node-id"><text>x</text></paragraph>
                </page>
              </document>
            </uneditor>
            """;
        var loaded = DocumentXml.Deserialize(xmlWithIds);
        Assert.NotEqual("root-id", loaded.Root.Id);
        Assert.NotEqual("node-id", loaded.Root.Children[0].Id);
        Assert.Null(loaded.Root.Attributes.GetString("id"));
        Assert.Null(loaded.Root.Children[0].Attributes.GetString("id"));
        Assert.DoesNotContain("root-id", DocumentXml.Serialize(loaded));
        Assert.DoesNotContain("node-id", DocumentXml.Serialize(loaded));
    }

    [Fact]
    public void SerializeNodeOmitsEmptyContentAndRoundTripsBlockElements()
    {
        var divider = new Node(BlockTypes.Divider);
        var dividerXml = DocumentXml.SerializeNode(divider);
        Assert.Equal("<divider/>", dividerXml);

        var paragraph = new Node(
            BlockTypes.Paragraph,
            Attributes.Empty.Set(AttributeKeys.Align, "center"),
            TextDelta.Empty);
        var paragraphXml = DocumentXml.SerializeNode(paragraph);
        Assert.Equal("<paragraph align=\"center\"/>", paragraphXml);
        Assert.False(paragraph.Attributes.ContainsKey(AttributeKeys.Delta));

        var withText = new Node(
            BlockTypes.Paragraph,
            Attributes.Empty.Set(AttributeKeys.Align, "right"),
            TextDelta.FromPlainText("hello"));
        var withTextXml = DocumentXml.SerializeNode(withText, indented: false);
        Assert.Equal("<paragraph align=\"right\"><text>hello</text></paragraph>", withTextXml);

        var page = new Node(
            BlockTypes.Page,
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("one")),
                new Node(BlockTypes.Divider),
            ]);
        var pageXml = DocumentXml.SerializeNode(page, indented: false);
        Assert.Equal("<page><paragraph><text>one</text></paragraph><divider/></page>", pageXml);

        var node = DocumentXml.DeserializeNode(pageXml);
        Assert.Equal(2, node.Children.Count);
        Assert.Equal(BlockTypes.Divider, node.Children[1].Type);
        Assert.Equal("one", node.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void MalformedXmlThrowsDocumentFormatExceptionWithClearMessages()
    {
        string[] malformed =
        [
            "",
            "   ",
            "<uneditor",
            "<other version=\"1\"><document><page/></document></other>",
            "<uneditor><document><page/></document></uneditor>",
            "<uneditor version=\"2\"><document><page/></document></uneditor>",
            "<uneditor version=\"one\"><document><page/></document></uneditor>",
            "<uneditor version=\"1\"/>",
            "<uneditor version=\"1\"><document/></uneditor>",
            "<uneditor version=\"1\"><document><page/><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><unknown/></document></uneditor>",
            "<uneditor version=\"1\"><document><block/></document></uneditor>",
            "<uneditor version=\"1\"><document><block type=\"\"/></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph level=\"1.2.3\"/></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph level=\"999999999999999999999999\"/></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><text>a</text><text level=\"1\" level=\"2\">b</text></paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph level=\"1\"><attribute name=\"level\" value=\"2\"/></paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><extension name=\"x\" value=\"1\"/><extension name=\"x\" value=\"2\"/></paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph>stray text</paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><text><foo/></text></paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><text><char code=\"12\"/></text></paragraph></document></uneditor>",
            "<uneditor version=\"1\" extra=\"1\"><document><page/></document></uneditor>",
            "<uneditor version=\"1\"><document extra=\"1\"><page/></document></uneditor>",
        ];

        foreach (var xml in malformed)
        {
            var exception = Assert.Throws<DocumentFormatException>(() => DocumentXml.Deserialize(xml));
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.IsAssignableFrom<FormatException>(exception);
        }

        Assert.Throws<DocumentFormatException>(() => DocumentXml.Deserialize(null!));
        Assert.Throws<DocumentFormatException>(() => DocumentXml.DeserializeNode(""));
        Assert.Throws<DocumentFormatException>(() => DocumentXml.DeserializeNode(
            "<uneditor version=\"1\"><document><page/></document></uneditor>"));
        Assert.Throws<ArgumentNullException>(() => DocumentXml.Serialize(null!));
        Assert.Throws<ArgumentNullException>(() => DocumentXml.SerializeNode(null!));
        Assert.Throws<ArgumentNullException>(() => DocumentXml.Deserialize(
            "<uneditor version=\"1\"><document><page/></document></uneditor>",
            null!));
        Assert.Throws<ArgumentNullException>(() => DocumentXml.Serialize(Document.Blank(), null!));
    }

    [Fact]
    public void DtdAndExternalEntitiesAreRejected()
    {
        const string xml = """
            <?xml version="1.0"?>
            <!DOCTYPE uneditors [<!ENTITY xxe SYSTEM "file:///etc/passwd">]>
            <uneditor version="1"><document><paragraph><text>&xxe;</text></paragraph></document></uneditor>
            """;

        var exception = Assert.Throws<DocumentFormatException>(() => DocumentXml.Deserialize(xml));
        Assert.Contains("well-formed", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CommentsAndProcessingInstructionsAreIgnored()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <!-- top level comment -->
            <uneditor version="1">
              <?pi something?>
              <document>
                <!-- node comment -->
                <paragraph>
                  <text>Hello <!-- run comment -->world</text>
                </paragraph>
              </document>
            </uneditor>
            """;

        var document = DocumentXml.Deserialize(xml);
        Assert.Equal(BlockTypes.Paragraph, document.Root.Type);
        Assert.Equal("Hello world", document.Root.Delta!.PlainText);
    }

    [Fact]
    public void AllBuiltInBlockTypesUseSemanticElementNamesAndRoundTrip()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            Attributes.Empty.Set(AttributeKeys.PageTitle, "All blocks"),
            children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("paragraph")),
                new Node(
                    BlockTypes.Heading,
                    Attributes.Empty.Set(AttributeKeys.Level, 2),
                    TextDelta.FromPlainText("heading")),
                new Node(
                    BlockTypes.TodoList,
                    Attributes.Empty.Set(AttributeKeys.Checked, true),
                    TextDelta.FromPlainText("todo")),
                new Node(BlockTypes.BulletedList, delta: TextDelta.FromPlainText("bullet")),
                new Node(BlockTypes.NumberedList, delta: TextDelta.FromPlainText("number")),
                new Node(BlockTypes.Quote, delta: TextDelta.FromPlainText("quote")),
                new Node(BlockTypes.Divider),
                new Node(
                    BlockTypes.Image,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "https://example.com/image.png")
                        .Set("width", 640)
                        .Set("height", 480)
                        .Set("ratio", 1.3333333333333333)
                        .Set("caption", XmlValue.Text("14"))),
                new Node(
                    BlockTypes.File,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "/attachments/doc.pdf")
                        .Set(AttributeKeys.FileName, "doc.pdf")
                        .Set(AttributeKeys.FileSize, 6789L)
                        .Set(AttributeKeys.MimeType, "application/pdf")
                        .Set(AttributeKeys.MediaKind, "pdf")),
                new Node(
                    BlockTypes.Table,
                    Attributes.Empty
                        .Set(AttributeKeys.ColsLen, 2)
                        .Set(AttributeKeys.RowsLen, 1)
                        .Set(AttributeKeys.HeaderRow, true)
                        .Set(AttributeKeys.HeaderColumn, false)
                        .Set(AttributeKeys.ColumnWidths, XmlValue.List(0.4d, 0.6d))
                        .Set(AttributeKeys.ColDefaultWidth, 160d),
                    children:
                    [
                        new Node(
                            BlockTypes.TableCell,
                            Attributes.Empty
                                .Set(AttributeKeys.RowPosition, 0)
                                .Set(AttributeKeys.ColPosition, 0),
                            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("cell"))]),
                        new Node(
                            BlockTypes.TableCell,
                            Attributes.Empty
                                .Set(AttributeKeys.RowPosition, 0)
                                .Set(AttributeKeys.ColPosition, 1),
                            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.Empty)]),
                    ]),
                new Node(
                    BlockTypes.Code,
                    Attributes.Empty.Set(AttributeKeys.Language, "csharp"),
                    TextDelta.FromPlainText("var x = 1;")),
                new Node(
                    BlockTypes.Math,
                    Attributes.Empty.Set(AttributeKeys.Latex, "x^2")),
                new Node(
                    BlockTypes.Callout,
                    Attributes.Empty
                        .Set(AttributeKeys.Icon, "💡")
                        .Set(AttributeKeys.BackgroundColor, "#FEF3C7"),
                    TextDelta.FromPlainText("callout")),
                new Node(
                    BlockTypes.ColumnList,
                    children:
                    [
                        new Node(
                            BlockTypes.Column,
                            Attributes.Empty.Set(AttributeKeys.ColumnWidth, 0.5d),
                            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("left"))]),
                        new Node(
                            BlockTypes.Column,
                            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("right"))]),
                    ]),
                new Node(
                    BlockTypes.Bookmark,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "https://avaloniaui.net")
                        .Set(AttributeKeys.Title, "Avalonia")),
                new Node(
                    BlockTypes.Video,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "https://example.com/video")
                        .Set(AttributeKeys.Provider, "Example")),
                new Node(
                    BlockTypes.Pdf,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "https://example.com/guide.pdf")
                        .Set(AttributeKeys.FileName, "guide.pdf")),
            ]));

        var xml = DocumentXml.Serialize(document, indented: false);

        foreach (var element in new[]
        {
            "<page ", "<paragraph>", "<heading ", "<todo-list ", "<bulleted-list>",
            "<numbered-list>", "<quote>", "<divider/>", "<image ", "<file ", "<table ",
            "<cell ", "<code ", "<math ", "<callout ", "<column-list>", "<column",
            "<bookmark ", "<video ", "<pdf ",
        })
        {
            Assert.Contains(element, xml);
        }

        Assert.DoesNotContain("<block ", xml);
        Assert.Contains("ratio=\"1.3333333333333333\"", xml);
        Assert.Contains("columnWidths=\"[0.4, 0.6]\"", xml);
        Assert.Contains("caption=\"&quot;14&quot;\"", xml);
        Assert.Contains("file_size=\"6789\"", xml);
        Assert.Contains("media_kind=\"pdf\"", xml);

        var reloaded = DocumentXml.Deserialize(xml);
        Assert.Equal(BlockTypes.Page, reloaded.Root.Type);
        Assert.Equal("All blocks", reloaded.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal(document.Root.Children.Count, reloaded.Root.Children.Count);
        Assert.Equal(
            document.Root.Children.Select(child => child.Type).ToArray(),
            reloaded.Root.Children.Select(child => child.Type).ToArray());
        for (var i = 0; i < document.Root.Children.Count; i++)
        {
            Assert.True(
                document.Root.Children[i].Attributes.Equals(reloaded.Root.Children[i].Attributes),
                $"child {i} ({document.Root.Children[i].Type}) attributes differ: {document.Root.Children[i].Attributes.ToXmlString()} vs {reloaded.Root.Children[i].Attributes.ToXmlString()}");
        }
        Assert.Equal(document.Root.Children.Select(child => child.Delta).ToArray(), reloaded.Root.Children.Select(child => child.Delta).ToArray());
        Assert.Equal(xml, DocumentXml.Serialize(reloaded, indented: false));
    }

    [Fact]
    public void RichTextPreservesWhitespaceSpecialCharactersUnicodeAndControlCharacters()
    {
        var delta = new TextDelta(
            new TextInsert(
                "  leading and trailing  ",
                Attributes.Empty.Set(InlineKeys.Bold, true)),
            new TextInsert(
                "line1\nline2\ttab\r\nend",
                Attributes.Empty.Set(InlineKeys.Italic, true)),
            new TextInsert(
                "<tag attr=\"x\">&' ]]> </tag>",
                Attributes.Empty.Set(InlineKeys.Underline, true)),
            new TextInsert(
                "emoji 😀 你好 🚀 ￼",
                Attributes.Empty.Set(InlineKeys.Code, true)),
            new TextInsert(
                "ctrl\u0001nul\u0000lone\uD800end",
                Attributes.Empty.Set(InlineKeys.Strikethrough, true)));
        var document = new Document(new Node(
            BlockTypes.Page,
            children: [new Node(BlockTypes.Paragraph, delta: delta)]));

        var compact = DocumentXml.Serialize(document, indented: false);
        var indented = DocumentXml.Serialize(document, indented: true);

        Assert.DoesNotContain('\r', compact);
        Assert.DoesNotContain("\u0001", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("\u0000", compact, StringComparison.Ordinal);
        Assert.Contains("&lt;tag attr=&quot;x&quot;&gt;&amp;' ]]&gt; &lt;/tag&gt;", compact);
        Assert.Contains("<char code=\"000D\"/>", compact);
        Assert.Contains("<char code=\"0001\"/>", compact);
        Assert.Contains("<char code=\"0000\"/>", compact);
        Assert.Contains("<char code=\"D800\"/>", compact);

        foreach (var xml in new[] { compact, indented })
        {
            var reloaded = DocumentXml.Deserialize(xml);
            var paragraph = reloaded.Root.Children[0];
            Assert.Equal(delta, paragraph.Delta);
            Assert.Equal(delta.PlainText, paragraph.Delta!.PlainText);
            Assert.Equal(delta.Runs.Count, paragraph.Delta.Runs.Count);
            for (var i = 0; i < delta.Runs.Count; i++)
            {
                Assert.Equal(delta.Runs[i].Text, paragraph.Delta.Runs[i].Text);
                Assert.Equal(delta.Runs[i].Attributes, paragraph.Delta.Runs[i].Attributes);
            }

            Assert.Equal(delta.PlainText.Length, paragraph.Delta.Length);
        }
    }

    [Fact]
    public void HandFormattedIndentedXmlIgnoresStructuralWhitespaceButPreservesRunWhitespace()
    {
        const string xml = """
            <uneditor version="1">
              <document>
                <page>
                  <paragraph align="left">
                    <text>  a  </text>
                    <text bold="true">b</text>
                    <text>   </text>
                  </paragraph>
                </page>
              </document>
            </uneditor>
            """;

        var document = DocumentXml.Deserialize(xml);
        var paragraph = document.Root.Children[0];

        Assert.Equal("  a  b   ", paragraph.Delta!.PlainText);
        Assert.Equal(3, paragraph.Delta.Runs.Count);
        Assert.Equal("  a  ", paragraph.Delta.Runs[0].Text);
        Assert.Equal("b", paragraph.Delta.Runs[1].Text);
        Assert.True(paragraph.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("   ", paragraph.Delta.Runs[2].Text);
    }

    [Fact]
    public void CDataSectionsAreParsedAsRunText()
    {
        const string xml = """
            <uneditor version="1">
              <document>
                <page>
                  <paragraph>
                    <text><![CDATA[a < b & c]]></text>
                    <text>d &gt; e</text>
                  </paragraph>
                </page>
              </document>
            </uneditor>
            """;

        var document = DocumentXml.Deserialize(xml);
        Assert.Equal("a < b & cd > e", document.Root.Children[0].Delta!.PlainText);

        var serialized = DocumentXml.Serialize(document, indented: false);
        Assert.Contains("a &lt; b &amp; cd &gt; e", serialized);
        Assert.Equal(
            "a < b & cd > e",
            DocumentXml.Deserialize(serialized).Root.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void UnknownAttributesInvalidNamesAndTypedValuesRoundTripLosslessly()
    {
        var attributes = Attributes.Empty
            .Set("font_size", XmlValue.Text("14"))
            .Set("truthy", XmlValue.Text("true"))
            .Set("nullable", XmlValue.Text("null"))
            .Set("emptyText", XmlValue.Text(""))
            .Set("listValue", XmlValue.List(XmlValue.Text("a,b"), XmlValue.Number(1.5), null))
            .Set("objectValue", XmlValue.Object(("z", true), ("a", XmlValue.List(1, 2)), ("n", null)))
            .Set("longValue", 5_000_000_000L)
            .Set("bad key", "rated")
            .Set("1numeric", "x")
            .Set("a:b", "colon")
            .Set("xmlns", "reserved")
            .Set("xmlfoo", "reserved")
            .Set("quote\"key", "quoted");

        var extensions = new Dictionary<string, XmlValue?>
        {
            ["extraNodeField"] = XmlValue.Object(("note", "kept")),
            ["extraNull"] = null,
            ["extraList"] = XmlValue.List(1, XmlValue.Text("two")),
        };

        var node = new Node(BlockTypes.Paragraph, attributes, delta: null, extraFields: extensions);
        var document = new Document(new Node(BlockTypes.Page, children: [node]));

        var compact = DocumentXml.Serialize(document, indented: false);
        var indented = DocumentXml.Serialize(document, indented: true);

        Assert.Contains("font_size=\"&quot;14&quot;\"", compact);
        Assert.Contains("truthy=\"&quot;true&quot;\"", compact);
        Assert.Contains("nullable=\"&quot;null&quot;\"", compact);
        Assert.Contains("emptyText=\"\"", compact);
        Assert.Contains("<attribute name=\"bad key\" value=\"rated\"/>", compact);
        Assert.Contains("<attribute name=\"1numeric\" value=\"x\"/>", compact);
        Assert.Contains("<attribute name=\"a:b\" value=\"colon\"/>", compact);
        Assert.Contains("<attribute name=\"xmlns\" value=\"reserved\"/>", compact);
        Assert.Contains("<attribute name=\"xmlfoo\" value=\"reserved\"/>", compact);
        Assert.Contains("<extension name=\"extraNodeField\" value=\"{note: kept}\"/>", compact);
        Assert.Contains("<extension name=\"extraNull\" value=\"null\"/>", compact);

        foreach (var xml in new[] { compact, indented })
        {
            var reloaded = DocumentXml.Deserialize(xml).Root.Children[0];
            Assert.Equal(attributes, reloaded.Attributes);
            Assert.Equal("14", reloaded.Attributes.GetString("font_size"));
            Assert.Equal("true", reloaded.Attributes.GetString("truthy"));
            Assert.Equal("null", reloaded.Attributes.GetString("nullable"));
            Assert.Equal("", reloaded.Attributes.GetString("emptyText"));
            Assert.Equal(5_000_000_000L, reloaded.Attributes.GetLong("longValue"));
            Assert.Equal("rated", reloaded.Attributes.GetString("bad key"));
            Assert.Equal(extensions.Count, reloaded.ExtraFields.Count);
            Assert.Equal(extensions["extraNodeField"], reloaded.ExtraFields["extraNodeField"]);
            Assert.Null(reloaded.ExtraFields["extraNull"]);
            Assert.Equal(extensions["extraList"], reloaded.ExtraFields["extraList"]);
            Assert.Equal(xml, DocumentXml.Serialize(DocumentXml.Deserialize(xml), indented: xml == indented));
        }
    }

    [Fact]
    public void InlineRunsSupportStructuredAndInvalidAttributeNames()
    {
        var attributes = Attributes.Empty
            .Set("custom_inline", XmlValue.Object(("weight", 1)))
            .Set("href", "https://example.com/docs")
            .Set("bad inline", "rated");
        var delta = new TextDelta(new TextInsert("Hello", attributes));
        var document = new Document(new Node(
            BlockTypes.Page,
            children: [new Node(BlockTypes.Paragraph, delta: delta)]));

        var compact = DocumentXml.Serialize(document, indented: false);
        Assert.Contains(
            "<text custom_inline=\"{weight: 1}\" href=\"https://example.com/docs\"><attribute name=\"bad inline\" value=\"rated\"/>Hello</text>",
            compact);

        var reloaded = DocumentXml.Deserialize(compact).Root.Children[0];
        Assert.Equal("Hello", reloaded.Delta!.PlainText);
        Assert.Equal(attributes, Assert.Single(reloaded.Delta.Runs).Attributes);
        Assert.Equal(compact, DocumentXml.Serialize(new Document(new Node(BlockTypes.Page, children: [reloaded])), indented: false));
    }

    [Fact]
    public void DeterministicOutputIgnoresInsertionOrdering()
    {
        var first = new Node(
            BlockTypes.Paragraph,
            Attributes.Empty
                .Set("z", 1)
                .Set("a", XmlValue.Object(("y", 2), ("x", 1)))
                .Set("m", true),
            TextDelta.FromPlainText("same"),
            extraFields: new Dictionary<string, XmlValue?>
            {
                ["second"] = "b",
                ["first"] = "a",
            });
        var second = new Node(
            BlockTypes.Paragraph,
            Attributes.Empty
                .Set("m", true)
                .Set("a", XmlValue.Object(("x", 1), ("y", 2)))
                .Set("z", 1),
            TextDelta.FromPlainText("same"),
            extraFields: new Dictionary<string, XmlValue?>
            {
                ["first"] = "a",
                ["second"] = "b",
            });
        var firstDoc = new Document(new Node(BlockTypes.Page, children: [first]));
        var secondDoc = new Document(new Node(BlockTypes.Page, children: [second]));

        Assert.Equal(
            DocumentXml.Serialize(firstDoc, indented: false),
            DocumentXml.Serialize(secondDoc, indented: false));
        Assert.Equal(
            DocumentXml.Serialize(firstDoc, indented: true),
            DocumentXml.Serialize(secondDoc, indented: true));
        Assert.Contains(
            "<paragraph a=\"{x: 1, y: 2}\" m=\"true\" z=\"1\"><extension name=\"first\" value=\"a\"/><extension name=\"second\" value=\"b\"/><text>same</text></paragraph>",
            DocumentXml.Serialize(firstDoc, indented: false));
    }

    [Fact]
    public void FileImageAndContentEditableMetadataRoundTrip()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            Attributes.Empty
                .Set(AttributeKeys.ContentEditable, false)
                .Set(AttributeKeys.PageTitle, "Page"),
            children:
            [
                new Node(
                    BlockTypes.Image,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "https://example.com/image.png")
                        .Set(AttributeKeys.FileName, "image.png")
                        .Set(AttributeKeys.FileSize, 1234L)
                        .Set(AttributeKeys.MimeType, "image/png")
                        .Set(AttributeKeys.MediaKind, "image")
                        .Set("width", 320.5)
                        .Set("height", 200)
                        .Set("description", "An <image> & caption")),
                new Node(
                    BlockTypes.File,
                    Attributes.Empty
                        .Set(AttributeKeys.Url, "/files/report.pdf")
                        .Set(AttributeKeys.FileName, "report.pdf")
                        .Set(AttributeKeys.FileSize, 6789L)
                        .Set(AttributeKeys.MimeType, "application/pdf")
                        .Set(AttributeKeys.MediaKind, "pdf")
                        .Set(AttributeKeys.ContentEditable, true)),
                new Node(
                    BlockTypes.ColumnList,
                    Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
                    children:
                    [
                        new Node(
                            BlockTypes.Column,
                            Attributes.Empty.Set(AttributeKeys.ContentEditable, true),
                            children:
                            [
                                new Node(
                                    BlockTypes.Paragraph,
                                    Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
                                    TextDelta.FromPlainText("locked")),
                            ]),
                    ]),
            ]));

        var xml = DocumentXml.Serialize(document, indented: true);
        Assert.Contains("contenteditable=\"false\"", xml);
        Assert.Contains("contenteditable=\"true\"", xml);
        Assert.Contains("file_size=\"6789\"", xml);
        Assert.Contains("media_kind=\"pdf\"", xml);
        Assert.Contains("width=\"320.5\"", xml);
        Assert.Contains("height=\"200\"", xml);
        Assert.Contains("description=\"An &lt;image&gt; &amp; caption\"", xml);

        var reloaded = DocumentXml.Deserialize(xml);
        Assert.False(ContentEditablePolicy.IsPageContentEditable(reloaded));
        Assert.False(ContentEditablePolicy.IsContentEditable(reloaded, new NodePath(0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(reloaded, new NodePath(1)));
        Assert.False(ContentEditablePolicy.IsContentEditable(reloaded, new NodePath(2)));
        Assert.True(ContentEditablePolicy.IsContentEditable(reloaded, new NodePath(2, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(reloaded, new NodePath(2, 0, 0)));

        var image = reloaded.Root.Children[0];
        Assert.Equal(1234L, image.Attributes.GetLong(AttributeKeys.FileSize));
        Assert.Equal(320.5d, image.Attributes.GetDouble("width"));
        Assert.Equal(200, image.Attributes.GetInt("height"));
        Assert.Equal("An <image> & caption", image.Attributes.GetString("description"));
        var file = reloaded.Root.Children[1];
        Assert.Equal("report.pdf", file.Attributes.GetString(AttributeKeys.FileName));
        Assert.Equal(6789L, file.Attributes.GetLong(AttributeKeys.FileSize));
        Assert.Equal("application/pdf", file.Attributes.GetString(AttributeKeys.MimeType));
        Assert.Equal("pdf", file.Attributes.GetString(AttributeKeys.MediaKind));
        Assert.Equal(xml, DocumentXml.Serialize(reloaded, indented: true));
    }

    [Fact]
    public void UnknownBlockTypesPreserveContentAndCollidingTypeNamesRoundTrip()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                new Node(
                    "custom/widget",
                    Attributes.Empty.Set("kind", "badge"),
                    new TextDelta(new TextInsert("Widget", Attributes.Empty.Set(InlineKeys.Bold, true))),
                    children:
                    [
                        new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("child")),
                        new Node("mystery", delta: TextDelta.FromPlainText("mystery")),
                    ],
                    extraFields: new Dictionary<string, XmlValue?> { ["extra"] = true }),
                new Node("cell", Attributes.Empty.Set("value", 1)),
                new Node("todo-list", delta: TextDelta.FromPlainText("collision")),
            ]));

        var xml = DocumentXml.Serialize(document, indented: false);
        Assert.Contains("<block type=\"custom/widget\" kind=\"badge\">", xml);
        Assert.Contains("<block type=\"cell\" value=\"1\"/>", xml);
        Assert.Contains("<block type=\"todo-list\"><text>collision</text></block>", xml);

        var reloaded = DocumentXml.Deserialize(xml);
        Assert.Equal("custom/widget", reloaded.Root.Children[0].Type);
        Assert.Equal("Widget", reloaded.Root.Children[0].Delta!.PlainText);
        Assert.Equal("badge", reloaded.Root.Children[0].Attributes.GetString("kind"));
        Assert.True(reloaded.Root.Children[0].ExtraFields["extra"]!.GetValue<bool>());
        Assert.Equal(2, reloaded.Root.Children[0].Children.Count);
        Assert.Equal("child", reloaded.Root.Children[0].Children[0].Delta!.PlainText);
        Assert.Equal("mystery", reloaded.Root.Children[0].Children[1].Delta!.PlainText);
        Assert.Equal("cell", reloaded.Root.Children[1].Type);
        Assert.Null(reloaded.Root.Children[1].Delta);
        Assert.Equal("todo-list", reloaded.Root.Children[2].Type);
        Assert.Equal("collision", reloaded.Root.Children[2].Delta!.PlainText);
        Assert.Equal(xml, DocumentXml.Serialize(reloaded, indented: false));
    }

    [Fact]
    public void EmptyTextMarkersDistinguishEmptyDeltasFromNonTextNodes()
    {
        const string xml = """
            <uneditor version="1">
              <document>
                <page>
                  <paragraph/>
                  <divider/>
                  <block type="mystery"/>
                  <block type="mystery-with-text"><text/></block>
                </page>
              </document>
            </uneditor>
            """;

        var document = DocumentXml.Deserialize(xml);
        Assert.Equal(TextDelta.Empty, document.Root.Children[0].Delta);
        Assert.Null(document.Root.Children[1].Delta);
        Assert.Null(document.Root.Children[2].Delta);
        Assert.Equal(TextDelta.Empty, document.Root.Children[3].Delta);

        var nonTextWithEmptyDelta = new Node(BlockTypes.Divider, delta: TextDelta.Empty);
        var unknownWithEmptyDelta = new Node("mystery", delta: TextDelta.Empty);
        var roundTrip = new Document(new Node(
            BlockTypes.Page,
            children: [nonTextWithEmptyDelta, unknownWithEmptyDelta]));
        var serialized = DocumentXml.Serialize(roundTrip, indented: false);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><uneditor version=\"1\"><document><page><divider><text/></divider><block type=\"mystery\"><text/></block></page></document></uneditor>",
            serialized);
        var reloaded = DocumentXml.Deserialize(serialized);
        Assert.Equal(TextDelta.Empty, reloaded.Root.Children[0].Delta);
        Assert.Equal(TextDelta.Empty, reloaded.Root.Children[1].Delta);
        Assert.Equal(serialized, DocumentXml.Serialize(reloaded, indented: false));
    }

    [Fact]
    public void NonInsertOnlyDocumentDeltasAreRejectedOnSerialize()
    {
        var node = new Node(
            BlockTypes.Paragraph,
            delta: new TextDelta(new TextRetain(1)));
        var document = new Document(new Node(BlockTypes.Page, children: [node]));

        var documentException = Assert.Throws<DocumentFormatException>(
            () => DocumentXml.Serialize(document));
        Assert.Contains("non-insert-only", documentException.Message);
        var nodeException = Assert.Throws<DocumentFormatException>(
            () => DocumentXml.SerializeNode(node));
        Assert.Contains("non-insert-only", nodeException.Message);
    }

    [Fact]
    public void NullAttributeValuesAndInvalidRunStructureAreRejected()
    {
        string[] invalid =
        [
            "<uneditor version=\"1\"><document><paragraph meta=\"null\"/></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><attribute name=\"x\" value=\"null\"/></paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><text><attribute name=\"x\" value=\"null\"/></text></paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><text><attribute name=\"x\"/></text></paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><text><char code=\"000D\">x</char></text></paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><extension name=\"x\"/></paragraph></document></uneditor>",
            "<uneditor version=\"1\"><document><paragraph><attribute><value>x</value></attribute></paragraph></document></uneditor>",
        ];

        foreach (var xml in invalid)
        {
            var exception = Assert.Throws<DocumentFormatException>(() => DocumentXml.Deserialize(xml));
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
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
