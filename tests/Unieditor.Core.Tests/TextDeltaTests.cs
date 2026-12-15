using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class TextDeltaTests
{
    private static Attributes Bold => Attributes.Empty.Set(InlineKeys.Bold, true);

    [Fact]
    public void JsonParseAndSerializePreserveOperationsAndUnknownInlineAttributes()
    {
        const string json = """
            [
              {"insert":"Hello "},
              {"insert":"world","attributes":{"bold":true,"font_color":"#ff0000","custom_unknown":{"nested":[1,2]}}},
              {"retain":3,"attributes":{"italic":true,"bold":null}},
              {"insert":"!","attributes":{"href":"https://example.com"}},
              {"delete":2}
            ]
            """;

        var delta = TextDelta.Parse(json);

        Assert.Equal(5, delta.Operations.Count);

        var plainInsert = Assert.IsType<TextInsert>(delta.Operations[0]);
        Assert.Equal("Hello ", plainInsert.Text);
        Assert.Null(plainInsert.Attributes);

        var styledInsert = Assert.IsType<TextInsert>(delta.Operations[1]);
        Assert.Equal("world", styledInsert.Text);
        Assert.True(styledInsert.Attributes!.GetBool(InlineKeys.Bold));
        Assert.Equal("#ff0000", styledInsert.Attributes.GetString(InlineKeys.FontColor));
        Assert.Equal(2, styledInsert.Attributes.Get("custom_unknown")!["nested"]![1]!.GetValue<int>());

        var retain = Assert.IsType<TextRetain>(delta.Operations[2]);
        Assert.Equal(3, retain.Length);
        Assert.True(retain.Attributes!.GetBool(InlineKeys.Italic));
        Assert.True(retain.Attributes.ContainsKey(InlineKeys.Bold));
        Assert.Null(retain.Attributes.Get(InlineKeys.Bold));

        var linkInsert = Assert.IsType<TextInsert>(delta.Operations[3]);
        Assert.Equal("!", linkInsert.Text);
        Assert.Equal("https://example.com", linkInsert.Attributes!.GetString(InlineKeys.Href));

        var delete = Assert.IsType<TextDelete>(delta.Operations[4]);
        Assert.Equal(2, delete.Length);

        var roundTrip = delta.ToJsonString();
        var reparsed = TextDelta.Parse(roundTrip);
        Assert.Equal(delta, reparsed);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(roundTrip)));
    }

    [Fact]
    public void EmptyFactoryMethodsAndParseTolerateEmptyInput()
    {
        Assert.Equal(TextDelta.Empty, TextDelta.FromJson(null));
        Assert.Equal(TextDelta.Empty, TextDelta.Parse(null));
        Assert.Equal(TextDelta.Empty, TextDelta.Parse(""));
        Assert.Equal(TextDelta.Empty, TextDelta.Parse("[]"));
        Assert.Equal(TextDelta.Empty, TextDelta.FromPlainText(""));
        Assert.True(TextDelta.Empty.IsEmpty);
        Assert.True(TextDelta.Empty.IsInsertOnly);
        Assert.Equal(0, TextDelta.Empty.Length);
        Assert.Equal("", TextDelta.Empty.PlainText);
        Assert.Empty(TextDelta.Empty.Operations);
        Assert.Empty(TextDelta.Empty.Runs);
        Assert.Equal("[]", TextDelta.Empty.ToJsonString());
    }

    [Fact]
    public void NormalizationDropsZeroLengthOpsAndMergesAdjacentEqualOps()
    {
        var boldCopy = Attributes.Empty.Set(InlineKeys.Bold, true);
        var delta = new TextDelta(
            new TextInsert(""),
            new TextInsert("a", Bold),
            new TextInsert("b", boldCopy),
            new TextInsert("c", Attributes.Empty.Set(InlineKeys.Italic, true)),
            new TextRetain(0),
            new TextRetain(2),
            new TextRetain(3),
            new TextDelete(0),
            new TextDelete(1),
            new TextDelete(2));

        Assert.Equal(4, delta.Operations.Count);

        var firstInsert = Assert.IsType<TextInsert>(delta.Operations[0]);
        Assert.Equal("ab", firstInsert.Text);
        Assert.True(firstInsert.Attributes!.GetBool(InlineKeys.Bold));

        var secondInsert = Assert.IsType<TextInsert>(delta.Operations[1]);
        Assert.Equal("c", secondInsert.Text);
        Assert.True(secondInsert.Attributes!.GetBool(InlineKeys.Italic));

        var retain = Assert.IsType<TextRetain>(delta.Operations[2]);
        Assert.Equal(5, retain.Length);

        var delete = Assert.IsType<TextDelete>(delta.Operations[3]);
        Assert.Equal(3, delete.Length);

        var nullAndEmptyAttributes = new TextDelta(
            new TextInsert("x", null),
            new TextInsert("y", Attributes.Empty));
        Assert.Equal("xy", nullAndEmptyAttributes.PlainText);
        Assert.Single(nullAndEmptyAttributes.Operations);

        var normalized = new TextDelta(new TextInsert("a"), new TextInsert("b"));
        Assert.Equal(TextDelta.FromPlainText("ab"), normalized);
        Assert.True(normalized == TextDelta.FromPlainText("ab"));
        Assert.Equal(normalized.GetHashCode(), TextDelta.FromPlainText("ab").GetHashCode());

        var parsed = TextDelta.Parse("""[{"insert":"a"},{"insert":"b"},{"retain":0}]""");
        Assert.Single(parsed.Operations);
        Assert.Equal("ab", parsed.PlainText);
    }

    [Fact]
    public void PlainTextLengthAndRunsExposeInsertedContent()
    {
        var delta = new TextDelta(
            new TextInsert("Hello "),
            new TextInsert("bold", Bold),
            new TextRetain(1, Attributes.Empty.Set(InlineKeys.Italic, true)),
            new TextInsert(" end"),
            new TextDelete(1));

        Assert.Equal("Hello bold end", delta.PlainText);
        Assert.Equal(14, delta.Length);
        Assert.False(delta.IsInsertOnly);

        var runs = delta.Runs;
        Assert.Equal(3, runs.Count);
        Assert.Equal("Hello ", runs[0].Text);
        Assert.True(runs[0].Attributes.IsEmpty);
        Assert.Equal("bold", runs[1].Text);
        Assert.True(runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal(" end", runs[2].Text);
        Assert.True(runs[2].Attributes.IsEmpty);

        var insertOnly = new TextDelta(
            new TextInsert("Hello ", null),
            new TextInsert("bold", Bold),
            new TextInsert(" world", Attributes.Empty));
        var mergedRuns = insertOnly.Runs;
        Assert.Equal(3, mergedRuns.Count);
        Assert.All(mergedRuns, run => Assert.NotNull(run.Attributes));
        Assert.True(mergedRuns[0].Attributes.IsEmpty);
        Assert.True(mergedRuns[2].Attributes.IsEmpty);
    }

    [Fact]
    public void InsertAndDeleteAttributesAreStrippedOfNullsAndCanonicalized()
    {
        var dirty = Attributes.From(
            [
                new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, JsonValue.Create(true)),
                new KeyValuePair<string, JsonNode?>(InlineKeys.Italic, null),
            ],
            includeNulls: true);

        var insert = new TextInsert("x", dirty);
        Assert.NotNull(insert.Attributes);
        Assert.True(insert.Attributes!.GetBool(InlineKeys.Bold));
        Assert.False(insert.Attributes.ContainsKey(InlineKeys.Italic));

        var onlyNull = new TextInsert(
            "y",
            Attributes.From(
                [new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, null)],
                includeNulls: true));
        Assert.Null(onlyNull.Attributes);

        var retainWithNull = new TextRetain(
            2,
            Attributes.From(
                [new KeyValuePair<string, JsonNode?>(InlineKeys.Bold, null)],
                includeNulls: true));
        Assert.NotNull(retainWithNull.Attributes);
        Assert.True(retainWithNull.Attributes!.ContainsKey(InlineKeys.Bold));
        Assert.Null(retainWithNull.Attributes.Get(InlineKeys.Bold));

        Assert.Throws<ArgumentNullException>(() => new TextInsert(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextRetain(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextDelete(-1));
        Assert.Throws<ArgumentNullException>(() => new TextDelta((TextOperation[])null!));
        Assert.Throws<ArgumentException>(() => new TextDelta(new TextOperation[] { null! }));
    }

    [Fact]
    public void InsertWorksAtStartMiddleEndAndBoundaries()
    {
        var baseDelta = TextDelta.FromPlainText("abcdef");

        Assert.Equal("Xabcdef", baseDelta.Insert(0, "X").PlainText);

        var middle = baseDelta.Insert(3, "X", Bold);
        Assert.Equal("abcXdef", middle.PlainText);
        var runs = middle.Runs;
        Assert.Equal(3, runs.Count);
        Assert.Equal("abc", runs[0].Text);
        Assert.True(runs[0].Attributes.IsEmpty);
        Assert.Equal("X", runs[1].Text);
        Assert.True(runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("def", runs[2].Text);

        Assert.Equal("abcdefX", baseDelta.Insert(6, "X").PlainText);
        Assert.Equal("abXcdef", baseDelta.Insert(2, "X").PlainText);
        Assert.Equal(baseDelta, baseDelta.Insert(2, ""));

        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Insert(-1, "x"));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Insert(7, "x"));
        Assert.Throws<ArgumentNullException>(() => baseDelta.Insert(0, null!));
        Assert.Throws<InvalidOperationException>(
            () => new TextDelta(new TextRetain(1), new TextInsert("x")).Insert(0, "y"));
    }

    [Fact]
    public void DeleteWorksAtBoundariesAndPreservesNeighborAttributes()
    {
        var baseDelta = TextDelta.FromPlainText("abcdef");

        Assert.Equal("cdef", baseDelta.Delete(0, 2).PlainText);
        Assert.Equal("abef", baseDelta.Delete(2, 2).PlainText);
        Assert.Equal("abcd", baseDelta.Delete(4, 2).PlainText);
        Assert.Equal(baseDelta, baseDelta.Delete(2, 0));
        Assert.Equal(TextDelta.Empty, baseDelta.Delete(0, 6));

        var rich = new TextDelta(new TextInsert("ab", Bold), new TextInsert("cd"));
        var after = rich.Delete(1, 2);
        Assert.Equal("ad", after.PlainText);
        Assert.True(after.IsInsertOnly);
        var runs = after.Runs;
        Assert.Equal(2, runs.Count);
        Assert.Equal("a", runs[0].Text);
        Assert.True(runs[0].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("d", runs[1].Text);
        Assert.True(runs[1].Attributes.IsEmpty);

        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Delete(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Delete(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Delete(7, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Delete(5, 2));
        Assert.Throws<InvalidOperationException>(
            () => new TextDelta(new TextRetain(1)).Delete(0, 1));
    }

    [Fact]
    public void FormatAppliesAttributesAndNullPatchRemovesThem()
    {
        var baseDelta = new TextDelta(
            new TextInsert("abc", Bold),
            new TextInsert("def"));

        var formatted = baseDelta.Format(
            1,
            3,
            Attributes.Empty.Set(InlineKeys.Italic, true).Set(InlineKeys.Bold, null));
        Assert.Equal("abcdef", formatted.PlainText);
        Assert.True(formatted.IsInsertOnly);

        var runs = formatted.Runs;
        Assert.Equal(3, runs.Count);
        Assert.Equal("a", runs[0].Text);
        Assert.True(runs[0].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("bcd", runs[1].Text);
        Assert.True(runs[1].Attributes.GetBool(InlineKeys.Italic));
        Assert.False(runs[1].Attributes.ContainsKey(InlineKeys.Bold));
        Assert.Equal("ef", runs[2].Text);
        Assert.True(runs[2].Attributes.IsEmpty);

        var unformatted = new TextDelta(new TextInsert("hello", Bold))
            .Format(1, 3, Attributes.Empty.Set(InlineKeys.Bold, null));
        var unformattedRuns = unformatted.Runs;
        Assert.Equal(3, unformattedRuns.Count);
        Assert.Equal("h", unformattedRuns[0].Text);
        Assert.True(unformattedRuns[0].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("ell", unformattedRuns[1].Text);
        Assert.True(unformattedRuns[1].Attributes.IsEmpty);
        Assert.Equal("o", unformattedRuns[2].Text);
        Assert.True(unformattedRuns[2].Attributes.GetBool(InlineKeys.Bold));

        var colored = TextDelta.FromPlainText("hello")
            .Format(2, 3, Attributes.Empty.Set(InlineKeys.FontColor, "red"));
        Assert.Equal("he", colored.Runs[0].Text);
        Assert.Equal("llo", colored.Runs[1].Text);
        Assert.Equal("red", colored.Runs[1].Attributes.GetString(InlineKeys.FontColor));

        Assert.Equal(baseDelta, baseDelta.Format(0, 6, Attributes.Empty));
        Assert.Equal(baseDelta, baseDelta.Format(2, 0, Bold));
        Assert.Equal(baseDelta, baseDelta.Format(6, 0, Bold));

        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Format(-1, 1, Bold));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Format(0, -1, Bold));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Format(7, 0, Bold));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseDelta.Format(4, 3, Bold));
        Assert.Throws<ArgumentNullException>(() => baseDelta.Format(0, 1, null!));
        Assert.Throws<InvalidOperationException>(
            () => new TextDelta(new TextRetain(1)).Format(0, 1, Bold));
    }

    [Fact]
    public void ComposeInsertOnlyBaseWithRetainInsertDeleteYieldsInsertOnlyResult()
    {
        var baseDelta = new TextDelta(
            new TextInsert("Hello "),
            new TextInsert("world", Bold));
        var change = new TextDelta(
            new TextRetain(6),
            new TextDelete(5),
            new TextInsert("there", Attributes.Empty.Set(InlineKeys.Italic, true)),
            new TextInsert("!"));

        var composed = baseDelta.Compose(change);

        Assert.True(composed.IsInsertOnly);
        Assert.Equal("Hello there!", composed.PlainText);
        var runs = composed.Runs;
        Assert.Equal(3, runs.Count);
        Assert.Equal("Hello ", runs[0].Text);
        Assert.True(runs[0].Attributes.IsEmpty);
        Assert.Equal("there", runs[1].Text);
        Assert.True(runs[1].Attributes.GetBool(InlineKeys.Italic));
        Assert.Equal("!", runs[2].Text);
        Assert.True(runs[2].Attributes.IsEmpty);
    }

    [Fact]
    public void ComposeAppliesAndRemovesInlineAttributes()
    {
        var baseDelta = new TextDelta(
            new TextInsert("ab", Attributes.Empty.Set(InlineKeys.Bold, true).Set(InlineKeys.FontColor, "red")),
            new TextInsert("cd", Attributes.Empty.Set(InlineKeys.Italic, true)));
        var change = new TextDelta(
            new TextRetain(1),
            new TextRetain(
                3,
                Attributes.Empty.Set(InlineKeys.Bold, null).Set(InlineKeys.Underline, true)));

        var composed = baseDelta.Compose(change);

        Assert.True(composed.IsInsertOnly);
        Assert.Equal("abcd", composed.PlainText);
        var runs = composed.Runs;
        Assert.Equal(3, runs.Count);

        Assert.Equal("a", runs[0].Text);
        Assert.True(runs[0].Attributes.GetBool(InlineKeys.Bold));
        Assert.Equal("red", runs[0].Attributes.GetString(InlineKeys.FontColor));

        Assert.Equal("b", runs[1].Text);
        Assert.False(runs[1].Attributes.ContainsKey(InlineKeys.Bold));
        Assert.Equal("red", runs[1].Attributes.GetString(InlineKeys.FontColor));
        Assert.True(runs[1].Attributes.GetBool(InlineKeys.Underline));

        Assert.Equal("cd", runs[2].Text);
        Assert.True(runs[2].Attributes.GetBool(InlineKeys.Italic));
        Assert.True(runs[2].Attributes.GetBool(InlineKeys.Underline));
        Assert.All(runs, run => Assert.True(run.Attributes.WithoutNulls().Equals(run.Attributes)));
    }

    [Fact]
    public void ComposeMergesRetainAttributePatches()
    {
        var first = new TextDelta(
            new TextRetain(5, Attributes.Empty.Set(InlineKeys.Bold, true)));
        var second = new TextDelta(
            new TextRetain(
                5,
                Attributes.Empty.Set(InlineKeys.Bold, null).Set(InlineKeys.Italic, true)));

        var composed = first.Compose(second);

        Assert.False(composed.IsInsertOnly);
        var retain = Assert.IsType<TextRetain>(Assert.Single(composed.Operations));
        Assert.Equal(5, retain.Length);
        Assert.True(retain.Attributes!.ContainsKey(InlineKeys.Bold));
        Assert.Null(retain.Attributes.Get(InlineKeys.Bold));
        Assert.True(retain.Attributes.GetBool(InlineKeys.Italic));
    }

    [Fact]
    public void ComposeHandlesInsertsDeletesAndIdentities()
    {
        var baseDelta = TextDelta.FromPlainText("abcdef");

        var replaced = baseDelta.Compose(
            new TextDelta(new TextRetain(2), new TextDelete(2), new TextInsert("XY")));
        Assert.True(replaced.IsInsertOnly);
        Assert.Equal("abXYef", replaced.PlainText);

        var prefixed = baseDelta.Compose(new TextDelta(new TextInsert("X")));
        Assert.Equal("Xabcdef", prefixed.PlainText);

        var noAttributeChange = TextDelta.FromPlainText("abc").Compose(
            new TextDelta(new TextRetain(3, Attributes.Empty.Set(InlineKeys.Bold, null))));
        Assert.True(noAttributeChange.IsInsertOnly);
        Assert.Equal(TextDelta.FromPlainText("abc"), noAttributeChange);

        Assert.Same(baseDelta, baseDelta.Compose(TextDelta.Empty));
        Assert.Same(baseDelta, TextDelta.Empty.Compose(baseDelta));
        Assert.Throws<ArgumentNullException>(() => baseDelta.Compose(null!));
    }

    [Fact]
    public void InvertUndoesRetainDeleteAndInsertChanges()
    {
        var baseDelta = new TextDelta(
            new TextInsert("Hello "),
            new TextInsert("bold", Bold),
            new TextInsert(" world"));
        var change = new TextDelta(
            new TextRetain(6),
            new TextRetain(4, Attributes.Empty.Set(InlineKeys.Italic, true).Set(InlineKeys.Bold, null)),
            new TextRetain(2, Attributes.Empty.Set(InlineKeys.FontColor, "red")),
            new TextDelete(4),
            new TextInsert("!", Attributes.Empty.Set(InlineKeys.FontColor, "blue")));

        var result = baseDelta.Compose(change);
        Assert.Equal("Hello bold w!", result.PlainText);

        var inverse = change.Invert(baseDelta);
        var restored = result.Compose(inverse);

        Assert.True(restored.IsInsertOnly);
        Assert.Equal(baseDelta.PlainText, restored.PlainText);
        Assert.Equal(baseDelta, restored);
    }

    [Fact]
    public void InvertRestoresOriginalAttributesThatWereChanged()
    {
        var baseDelta = new TextDelta(
            new TextInsert("ab", Bold),
            new TextInsert("cd"));
        var change = new TextDelta(
            new TextRetain(4, Attributes.Empty.Set(InlineKeys.Bold, null).Set(InlineKeys.Italic, true)));

        var result = baseDelta.Compose(change);
        Assert.False(result.Runs[0].Attributes.GetBool(InlineKeys.Bold));
        Assert.True(result.Runs[0].Attributes.GetBool(InlineKeys.Italic));

        var restored = result.Compose(change.Invert(baseDelta));

        Assert.Equal(baseDelta, restored);
    }

    [Fact]
    public void InvertReinsertsDeletedRunsWithTheirAttributes()
    {
        var baseDelta = new TextDelta(new TextInsert("ab", Bold), new TextInsert("cd"));
        var change = new TextDelta(new TextDelete(3));

        var inverse = change.Invert(baseDelta);

        Assert.Equal(
            new TextDelta(new TextInsert("ab", Bold), new TextInsert("c")),
            inverse);
    }

    [Fact]
    public void InvertOfInsertBecomesDeleteAndValidatesArguments()
    {
        var baseDelta = TextDelta.FromPlainText("abc");
        var change = TextDelta.FromPlainText("XY");

        var result = baseDelta.Compose(change);
        Assert.Equal("XYabc", result.PlainText);

        var inverse = change.Invert(baseDelta);
        Assert.Equal(new TextDelta(new TextDelete(2)), inverse);
        Assert.Equal(baseDelta, result.Compose(inverse));

        Assert.Throws<ArgumentNullException>(() => change.Invert(null!));
        Assert.Throws<ArgumentException>(
            () => change.Invert(new TextDelta(new TextRetain(1))));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new TextDelta(new TextRetain(5)).Invert(TextDelta.FromPlainText("ab")));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new TextDelta(new TextDelete(3)).Invert(TextDelta.FromPlainText("ab")));
    }

    [Fact]
    public void SliceExtractsRangesAndValidatesBounds()
    {
        var delta = new TextDelta(
            new TextInsert("Hello "),
            new TextInsert("world", Bold));

        Assert.Equal(TextDelta.FromPlainText("Hello"), delta.Slice(0, 5));
        Assert.Equal(
            new TextDelta(new TextInsert("lo "), new TextInsert("wo", Bold)),
            delta.Slice(3, 5));
        Assert.Equal(new TextDelta(new TextInsert("world", Bold)), delta.Slice(6, 5));
        Assert.Equal(TextDelta.Empty, delta.Slice(5, 0));
        Assert.Equal(TextDelta.Empty, delta.Slice(delta.Length, 0));
        Assert.Equal(delta, delta.Slice(0, delta.Length));

        Assert.Throws<ArgumentOutOfRangeException>(() => delta.Slice(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => delta.Slice(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => delta.Slice(delta.Length + 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => delta.Slice(delta.Length, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => delta.Slice(0, delta.Length + 1));

        var change = new TextDelta(
            new TextRetain(2),
            new TextInsert("AB"),
            new TextDelete(3),
            new TextInsert("C"));
        Assert.Equal(new TextDelta(new TextRetain(2)), change.Slice(0, 2));
        Assert.Equal(
            new TextDelta(new TextInsert("AB"), new TextDelete(3), new TextInsert("C")),
            change.Slice(2, 3));
        Assert.Equal(new TextDelta(new TextInsert("B")), change.Slice(3, 1));
    }

    [Fact]
    public void JsonParserRejectsMalformedOperations()
    {
        Assert.Throws<FormatException>(() => TextDelta.FromJson(JsonNode.Parse("{}")));
        Assert.Throws<FormatException>(() => TextDelta.Parse("{bad"));
        Assert.Throws<FormatException>(() => TextDelta.Parse("""[{"insert":123}]"""));
        Assert.Throws<FormatException>(() => TextDelta.Parse("""[{"insert":{"object":"value"}}]"""));
        Assert.Throws<FormatException>(() => TextDelta.Parse("""[{"retain":-1}]"""));
        Assert.Throws<FormatException>(() => TextDelta.Parse("""[{"retain":"3"}]"""));
        Assert.Throws<FormatException>(() => TextDelta.Parse("""[{"delete":1.5}]"""));
        Assert.Throws<FormatException>(() => TextDelta.Parse("""[{"unknown":1}]"""));
        Assert.Throws<FormatException>(() => TextDelta.Parse("""[{"insert":"a","delete":1}]"""));
        Assert.Throws<FormatException>(() => TextDelta.Parse("""[42]"""));
        Assert.Throws<FormatException>(
            () => TextDelta.Parse("""[{"insert":"a","attributes":[1]}]"""));
        Assert.Throws<FormatException>(
            () => TextDelta.Parse("""[{"delete":1,"attributes":{"bold":true}}]"""));

        var tolerant = TextDelta.Parse(
            """[{"retain":1,"attributes":{"bold":"custom","unknown_key":{"nested":true}},"extra":true}]""");
        var retain = Assert.IsType<TextRetain>(Assert.Single(tolerant.Operations));
        Assert.Equal("custom", retain.Attributes!.GetString(InlineKeys.Bold));
        Assert.True(retain.Attributes.Get("unknown_key")!["nested"]!.GetValue<bool>());
    }
}
