using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DocumentXmlMetadataTests
{
    [Fact]
    public void MetadataSerializesBeforeRootBlockWithSortedAttributesAndRoundTrips()
    {
        var metadata = new DocumentMetadata(
        [
            new("title", XmlValue.Text("My Doc")),
            new("author", XmlValue.Text("Ada")),
            new("tags", XmlValue.List(XmlValue.Text("notes"), XmlValue.Text("draft"))),
            new("custom", XmlValue.Object(("theme", XmlValue.Text("dark")))),
        ]);
        var document = new Document(
            new Node(BlockTypes.Page, children:
            [
                new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Hello")),
            ]),
            metadata);

        var compact = DocumentXml.Serialize(document, indented: false);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><uneditor version=\"1\"><document><metadata author=\"Ada\" custom=\"{theme: dark}\" tags=\"[notes, draft]\" title=\"My Doc\"/><page><paragraph><text>Hello</text></paragraph></page></document></uneditor>",
            compact);

        var indented = DocumentXml.Serialize(document, indented: true);
        Assert.Equal(
            """
            <?xml version="1.0" encoding="utf-8"?>
            <uneditor version="1">
              <document>
                <metadata author="Ada" custom="{theme: dark}" tags="[notes, draft]" title="My Doc"/>
                <page>
                  <paragraph>
                    <text>Hello</text>
                  </paragraph>
                </page>
              </document>
            </uneditor>
            """,
            indented);

        var fromCompact = DocumentXml.Deserialize(compact);
        var fromIndented = DocumentXml.Deserialize(indented);
        Assert.Equal(metadata, fromCompact.Metadata);
        Assert.Equal(metadata, fromIndented.Metadata);
        Assert.Equal(compact, DocumentXml.Serialize(fromCompact, indented: false));
        Assert.Equal(indented, DocumentXml.Serialize(fromIndented, indented: true));
        Assert.Equal("Hello", fromCompact.Root.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void MetadataRoundTripsTypedNullEmptyAndUnsafeKeys()
    {
        var metadata = new DocumentMetadata(
        [
            new("title", XmlValue.Text("My Doc")),
            new("count", XmlValue.Integer(2)),
            new("longValue", XmlValue.Integer(5_000_000_000L)),
            new("ratio", XmlValue.Number(1.5)),
            new("flag", XmlValue.Boolean(true)),
            new("listValue", XmlValue.List(XmlValue.Text("a,b"), XmlValue.Number(2.5), null)),
            new("objectValue", XmlValue.Object(
                ("z", XmlValue.Boolean(true)),
                ("a", XmlValue.List(XmlValue.Integer(1), XmlValue.Integer(2))),
                ("n", null))),
            new("emptyText", XmlValue.Text("")),
            new("nullable", null),
            new("quoted", XmlValue.Text("true")),
            new("bad key", XmlValue.Text("rated")),
            new("1numeric", XmlValue.Text("x")),
            new("a:b", XmlValue.Text("colon")),
            new("xmlns", XmlValue.Text("reserved")),
            new("xmlfoo", XmlValue.Text("reserved")),
            new("quote\"key", XmlValue.Text("quoted")),
        ]);
        var document = new Document(new Node(BlockTypes.Page), metadata);

        var compact = DocumentXml.Serialize(document, indented: false);
        var indented = DocumentXml.Serialize(document, indented: true);

        Assert.Contains("<metadata ", compact);
        Assert.Contains("count=\"2\"", compact);
        Assert.Contains("longValue=\"5000000000\"", compact);
        Assert.Contains("ratio=\"1.5\"", compact);
        Assert.Contains("flag=\"true\"", compact);
        Assert.Contains("emptyText=\"\"", compact);
        Assert.Contains("nullable=\"null\"", compact);
        Assert.Contains("quoted=\"&quot;true&quot;\"", compact);
        Assert.Contains("<meta name=\"bad key\" value=\"rated\"/>", compact);
        Assert.Contains("<meta name=\"1numeric\" value=\"x\"/>", compact);
        Assert.Contains("<meta name=\"a:b\" value=\"colon\"/>", compact);
        Assert.Contains("<meta name=\"xmlns\" value=\"reserved\"/>", compact);
        Assert.Contains("<meta name=\"xmlfoo\" value=\"reserved\"/>", compact);
        Assert.Contains("<meta name=\"quote&quot;key\" value=\"quoted\"/>", compact);
        Assert.DoesNotContain(" bad key=", compact);
        Assert.Contains("\n      <meta name=\"bad key\" value=\"rated\"/>", indented);
        Assert.Contains("\n      <meta name=\"1numeric\" value=\"x\"/>", indented);
        Assert.Contains("\n    </metadata>\n    <page/>", indented);
        Assert.DoesNotContain('\n', compact);

        foreach (var xml in new[] { compact, indented })
        {
            var reloaded = DocumentXml.Deserialize(xml);
            var restored = reloaded.Metadata;
            Assert.Equal(metadata, restored);
            Assert.Equal(16, restored.Count);
            Assert.True(restored.ContainsKey("nullable"));
            Assert.Null(restored["nullable"]);
            Assert.False(restored.ContainsKey("missing"));
            Assert.Equal("", restored.GetString("emptyText"));
            Assert.Equal(XmlValue.Text("true"), restored["quoted"]);
            Assert.Equal(XmlValueKind.Text, restored["quoted"]!.Kind);
            Assert.Equal(XmlValueKind.Integer, restored["count"]!.Kind);
            Assert.Equal(XmlValueKind.FloatingPoint, restored["ratio"]!.Kind);
            Assert.Equal(XmlValueKind.Boolean, restored["flag"]!.Kind);
            Assert.Equal(XmlValueKind.List, restored["listValue"]!.Kind);
            Assert.Equal(XmlValueKind.Object, restored["objectValue"]!.Kind);
            Assert.Equal(5_000_000_000L, restored.GetLong("longValue"));
            Assert.Equal(2, restored.GetInt("count"));
            Assert.Equal(1.5d, restored.GetDouble("ratio"));
            Assert.True(restored.GetBool("flag"));
            Assert.Equal("rated", restored.GetString("bad key"));
            Assert.Equal("x", restored.GetString("1numeric"));
            Assert.Equal("colon", restored.GetString("a:b"));
            Assert.Equal("reserved", restored.GetString("xmlns"));
            Assert.Equal("reserved", restored.GetString("xmlfoo"));
            Assert.Equal("quoted", restored.GetString("quote\"key"));
            Assert.Equal(xml, DocumentXml.Serialize(reloaded, indented: xml == indented));
        }
    }

    [Fact]
    public void MetadataSerializationIsDeterministicRegardlessOfInsertionOrder()
    {
        var root = new Node(BlockTypes.Page);
        var first = new Document(root, new DocumentMetadata(
        [
            new("z", XmlValue.Integer(2)),
            new("a", XmlValue.Integer(1)),
            new("bad key", XmlValue.Text("x")),
            new("xmlfoo", XmlValue.Text("y")),
        ]));
        var second = new Document(root, new DocumentMetadata(
        [
            new("xmlfoo", XmlValue.Text("y")),
            new("a", XmlValue.Integer(1)),
            new("bad key", XmlValue.Text("x")),
            new("z", XmlValue.Integer(2)),
        ]));

        var firstCompact = DocumentXml.Serialize(first, indented: false);
        var firstIndented = DocumentXml.Serialize(first, indented: true);
        Assert.Equal(firstCompact, DocumentXml.Serialize(second, indented: false));
        Assert.Equal(firstIndented, DocumentXml.Serialize(second, indented: true));
        Assert.Contains("<metadata a=\"1\" z=\"2\"><meta name=\"bad key\" value=\"x\"/><meta name=\"xmlfoo\" value=\"y\"/></metadata>", firstCompact);
        Assert.Equal(firstCompact, DocumentXml.Serialize(DocumentXml.Deserialize(firstCompact), indented: false));
        Assert.Equal(firstIndented, DocumentXml.Serialize(DocumentXml.Deserialize(firstIndented), indented: true));
    }

    [Fact]
    public void MissingOrEmptyMetadataDeserializesToEmptyAndIsOmittedOnOutput()
    {
        const string withoutMetadata = "<uneditor version=\"1\"><document><page><paragraph><text>x</text></paragraph></page></document></uneditor>";
        var document = DocumentXml.Deserialize(withoutMetadata);
        Assert.True(document.Metadata.IsEmpty);
        Assert.Same(DocumentMetadata.Empty, document.Metadata);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>" + withoutMetadata,
            DocumentXml.Serialize(document, indented: false));

        const string emptyMetadataElement = "<uneditor version=\"1\"><document><metadata/><page/></document></uneditor>";
        var empty = DocumentXml.Deserialize(emptyMetadataElement);
        Assert.True(empty.Metadata.IsEmpty);
        var serialized = DocumentXml.Serialize(empty, indented: false);
        Assert.DoesNotContain("<metadata", serialized, StringComparison.Ordinal);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><uneditor version=\"1\"><document><page/></document></uneditor>",
            serialized);
    }

    [Fact]
    public void HandFormattedMetadataAcceptsCommentsWhitespaceAndChildMetaEntries()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <uneditor version="1">
              <document>
                <!-- metadata comment -->
                <metadata title="Hand" count="2">
                  <?meta-pi?>
                  <meta name="bad key" value="rated"/>
                  <!-- child comment -->
                  <meta name="nullable" value="null"/>
                </metadata>
                <!-- block comment -->
                <paragraph><text>Hello</text></paragraph>
              </document>
            </uneditor>
            """;

        var document = DocumentXml.Deserialize(xml);
        Assert.Equal(BlockTypes.Paragraph, document.Root.Type);
        Assert.Equal("Hello", document.Root.Delta!.PlainText);
        Assert.Equal("Hand", document.Metadata.GetString("title"));
        Assert.Equal(2, document.Metadata.GetInt("count"));
        Assert.Equal("rated", document.Metadata.GetString("bad key"));
        Assert.True(document.Metadata.ContainsKey("nullable"));
        Assert.Null(document.Metadata.Get("nullable"));

        var compact = DocumentXml.Serialize(document, indented: false);
        Assert.StartsWith(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><uneditor version=\"1\"><document><metadata count=\"2\" nullable=\"null\" title=\"Hand\"><meta name=\"bad key\" value=\"rated\"/></metadata><paragraph><text>Hello</text></paragraph></document></uneditor>",
            compact);
        Assert.Equal(document.Metadata, DocumentXml.Deserialize(compact).Metadata);
    }

    [Fact]
    public void InvalidMetadataStructureAndValuesThrowDocumentFormatException()
    {
        string[] malformed =
        [
            "<uneditor version=\"1\"><document><metadata><foo/></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata><meta/></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata><meta value=\"1\"/></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata><meta name=\"x\"/></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata><meta name=\"x\" value=\"1\" extra=\"2\"/></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata x=\"1\"><meta name=\"x\" value=\"2\"/></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata><meta name=\"x\" value=\"1\"/><meta name=\"x\" value=\"null\"/></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata>text</metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata><meta name=\"x\" value=\"1\">text</meta></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata><meta name=\"x\" value=\"1\"><child/></meta></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata><meta name=\"x\" value=\"[1,\"/></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata/><metadata/><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata title=\"1\"/><page/><metadata title=\"2\"/></document></uneditor>",
            "<uneditor version=\"1\"><document><page/><metadata title=\"late\"/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata xmlns=\"urn:x\" title=\"x\"/><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata xmlns:p=\"urn:p\" title=\"x\"/><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata><meta name=\"x\" value=\"1\" xmlns:p=\"urn:p\"/></metadata><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata/></document></uneditor>",
            "<uneditor version=\"1\"><document><metadata title=\"1\" title=\"2\"/><page/></document></uneditor>",
            "<uneditor version=\"1\"><document><page><metadata title=\"inside\"/></page></document></uneditor>",
        ];

        foreach (var xml in malformed)
        {
            var exception = Assert.Throws<DocumentFormatException>(() => DocumentXml.Deserialize(xml));
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.IsAssignableFrom<FormatException>(exception);
        }
    }

    [Fact]
    public void SerializeNodeAndDeserializeNodeAreUnaffectedByDocumentMetadata()
    {
        var root = new Node(
            BlockTypes.Page,
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("x"))]);
        var withMetadata = new Document(
            root,
            new DocumentMetadata(
            [
                new("title", XmlValue.Text("Doc")),
                new("bad key", XmlValue.Text("x")),
            ]));
        var withoutMetadata = new Document(root);

        var withMetadataXml = DocumentXml.SerializeNode(withMetadata.Root);
        Assert.Equal(DocumentXml.SerializeNode(withoutMetadata.Root), withMetadataXml);
        Assert.DoesNotContain("<metadata", withMetadataXml, StringComparison.Ordinal);
        Assert.DoesNotContain("bad key", withMetadataXml, StringComparison.Ordinal);

        var compact = DocumentXml.SerializeNode(withMetadata.Root, indented: false);
        Assert.Equal("<page><paragraph><text>x</text></paragraph></page>", compact);
        var reloaded = DocumentXml.DeserializeNode(compact);
        Assert.Equal(BlockTypes.Page, reloaded.Type);
        Assert.Equal("x", reloaded.Children[0].Delta!.PlainText);
    }

    [Fact]
    public void MetadataRoundTripsWithRichTableFileLinkContentEditableAndUnknownBlocks()
    {
        var metadata = new DocumentMetadata(
        [
            new("title", XmlValue.Text("Rich metadata demo")),
            new("author", XmlValue.Text("Ada")),
            new("tags", XmlValue.List(XmlValue.Text("notes"), XmlValue.Text("draft"))),
            new("revision", XmlValue.Integer(3)),
            new("nullable", null),
            new("bad key", XmlValue.Text("rated")),
        ]);

        var richDelta = new TextDelta(
            new TextInsert("Hello ", Attributes.Empty.Set(InlineKeys.Bold, true)),
            new TextInsert(
                "world",
                Attributes.Empty
                    .Set(InlineKeys.Italic, true)
                    .Set(InlineKeys.Href, "https://example.com")));
        var table = new Node(
            BlockTypes.Table,
            Attributes.Empty
                .Set(AttributeKeys.ColsLen, 2)
                .Set(AttributeKeys.RowsLen, 1)
                .Set(AttributeKeys.HeaderRow, true)
                .Set(AttributeKeys.ColumnWidths, XmlValue.List(XmlValue.Number(0.4), XmlValue.Number(0.6)))
                .Set(AttributeKeys.ColDefaultWidth, 160d),
            children:
            [
                new Node(
                    BlockTypes.TableCell,
                    Attributes.Empty
                        .Set(AttributeKeys.RowPosition, 0)
                        .Set(AttributeKeys.ColPosition, 0),
                    children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("A"))]),
                new Node(
                    BlockTypes.TableCell,
                    Attributes.Empty
                        .Set(AttributeKeys.RowPosition, 0)
                        .Set(AttributeKeys.ColPosition, 1),
                    children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("B"))]),
            ]);
        var image = new Node(
            BlockTypes.Image,
            Attributes.Empty
                .Set(AttributeKeys.Url, "https://example.com/image.png")
                .Set(AttributeKeys.FileName, "image.png")
                .Set(AttributeKeys.FileSize, 1234L)
                .Set(AttributeKeys.MimeType, "image/png")
                .Set(AttributeKeys.MediaKind, "image")
                .Set("width", 640)
                .Set("height", 480)
                .Set("description", "An <image> & caption"));
        var file = new Node(
            BlockTypes.File,
            Attributes.Empty
                .Set(AttributeKeys.Url, "/files/report.pdf")
                .Set(AttributeKeys.FileName, "report.pdf")
                .Set(AttributeKeys.FileSize, 6789L)
                .Set(AttributeKeys.MimeType, "application/pdf")
                .Set(AttributeKeys.MediaKind, "pdf"));
        var bookmark = new Node(
            BlockTypes.Bookmark,
            Attributes.Empty
                .Set(AttributeKeys.Url, "https://avaloniaui.net")
                .Set(AttributeKeys.Title, "Avalonia UI")
                .Set(AttributeKeys.Description, "UI framework")
                .Set(AttributeKeys.SiteName, "Avalonia")
                .Set(AttributeKeys.ThumbnailUrl, "https://avaloniaui.net/thumb.png"));
        var video = new Node(
            BlockTypes.Video,
            Attributes.Empty
                .Set(AttributeKeys.Url, "https://youtube.com/watch?v=x")
                .Set(AttributeKeys.Title, "Talk")
                .Set(AttributeKeys.Description, "Conference talk")
                .Set(AttributeKeys.SiteName, "YouTube")
                .Set(AttributeKeys.Provider, "YouTube")
                .Set(AttributeKeys.ThumbnailUrl, "https://i.ytimg.com/vi/x/hq.jpg"));
        var pdf = new Node(
            BlockTypes.Pdf,
            Attributes.Empty
                .Set(AttributeKeys.Url, "https://example.com/guide.pdf")
                .Set(AttributeKeys.Title, "Guide")
                .Set(AttributeKeys.FileName, "guide.pdf")
                .Set(AttributeKeys.FileSize, 5000L)
                .Set(AttributeKeys.MimeType, "application/pdf")
                .Set(AttributeKeys.Provider, "Example"));
        var code = new Node(
            BlockTypes.Code,
            Attributes.Empty.Set(AttributeKeys.Language, "csharp"),
            TextDelta.FromPlainText("var x = 1;"));
        var unknown = new Node(
            "custom/widget",
            Attributes.Empty
                .Set("kind", "badge")
                .Set(AttributeKeys.ContentEditable, false),
            TextDelta.FromPlainText("Widget"),
            children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("child"))],
            extraFields: new Dictionary<string, XmlValue?>
            {
                ["extra"] = XmlValue.Object(("note", XmlValue.Text("kept"))),
                ["extraNull"] = null,
            });
        var page = new Node(
            BlockTypes.Page,
            Attributes.Empty
                .Set(AttributeKeys.PageTitle, "Metadata demo")
                .Set(AttributeKeys.ContentEditable, false),
            children:
            [
                new Node(
                    BlockTypes.Paragraph,
                    Attributes.Empty
                        .Set(AttributeKeys.Align, "left")
                        .Set(AttributeKeys.ContentEditable, true),
                    richDelta),
                table,
                image,
                file,
                bookmark,
                video,
                pdf,
                code,
                unknown,
                new Node(BlockTypes.Divider),
            ]);
        var document = new Document(page, metadata);

        var compact = DocumentXml.Serialize(document, indented: false);
        var indented = DocumentXml.Serialize(document, indented: true);
        Assert.Contains("<metadata ", compact);
        Assert.Contains("<metadata ", indented);
        Assert.True(compact.IndexOf("<metadata ", StringComparison.Ordinal) <
            compact.IndexOf("<page ", StringComparison.Ordinal));
        Assert.Contains("bad key", compact);
        Assert.Contains("<meta name=\"bad key\" value=\"rated\"/>", compact);
        Assert.Contains("contenteditable=\"false\"", compact);
        Assert.Contains("contenteditable=\"true\"", compact);
        Assert.Contains("language=\"csharp\"", compact);
        Assert.Contains("<block type=\"custom/widget\"", compact);
        Assert.Contains("<extension name=\"extra\"", compact);
        Assert.Contains("<extension name=\"extraNull\" value=\"null\"/>", compact);

        foreach (var xml in new[] { compact, indented })
        {
            var reloaded = DocumentXml.Deserialize(xml);
            Assert.Equal(metadata, reloaded.Metadata);
            Assert.Equal("Rich metadata demo", reloaded.Metadata.GetString("title"));
            Assert.Equal(3, reloaded.Metadata.GetInt("revision"));
            Assert.True(reloaded.Metadata.ContainsKey("nullable"));
            Assert.Null(reloaded.Metadata.Get("nullable"));
            Assert.Equal("rated", reloaded.Metadata.GetString("bad key"));
            AssertNodesEquivalent(page, reloaded.Root);
            Assert.False(ContentEditablePolicy.IsPageContentEditable(reloaded));
            Assert.True(ContentEditablePolicy.IsContentEditable(reloaded, new NodePath(0)));
            Assert.False(ContentEditablePolicy.IsContentEditable(reloaded, new NodePath(8)));

            var restoredBookmark = reloaded.Root.Children[4];
            Assert.Equal("https://avaloniaui.net", restoredBookmark.Attributes.GetString(AttributeKeys.Url));
            Assert.Equal("Avalonia UI", restoredBookmark.Attributes.GetString(AttributeKeys.Title));
            Assert.Equal("UI framework", restoredBookmark.Attributes.GetString(AttributeKeys.Description));
            Assert.Equal("Avalonia", restoredBookmark.Attributes.GetString(AttributeKeys.SiteName));
            Assert.Equal("https://avaloniaui.net/thumb.png", restoredBookmark.Attributes.GetString(AttributeKeys.ThumbnailUrl));

            var restoredVideo = reloaded.Root.Children[5];
            Assert.Equal("YouTube", restoredVideo.Attributes.GetString(AttributeKeys.Provider));
            Assert.Equal("Talk", restoredVideo.Attributes.GetString(AttributeKeys.Title));
            Assert.Equal("Conference talk", restoredVideo.Attributes.GetString(AttributeKeys.Description));
            Assert.Equal("YouTube", restoredVideo.Attributes.GetString(AttributeKeys.SiteName));
            Assert.Equal("https://i.ytimg.com/vi/x/hq.jpg", restoredVideo.Attributes.GetString(AttributeKeys.ThumbnailUrl));
            Assert.Equal("https://youtube.com/watch?v=x", restoredVideo.Attributes.GetString(AttributeKeys.Url));

            var restoredPdf = reloaded.Root.Children[6];
            Assert.Equal("guide.pdf", restoredPdf.Attributes.GetString(AttributeKeys.FileName));
            Assert.Equal(5000L, restoredPdf.Attributes.GetLong(AttributeKeys.FileSize));
            Assert.Equal("application/pdf", restoredPdf.Attributes.GetString(AttributeKeys.MimeType));
            Assert.Equal("Example", restoredPdf.Attributes.GetString(AttributeKeys.Provider));

            var restoredImage = reloaded.Root.Children[2];
            Assert.Equal("image.png", restoredImage.Attributes.GetString(AttributeKeys.FileName));
            Assert.Equal(1234L, restoredImage.Attributes.GetLong(AttributeKeys.FileSize));
            Assert.Equal("image/png", restoredImage.Attributes.GetString(AttributeKeys.MimeType));
            Assert.Equal("image", restoredImage.Attributes.GetString(AttributeKeys.MediaKind));
            Assert.Equal("An <image> & caption", restoredImage.Attributes.GetString("description"));

            var restoredFile = reloaded.Root.Children[3];
            Assert.Equal("/files/report.pdf", restoredFile.Attributes.GetString(AttributeKeys.Url));
            Assert.Equal("report.pdf", restoredFile.Attributes.GetString(AttributeKeys.FileName));
            Assert.Equal(6789L, restoredFile.Attributes.GetLong(AttributeKeys.FileSize));
            Assert.Equal("application/pdf", restoredFile.Attributes.GetString(AttributeKeys.MimeType));
            Assert.Equal("pdf", restoredFile.Attributes.GetString(AttributeKeys.MediaKind));

            var restoredUnknown = reloaded.Root.Children[8];
            Assert.Equal("badge", restoredUnknown.Attributes.GetString("kind"));
            Assert.Equal("kept", restoredUnknown.ExtraFields["extra"]!["note"]!.AsText());
            Assert.True(restoredUnknown.ExtraFields.ContainsKey("extraNull"));
            Assert.Null(restoredUnknown.ExtraFields["extraNull"]);

            Assert.Equal(xml, DocumentXml.Serialize(reloaded, indented: xml == indented));
        }
    }

    private static void AssertNodesEquivalent(Node expected, Node actual)
    {
        Assert.Equal(expected.Type, actual.Type);
        Assert.Equal(expected.Attributes, actual.Attributes);
        Assert.Equal(expected.Delta, actual.Delta);
        Assert.Equal(expected.ExtraFields.Count, actual.ExtraFields.Count);
        foreach (var pair in expected.ExtraFields)
        {
            Assert.True(
                actual.ExtraFields.TryGetValue(pair.Key, out var value),
                $"Missing extension field '{pair.Key}'.");
            Assert.True(
                XmlValue.AreEqual(pair.Value, value),
                $"Extension field '{pair.Key}' differs.");
        }

        Assert.Equal(expected.Children.Count, actual.Children.Count);
        for (var i = 0; i < expected.Children.Count; i++)
        {
            AssertNodesEquivalent(expected.Children[i], actual.Children[i]);
        }
    }
}
