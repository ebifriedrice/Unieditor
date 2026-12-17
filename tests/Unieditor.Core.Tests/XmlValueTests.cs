using Unieditor.Core.Documents;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class XmlValueTests
{
    [Fact]
    public void ParseAndFormatRoundTripEveryKind()
    {
        XmlValue[] values =
        [
            XmlValue.Text("hello"),
            XmlValue.Text(""),
            XmlValue.Text("14"),
            XmlValue.Text("true"),
            XmlValue.Text("null"),
            XmlValue.Text("[not a list]"),
            XmlValue.Text("{not an object}"),
            XmlValue.Text("\"quoted\""),
            XmlValue.Text("spaces at both ends "),
            XmlValue.Text("a,b[0]{x}:y\\z"),
            XmlValue.Text("line1\nline2\ttab"),
            XmlValue.Text("emoji 😀 你好 \U0001F680"),
            XmlValue.Text("ctrl\u0001nul\u0000lone\uD800end"),
            XmlValue.Boolean(true),
            XmlValue.Boolean(false),
            XmlValue.Integer(0),
            XmlValue.Integer(42),
            XmlValue.Integer(-42),
            XmlValue.Integer(long.MinValue),
            XmlValue.Integer(long.MaxValue),
            XmlValue.Number(0.25d),
            XmlValue.Number(1d),
            XmlValue.Number(-3.5d),
            XmlValue.Number(double.NaN),
            XmlValue.Number(double.PositiveInfinity),
            XmlValue.Number(double.NegativeInfinity),
            XmlValue.List(),
            XmlValue.List(
                null,
                XmlValue.Text("a,b"),
                XmlValue.Text(""),
                XmlValue.Integer(1),
                XmlValue.Number(2.5d),
                XmlValue.Boolean(false),
                XmlValue.List(XmlValue.Text("nested"), null)),
            XmlValue.Object(),
            XmlValue.Object(
                ("z", XmlValue.Integer(1)),
                ("a key", XmlValue.Text("value, with: delimiters")),
                ("empty", XmlValue.Text("")),
                ("nullable", null),
                ("nested", XmlValue.Object(("flag", true)))),
        ];

        foreach (var value in values)
        {
            var formatted = value.ToXmlString();
            var parsed = XmlValue.Parse(formatted);
            Assert.NotNull(parsed);
            Assert.Equal(value.Kind, parsed!.Kind);
            Assert.Equal(value, parsed);
            Assert.Equal(formatted, parsed.ToXmlString());
        }
    }

    [Fact]
    public void BareLexicalFormsInferTheirKinds()
    {
        Assert.Null(XmlValue.Parse("null"));
        Assert.Equal(XmlValue.Text(""), XmlValue.Parse(""));
        Assert.Equal(XmlValue.Boolean(true), XmlValue.Parse("true"));
        Assert.Equal(XmlValue.Boolean(false), XmlValue.Parse("false"));
        Assert.Equal(XmlValue.Integer(1), XmlValue.Parse("1"));
        Assert.Equal(XmlValue.Integer(-42), XmlValue.Parse("-42"));
        Assert.Equal(XmlValue.Number(1d), XmlValue.Parse("1.0"));
        Assert.Equal(XmlValue.Number(1000d), XmlValue.Parse("1e3"));
        Assert.Equal(XmlValue.Number(double.PositiveInfinity), XmlValue.Parse("+Infinity"));
        Assert.Equal(XmlValue.Number(double.NaN), XmlValue.Parse("NaN"));
        Assert.Equal(XmlValue.Text("plain text"), XmlValue.Parse("plain text"));
        Assert.Equal(XmlValue.Text("true "), XmlValue.Parse("true "));
        Assert.Equal(XmlValue.Text(" leading"), XmlValue.Parse(" leading"));
        Assert.Equal(
            XmlValue.List(XmlValue.Text("a"), XmlValue.Integer(2), null),
            XmlValue.Parse("[a, 2, null]"));
        Assert.Equal(
            XmlValue.Object(("key", XmlValue.Integer(1)), ("quoted key", XmlValue.Text("v"))),
            XmlValue.Parse("""{key: 1, "quoted key": v}"""));
        Assert.Equal(
            XmlValue.Object(("nested", XmlValue.List(1, 2))),
            XmlValue.Parse("""{"nested": [1, 2]}"""));
        Assert.Equal(XmlValue.Text("x"), XmlValue.Parse("\"x\""));
        Assert.Equal(XmlValue.Text("a\nb"), XmlValue.Parse("\"a\\nb\""));
        Assert.Equal(XmlValue.Text("😀"), XmlValue.Parse("\"\\uD83D\\uDE00\""));
    }

    [Fact]
    public void TextQuotingEscapesAmbiguousAndInvalidCharacters()
    {
        var numericText = XmlValue.Text("14");
        Assert.Equal("\"14\"", numericText.ToXmlString());
        Assert.Equal(XmlValue.Text("\"quoted\""), XmlValue.Parse("\"\\\"quoted\\\"\""));

        var controls = XmlValue.Text("a\u0001b\u0000\uD800c\n\t\r\\\"");
        var formatted = controls.ToXmlString();
        Assert.StartsWith("\"", formatted);
        Assert.Contains("\\u0001", formatted);
        Assert.Contains("\\u0000", formatted);
        Assert.Contains("\\uD800", formatted);
        Assert.Contains("\\n\\t\\r", formatted);
        Assert.Equal(controls, XmlValue.Parse(formatted));

        Assert.Equal("\"null\"", XmlValue.Text("null").ToXmlString());
        Assert.Equal("\"NaN\"", XmlValue.Text("NaN").ToXmlString());
        Assert.Equal("\"[1]\"", XmlValue.Text("[1]").ToXmlString());
        Assert.Equal("\"{a: 1}\"", XmlValue.Text("{a: 1}").ToXmlString());
        Assert.Equal("[\"a,b\"]", XmlValue.List(XmlValue.Text("a,b")).ToXmlString());
    }

    [Fact]
    public void InvalidLiteralsThrowFormatException()
    {
        string[] invalid =
        [
            "[1,]",
            "[1 2, 3]",
            "{a: 1,}",
            "{a 1}",
            "{a: }",
            "{a: 1, a: 2}",
            "\"unterminated",
            "\"\\q\"",
            "\"\\u12\"",
            "999999999999999999999999999999",
            "1.2.3",
            "[1",
            "{a: 1",
        ];

        foreach (var literal in invalid)
        {
            var exception = Assert.Throws<FormatException>(() => XmlValue.Parse(literal));
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
        }

        Assert.Throws<ArgumentNullException>(() => XmlValue.Parse(null!));
    }

    [Fact]
    public void TypedAccessorsCoerceOnlyCompatibleValues()
    {
        Assert.True(XmlValue.Integer(5_000_000_000L).TryGetLong(out var longValue));
        Assert.Equal(5_000_000_000L, longValue);
        Assert.False(XmlValue.Integer(5_000_000_000L).TryGetInt(out _));
        Assert.True(XmlValue.Integer(5_000_000_000L).TryGetDouble(out var doubleValue));
        Assert.Equal(5_000_000_000d, doubleValue);
        Assert.Equal(5_000_000_000L, XmlValue.Integer(5_000_000_000L).GetValue<long>());

        Assert.True(XmlValue.Number(12.0).TryGetLong(out var integral));
        Assert.Equal(12L, integral);
        Assert.True(XmlValue.Number(12.0).TryGetInt(out var intValue));
        Assert.Equal(12, intValue);
        Assert.False(XmlValue.Number(1.5).TryGetLong(out _));
        Assert.True(XmlValue.Number(1.5).TryGetDouble(out var fraction));
        Assert.Equal(1.5d, fraction);
        Assert.True(XmlValue.Text("42").TryGetValue<string>(out var text));
        Assert.Equal("42", text);
        Assert.False(XmlValue.Text("42").TryGetInt(out _));
        Assert.False(XmlValue.Text("true").TryGetBool(out _));
        Assert.Throws<InvalidOperationException>(() => XmlValue.Text("42").GetValue<int>());

        var list = XmlValue.List(XmlValue.Text("a"), null, XmlValue.Integer(3));
        Assert.True(list.IsList);
        Assert.Equal(3, list.Count);
        Assert.Equal("a", list[0]!.GetValue<string>());
        Assert.Null(list[1]);
        Assert.Null(list[-1]);
        Assert.Null(list[3]);
        Assert.Null(list["key"]);
        Assert.Equal("v", list[99] ?? "v");
        Assert.Empty(list.Members);

        var obj = XmlValue.Object(("a", 1), ("b", null));
        Assert.True(obj.IsObject);
        Assert.Equal(2, obj.Count);
        Assert.Equal(1, obj["a"]!.GetValue<int>());
        Assert.Null(obj["b"]);
        Assert.Null(obj["missing"]);
        Assert.Null(obj[0]);
        Assert.Empty(obj.Items);
        Assert.True(obj.Members.ContainsKey("b"));
    }

    [Fact]
    public void ImplicitConversionsAndFromFactoryBuildTypedValues()
    {
        Attributes attributes = Attributes.Empty
            .Set("string", "text")
            .Set("bool", true)
            .Set("int", 42)
            .Set("long", 5_000_000_000L)
            .Set("float", 0.5f)
            .Set("double", 0.25d);

        Assert.Equal("text", attributes.GetString("string"));
        Assert.True(attributes.GetBool("bool"));
        Assert.Equal(42, attributes.GetInt("int"));
        Assert.Equal(5_000_000_000L, attributes.GetLong("long"));
        Assert.Equal(0.5d, attributes.GetDouble("float"), 6);
        Assert.Equal(0.25d, attributes.GetDouble("double"), 6);
        Assert.Null(XmlValue.From(null));
        Assert.Equal(XmlValue.Text("x"), XmlValue.From("x"));
        Assert.Equal(XmlValue.Integer(7), XmlValue.From((byte)7));
        Assert.Equal(XmlValue.List(1, 2), XmlValue.From(new XmlValue?[] { 1, 2 }));
        Assert.Equal(
            XmlValue.Object(("a", 1)),
            XmlValue.From(new Dictionary<string, XmlValue?> { ["a"] = XmlValue.Integer(1) }));
        Assert.Equal(XmlValue.Text("x"), XmlValue.From(XmlValue.Text("x")));
        Assert.Throws<ArgumentException>(() => XmlValue.From(new object()));
        Assert.Throws<ArgumentException>(() => XmlValue.Object(("a", 1), ("a", 2)));
    }

    [Fact]
    public void EqualityAndHashingRespectKindsAndObjectOrder()
    {
        var left = XmlValue.Object(("a", XmlValue.List(1, 2)), ("b", XmlValue.Object(("x", true))));
        var right = XmlValue.Object(("b", XmlValue.Object(("x", true))), ("a", XmlValue.List(1, 2)));

        Assert.Equal(left, right);
        Assert.True(left == right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());

        Assert.NotEqual(XmlValue.Integer(1), XmlValue.Number(1d));
        Assert.NotEqual(XmlValue.Text("1"), XmlValue.Integer(1));
        Assert.NotEqual(XmlValue.List(1, 2), XmlValue.List(2, 1));
        Assert.NotEqual(left, left.SetMemberForTest());
        Assert.False(XmlValue.AreEqual(null, XmlValue.Text("")));
        Assert.True(XmlValue.AreEqual(null, null));
        Assert.Equal("null", XmlValue.Format(null));
        Assert.Equal("true", XmlValue.Format(XmlValue.Boolean(true)));
    }
}

internal static class XmlValueTestHelpers
{
    public static XmlValue SetMemberForTest(this XmlValue value)
    {
        return XmlValue.Object(
            ("a", XmlValue.List(1, 2)),
            ("b", XmlValue.Object(("x", false))));
    }
}
