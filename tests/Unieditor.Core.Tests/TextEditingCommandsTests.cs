using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class TextEditingCommandsTests
{
    private static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, System.Text.Json.Nodes.JsonNode?>>();
        foreach (var (key, value) in pairs)
        {
            System.Text.Json.Nodes.JsonNode? node = value switch
            {
                null => null,
                bool boolean => System.Text.Json.Nodes.JsonValue.Create(boolean),
                string text => System.Text.Json.Nodes.JsonValue.Create(text),
                int number => System.Text.Json.Nodes.JsonValue.Create(number),
                _ => throw new ArgumentException("Unsupported test attribute value."),
            };
            entries.Add(new KeyValuePair<string, System.Text.Json.Nodes.JsonNode?>(key, node));
        }

        return Attributes.From(entries, includeNulls: true);
    }

    private static Node Paragraph(params (string Text, Attributes? Attributes)[] runs)
    {
        var operations = new List<TextOperation>();
        foreach (var (text, attributes) in runs)
        {
            operations.Add(new TextInsert(text, attributes));
        }

        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromOperations(operations));
    }

    private static EditorState StateAt(Document document, int offset, NodePath? path = null)
    {
        return new EditorState(document, DocumentSelection.Collapsed(new DocumentPosition(path ?? new NodePath(0), offset)));
    }

    private static EditorState WithPendingMarks(EditorState state, Attributes marks)
    {
        var transaction = state.CreateTransaction();
        transaction.SetPendingMarks(marks);
        Assert.True(state.Apply(transaction));
        return state;
    }

    [Fact]
    public void ResolveInsertAttributesInheritsFromPrecedingCharacterAndSafeKeysOnly()
    {
        var bold = Attrs((InlineKeys.Bold, true), (InlineKeys.FontColor, "red"));
        var italic = Attrs((InlineKeys.Italic, true), (InlineKeys.Underline, true));
        var document = new Document(new Node(
            BlockTypes.Page,
            children:
            [
                Paragraph(
                    ("A", bold),
                    ("B", italic.Set(InlineKeys.Href, "https://example.com").Set("unknown", true))),
                new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            ]));
        var path = new NodePath(0);

        Assert.Equal(bold, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 1), new DocumentPosition(path, 1)));
        Assert.Equal(italic, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 2), new DocumentPosition(path, 2)));
        Assert.Equal(bold, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 1), new DocumentPosition(path, 0)));
        Assert.Equal(Attributes.Empty, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 0), new DocumentPosition(new NodePath(1), 0)));
        Assert.Equal(Attributes.Empty, TextEditingCommands.ResolveInsertAttributes(StateAt(document, 1), new DocumentPosition(new NodePath(9), 0)));
    }

    [Fact]
    public void ResolveInsertAttributesAppliesPendingMarkOverridesAndStripsFalseOrNull()
    {
        var inherited = Attrs(
            (InlineKeys.Bold, true),
            (InlineKeys.Italic, true),
            (InlineKeys.Underline, true),
            (InlineKeys.Code, true),
            (InlineKeys.BgColor, "yellow"));
        var document = new Document(new Node(BlockTypes.Page, children: [Paragraph(("A", inherited))]));
        var state = WithPendingMarks(
            StateAt(document, 1),
            Attrs(
                (InlineKeys.Bold, true),
                (InlineKeys.Italic, null),
                (InlineKeys.Underline, false),
                (InlineKeys.BgColor, "blue"),
                (InlineKeys.Strikethrough, true)));
        var resolved = TextEditingCommands.ResolveInsertAttributes(state, new DocumentPosition(new NodePath(0), 1));

        Assert.True(resolved.GetBool(InlineKeys.Bold));
        Assert.True(resolved.GetBool(InlineKeys.Code));
        Assert.True(resolved.GetBool(InlineKeys.Strikethrough));
        Assert.Equal("blue", resolved.GetString(InlineKeys.BgColor));
        Assert.False(resolved.ContainsKey(InlineKeys.Italic));
        Assert.False(resolved.ContainsKey(InlineKeys.Underline));
        Assert.False(resolved.Get(InlineKeys.Italic) is not null);
        Assert.False(resolved.Get(InlineKeys.Underline) is not null);
        Assert.Equal(4, resolved.Count);
    }
}
