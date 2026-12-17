using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Unieditor.Core.Blocks;
using Unieditor.Core.Text;

namespace Unieditor.Core.Documents;

/// <summary>
/// Serializes and parses the native Unieditor XML document format. The format is a
/// human-readable XML 1.0 document rooted at <c>&lt;uneditor version="1"&gt;</c> with a single
/// <c>&lt;document&gt;</c> containing one block element. Built-in block types use semantic
/// element names (<c>paragraph</c>, <c>heading</c>, <c>todo-list</c>, <c>column-list</c>,
/// <c>table</c>, <c>cell</c>, and so on); unknown block types round-trip losslessly as
/// <c>&lt;block type="..."&gt;</c>. Rich text is a sequence of <c>&lt;text&gt;</c> run
/// elements with attributes, unknown attribute values use the typed lexical form implemented
/// by <see cref="XmlValue"/>, and unknown node extension fields are stored in
/// <c>&lt;extension&gt;</c> elements.
/// </summary>
public static class DocumentXml
{
    public const string RootElementName = "uneditor";
    public const string DocumentElementName = "document";
    public const int CurrentVersion = 1;

    private const string XmlDeclaration = "<?xml version=\"1.0\" encoding=\"utf-8\"?>";

    private static readonly Dictionary<string, string> BlockTypeToElement = new(StringComparer.Ordinal)
    {
        [BlockTypes.Page] = "page",
        [BlockTypes.Paragraph] = "paragraph",
        [BlockTypes.Heading] = "heading",
        [BlockTypes.TodoList] = "todo-list",
        [BlockTypes.BulletedList] = "bulleted-list",
        [BlockTypes.NumberedList] = "numbered-list",
        [BlockTypes.Quote] = "quote",
        [BlockTypes.Divider] = "divider",
        [BlockTypes.Image] = "image",
        [BlockTypes.File] = "file",
        [BlockTypes.Table] = "table",
        [BlockTypes.TableCell] = "cell",
        [BlockTypes.Code] = "code",
        [BlockTypes.Math] = "math",
        [BlockTypes.Callout] = "callout",
        [BlockTypes.ColumnList] = "column-list",
        [BlockTypes.Column] = "column",
        [BlockTypes.Bookmark] = "bookmark",
        [BlockTypes.Video] = "video",
        [BlockTypes.Pdf] = "pdf",
    };

    private static readonly Dictionary<string, string> ElementToBlockType =
        CreateElementMap();

    public static string Serialize(Document document, bool indented = true)
    {
        return Serialize(document, BlockRegistry.CreateDefault(), indented);
    }

    public static string Serialize(Document document, BlockRegistry registry, bool indented = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(registry);
        var output = new DocumentXmlWriter(indented, registry);
        return output.WriteDocument(document.Root, document.Metadata);
    }

    public static Document Deserialize(string xml)
    {
        return Deserialize(xml, BlockRegistry.CreateDefault());
    }

    /// <summary>
    /// Parses document XML using <paramref name="registry"/> to decide whether a node type is
    /// text-capable. Text-capable nodes without explicit <c>&lt;text&gt;</c> runs receive
    /// <see cref="TextDelta.Empty"/> so custom text blocks remain editable after a round-trip;
    /// non-text and unknown nodes stay without a delta.
    /// </summary>
    public static Document Deserialize(string xml, BlockRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        var root = LoadRootElement(xml, "Document XML");
        ValidateElementNamespace(root);
        if (!string.Equals(root.Name.LocalName, RootElementName, StringComparison.Ordinal))
        {
            throw new DocumentFormatException(
                $"Document XML root element must be <{RootElementName}>.");
        }

        var version = ReadStructuralAttributes(root, RootElementName);
        if (!version.TryGetValue("version", out var versionText))
        {
            throw new DocumentFormatException(
                $"Document XML root element <{RootElementName}> must declare version=\"{CurrentVersion}\".");
        }

        if (!int.TryParse(versionText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var versionNumber) ||
            versionNumber != CurrentVersion)
        {
            throw new DocumentFormatException(
                $"Unsupported document XML version '{versionText}'; expected version {CurrentVersion}.");
        }

        if (version.Count != 1)
        {
            var unexpected = FirstKeyNot(version, "version");
            throw new DocumentFormatException(
                $"Unexpected attribute '{unexpected}' on <{RootElementName}>.");
        }

        XElement? documentElement = null;
        foreach (var node in root.Nodes())
        {
            switch (node)
            {
                case XElement element:
                    ValidateElementNamespace(element);
                    if (!string.Equals(element.Name.LocalName, DocumentElementName, StringComparison.Ordinal))
                    {
                        throw new DocumentFormatException(
                            $"Document XML root element must contain a single <{DocumentElementName}> element.");
                    }

                    if (documentElement is not null)
                    {
                        throw new DocumentFormatException(
                            $"Document XML root element must contain a single <{DocumentElementName}> element.");
                    }

                    documentElement = element;
                    break;

                case XText text when string.IsNullOrWhiteSpace(text.Value):
                    break;

                case XText:
                    throw new DocumentFormatException($"Unexpected text content in <{RootElementName}>.");

                case XComment:
                case XProcessingInstruction:
                    break;

                default:
                    throw new DocumentFormatException($"Unexpected content in <{RootElementName}>.");
            }
        }

        if (documentElement is null)
        {
            throw new DocumentFormatException(
                $"Document XML root element must contain a single <{DocumentElementName}> element.");
        }

        var documentAttributes = ReadStructuralAttributes(documentElement, DocumentElementName);
        if (documentAttributes.Count != 0)
        {
            throw new DocumentFormatException(
                $"Unexpected attribute '{documentAttributes.Keys.First()}' on <{DocumentElementName}>.");
        }

        XElement? rootBlock = null;
        DocumentMetadata? metadata = null;
        foreach (var node in documentElement.Nodes())
        {
            switch (node)
            {
                case XElement element:
                    ValidateElementNamespace(element);
                    if (string.Equals(element.Name.LocalName, "metadata", StringComparison.Ordinal))
                    {
                        if (metadata is not null)
                        {
                            throw new DocumentFormatException(
                                $"The <{DocumentElementName}> element must contain at most one <metadata> element.");
                        }

                        if (rootBlock is not null)
                        {
                            throw new DocumentFormatException(
                                $"The <metadata> element must appear before the root block in <{DocumentElementName}>.");
                        }

                        metadata = ParseDocumentMetadata(element);
                        break;
                    }

                    if (rootBlock is not null)
                    {
                        throw new DocumentFormatException(
                            $"The <{DocumentElementName}> element must contain a single block element.");
                    }

                    rootBlock = element;
                    break;

                case XText text when string.IsNullOrWhiteSpace(text.Value):
                    break;

                case XText:
                    throw new DocumentFormatException(
                        $"Unexpected text content in <{DocumentElementName}>.");

                case XComment:
                case XProcessingInstruction:
                    break;

                default:
                    throw new DocumentFormatException($"Unexpected content in <{DocumentElementName}>.");
            }
        }

        if (rootBlock is null)
        {
            throw new DocumentFormatException(
                $"The <{DocumentElementName}> element must contain a single block element.");
        }

        return new Document(ParseNodeElement(rootBlock, registry), metadata);
    }

    public static string SerializeNode(Node node, bool indented = true)
    {
        return SerializeNode(node, BlockRegistry.CreateDefault(), indented);
    }

    public static string SerializeNode(Node node, BlockRegistry registry, bool indented = true)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(registry);
        var output = new DocumentXmlWriter(indented, registry);
        return output.WriteNode(node);
    }

    public static Node DeserializeNode(string xml)
    {
        return DeserializeNode(xml, BlockRegistry.CreateDefault());
    }

    public static Node DeserializeNode(string xml, BlockRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        var root = LoadRootElement(xml, "Node XML");
        ValidateElementNamespace(root);
        if (string.Equals(root.Name.LocalName, RootElementName, StringComparison.Ordinal) ||
            string.Equals(root.Name.LocalName, DocumentElementName, StringComparison.Ordinal))
        {
            throw new DocumentFormatException(
                "DeserializeNode expects a single block element, not a document wrapper.");
        }

        return ParseNodeElement(root, registry);
    }

    private static Dictionary<string, string> CreateElementMap()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in BlockTypeToElement)
        {
            result.Add(pair.Value, pair.Key);
        }

        return result;
    }

    private static XElement LoadRootElement(string xml, string label)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            throw new DocumentFormatException($"{label} cannot be null or empty.");
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = false,
            CheckCharacters = true,
            ConformanceLevel = ConformanceLevel.Document,
        };

        try
        {
            using var stringReader = new StringReader(xml);
            using var reader = XmlReader.Create(stringReader, settings);
            var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
            if (document.Root is null)
            {
                throw new DocumentFormatException($"{label} must contain a root element.");
            }

            return document.Root;
        }
        catch (XmlException ex)
        {
            throw new DocumentFormatException($"{label} is not well-formed XML: {ex.Message}", ex);
        }
    }

    private static void ValidateElementNamespace(XElement element)
    {
        if (element.Name.NamespaceName.Length != 0)
        {
            throw new DocumentFormatException(
                $"XML namespaces are not supported; found element '<{element.Name.LocalName}>' in namespace '{element.Name.NamespaceName}'.");
        }
    }

    private static Dictionary<string, string> ReadStructuralAttributes(XElement element, string elementName)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration ||
                attribute.Name.NamespaceName.Length != 0)
            {
                throw new DocumentFormatException(
                    $"XML namespaces are not supported on <{elementName}>.");
            }

            if (!result.TryAdd(attribute.Name.LocalName, attribute.Value))
            {
                throw new DocumentFormatException(
                    $"Duplicate attribute '{attribute.Name.LocalName}' on <{elementName}>.");
            }
        }

        return result;
    }

    private static Node ParseNodeElement(XElement element, BlockRegistry registry)
    {
        ValidateElementNamespace(element);
        var localName = element.Name.LocalName;
        string type;
        var isUnknownBlockWrapper = false;
        Dictionary<string, string> structural;

        if (string.Equals(localName, "block", StringComparison.Ordinal))
        {
            isUnknownBlockWrapper = true;
            structural = ReadStructuralAttributes(element, localName);
            if (!structural.TryGetValue("type", out var rawType) || string.IsNullOrWhiteSpace(rawType))
            {
                throw new DocumentFormatException(
                    "A <block> element must carry a non-empty 'type' attribute.");
            }

            type = rawType;
        }
        else if (ElementToBlockType.TryGetValue(localName, out var mappedType))
        {
            type = mappedType;
            structural = ReadStructuralAttributes(element, localName);
        }
        else
        {
            throw new DocumentFormatException($"Unknown block element '<{localName}>' in document XML.");
        }

        var attributeEntries = new List<KeyValuePair<string, XmlValue?>>();
        var attributeKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pair in structural)
        {
            if (pair.Key == "id" || (isUnknownBlockWrapper && pair.Key == "type"))
            {
                continue;
            }

            if (!attributeKeys.Add(pair.Key))
            {
                throw new DocumentFormatException($"Node '{type}' declares attribute '{pair.Key}' more than once.");
            }

            attributeEntries.Add(new KeyValuePair<string, XmlValue?>(
                pair.Key,
                ParseTypedAttributeValue(pair.Value, type, pair.Key)));
        }

        var extraFields = new Dictionary<string, XmlValue?>(StringComparer.Ordinal);
        var textOperations = new List<TextOperation>();
        var hasTextElements = false;
        var children = new List<Node>();

        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text when string.IsNullOrWhiteSpace(text.Value):
                    break;

                case XText:
                    throw new DocumentFormatException(
                        $"Node '{type}' has unexpected text content; text runs must be inside <text> elements.");

                case XElement child:
                    ValidateElementNamespace(child);
                    var childName = child.Name.LocalName;
                    if (childName == "text")
                    {
                        hasTextElements = true;
                        ParseTextElement(child, type, textOperations);
                    }
                    else if (childName == "attribute")
                    {
                        ParseAttributeElement(child, type, attributeEntries, attributeKeys);
                    }
                    else if (childName == "extension")
                    {
                        ParseExtensionElement(child, type, extraFields);
                    }
                    else
                    {
                        children.Add(ParseNodeElement(child, registry));
                    }

                    break;

                case XComment:
                case XProcessingInstruction:
                    break;

                default:
                    throw new DocumentFormatException($"Unexpected content in node '{type}'.");
            }
        }

        var attributes = attributeEntries.Count == 0
            ? Attributes.Empty
            : Attributes.From(attributeEntries);

        TextDelta? delta;
        if (hasTextElements)
        {
            delta = textOperations.Count == 0
                ? TextDelta.Empty
                : TextDelta.FromOperations(textOperations);
        }
        else
        {
            delta = registry.Get(type).IsTextBlock ? TextDelta.Empty : null;
        }

        return new Node(
            type,
            attributes,
            delta,
            children,
            id: null,
            extraFields: extraFields.Count == 0 ? null : extraFields);
    }

    private static void ParseTextElement(
        XElement element,
        string nodeType,
        List<TextOperation> operations)
    {
        var runAttributes = new List<KeyValuePair<string, XmlValue?>>();
        var runKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration ||
                attribute.Name.NamespaceName.Length != 0)
            {
                throw new DocumentFormatException(
                    $"XML namespaces are not supported on <text> inside node '{nodeType}'.");
            }

            var key = attribute.Name.LocalName;
            if (!runKeys.Add(key))
            {
                throw new DocumentFormatException(
                    $"Text run in node '{nodeType}' declares attribute '{key}' more than once.");
            }

            runAttributes.Add(new KeyValuePair<string, XmlValue?>(
                key,
                ParseTypedAttributeValue(attribute.Value, nodeType, key)));
        }

        var text = new StringBuilder();
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText textNode:
                    text.Append(textNode.Value);
                    break;

                case XElement child:
                    ValidateElementNamespace(child);
                    if (child.Name.LocalName == "attribute")
                    {
                        ParseRunAttributeElement(child, nodeType, runAttributes, runKeys);
                    }
                    else if (child.Name.LocalName == "char")
                    {
                        text.Append(ParseCharElement(child, nodeType));
                    }
                    else
                    {
                        throw new DocumentFormatException(
                            $"Unexpected element '<{child.Name.LocalName}>' inside a <text> run in node '{nodeType}'.");
                    }

                    break;

                case XComment:
                case XProcessingInstruction:
                    break;

                default:
                    throw new DocumentFormatException(
                        $"Unexpected content inside a <text> run in node '{nodeType}'.");
            }
        }

        if (text.Length == 0)
        {
            return;
        }

        var attributes = runAttributes.Count == 0 ? null : Attributes.From(runAttributes);
        operations.Add(new TextInsert(text.ToString(), attributes));
    }

    private static void ParseRunAttributeElement(
        XElement element,
        string nodeType,
        List<KeyValuePair<string, XmlValue?>> entries,
        HashSet<string> keys)
    {
        var values = ReadMetadataAttributes(element, "attribute", nodeType);
        if (!values.TryGetValue("name", out var name))
        {
            throw new DocumentFormatException(
                $"An <attribute> element in node '{nodeType}' must carry a 'name' attribute.");
        }

        if (!values.TryGetValue("value", out var rawValue))
        {
            throw new DocumentFormatException(
                $"Attribute '{name}' in node '{nodeType}' must carry a 'value' attribute.");
        }

        EnsureNoMetadataExtras(values, "attribute", nodeType, "name", "value");
        EnsureEmptyMetadataElement(element, "attribute", nodeType);
        if (!keys.Add(name))
        {
            throw new DocumentFormatException(
                $"Text run in node '{nodeType}' declares attribute '{name}' more than once.");
        }

        entries.Add(new KeyValuePair<string, XmlValue?>(
            name,
            ParseTypedAttributeValue(rawValue, nodeType, name)));
    }

    private static void ParseAttributeElement(
        XElement element,
        string nodeType,
        List<KeyValuePair<string, XmlValue?>> entries,
        HashSet<string> keys)
    {
        var values = ReadMetadataAttributes(element, "attribute", nodeType);
        if (!values.TryGetValue("name", out var name))
        {
            throw new DocumentFormatException(
                $"An <attribute> element in node '{nodeType}' must carry a 'name' attribute.");
        }

        if (!values.TryGetValue("value", out var rawValue))
        {
            throw new DocumentFormatException(
                $"Attribute '{name}' in node '{nodeType}' must carry a 'value' attribute.");
        }

        EnsureNoMetadataExtras(values, "attribute", nodeType, "name", "value");
        EnsureEmptyMetadataElement(element, "attribute", nodeType);
        if (!keys.Add(name))
        {
            throw new DocumentFormatException(
                $"Node '{nodeType}' declares attribute '{name}' more than once.");
        }

        entries.Add(new KeyValuePair<string, XmlValue?>(
            name,
            ParseTypedAttributeValue(rawValue, nodeType, name)));
    }

    private static void ParseExtensionElement(
        XElement element,
        string nodeType,
        Dictionary<string, XmlValue?> extraFields)
    {
        var values = ReadMetadataAttributes(element, "extension", nodeType);
        if (!values.TryGetValue("name", out var name))
        {
            throw new DocumentFormatException(
                $"An <extension> element in node '{nodeType}' must carry a 'name' attribute.");
        }

        if (!values.TryGetValue("value", out var rawValue))
        {
            throw new DocumentFormatException(
                $"Extension '{name}' in node '{nodeType}' must carry a 'value' attribute.");
        }

        EnsureNoMetadataExtras(values, "extension", nodeType, "name", "value");
        EnsureEmptyMetadataElement(element, "extension", nodeType);
        if (extraFields.ContainsKey(name))
        {
            throw new DocumentFormatException(
                $"Node '{nodeType}' declares extension '{name}' more than once.");
        }

        XmlValue? value;
        try
        {
            value = XmlValue.Parse(rawValue);
        }
        catch (FormatException ex)
        {
            throw new DocumentFormatException(
                $"Extension '{name}' in node '{nodeType}' has an invalid value: {ex.Message}",
                ex);
        }

        extraFields[name] = value;
    }

    private static DocumentMetadata ParseDocumentMetadata(XElement element)
    {
        var attributes = ReadStructuralAttributes(element, "metadata");
        var entries = new List<KeyValuePair<string, XmlValue?>>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pair in attributes)
        {
            if (!keys.Add(pair.Key))
            {
                throw new DocumentFormatException(
                    $"Document metadata declares key '{pair.Key}' more than once.");
            }

            entries.Add(new KeyValuePair<string, XmlValue?>(
                pair.Key,
                ParseMetadataValue(pair.Value, pair.Key)));
        }

        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text when string.IsNullOrWhiteSpace(text.Value):
                    break;

                case XText:
                    throw new DocumentFormatException(
                        $"Unexpected text content in <metadata> inside <{DocumentElementName}>.");

                case XComment:
                case XProcessingInstruction:
                    break;

                case XElement child:
                    ValidateElementNamespace(child);
                    if (!string.Equals(child.Name.LocalName, "meta", StringComparison.Ordinal))
                    {
                        throw new DocumentFormatException(
                            $"Unexpected element '<{child.Name.LocalName}>' inside <metadata>.");
                    }

                    var values = ReadStructuralAttributes(child, "meta");
                    if (!values.TryGetValue("name", out var name))
                    {
                        throw new DocumentFormatException(
                            "A <meta> element inside <metadata> must carry a 'name' attribute.");
                    }

                    if (!values.TryGetValue("value", out var rawValue))
                    {
                        throw new DocumentFormatException(
                            $"Metadata entry '{name}' must carry a 'value' attribute.");
                    }

                    foreach (var key in values.Keys)
                    {
                        if (key is not ("name" or "value"))
                        {
                            throw new DocumentFormatException(
                                $"Unexpected attribute '{key}' on <meta> inside <metadata>.");
                        }
                    }

                    EnsureEmptyMetaElement(child);
                    if (!keys.Add(name))
                    {
                        throw new DocumentFormatException(
                            $"Document metadata declares key '{name}' more than once.");
                    }

                    entries.Add(new KeyValuePair<string, XmlValue?>(
                        name,
                        ParseMetadataValue(rawValue, name)));
                    break;

                default:
                    throw new DocumentFormatException("Unexpected content in <metadata>.");
            }
        }

        return entries.Count == 0 ? DocumentMetadata.Empty : DocumentMetadata.From(entries);
    }

    private static void EnsureEmptyMetaElement(XElement element)
    {
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text when string.IsNullOrWhiteSpace(text.Value):
                    break;

                case XComment:
                case XProcessingInstruction:
                    break;

                default:
                    throw new DocumentFormatException(
                        "A <meta> element inside <metadata> must be empty.");
            }
        }
    }

    private static XmlValue? ParseMetadataValue(string rawValue, string key)
    {
        try
        {
            return XmlValue.Parse(rawValue);
        }
        catch (FormatException ex) when (ex is not DocumentFormatException)
        {
            throw new DocumentFormatException(
                $"Document metadata key '{key}' has an invalid typed value: {ex.Message}",
                ex);
        }
    }

    private static char ParseCharElement(XElement element, string nodeType)
    {
        var values = ReadMetadataAttributes(element, "char", nodeType);
        if (!values.TryGetValue("code", out var codeText) ||
            codeText.Length != 4 ||
            !int.TryParse(codeText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var codeUnit) ||
            codeUnit is < 0 or > 0xFFFF)
        {
            throw new DocumentFormatException(
                $"A <char> element in node '{nodeType}' must carry a four-digit hexadecimal 'code' attribute.");
        }

        EnsureNoMetadataExtras(values, "char", nodeType, "code");
        EnsureEmptyMetadataElement(element, "char", nodeType);
        return (char)codeUnit;
    }

    private static Dictionary<string, string> ReadMetadataAttributes(
        XElement element,
        string elementName,
        string nodeType)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration ||
                attribute.Name.NamespaceName.Length != 0)
            {
                throw new DocumentFormatException(
                    $"XML namespaces are not supported on <{elementName}> in node '{nodeType}'.");
            }

            if (!values.TryAdd(attribute.Name.LocalName, attribute.Value))
            {
                throw new DocumentFormatException(
                    $"Duplicate attribute '{attribute.Name.LocalName}' on <{elementName}> in node '{nodeType}'.");
            }
        }

        return values;
    }

    private static void EnsureNoMetadataExtras(
        Dictionary<string, string> values,
        string elementName,
        string nodeType,
        params string[] allowed)
    {
        foreach (var key in values.Keys)
        {
            if (!allowed.Contains(key, StringComparer.Ordinal))
            {
                throw new DocumentFormatException(
                    $"Unexpected attribute '{key}' on <{elementName}> in node '{nodeType}'.");
            }
        }
    }

    private static void EnsureEmptyMetadataElement(XElement element, string elementName, string nodeType)
    {
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text when string.IsNullOrWhiteSpace(text.Value):
                    break;
                case XComment:
                case XProcessingInstruction:
                    break;
                default:
                    throw new DocumentFormatException(
                        $"A <{elementName}> element in node '{nodeType}' must be empty.");
            }
        }
    }

    private static XmlValue ParseTypedAttributeValue(string rawValue, string nodeType, string attributeName)
    {
        try
        {
            var parsed = XmlValue.Parse(rawValue);
            if (parsed is null)
            {
                throw new DocumentFormatException(
                    $"Attribute '{attributeName}' on node '{nodeType}' cannot be null.");
            }

            return parsed;
        }
        catch (FormatException ex) when (ex is not DocumentFormatException)
        {
            throw new DocumentFormatException(
                $"Attribute '{attributeName}' on node '{nodeType}' has an invalid typed value: {ex.Message}",
                ex);
        }
    }

    private static string? FirstKeyNot(Dictionary<string, string> values, string allowed)
    {
        foreach (var key in values.Keys)
        {
            if (!string.Equals(key, allowed, StringComparison.Ordinal))
            {
                return key;
            }
        }

        return null;
    }

    private sealed class DocumentXmlWriter
    {
        private readonly bool _indented;
        private readonly BlockRegistry _registry;
        private readonly StringBuilder _builder = new();

        public DocumentXmlWriter(bool indented, BlockRegistry registry)
        {
            _indented = indented;
            _registry = registry;
        }

        public string WriteDocument(Node root, DocumentMetadata metadata)
        {
            ArgumentNullException.ThrowIfNull(metadata);
            _builder.Append(XmlDeclaration);
            if (_indented)
            {
                _builder.Append('\n');
            }

            _builder.Append('<').Append(RootElementName).Append(" version=\"")
                .Append(CurrentVersion.ToString(CultureInfo.InvariantCulture))
                .Append("\">");
            AppendNewLineAndIndent(1);
            _builder.Append('<').Append(DocumentElementName).Append('>');
            if (!metadata.IsEmpty)
            {
                AppendNewLineAndIndent(2);
                WriteMetadata(metadata, 2);
            }

            AppendNewLineAndIndent(2);
            WriteNode(root, 2);
            AppendNewLineAndIndent(1);
            _builder.Append("</").Append(DocumentElementName).Append('>');
            AppendNewLineAndIndent(0);
            _builder.Append("</").Append(RootElementName).Append('>');
            return _builder.ToString();
        }

        private void WriteMetadata(DocumentMetadata metadata, int depth)
        {
            var xmlAttributes = new List<KeyValuePair<string, string>>();
            var metadataChildren = new List<KeyValuePair<string, string>>();
            foreach (var pair in metadata)
            {
                var formatted = XmlValue.Format(pair.Value);
                if (IsSafeXmlAttributeName(pair.Key))
                {
                    xmlAttributes.Add(new KeyValuePair<string, string>(pair.Key, formatted));
                }
                else
                {
                    metadataChildren.Add(new KeyValuePair<string, string>(pair.Key, formatted));
                }
            }

            xmlAttributes.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));
            metadataChildren.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));

            _builder.Append("<metadata");
            foreach (var pair in xmlAttributes)
            {
                AppendAttribute(pair.Key, pair.Value);
            }

            if (metadataChildren.Count == 0)
            {
                _builder.Append("/>");
                return;
            }

            _builder.Append('>');
            foreach (var pair in metadataChildren)
            {
                AppendNewLineAndIndent(depth + 1);
                _builder.Append("<meta");
                AppendAttribute("name", pair.Key);
                AppendAttribute("value", pair.Value);
                _builder.Append("/>");
            }

            AppendNewLineAndIndent(depth);
            _builder.Append("</metadata>");
        }

        public string WriteNode(Node node)
        {
            ArgumentNullException.ThrowIfNull(node);
            WriteNode(node, 0);
            return _builder.ToString();
        }

        private void WriteNode(Node node, int depth)
        {
            var elementName = BlockTypeToElement.TryGetValue(node.Type, out var mapped)
                ? mapped
                : "block";
            var isBlockWrapper = elementName == "block";

            var xmlAttributes = new List<KeyValuePair<string, string>>();
            var metadataAttributes = new List<KeyValuePair<string, string>>();
            foreach (var pair in node.Attributes)
            {
                if (pair.Value is null)
                {
                    continue;
                }

                if (pair.Key == AttributeKeys.Delta)
                {
                    continue;
                }

                var formatted = pair.Value.ToXmlString();
                if (IsSafeXmlAttributeName(pair.Key) &&
                    pair.Key != "id" &&
                    !(isBlockWrapper && pair.Key == "type"))
                {
                    xmlAttributes.Add(new KeyValuePair<string, string>(pair.Key, formatted));
                }
                else
                {
                    metadataAttributes.Add(new KeyValuePair<string, string>(pair.Key, formatted));
                }
            }

            xmlAttributes.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));
            if (isBlockWrapper)
            {
                xmlAttributes.Insert(0, new KeyValuePair<string, string>("type", node.Type));
            }

            metadataAttributes.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));

            var extensions = new List<KeyValuePair<string, string>>();
            foreach (var pair in node.ExtraFields)
            {
                extensions.Add(new KeyValuePair<string, string>(
                    pair.Key,
                    XmlValue.Format(pair.Value)));
            }

            extensions.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));

            var hasRuns = false;
            if (node.Delta is not null && !node.Delta.IsEmpty)
            {
                if (!node.Delta.IsInsertOnly)
                {
                    throw new DocumentFormatException(
                        $"Node '{node.Type}' has a non-insert-only text delta, which cannot be stored in the document XML format.");
                }

                foreach (var operation in node.Delta.Operations)
                {
                    if (operation is TextInsert insert && insert.Text.Length > 0)
                    {
                        hasRuns = true;
                        break;
                    }
                }
            }

            var hasEmptyTextMarker = node.Delta is { IsEmpty: true } &&
                !_registry.Get(node.Type).IsTextBlock;
            var hasContent = metadataAttributes.Count > 0 ||
                extensions.Count > 0 ||
                hasRuns ||
                hasEmptyTextMarker ||
                node.Children.Count > 0;

            _builder.Append('<').Append(elementName);
            foreach (var pair in xmlAttributes)
            {
                AppendAttribute(pair.Key, pair.Value);
            }

            if (!hasContent)
            {
                _builder.Append("/>");
                return;
            }

            _builder.Append('>');
            foreach (var pair in metadataAttributes)
            {
                AppendNewLineAndIndent(depth + 1);
                _builder.Append("<attribute");
                AppendAttribute("name", pair.Key);
                AppendAttribute("value", pair.Value);
                _builder.Append("/>");
            }

            foreach (var pair in extensions)
            {
                AppendNewLineAndIndent(depth + 1);
                _builder.Append("<extension");
                AppendAttribute("name", pair.Key);
                AppendAttribute("value", pair.Value);
                _builder.Append("/>");
            }

            if (hasEmptyTextMarker)
            {
                AppendNewLineAndIndent(depth + 1);
                _builder.Append("<text/>");
            }
            else
            {
                foreach (var operation in node.Delta is not null && !node.Delta.IsEmpty && node.Delta.IsInsertOnly
                    ? node.Delta.Operations
                    : Array.Empty<TextOperation>())
                {
                    if (operation is not TextInsert insert || insert.Text.Length == 0)
                    {
                        continue;
                    }

                    AppendNewLineAndIndent(depth + 1);
                    WriteRun(insert);
                }
            }

            foreach (var child in node.Children)
            {
                AppendNewLineAndIndent(depth + 1);
                WriteNode(child, depth + 1);
            }

            AppendNewLineAndIndent(depth);
            _builder.Append("</").Append(elementName).Append('>');
        }

        private void WriteRun(TextInsert insert)
        {
            var xmlAttributes = new List<KeyValuePair<string, string>>();
            var metadataAttributes = new List<KeyValuePair<string, string>>();
            if (insert.Attributes is not null)
            {
                foreach (var pair in insert.Attributes)
                {
                    if (pair.Value is null)
                    {
                        continue;
                    }

                    var formatted = pair.Value.ToXmlString();
                    if (IsSafeXmlAttributeName(pair.Key))
                    {
                        xmlAttributes.Add(new KeyValuePair<string, string>(pair.Key, formatted));
                    }
                    else
                    {
                        metadataAttributes.Add(new KeyValuePair<string, string>(pair.Key, formatted));
                    }
                }
            }

            xmlAttributes.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));
            metadataAttributes.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));

            _builder.Append("<text");
            foreach (var pair in xmlAttributes)
            {
                AppendAttribute(pair.Key, pair.Value);
            }

            _builder.Append('>');
            foreach (var pair in metadataAttributes)
            {
                _builder.Append("<attribute");
                AppendAttribute("name", pair.Key);
                AppendAttribute("value", pair.Value);
                _builder.Append("/>");
            }

            WriteTextContent(insert.Text);
            _builder.Append("</text>");
        }

        private void WriteTextContent(string text)
        {
            var literalStart = 0;
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (ch == '\r')
                {
                    AppendLiteralText(text, literalStart, i);
                    AppendCharElement(ch);
                    literalStart = i + 1;
                    continue;
                }

                if (char.IsHighSurrogate(ch) &&
                    i + 1 < text.Length &&
                    char.IsLowSurrogate(text[i + 1]))
                {
                    i++;
                    continue;
                }

                if (char.IsSurrogate(ch) || !XmlValue.IsValidXmlChar(ch))
                {
                    AppendLiteralText(text, literalStart, i);
                    AppendCharElement(ch);
                    literalStart = i + 1;
                }
            }

            AppendLiteralText(text, literalStart, text.Length);
        }

        private void AppendLiteralText(string text, int start, int end)
        {
            for (var i = start; i < end; i++)
            {
                var ch = text[i];
                if (char.IsHighSurrogate(ch) &&
                    i + 1 < end &&
                    char.IsLowSurrogate(text[i + 1]))
                {
                    _builder.Append(ch);
                    _builder.Append(text[++i]);
                    continue;
                }

                switch (ch)
                {
                    case '&':
                        _builder.Append("&amp;");
                        break;
                    case '<':
                        _builder.Append("&lt;");
                        break;
                    case '>':
                        _builder.Append("&gt;");
                        break;
                    case '"':
                        _builder.Append("&quot;");
                        break;
                    default:
                        _builder.Append(ch);
                        break;
                }
            }
        }

        private void AppendCharElement(char ch)
        {
            _builder.Append("<char code=\"");
            _builder.Append(((int)ch).ToString("X4", CultureInfo.InvariantCulture));
            _builder.Append("\"/>");
        }

        private void AppendAttribute(string name, string value)
        {
            _builder.Append(' ').Append(name).Append("=\"");
            AppendEscapedAttributeValue(value);
            _builder.Append('"');
        }

        private void AppendEscapedAttributeValue(string value)
        {
            for (var i = 0; i < value.Length; i++)
            {
                var ch = value[i];
                switch (ch)
                {
                    case '&':
                        _builder.Append("&amp;");
                        break;
                    case '<':
                        _builder.Append("&lt;");
                        break;
                    case '>':
                        _builder.Append("&gt;");
                        break;
                    case '"':
                        _builder.Append("&quot;");
                        break;
                    case '\t':
                        _builder.Append("&#x9;");
                        break;
                    case '\n':
                        _builder.Append("&#xA;");
                        break;
                    case '\r':
                        _builder.Append("&#xD;");
                        break;
                    default:
                        if (char.IsHighSurrogate(ch) &&
                            i + 1 < value.Length &&
                            char.IsLowSurrogate(value[i + 1]))
                        {
                            _builder.Append(ch);
                            _builder.Append(value[++i]);
                        }
                        else if (char.IsSurrogate(ch) || !XmlValue.IsValidXmlChar(ch))
                        {
                            throw new DocumentFormatException(
                                "Document XML cannot represent an attribute value containing characters outside XML 1.0.");
                        }
                        else
                        {
                            _builder.Append(ch);
                        }

                        break;
                }
            }
        }

        private void AppendNewLineAndIndent(int depth)
        {
            if (!_indented)
            {
                return;
            }

            _builder.Append('\n');
            _builder.Append(' ', depth * 2);
        }
    }

    private static bool IsSafeXmlAttributeName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        if (name.StartsWith("xml", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (name.IndexOf(':') >= 0)
        {
            return false;
        }

        try
        {
            XmlConvert.VerifyNCName(name);
            return true;
        }
        catch (XmlException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
