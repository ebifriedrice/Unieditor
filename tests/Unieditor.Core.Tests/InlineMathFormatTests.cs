using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class InlineMathFormatTests
{
    private static Attributes Attrs(params (string Key, object? Value)[] pairs)
    {
        var entries = new List<KeyValuePair<string, JsonNode?>>();
        foreach (var (key, value) in pairs)
        {
            JsonNode? node = value switch
            {
                null => null,
                bool boolean => JsonValue.Create(boolean),
                string text => JsonValue.Create(text),
                int number => JsonValue.Create(number),
                _ => throw new ArgumentException("Unsupported test attribute value."),
            };
            entries.Add(new KeyValuePair<string, JsonNode?>(key, node));
        }

        return Attributes.From(entries, includeNulls: true);
    }

    [Fact]
    public void ToPlainTextExpandsInlineMathRunsAndCopiesOtherRunsVerbatim()
    {
        var delta = new TextDelta(
            new TextInsert("Before "),
            new TextInsert(
                InlineMathFormat.Placeholder,
                InlineMathFormat.CreateAttributes("x^2")),
            new TextInsert(" and "),
            new TextInsert(
                InlineMathFormat.Placeholder,
                InlineMathFormat.CreateAttributes("\\frac{1}{2}")),
            new TextInsert(" after"));

        var plain = InlineMathFormat.ToPlainText(delta);

        Assert.Equal("Before $x^2$ and $\\frac{1}{2}$ after", plain);
        Assert.Equal("Before \uFFFC and \uFFFC after", delta.PlainText);
        Assert.Equal("Before $x^2$ and $\\frac{1}{2}$ after", InlineMathFormat.ToPlainText(delta.Runs));
        Assert.Equal("\uFFFC", InlineMathFormat.Placeholder);
        Assert.Equal('\uFFFC', InlineMathFormat.PlaceholderChar);
    }

    [Fact]
    public void CreateAttributesStoresLatexUnderInlineMathKeyOnly()
    {
        var attributes = InlineMathFormat.CreateAttributes("e=mc^2");

        Assert.Equal(1, attributes.Count);
        Assert.Equal("e=mc^2", attributes.GetString(InlineKeys.InlineMath));
        Assert.True(InlineMathFormat.TryGetLatex(attributes, out var latex));
        Assert.Equal("e=mc^2", latex);
        Assert.False(InlineMathFormat.TryGetLatex(Attributes.Empty, out var missing));
        Assert.Equal(string.Empty, missing);
    }

    [Fact]
    public void ToPlainTextLeavesNonStringInlineMathAttributeAsRawText()
    {
        var delta = new TextDelta(
            new TextInsert(InlineMathFormat.Placeholder, Attrs((InlineKeys.InlineMath, true))),
            new TextInsert("tail"));

        Assert.Equal("\uFFFCtail", InlineMathFormat.ToPlainText(delta));
    }

    [Fact]
    public void DocumentTextGetBlockTextUsesInlineMathPlainTextProjection()
    {
        var node = new Node(
            BlockTypes.Paragraph,
            delta: new TextDelta(
                new TextInsert("solve "),
                new TextInsert(
                    InlineMathFormat.Placeholder,
                    InlineMathFormat.CreateAttributes("2+2=4"))));

        Assert.Equal("solve $2+2=4$", DocumentText.GetBlockText(node));
        Assert.Equal("solve \uFFFC", node.Delta!.PlainText);
    }
}
