using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Text;

namespace Unieditor.Core.Documents;

/// <summary>
/// Serializes and parses AppFlowy-compatible document JSON:
/// <c>{"document": {"type": "...", "data": {...}, "children": [...]}}</c>.
/// Unknown data keys and unknown top-level node fields are preserved losslessly.
/// </summary>
public static class DocumentJson
{
    private static readonly JsonSerializerOptions CompactOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions IndentedOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(Document document, bool indented = false)
    {
        return Serialize(document, BlockRegistry.CreateDefault(), indented);
    }

    /// <summary>
    /// Serializes a document using its block registry. The registry is accepted for symmetry
    /// with <see cref="Deserialize(string, BlockRegistry)"/>; serialization output keeps the
    /// established schema, omitting empty data and empty text deltas.
    /// </summary>
    public static string Serialize(Document document, BlockRegistry registry, bool indented = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(registry);
        var wrapper = new JsonObject
        {
            ["document"] = SerializeNodeCore(document.Root),
        };
        return wrapper.ToJsonString(indented ? IndentedOptions : CompactOptions);
    }

    public static Document Deserialize(string json)
    {
        return Deserialize(json, BlockRegistry.CreateDefault());
    }

    /// <summary>
    /// Parses document JSON using <paramref name="registry"/> to decide whether a node type is
    /// text-capable. Text-capable nodes without a delta receive <see cref="TextDelta.Empty"/>
    /// so custom text blocks remain editable after a round-trip; non-text and unknown nodes
    /// stay without a delta.
    /// </summary>
    public static Document Deserialize(string json, BlockRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new DocumentFormatException("Document JSON cannot be null or empty.");
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new DocumentFormatException("Document JSON is not valid JSON.", ex);
        }

        if (parsed is not JsonObject rootObject)
        {
            throw new DocumentFormatException("Document JSON must be an object.");
        }

        JsonObject rootNodeObject;
        if (rootObject.TryGetPropertyValue("document", out var documentNode))
        {
            if (documentNode is not JsonObject documentObject)
            {
                throw new DocumentFormatException("The 'document' property must be a node object.");
            }

            rootNodeObject = documentObject;
        }
        else
        {
            rootNodeObject = rootObject;
        }

        return new Document(DeserializeNodeCore(rootNodeObject, registry));
    }

    public static JsonObject SerializeNode(Node node)
    {
        return SerializeNode(node, BlockRegistry.CreateDefault());
    }

    public static JsonObject SerializeNode(Node node, BlockRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return SerializeNodeCore(node);
    }

    private static JsonObject SerializeNodeCore(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        var result = new JsonObject
        {
            ["type"] = node.Type,
        };

        var data = new JsonObject();
        foreach (var pair in node.Attributes)
        {
            if (pair.Key == AttributeKeys.Delta || pair.Value is null)
            {
                continue;
            }

            data[pair.Key] = pair.Value.DeepClone();
        }

        if (node.Delta is not null && !node.Delta.IsEmpty)
        {
            data[AttributeKeys.Delta] = node.Delta.ToJson();
        }

        if (data.Count > 0)
        {
            result["data"] = data;
        }

        if (node.Children.Count > 0)
        {
            var children = new JsonArray();
            foreach (var child in node.Children)
            {
                children.Add(SerializeNodeCore(child));
            }

            result["children"] = children;
        }

        foreach (var pair in node.ExtraFields)
        {
            if (pair.Key is "type" or "data" or "children" or "id")
            {
                continue;
            }

            result[pair.Key] = pair.Value?.DeepClone();
        }

        return result;
    }

    public static Node DeserializeNode(JsonObject nodeObject)
    {
        return DeserializeNode(nodeObject, BlockRegistry.CreateDefault());
    }

    public static Node DeserializeNode(JsonObject nodeObject, BlockRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return DeserializeNodeCore(nodeObject, registry);
    }

    private static Node DeserializeNodeCore(JsonObject nodeObject, BlockRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(nodeObject);
        var type = ReadType(nodeObject);

        var attributes = Attributes.Empty;
        TextDelta? delta = null;
        if (nodeObject.TryGetPropertyValue("data", out var dataNode))
        {
            if (dataNode is not JsonObject dataObject)
            {
                throw new DocumentFormatException($"Node '{type}' has an invalid 'data' property; expected an object.");
            }

            var entries = new List<KeyValuePair<string, JsonNode?>>();
            foreach (var pair in dataObject)
            {
                if (pair.Key == AttributeKeys.Delta)
                {
                    try
                    {
                        delta = TextDelta.FromJson(pair.Value);
                    }
                    catch (FormatException ex)
                    {
                        throw new DocumentFormatException($"Node '{type}' has an invalid text delta: {ex.Message}", ex);
                    }
                }
                else if (pair.Value is not null)
                {
                    entries.Add(new KeyValuePair<string, JsonNode?>(pair.Key, pair.Value.DeepClone()));
                }
            }

            if (entries.Count > 0)
            {
                attributes = Attributes.From(entries, includeNulls: false);
            }
        }

        if (delta is null && IsTextCapable(type, registry))
        {
            delta = TextDelta.Empty;
        }

        var children = new List<Node>();
        if (nodeObject.TryGetPropertyValue("children", out var childrenNode))
        {
            if (childrenNode is not JsonArray childrenArray)
            {
                throw new DocumentFormatException(
                    $"Node '{type}' has an invalid 'children' property; expected an array.");
            }

            foreach (var childNode in childrenArray)
            {
                if (childNode is not JsonObject childObject)
                {
                    throw new DocumentFormatException(
                        $"Node '{type}' children must contain only node objects.");
                }

                children.Add(DeserializeNodeCore(childObject, registry));
            }
        }

        Dictionary<string, JsonNode?>? extraFields = null;
        foreach (var pair in nodeObject)
        {
            if (pair.Key is "type" or "data" or "children" or "id")
            {
                continue;
            }

            extraFields ??= new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
            extraFields[pair.Key] = pair.Value?.DeepClone();
        }

        return new Node(type, attributes, delta, children, id: null, extraFields: extraFields);
    }

    private static string ReadType(JsonObject nodeObject)
    {
        if (!nodeObject.TryGetPropertyValue("type", out var typeNode) ||
            typeNode is not JsonValue typeValue ||
            !typeValue.TryGetValue<string>(out var type) ||
            string.IsNullOrWhiteSpace(type))
        {
            throw new DocumentFormatException(
                "Node JSON must contain a non-empty string 'type' property.");
        }

        return type;
    }

    private static bool IsTextCapable(string type, BlockRegistry registry)
    {
        return registry.Get(type).IsTextBlock;
    }
}
