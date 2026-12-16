using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class RichTextContentTests
{
    private static TextDelta Delta(params (string Text, Attributes? Attributes)[] runs)
    {
        var operations = new List<TextOperation>();
        foreach (var (text, attributes) in runs)
        {
            operations.Add(new TextInsert(text, attributes));
        }

        return TextDelta.FromOperations(operations);
    }

    [Fact]
    public void FromDeltaProjectsFlagsStringsAndInlineMath()
    {
        var math = TestHelpers.Attrs(("inline_math", "\\frac{1}{2}"));
        var boldRed = TestHelpers.Attrs(
            (InlineKeys.Bold, true),
            (InlineKeys.FontColor, "#aa0000"));
        var delta = Delta(
            ("plain ", null),
            ("bold", boldRed),
            ("\uFFFC", math));

        var content = RichTextContent.FromDelta(delta);

        Assert.False(content.IsEmpty);
        Assert.Equal("plain bold\uFFFC", content.Text);
        Assert.Equal("plain bold$\\frac{1}{2}$", content.PlainText);
        Assert.Equal(content.Text.Length, content.Length);
        Assert.Equal(3, content.Runs.Count);
        Assert.Equal("plain ", content.Runs[0].Text);
        Assert.False(content.Runs[0].Bold);
        Assert.Equal("bold", content.Runs[1].Text);
        Assert.True(content.Runs[1].Bold);
        Assert.Equal("#aa0000", content.Runs[1].FontColor);
        Assert.Equal("\uFFFC", content.Runs[2].Text);
        Assert.Equal("\\frac{1}{2}", content.Runs[2].InlineMath);
        Assert.Same(math, content.Runs[2].RawAttributes);
    }

    [Fact]
    public void FromDeltaMergesAdjacentRunsWithEqualPresentationAndKeepsFirstRawAttributes()
    {
        var first = TestHelpers.Attrs(
            (InlineKeys.Bold, true),
            ("ext", "first"));
        var second = TestHelpers.Attrs(
            (InlineKeys.Bold, true),
            ("ext", "second"),
            ("unused", true));
        var delta = Delta(
            ("hel", first),
            ("lo", second));

        var content = RichTextContent.FromDelta(delta);

        var run = Assert.Single(content.Runs);
        Assert.Equal("hello", run.Text);
        Assert.True(run.Bold);
        Assert.Same(first, run.RawAttributes);
    }

    [Fact]
    public void FromDeltaDoesNotMergeRunsWithDifferentPresentationValues()
    {
        var baseAttrs = TestHelpers.Attrs((InlineKeys.Bold, true));
        var colored = TestHelpers.Attrs((InlineKeys.Bold, true), (InlineKeys.FontColor, "red"));
        var linked = TestHelpers.Attrs((InlineKeys.Bold, true), (InlineKeys.Href, "https://example.com"));
        var delta = Delta(
            ("a", baseAttrs),
            ("b", colored),
            ("c", linked),
            ("d", null));

        var content = RichTextContent.FromDelta(delta);

        Assert.Equal(4, content.Runs.Count);
        Assert.Equal("abcd", content.Text);
        Assert.Equal("red", content.Runs[1].FontColor);
        Assert.Equal("https://example.com", content.Runs[2].Href);
        Assert.False(content.Runs[3].Bold);
    }

    [Fact]
    public void EmptyDeltaReturnsSharedEmptyContent()
    {
        var content = RichTextContent.FromDelta(TextDelta.Empty);

        Assert.Same(RichTextContent.Empty, content);
        Assert.True(content.IsEmpty);
        Assert.Equal(0, content.Length);
        Assert.Equal(string.Empty, content.Text);
        Assert.Equal(string.Empty, content.PlainText);
        Assert.Empty(content.Runs);
    }

    [Fact]
    public void ConstructorDropsEmptyRunsAndRendersInlineMathAsDollarDelimitedText()
    {
        var content = new RichTextContent(
        [
            new InlineRun(string.Empty),
            new InlineRun("\uFFFC", InlineMath: "e=mc^2"),
            new InlineRun("!"),
        ]);

        Assert.Equal(2, content.Runs.Count);
        Assert.Equal("\uFFFC!", content.Text);
        Assert.Equal("$e=mc^2$!", content.PlainText);
        Assert.Equal(2, content.Length);
    }
}
