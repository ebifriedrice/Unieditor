using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class TextBoundaryTests
{
    [Fact]
    public void EmptyTextReturnsZeroForAllHelpers()
    {
        Assert.Equal(0, TextBoundary.PreviousGrapheme("", 0));
        Assert.Equal(0, TextBoundary.NextGrapheme("", 0));
        Assert.Equal((0, 0), TextBoundary.WordAt("", 0));
        Assert.Equal(0, TextBoundary.PreviousWordStart("", 0));
        Assert.Equal(0, TextBoundary.NextWordStart("", 0));
        Assert.Equal(0, TextBoundary.NextWordEnd("", 0));
        Assert.Equal(0, TextBoundary.LineStart("", 0));
        Assert.Equal(0, TextBoundary.LineEnd("", 0));
    }

    [Fact]
    public void GraphemeMovementStepsOverAsciiCharacters()
    {
        const string text = "abc";

        Assert.Equal(0, TextBoundary.PreviousGrapheme(text, 0));
        Assert.Equal(0, TextBoundary.PreviousGrapheme(text, 1));
        Assert.Equal(1, TextBoundary.PreviousGrapheme(text, 2));
        Assert.Equal(2, TextBoundary.PreviousGrapheme(text, 3));

        Assert.Equal(1, TextBoundary.NextGrapheme(text, 0));
        Assert.Equal(2, TextBoundary.NextGrapheme(text, 1));
        Assert.Equal(3, TextBoundary.NextGrapheme(text, 2));
        Assert.Equal(3, TextBoundary.NextGrapheme(text, 3));
    }

    [Fact]
    public void GraphemeMovementTreatsCombiningMarksAsOneCluster()
    {
        const string text = "ae\u0301b";

        Assert.Equal(4, text.Length);
        Assert.Equal(0, TextBoundary.PreviousGrapheme(text, 0));
        Assert.Equal(0, TextBoundary.PreviousGrapheme(text, 1));
        Assert.Equal(1, TextBoundary.PreviousGrapheme(text, 2));
        Assert.Equal(1, TextBoundary.PreviousGrapheme(text, 3));
        Assert.Equal(3, TextBoundary.PreviousGrapheme(text, 4));

        Assert.Equal(1, TextBoundary.NextGrapheme(text, 0));
        Assert.Equal(3, TextBoundary.NextGrapheme(text, 1));
        Assert.Equal(3, TextBoundary.NextGrapheme(text, 2));
        Assert.Equal(4, TextBoundary.NextGrapheme(text, 3));
        Assert.Equal(4, TextBoundary.NextGrapheme(text, 4));
    }

    [Fact]
    public void GraphemeMovementTreatsSurrogatePairsAsOneCluster()
    {
        const string text = "a😀b";

        Assert.Equal(4, text.Length);
        Assert.Equal(1, TextBoundary.NextGrapheme(text, 0));
        Assert.Equal(3, TextBoundary.NextGrapheme(text, 1));
        Assert.Equal(3, TextBoundary.NextGrapheme(text, 2));
        Assert.Equal(4, TextBoundary.NextGrapheme(text, 3));

        Assert.Equal(3, TextBoundary.PreviousGrapheme(text, 4));
        Assert.Equal(1, TextBoundary.PreviousGrapheme(text, 3));
        Assert.Equal(1, TextBoundary.PreviousGrapheme(text, 2));
        Assert.Equal(0, TextBoundary.PreviousGrapheme(text, 1));
    }

    [Fact]
    public void GraphemeMovementTreatsZwjEmojiSequenceAsOneCluster()
    {
        const string emoji = "👨‍👩‍👧‍👦";
        var text = "x" + emoji + "y";

        Assert.True(emoji.Length > 2);
        Assert.Equal(0, TextBoundary.PreviousGrapheme(text, 0));
        Assert.Equal(1, TextBoundary.NextGrapheme(text, 0));
        Assert.Equal(1 + emoji.Length, TextBoundary.NextGrapheme(text, 1));
        Assert.Equal(1 + emoji.Length, TextBoundary.NextGrapheme(text, 1 + emoji.Length - 1));
        Assert.Equal(text.Length, TextBoundary.NextGrapheme(text, 1 + emoji.Length));

        Assert.Equal(1 + emoji.Length, TextBoundary.PreviousGrapheme(text, text.Length));
        Assert.Equal(1, TextBoundary.PreviousGrapheme(text, 1 + emoji.Length));
        Assert.Equal(0, TextBoundary.PreviousGrapheme(text, 1));

        Assert.Equal((1, emoji.Length), TextBoundary.WordAt(text, 1));
    }

    [Fact]
    public void WordAtSelectsWordsWithLettersDigitsAndUnderscore()
    {
        const string text = "foo_bar123 baz";

        Assert.Equal((0, 10), TextBoundary.WordAt(text, 0));
        Assert.Equal((0, 10), TextBoundary.WordAt(text, 9));
        Assert.Equal((10, 1), TextBoundary.WordAt(text, 10));
        Assert.Equal((11, 3), TextBoundary.WordAt(text, 11));
        Assert.Equal((11, 3), TextBoundary.WordAt(text, 13));
        Assert.Equal((11, 3), TextBoundary.WordAt(text, text.Length));
    }

    [Fact]
    public void WordAtHandlesCjkRunsAndCombiningMarks()
    {
        const string cjk = "你好，世界";
        Assert.Equal((0, 2), TextBoundary.WordAt(cjk, 0));
        Assert.Equal((0, 2), TextBoundary.WordAt(cjk, 1));
        Assert.Equal((2, 1), TextBoundary.WordAt(cjk, 2));
        Assert.Equal((3, 2), TextBoundary.WordAt(cjk, 3));
        Assert.Equal((3, 2), TextBoundary.WordAt(cjk, 4));

        const string combining = "cafe\u0301 au lait";
        Assert.Equal((0, 5), TextBoundary.WordAt(combining, 3));
        Assert.Equal((9, 4), TextBoundary.WordAt(combining, 10));
    }

    [Fact]
    public void PreviousAndNextWordStartSkipWhitespaceAndPunctuation()
    {
        const string text = "hello world";

        Assert.Equal(0, TextBoundary.PreviousWordStart(text, 0));
        Assert.Equal(0, TextBoundary.PreviousWordStart(text, 3));
        Assert.Equal(0, TextBoundary.PreviousWordStart(text, 5));
        Assert.Equal(0, TextBoundary.PreviousWordStart(text, 6));
        Assert.Equal(6, TextBoundary.PreviousWordStart(text, 7));
        Assert.Equal(6, TextBoundary.PreviousWordStart(text, text.Length));

        Assert.Equal(6, TextBoundary.NextWordStart(text, 0));
        Assert.Equal(6, TextBoundary.NextWordStart(text, 3));
        Assert.Equal(6, TextBoundary.NextWordStart(text, 5));
        Assert.Equal(text.Length, TextBoundary.NextWordStart(text, 6));
        Assert.Equal(text.Length, TextBoundary.NextWordStart(text, text.Length));

        const string punctuated = "foo, bar";
        Assert.Equal(5, TextBoundary.NextWordStart(punctuated, 0));
        Assert.Equal(5, TextBoundary.NextWordStart(punctuated, 3));
        Assert.Equal(5, TextBoundary.NextWordStart(punctuated, 4));
        Assert.Equal(punctuated.Length, TextBoundary.NextWordStart(punctuated, 5));
        Assert.Equal(0, TextBoundary.PreviousWordStart(punctuated, 4));
        Assert.Equal(0, TextBoundary.PreviousWordStart(punctuated, 5));
        Assert.Equal(5, TextBoundary.PreviousWordStart(punctuated, punctuated.Length));

        const string spaced = "  hello  ";
        Assert.Equal(2, TextBoundary.NextWordStart(spaced, 0));
        Assert.Equal(spaced.Length, TextBoundary.NextWordStart(spaced, 2));
        Assert.Equal(2, TextBoundary.PreviousWordStart(spaced, spaced.Length));
        Assert.Equal(0, TextBoundary.PreviousWordStart(spaced, 2));
    }

    [Fact]
    public void NextWordEndReturnsEndOfNextWordSkippingLeadingNonWordClusters()
    {
        const string text = "hello world";

        Assert.Equal(5, TextBoundary.NextWordEnd(text, 0));
        Assert.Equal(5, TextBoundary.NextWordEnd(text, 3));
        Assert.Equal(5, TextBoundary.NextWordEnd(text, 4));
        Assert.Equal(text.Length, TextBoundary.NextWordEnd(text, 5));
        Assert.Equal(text.Length, TextBoundary.NextWordEnd(text, 6));
        Assert.Equal(text.Length, TextBoundary.NextWordEnd(text, 10));
        Assert.Equal(text.Length, TextBoundary.NextWordEnd(text, text.Length));

        const string punctuated = "foo, bar!";
        Assert.Equal(3, TextBoundary.NextWordEnd(punctuated, 0));
        Assert.Equal(3, TextBoundary.NextWordEnd(punctuated, 2));
        Assert.Equal(8, TextBoundary.NextWordEnd(punctuated, 3));
        Assert.Equal(8, TextBoundary.NextWordEnd(punctuated, 4));
        Assert.Equal(8, TextBoundary.NextWordEnd(punctuated, 5));
        Assert.Equal(punctuated.Length, TextBoundary.NextWordEnd(punctuated, 8));
        Assert.Equal(punctuated.Length, TextBoundary.NextWordEnd(punctuated, 9));

        const string spaced = "  hello  ";
        Assert.Equal(7, TextBoundary.NextWordEnd(spaced, 0));
        Assert.Equal(7, TextBoundary.NextWordEnd(spaced, 2));
        Assert.Equal(spaced.Length, TextBoundary.NextWordEnd(spaced, 7));

        const string combining = "cafe\u0301 au lait";
        Assert.Equal(5, TextBoundary.NextWordEnd(combining, 0));
        Assert.Equal(8, TextBoundary.NextWordEnd(combining, 5));

        const string cjk = "你好，世界";
        Assert.Equal(2, TextBoundary.NextWordEnd(cjk, 0));
        Assert.Equal(5, TextBoundary.NextWordEnd(cjk, 2));
    }

    [Fact]
    public void LineHelpersUseSoftNewlines()
    {
        const string text = "first line\nsecond line\n\nfourth";

        Assert.Equal(0, TextBoundary.LineStart(text, 0));
        Assert.Equal(0, TextBoundary.LineStart(text, 5));
        Assert.Equal(0, TextBoundary.LineStart(text, 10));
        Assert.Equal(11, TextBoundary.LineStart(text, 11));
        Assert.Equal(11, TextBoundary.LineStart(text, 15));
        Assert.Equal(11, TextBoundary.LineStart(text, 22));
        Assert.Equal(23, TextBoundary.LineStart(text, 23));
        Assert.Equal(24, TextBoundary.LineStart(text, 24));
        Assert.Equal(24, TextBoundary.LineStart(text, text.Length));

        Assert.Equal(10, TextBoundary.LineEnd(text, 0));
        Assert.Equal(10, TextBoundary.LineEnd(text, 5));
        Assert.Equal(10, TextBoundary.LineEnd(text, 10));
        Assert.Equal(22, TextBoundary.LineEnd(text, 11));
        Assert.Equal(22, TextBoundary.LineEnd(text, 22));
        Assert.Equal(23, TextBoundary.LineEnd(text, 23));
        Assert.Equal(text.Length, TextBoundary.LineEnd(text, 24));
        Assert.Equal(text.Length, TextBoundary.LineEnd(text, text.Length));

        Assert.Equal(0, TextBoundary.LineStart("hello", 3));
        Assert.Equal(5, TextBoundary.LineEnd("hello", 3));
        Assert.Equal(0, TextBoundary.LineStart("hello", 5));
        Assert.Equal(5, TextBoundary.LineEnd("hello", 5));

        Assert.Equal(0, TextBoundary.LineStart("\n", 0));
        Assert.Equal(0, TextBoundary.LineEnd("\n", 0));
        Assert.Equal(1, TextBoundary.LineStart("\n", 1));
        Assert.Equal(1, TextBoundary.LineEnd("\n", 1));
    }

    [Fact]
    public void AllHelpersValidateTextAndIndex()
    {
        Assert.Throws<ArgumentNullException>(() => TextBoundary.PreviousGrapheme(null!, 0));
        Assert.Throws<ArgumentNullException>(() => TextBoundary.NextGrapheme(null!, 0));
        Assert.Throws<ArgumentNullException>(() => TextBoundary.WordAt(null!, 0));
        Assert.Throws<ArgumentNullException>(() => TextBoundary.PreviousWordStart(null!, 0));
        Assert.Throws<ArgumentNullException>(() => TextBoundary.NextWordStart(null!, 0));
        Assert.Throws<ArgumentNullException>(() => TextBoundary.NextWordEnd(null!, 0));
        Assert.Throws<ArgumentNullException>(() => TextBoundary.LineStart(null!, 0));
        Assert.Throws<ArgumentNullException>(() => TextBoundary.LineEnd(null!, 0));

        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.PreviousGrapheme("ab", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.NextGrapheme("ab", 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.WordAt("ab", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.WordAt("ab", 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.PreviousWordStart("ab", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.NextWordStart("ab", 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.NextWordEnd("ab", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.NextWordEnd("ab", 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.LineStart("ab", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextBoundary.LineEnd("ab", 3));
    }
}
