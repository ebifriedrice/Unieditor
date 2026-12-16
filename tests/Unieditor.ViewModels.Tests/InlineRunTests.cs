using Unieditor.Core.Documents;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class InlineRunTests
{
    [Fact]
    public void FromAttributesProjectsMarksLinkColorsInlineMathAndRawAttributes()
    {
        var attributes = TestHelpers.Attrs(
            (InlineKeys.Bold, true),
            (InlineKeys.Italic, true),
            (InlineKeys.Underline, true),
            (InlineKeys.Strikethrough, true),
            (InlineKeys.Code, true),
            (InlineKeys.Href, "https://example.com"),
            (InlineKeys.FontColor, "#112233"),
            (InlineKeys.BgColor, "#ddeeff"),
            ("inline_math", "x^2"),
            ("custom_ext", "kept"));

        var run = InlineRun.FromAttributes("\uFFFC", attributes);

        Assert.Equal("\uFFFC", run.Text);
        Assert.True(run.Bold);
        Assert.True(run.Italic);
        Assert.True(run.Underline);
        Assert.True(run.Strikethrough);
        Assert.True(run.Code);
        Assert.Equal("https://example.com", run.Href);
        Assert.Equal("#112233", run.FontColor);
        Assert.Equal("#ddeeff", run.BackgroundColor);
        Assert.Equal("x^2", run.InlineMath);
        Assert.Same(attributes, run.RawAttributes);
        Assert.Equal("kept", run.RawAttributes!.GetString("custom_ext"));
    }

    [Fact]
    public void InlineMathKeyMatchesCoreConstant()
    {
        Assert.Equal(InlineKeys.InlineMath, InlineRun.InlineMathKey);
    }

    [Fact]
    public void FromAttributesDefaultsMissingValues()
    {
        var run = InlineRun.FromAttributes("plain", Attributes.Empty);

        Assert.False(run.Bold);
        Assert.False(run.Italic);
        Assert.False(run.Underline);
        Assert.False(run.Strikethrough);
        Assert.False(run.Code);
        Assert.Null(run.Href);
        Assert.Null(run.FontColor);
        Assert.Null(run.BackgroundColor);
        Assert.Null(run.InlineMath);
        Assert.Equal(Attributes.Empty, run.RawAttributes);
    }

    [Fact]
    public void FromAttributesUsesCoreTruthinessForBooleanMarks()
    {
        var attributes = TestHelpers.Attrs(
            (InlineKeys.Bold, false),
            (InlineKeys.Italic, "stored-as-string"),
            (InlineKeys.Underline, 1),
            (InlineKeys.Code, null));

        var run = InlineRun.FromAttributes("text", attributes);

        Assert.False(run.Bold);
        Assert.True(run.Italic);
        Assert.True(run.Underline);
        Assert.False(run.Code);
    }

    [Fact]
    public void FromAttributesReadsStringValuesOnly()
    {
        var attributes = TestHelpers.Attrs(
            (InlineKeys.Href, 42),
            (InlineKeys.FontColor, "red"),
            (InlineKeys.BgColor, true));

        var run = InlineRun.FromAttributes("text", attributes);

        Assert.Null(run.Href);
        Assert.Equal("red", run.FontColor);
        Assert.Null(run.BackgroundColor);
    }
}
