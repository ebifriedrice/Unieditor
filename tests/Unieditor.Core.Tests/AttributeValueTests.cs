using Unieditor.Core.Documents;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class AttributeValueTests
{
    [Fact]
    public void FactoriesCreateEachKindWithExpectedFlagsCountAndPayload()
    {
        var text = AttributeValue.Text("hello");
        var boolean = AttributeValue.Boolean(true);
        var integer = AttributeValue.Integer(42);
        var number = AttributeValue.Number(1.5d);
        var list = AttributeValue.List(AttributeValue.Text("a"), null, AttributeValue.Integer(2));
        var obj = AttributeValue.Object(("key", AttributeValue.Text("value")), ("nullable", null));

        Assert.True(text.IsText);
        Assert.Equal(AttributeValueKind.Text, text.Kind);
        Assert.Equal("hello", text.AsText());
        Assert.Equal(0, text.Count);
        Assert.Empty(text.Items);
        Assert.Empty(text.Members);
        Assert.Null(text["key"]);
        Assert.Null(text[0]);

        Assert.True(boolean.IsBoolean);
        Assert.True(boolean.TryGetBool(out var boolValue));
        Assert.True(boolValue);
        Assert.Equal(AttributeValueKind.Boolean, boolean.Kind);

        Assert.True(integer.IsInteger);
        Assert.Equal(AttributeValueKind.Integer, integer.Kind);
        Assert.Equal(42L, integer.GetValue<long>());

        Assert.True(number.IsFloatingPoint);
        Assert.Equal(AttributeValueKind.FloatingPoint, number.Kind);
        Assert.Equal(1.5d, number.GetValue<double>());

        Assert.True(list.IsList);
        Assert.Equal(AttributeValueKind.List, list.Kind);
        Assert.Equal(3, list.Count);
        Assert.Equal("a", list[0]!.AsText());
        Assert.Null(list[1]);
        Assert.Equal(2, list[2]!.GetValue<int>());
        Assert.Null(list[-1]);
        Assert.Null(list[3]);
        Assert.Null(list["key"]);
        Assert.Empty(list.Members);

        Assert.True(obj.IsObject);
        Assert.Equal(AttributeValueKind.Object, obj.Kind);
        Assert.Equal(2, obj.Count);
        Assert.Equal("value", obj["key"]!.AsText());
        Assert.Null(obj["nullable"]);
        Assert.Null(obj["missing"]);
        Assert.Null(obj[0]);
        Assert.Empty(obj.Items);
        Assert.True(obj.Members.ContainsKey("nullable"));
        Assert.True(obj.Members.ContainsKey("key"));
    }

    [Fact]
    public void FromMapsClrInputsAndNestedCollections()
    {
        var existing = AttributeValue.Text("existing");
        var list = AttributeValue.From(new AttributeValue?[] { "a", 2, null });
        var obj = AttributeValue.From(new Dictionary<string, AttributeValue?>
        {
            ["flag"] = AttributeValue.Boolean(true),
            ["nested"] = AttributeValue.Object(("count", 3)),
        });

        Assert.Null(AttributeValue.From(null));
        Assert.Same(existing, AttributeValue.From(existing));
        Assert.Equal(AttributeValue.Text("x"), AttributeValue.From("x"));
        Assert.Equal(AttributeValue.Boolean(false), AttributeValue.From(false));
        Assert.Equal(AttributeValue.Integer(7), AttributeValue.From((byte)7));
        Assert.Equal(AttributeValue.Integer(-7), AttributeValue.From((sbyte)-7));
        Assert.Equal(AttributeValue.Integer(7), AttributeValue.From((short)7));
        Assert.Equal(AttributeValue.Integer(7), AttributeValue.From((ushort)7));
        Assert.Equal(AttributeValue.Integer(7), AttributeValue.From(7));
        Assert.Equal(AttributeValue.Integer(7), AttributeValue.From((uint)7));
        Assert.Equal(AttributeValue.Integer(5_000_000_000L), AttributeValue.From(5_000_000_000L));
        Assert.Equal(AttributeValue.Number(0.5d), AttributeValue.From(0.5f));
        Assert.Equal(AttributeValue.Number(0.25d), AttributeValue.From(0.25d));
        Assert.Equal(AttributeValue.Number(0.75d), AttributeValue.From(0.75m));
        Assert.Equal(AttributeValue.List("a", 2, null), list);
        Assert.NotNull(obj);
        Assert.Equal(AttributeValue.Object(("flag", true), ("nested", AttributeValue.Object(("count", 3)))), obj);
        Assert.Equal(3, obj["nested"]!["count"]!.GetValue<int>());
        Assert.Throws<ArgumentException>(() => AttributeValue.From(new object()));
    }

    [Fact]
    public void ImplicitConversionsAndTypedSettersBuildAttributeValues()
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

        AttributeValue? nullString = (string?)null;
        Assert.Null(nullString);
        AttributeValue implicitString = "value";
        AttributeValue implicitBool = true;
        AttributeValue implicitInt = 9;
        AttributeValue implicitLong = 10L;
        AttributeValue implicitFloat = 1.25f;
        AttributeValue implicitDouble = 2.5d;
        Assert.Equal(AttributeValue.Text("value"), implicitString);
        Assert.Equal(AttributeValue.Boolean(true), implicitBool);
        Assert.Equal(AttributeValue.Integer(9), implicitInt);
        Assert.Equal(AttributeValue.Integer(10), implicitLong);
        Assert.Equal(AttributeValue.Number(1.25d), implicitFloat);
        Assert.Equal(AttributeValue.Number(2.5d), implicitDouble);
    }

    [Fact]
    public void TypedReadersOnlyCoerceCompatibleValues()
    {
        Assert.True(AttributeValue.Integer(5_000_000_000L).TryGetLong(out var longValue));
        Assert.Equal(5_000_000_000L, longValue);
        Assert.False(AttributeValue.Integer(5_000_000_000L).TryGetInt(out _));
        Assert.True(AttributeValue.Integer(5_000_000_000L).TryGetDouble(out var doubleValue));
        Assert.Equal(5_000_000_000d, doubleValue);
        Assert.Equal(5_000_000_000L, AttributeValue.Integer(5_000_000_000L).GetValue<long>());

        Assert.True(AttributeValue.Number(12.0).TryGetLong(out var integral));
        Assert.Equal(12L, integral);
        Assert.True(AttributeValue.Number(12.0).TryGetInt(out var intValue));
        Assert.Equal(12, intValue);
        Assert.False(AttributeValue.Number(1.5).TryGetLong(out _));
        Assert.True(AttributeValue.Number(1.5).TryGetDouble(out var fraction));
        Assert.Equal(1.5d, fraction);
        Assert.True(AttributeValue.Number(double.NaN).TryGetDouble(out var nan));
        Assert.True(double.IsNaN(nan));
        Assert.False(AttributeValue.Number(double.PositiveInfinity).TryGetInt(out _));
        Assert.False(AttributeValue.Number(double.PositiveInfinity).TryGetLong(out _));

        Assert.True(AttributeValue.Text("42").TryGetValue<string>(out var text));
        Assert.Equal("42", text);
        Assert.False(AttributeValue.Text("42").TryGetInt(out _));
        Assert.False(AttributeValue.Text("true").TryGetBool(out _));
        var original = AttributeValue.Integer(4);
        Assert.True(original.TryGetValue<AttributeValue>(out var sameValue));
        Assert.Same(original, sameValue);
        Assert.Equal(0.5d, AttributeValue.Number(0.5d).GetValue<float>(), 6);
        Assert.Equal(1.5m, AttributeValue.Number(1.5d).GetValue<decimal>());
        Assert.Throws<InvalidOperationException>(() => AttributeValue.Text("42").GetValue<int>());
        Assert.Throws<InvalidOperationException>(() => AttributeValue.Number(double.NaN).GetValue<decimal>());
    }

    [Fact]
    public void EqualityAndHashingAreDeepAndObjectOrderInsensitive()
    {
        var left = AttributeValue.Object(
            ("a", AttributeValue.List(1, 2)),
            ("b", AttributeValue.Object(("x", true), ("nullable", null))));
        var right = AttributeValue.Object(
            ("b", AttributeValue.Object(("nullable", null), ("x", true))),
            ("a", AttributeValue.List(1, 2)));

        Assert.Equal(left, right);
        Assert.True(left == right);
        Assert.False(left != right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());

        var changedMember = AttributeValue.Object(
            ("a", AttributeValue.List(1, 2)),
            ("b", AttributeValue.Object(("x", false), ("nullable", null))));
        Assert.NotEqual(left, changedMember);
        Assert.NotEqual(left.GetHashCode(), changedMember.GetHashCode());

        Assert.NotEqual(AttributeValue.Integer(1), AttributeValue.Number(1d));
        Assert.NotEqual(AttributeValue.Text("1"), AttributeValue.Integer(1));
        Assert.NotEqual(AttributeValue.List(1, 2), AttributeValue.List(2, 1));
        Assert.Equal(AttributeValue.List(1, 2).GetHashCode(), AttributeValue.List(1, 2).GetHashCode());
        Assert.Equal(AttributeValue.List().GetHashCode(), AttributeValue.List().GetHashCode());
        Assert.Equal(AttributeValue.Object().GetHashCode(), AttributeValue.Object().GetHashCode());
    }

    [Fact]
    public void NullabilityDistinguishesMissingMembersFromExplicitNulls()
    {
        var list = AttributeValue.List(1, null);
        var obj = AttributeValue.Object(("nullable", null));
        var missing = AttributeValue.Object();

        Assert.Equal(2, list.Count);
        Assert.Null(list[1]);
        Assert.True(obj.Members.ContainsKey("nullable"));
        Assert.Null(obj["nullable"]);
        Assert.False(missing.Members.ContainsKey("nullable"));
        Assert.Null(missing["nullable"]);
        Assert.NotEqual(obj, missing);

        Assert.False(AttributeValue.AreEqual(null, AttributeValue.Text("")));
        Assert.True(AttributeValue.AreEqual(null, null));
        Assert.True(AttributeValue.AreEqual(obj, AttributeValue.Object(("nullable", null))));
        Assert.True(AttributeValue.AreEqual(
            AttributeValue.List(new AttributeValue?[] { null }),
            AttributeValue.List(new AttributeValue?[] { null })));
        Assert.False(AttributeValue.AreEqual(
            AttributeValue.List(new AttributeValue?[] { null }),
            AttributeValue.List()));
    }

    [Fact]
    public void ValuesAreImmutableAndCopyInputCollectionsAndRecordValues()
    {
        var sourceList = new List<AttributeValue?> { AttributeValue.Integer(1) };
        var list = AttributeValue.List(sourceList);
        sourceList.Add(AttributeValue.Integer(99));
        Assert.Single(list.Items);
        Assert.Equal(1, list[0]!.GetValue<int>());

        var sourceMembers = new List<KeyValuePair<string, AttributeValue?>>
        {
            new("meta", AttributeValue.Object(("count", 1))),
            new("bold", true),
        };
        var obj = AttributeValue.Object(sourceMembers);
        sourceMembers.Add(new KeyValuePair<string, AttributeValue?>("extra", "changed"));
        sourceMembers[0] = new KeyValuePair<string, AttributeValue?>("meta", AttributeValue.Object(("count", 99)));
        Assert.Equal(1, obj["meta"]!["count"]!.GetValue<int>());
        Assert.True(obj["bold"]!.GetValue<bool>());
        Assert.False(obj.Members.ContainsKey("extra"));

        var text = Assert.IsType<AttributeValue.TextValue>(AttributeValue.Text("before"));
        var copy = text with { Value = "after" };
        Assert.Equal("before", text.Value);
        Assert.Equal("after", copy.Value);
        Assert.NotEqual(text, copy);
        Assert.Throws<ArgumentNullException>(() => text with { Value = null! });
        Assert.Throws<ArgumentNullException>(() => AttributeValue.Text(null!));
        Assert.Throws<ArgumentNullException>(() => AttributeValue.List((IEnumerable<AttributeValue?>)null!));
        Assert.Throws<ArgumentNullException>(() => AttributeValue.List((AttributeValue?[])null!));
        Assert.Throws<ArgumentNullException>(() => AttributeValue.Object((IEnumerable<KeyValuePair<string, AttributeValue?>>)null!));
        Assert.Throws<ArgumentException>(() => AttributeValue.Object(("a", 1), ("a", 2)));
        Assert.Throws<ArgumentException>(() => AttributeValue.Object(("a", 1), (null!, 2)));
    }
}
