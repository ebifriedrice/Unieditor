using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;

namespace Unieditor.ViewModels.Tests;

internal static class TestHelpers
{
    public static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, AttributeValue?>>();
        foreach (var (key, value) in pairs)
        {
            AttributeValue? node = value switch
            {
                null => null,
                AttributeValue typedValue => typedValue,
                bool boolean => AttributeValue.From(boolean),
                string text => AttributeValue.From(text),
                int number => AttributeValue.From(number),
                _ => throw new ArgumentException("Unsupported test attribute value.", nameof(pairs)),
            };
            entries.Add(new KeyValuePair<string, AttributeValue?>(key, node));
        }

        return Attributes.From(entries, includeNulls: true);
    }

    public static Node Paragraph(string text = "")
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text));
    }

    public static Node TextBlock(
        string type,
        string text = "",
        Attributes? attributes = null,
        IEnumerable<Node>? children = null,
        string? id = null)
    {
        return new Node(
            type,
            attributes: attributes,
            delta: TextDelta.FromPlainText(text),
            children: children,
            id: id);
    }

    public static Node NonTextBlock(
        string type,
        Attributes? attributes = null,
        IEnumerable<Node>? children = null,
        string? id = null)
    {
        return new Node(type, attributes: attributes, children: children, id: id);
    }

    public static Document Page(params Node[] children)
    {
        return new Document(new Node(BlockTypes.Page, children: children));
    }

    public static EditorState Collapsed(Document document, NodePath path, int offset)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path, offset)));
    }

    public static EditorState Ranged(
        Document document,
        NodePath startPath,
        int startOffset,
        NodePath endPath,
        int endOffset)
    {
        return new EditorState(
            document,
            new DocumentSelection(
                new DocumentPosition(startPath, startOffset),
                new DocumentPosition(endPath, endOffset)));
    }

    public static EditorViewModel Editor(params Node[] blocks)
    {
        return new EditorViewModel(Page(blocks));
    }

    public static EditorViewModel EditorAt(Document document, NodePath path, int offset)
    {
        return new EditorViewModel(Collapsed(document, path, offset));
    }
}

internal sealed class FakeClipboard : IEditorClipboard
{
    public ClipboardPayload? Payload { get; set; }

    public int SetCount { get; private set; }

    public int GetCount { get; private set; }

    public List<string> Calls { get; } = new();

    public Task SetAsync(ClipboardPayload payload, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Payload = payload;
        SetCount++;
        Calls.Add("set");
        return Task.CompletedTask;
    }

    public Task<ClipboardPayload?> GetAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        GetCount++;
        Calls.Add("get");
        return Task.FromResult(Payload);
    }
}
