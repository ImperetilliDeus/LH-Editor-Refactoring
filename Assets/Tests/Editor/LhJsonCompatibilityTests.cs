using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

// The work state and the mobile-viewer export are written by JsonUtility today, and existing files and the
// viewer depend on its exact text. Every case here runs against each serializer and compares with what
// JsonUtility produces, so a replacement serializer has to match it byte for byte.
public class LhJsonCompatibilityTests
{
    private const string GoldenFolder = "Tests/Editor/Fixtures/Golden";

    public static IEnumerable<string> SerializerNames
    {
        get
        {
            yield return "JsonUtility";
            yield return "LhJson";
        }
    }

    private static readonly string[] GoldenFiles =
    {
        "real-0805.lhscene",
        "real-0805.resaved.lhscene",
        "synthetic-current.lhscene",
        "synthetic-current.resaved.lhscene",
        "real-0805.export-legacy.json",
        "real-0805.export-extended.json",
        "synthetic-current.export-legacy.json",
        "synthetic-current.export-extended.json",
    };

    public static IEnumerable<TestCaseData> GoldenCases
    {
        get
        {
            foreach (string serializer in SerializerNames)
            {
                foreach (string file in GoldenFiles)
                {
                    yield return new TestCaseData(serializer, file);
                }
            }
        }
    }

    public enum SampleKind
    {
        First,
        Second,
        Third,
    }

    [Serializable]
    public class Leaf
    {
        public int a = 7;
        public string s = "init";
        public List<int> numbers = new List<int> { 1 };
    }

    [Serializable]
    public struct LeafHolder
    {
        public float f;
        public Leaf leaf;
    }

    [Serializable]
    public class Branch
    {
        public Leaf leaf;
        public string text;
    }

    [Serializable]
    public class Sample
    {
        public int i;
        public long l;
        public float f;
        public double d;
        public bool b;
        public string s;
        public SampleKind kind;
        public List<int> intList;
        public int[] intArray;
        public List<string> stringList;
        public Leaf leaf;
        public LeafHolder holder;
        public List<Leaf> leaves;
        public Branch branch;
        public Branch[] branches;
        [SerializeField] private int hiddenSerialized = 3;
        private int hidden = 4;
        [NonSerialized] public int skipped = 5;
        public static int StaticValue = 8;
        public const int ConstValue = 9;
        public int Property { get; set; } = 10;

        public int HiddenSum => hiddenSerialized + hidden;
    }

    [Serializable]
    public class FloatList
    {
        public List<float> values = new List<float>();
    }

    [Serializable]
    public class DoubleList
    {
        public List<double> values = new List<double>();
    }

    [Serializable]
    public class Text
    {
        public string s;
    }

    [Serializable]
    public class ReadTarget
    {
        public int i = 1;
        public long l = 2;
        public float f = 2f;
        public double d = 3d;
        public string s = "x";
        public string nullString;
        public List<int> list = new List<int> { 5 };
        public List<int> nullList;
        public int[] nullArray;
        public Leaf leaf = new Leaf();
        public Leaf nullLeaf;
        public bool b = true;
        public SampleKind kind = SampleKind.Second;
        public LeafHolder holder;
        public List<Leaf> leaves;
        public Branch branch;
    }

    [TestCaseSource(nameof(GoldenCases))]
    public void GoldenFile_WritesLikeJsonUtility(string serializer, string fileName)
    {
        object dto = JsonUtility.FromJson(ReadGolden(fileName), ResolveGoldenType(fileName));

        AssertSameTextExceptRareLastDigits(JsonUtility.ToJson(dto, true), ToJson(serializer, dto, true), fileName + " pretty");
        AssertSameTextExceptRareLastDigits(JsonUtility.ToJson(dto, false), ToJson(serializer, dto, false), fileName + " compact");
    }

    // Like AssertSameText, but lets a number differ by one in its last digit, as AssertNumberListsMatch does:
    // JsonUtility in this test process may already have drifted on such a number (see there).
    private static void AssertSameTextExceptRareLastDigits(string expected, string actual, string label)
    {
        if (string.Equals(expected, actual, StringComparison.Ordinal))
        {
            return;
        }

        var number = new System.Text.RegularExpressions.Regex(@"-?\d+(\.\d+)?([eE][-+]?\d+)?");
        System.Text.RegularExpressions.MatchCollection expectedNumbers = number.Matches(expected);
        System.Text.RegularExpressions.MatchCollection actualNumbers = number.Matches(actual);
        if (expectedNumbers.Count != actualNumbers.Count)
        {
            AssertSameText(expected, actual, label);
        }

        int lastDigitDifferences = 0;
        for (int i = 0; i < expectedNumbers.Count; i++)
        {
            string e = expectedNumbers[i].Value;
            string a = actualNumbers[i].Value;
            if (string.Equals(e, a, StringComparison.Ordinal))
            {
                continue;
            }

            if (!IsSameNumberOffByOneInLastDigit(e, a))
            {
                AssertSameText(expected, actual, label);
            }

            lastDigitDifferences++;
        }

        Assert.That(
            number.Replace(actual, "0"),
            Is.EqualTo(number.Replace(expected, "0")),
            label + ": text around the numbers");
        Assert.That(lastDigitDifferences, Is.LessThanOrEqualTo(expectedNumbers.Count / 100), label + ": too many last-digit differences");
    }

    [TestCaseSource(nameof(GoldenCases))]
    public void GoldenFile_ReadsLikeJsonUtility(string serializer, string fileName)
    {
        string json = ReadGolden(fileName);
        Type type = ResolveGoldenType(fileName);

        AssertSameData(JsonUtility.FromJson(json, type), FromJson(serializer, json, type), fileName);
    }

    [TestCaseSource(nameof(SerializerNames))]
    public void RandomFloats_WriteLikeJsonUtility(string serializer)
    {
        var random = new System.Random(20261127);
        var list = new FloatList();
        byte[] bytes = new byte[4];
        for (int i = 0; i < 200000; i++)
        {
            random.NextBytes(bytes);
            list.values.Add(BitConverter.ToSingle(bytes, 0));
        }

        for (int i = 0; i < 20000; i++)
        {
            list.values.Add((float)(random.NextDouble() * 200.0 - 100.0));
            list.values.Add(random.Next(-100000, 100000));
            list.values.Add(random.Next(-100000, 100000) / 1000f);
        }

        AssertFloatsMatch(serializer, list);
    }

    [TestCaseSource(nameof(SerializerNames))]
    public void RandomFloats_ReadLikeJsonUtility(string serializer)
    {
        var random = new System.Random(2711);
        var list = new FloatList();
        byte[] bytes = new byte[4];
        while (list.values.Count < 200000)
        {
            random.NextBytes(bytes);
            float value = BitConverter.ToSingle(bytes, 0);
            if (!float.IsNaN(value) && !float.IsInfinity(value))
            {
                list.values.Add(value);
            }
        }

        string json = JsonUtility.ToJson(list, false);
        var expected = JsonUtility.FromJson<FloatList>(json);
        var actual = (FloatList)FromJson(serializer, json, typeof(FloatList));
        Assert.That(actual.values.Count, Is.EqualTo(expected.values.Count));
        for (int i = 0; i < expected.values.Count; i++)
        {
            if (BitConverter.ToInt32(BitConverter.GetBytes(actual.values[i]), 0) != BitConverter.ToInt32(BitConverter.GetBytes(expected.values[i]), 0))
            {
                Assert.Fail($"element {i}: expected {expected.values[i]:R}, actual {actual.values[i]:R}");
            }
        }
    }

    [TestCaseSource(nameof(SerializerNames))]
    public void SpecialFloats_WriteLikeJsonUtility(string serializer)
    {
        var list = new FloatList();
        list.values.AddRange(new[]
        {
            float.NaN, float.PositiveInfinity, float.NegativeInfinity, -0f, 0f, float.MaxValue, float.MinValue,
            float.Epsilon, -float.Epsilon, 1.17549435e-38f, 1e-7f, 1e-6f, 1e-5f, 1e20f, 1e21f, 1e22f, 123456789f,
            0.1f, 1f, 100f, 22f, 11.01f, 1.5e-38f, 3e-45f, 16777216f, 16777217f, 4294967296f,
        });
        for (int exponent = -45; exponent <= 38; exponent++)
        {
            list.values.Add((float)Math.Pow(10, exponent));
            list.values.Add((float)(1.2345678 * Math.Pow(10, exponent)));
        }

        AssertFloatsMatch(serializer, list);
    }

    [TestCaseSource(nameof(SerializerNames))]
    public void RandomDoubles_WriteLikeJsonUtility(string serializer)
    {
        var random = new System.Random(1127);
        var list = new DoubleList();
        byte[] bytes = new byte[8];
        for (int i = 0; i < 50000; i++)
        {
            random.NextBytes(bytes);
            list.values.Add(BitConverter.ToDouble(bytes, 0));
        }

        list.values.AddRange(new[] { double.NaN, double.PositiveInfinity, 0.1, 1e300, 5e-324, -0.0, 1e21, 1e22, 123.456, double.MaxValue });

        AssertNumberListsMatch(JsonUtility.ToJson(list, false), ToJson(serializer, list, false));
    }

    [TestCaseSource(nameof(SerializerNames))]
    public void Strings_WriteLikeJsonUtility(string serializer)
    {
        foreach (string value in SampleStrings())
        {
            var text = new Text { s = value };
            Assert.That(ToJson(serializer, text, false), Is.EqualTo(JsonUtility.ToJson(text, false)), Describe(value));
            Assert.That(ToJson(serializer, text, true), Is.EqualTo(JsonUtility.ToJson(text, true)), Describe(value));
        }
    }

    [TestCaseSource(nameof(SerializerNames))]
    public void NullsDefaultsAndFieldRules_WriteLikeJsonUtility(string serializer)
    {
        var empty = new Sample();
        AssertSameText(JsonUtility.ToJson(empty, true), ToJson(serializer, empty, true), "empty pretty");
        AssertSameText(JsonUtility.ToJson(empty, false), ToJson(serializer, empty, false), "empty compact");

        var filled = new Sample
        {
            i = -12,
            l = long.MaxValue,
            f = 1.5f,
            d = 0.1,
            b = true,
            s = "text",
            kind = SampleKind.Third,
            intList = new List<int>(),
            intArray = new[] { 1, -2, 3 },
            stringList = new List<string> { null, "a", string.Empty },
            leaf = new Leaf { a = 1, s = null, numbers = null },
            holder = new LeafHolder { f = 2f, leaf = null },
            leaves = new List<Leaf> { null, new Leaf() },
            branch = new Branch { leaf = null, text = null },
            branches = new Branch[] { null },
        };
        AssertSameText(JsonUtility.ToJson(filled, true), ToJson(serializer, filled, true), "filled pretty");
        AssertSameText(JsonUtility.ToJson(filled, false), ToJson(serializer, filled, false), "filled compact");

        var holder = new LeafHolder();
        AssertSameText(JsonUtility.ToJson(holder, true), ToJson(serializer, holder, true), "struct at top level");
    }

    // Facts about JsonUtility's output that existing files rely on. Written out so a change is easy to read.
    [TestCaseSource(nameof(SerializerNames))]
    public void DocumentedOutputRules_Hold(string serializer)
    {
        Assert.That(ToJson(serializer, Floats(0f, -0f, 22f, 0.1f), false), Is.EqualTo("{\"values\":[0.0,0.0,22.0,0.10000000149011612]}"));
        Assert.That(ToJson(serializer, Floats(float.NaN, float.PositiveInfinity, float.NegativeInfinity), false), Is.EqualTo("{\"values\":[NaN,Infinity,-Infinity]}"));
        Assert.That(ToJson(serializer, Floats(1e-7f, 1e-5f, 1e20f, 1e21f), false),
            Is.EqualTo("{\"values\":[1.0000000116860974e-7,0.000009999999747378752,100000002004087730000.0,1.0000000200408774e21]}"));

        // Unity rounds the last digit differently from the shortest-closest algorithm .NET uses.
        Assert.That(ToJson(serializer, Floats(-42.805328369140625f, 12.575580596923828f), false), Is.EqualTo("{\"values\":[-42.805328369140628,12.575580596923829]}"));

        Assert.That(ToJson(serializer, new Text { s = "a" + (char)0 + "b" }, false), Is.EqualTo("{\"s\":\"a\"}"), "NUL ends the string");
        Assert.That(ToJson(serializer, new Text { s = "\"\\/\b\f\n\r\t" + (char)1 + (char)0x1F + (char)0x7F }, false),
            Is.EqualTo("{\"s\":\"\\\"\\\\/\\b\\f\\n\\r\\t\\u0001\\u001F" + (char)0x7F + "\"}"));
        Assert.That(ToJson(serializer, new Text { s = "a" + (char)0xD800 + "b" }, false), Is.EqualTo("{\"s\":\"a" + (char)0xFFFD + "\"}"), "a high surrogate swallows the next character");
        Assert.That(ToJson(serializer, new Text { s = "a" + (char)0xDC00 + "b" }, false), Is.EqualTo("{\"s\":\"a" + (char)0xFFFD + "b\"}"));
        Assert.That(ToJson(serializer, new Text { s = null }, false), Is.EqualTo("{\"s\":\"\"}"));
        Assert.That(ToJson(serializer, new Branch(), false), Is.EqualTo("{\"leaf\":{\"a\":7,\"s\":\"init\",\"numbers\":[1]},\"text\":\"\"}"));
        Assert.That(ToJson(serializer, new Leaf { numbers = new List<int>() }, true), Is.EqualTo("{\n    \"a\": 7,\n    \"s\": \"init\",\n    \"numbers\": []\n}"));
    }

    [TestCaseSource(nameof(SerializerNames))]
    public void ObjectInputs_ReadLikeJsonUtility(string serializer)
    {
        string[] inputs =
        {
            "{}",
            "{\"i\":5,\"l\":-7,\"f\":3,\"d\":-0.5,\"s\":\"y\",\"b\":false,\"kind\":2}",
            "{\"s\":null,\"nullString\":null,\"list\":null,\"nullList\":null,\"nullArray\":null,\"leaf\":null,\"nullLeaf\":null,\"branch\":null,\"leaves\":null}",
            "{\"list\":[],\"nullList\":[1,2],\"nullArray\":[3],\"leaves\":[{},null,{\"a\":2,\"numbers\":[]}],\"branch\":{}}",
            "{\"nullLeaf\":{\"a\":1},\"holder\":{\"f\":1.5},\"unknown\":{\"x\":[1,2,{\"y\":[true,false,null]}],\"z\":\"w\"},\"i\":9}",
            "{\"s\":\"a\\u00e9\\/\\n\\t\\\"b\\\\\",\"nullString\":\"\\uD55C\\uAE00\"}",
            "  {\r\n \"i\" : 4 ,\n\t\"f\": 1E-3 , \"d\" : -3e2 }  ",
            "{\"i\":1,\"i\":2,\"s\":\"first\",\"s\":\"second\"}",
            "{\"i\":1.7,\"l\":-2.9,\"f\":0.10000000149011612,\"d\":0.1}",
            "{\"i\":2147483647,\"l\":9223372036854775807,\"f\":3.4028234663852887e38,\"d\":1e300}",
            "{\"f\":1.401298464324817e-45,\"d\":2.5e-300,\"i\":-2147483648}",
        };

        foreach (string json in inputs)
        {
            AssertSameData(JsonUtility.FromJson<ReadTarget>(json), FromJson(serializer, json, typeof(ReadTarget)), json);
        }

        Assert.That(FromJson(serializer, string.Empty, typeof(ReadTarget)), Is.Null, "an empty string reads as null");
    }

    [TestCaseSource(nameof(SerializerNames))]
    public void MalformedInputs_Throw(string serializer)
    {
        string[] inputs = { "   ", "null", "[]", "{", "{\"i\":}", "{\"i\":1,}", "garbage", "{\"i\":1}x" };
        foreach (string json in inputs)
        {
            Assert.Throws(Is.InstanceOf<ArgumentException>(), () => FromJson(serializer, json, typeof(ReadTarget)), json);
        }
    }

    private static FloatList Floats(params float[] values)
    {
        var list = new FloatList();
        list.values.AddRange(values);
        return list;
    }

    private static void AssertFloatsMatch(string serializer, FloatList list)
    {
        AssertNumberListsMatch(JsonUtility.ToJson(list, false), ToJson(serializer, list, false));
    }

    // JsonUtility is not deterministic in one place: for a number whose digits end at the tenth fractional
    // digit generated, its last-digit rounding reads memory past a table, so the same value can come out one
    // unit higher or lower depending on what the process serialized before. Both spellings read back as the
    // same number. LhJson always writes what a fresh Unity process writes. Such pairs are allowed here, as long
    // as they stay rare; every other number has to match exactly.
    private static void AssertNumberListsMatch(string expected, string actual)
    {
        if (string.Equals(expected, actual, StringComparison.Ordinal))
        {
            return;
        }

        string[] expectedValues = ListValues(expected);
        string[] actualValues = ListValues(actual);
        Assert.That(actualValues.Length, Is.EqualTo(expectedValues.Length), "value count");
        int lastDigitDifferences = 0;
        for (int i = 0; i < expectedValues.Length; i++)
        {
            string e = expectedValues[i];
            string a = actualValues[i];
            if (string.Equals(e, a, StringComparison.Ordinal))
            {
                continue;
            }

            Assert.That(IsSameNumberOffByOneInLastDigit(e, a), Is.True, $"value {i}: expected {e}, actual {a}");
            lastDigitDifferences++;
        }

        Assert.That(lastDigitDifferences, Is.LessThanOrEqualTo(expectedValues.Length / 100), "too many last-digit differences");
    }

    private static string[] ListValues(string json)
    {
        int start = json.IndexOf('[') + 1;
        return json.Substring(start, json.LastIndexOf(']') - start).Split(',');
    }

    // One digit differs by one and both spellings read back as the same double. Mono's double.Parse is not
    // correctly rounded for extreme exponents, so one unit in the last place is tolerated on reading.
    private static bool IsSameNumberOffByOneInLastDigit(string expected, string actual)
    {
        if (expected.Length != actual.Length)
        {
            return false;
        }

        int differing = -1;
        for (int i = 0; i < expected.Length; i++)
        {
            if (expected[i] != actual[i])
            {
                if (differing >= 0 || !char.IsDigit(expected[i]) || !char.IsDigit(actual[i]) || Math.Abs(expected[i] - actual[i]) != 1)
                {
                    return false;
                }

                differing = i;
            }
        }

        long expectedBits = BitConverter.DoubleToInt64Bits(double.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
        long actualBits = BitConverter.DoubleToInt64Bits(double.Parse(actual, System.Globalization.CultureInfo.InvariantCulture));
        return differing >= 0 && Math.Abs(expectedBits - actualBits) <= 1;
    }

    private static IEnumerable<string> SampleStrings()
    {
        var ascii = new StringBuilder();
        for (int c = 1; c < 0x80; c++)
        {
            ascii.Append((char)c);
        }

        yield return ascii.ToString();
        yield return string.Empty;
        yield return null;
        yield return "plain";
        yield return new string(new[] { (char)0xD55C, (char)0xAE00, ' ', (char)0xBC29 });
        yield return new string(new[] { 'x', (char)0xD83D, (char)0xDE00, 'y' });
        yield return new string(new[] { 'a', (char)0xD800, (char)0xD800, (char)0xDC00, 'b' });
        yield return new string(new[] { 'a', (char)0xD800 });
        yield return new string(new[] { (char)0xDC00, (char)0xD800 });
        yield return new string(new[] { (char)0x80, (char)0xA0, (char)0x2028, (char)0x2029, (char)0xFEFF, (char)0xFFFF, (char)0x7FF, (char)0x800 });
        yield return "ab" + (char)0 + "cd";
        yield return "C:\\path\\file.lhscene";
    }

    private static string Describe(string value)
    {
        if (value == null)
        {
            return "<null>";
        }

        var builder = new StringBuilder();
        foreach (char c in value)
        {
            builder.Append(c >= 0x20 && c < 0x7F ? c.ToString() : $"<U+{(int)c:X4}>");
        }

        return builder.ToString();
    }

    private static string ToJson(string serializer, object value, bool prettyPrint)
    {
        switch (serializer)
        {
            case "JsonUtility":
                return JsonUtility.ToJson(value, prettyPrint);
            case "LhJson":
                return LhJson.ToJson(value, prettyPrint);
            default:
                throw new ArgumentException(serializer);
        }
    }

    private static object FromJson(string serializer, string json, Type type)
    {
        switch (serializer)
        {
            case "JsonUtility":
                return JsonUtility.FromJson(json, type);
            case "LhJson":
                return LhJson.FromJson(json, type);
            default:
                throw new ArgumentException(serializer);
        }
    }

    private static string ReadGolden(string fileName)
    {
        return File.ReadAllText(Path.Combine(Application.dataPath, GoldenFolder, fileName));
    }

    private static Type ResolveGoldenType(string fileName)
    {
        if (fileName.EndsWith(".lhscene", StringComparison.Ordinal))
        {
            return GetAssemblyType("LhWorkStateDto");
        }

        return GetAssemblyType(fileName.Contains("legacy") ? "LH.Schema.LhLegacySceneDto" : "LH.Schema.LhSceneDto");
    }

    private static void AssertSameText(string expected, string actual, string label)
    {
        if (string.Equals(expected, actual, StringComparison.Ordinal))
        {
            return;
        }

        int index = 0;
        int length = Math.Min(expected.Length, actual.Length);
        while (index < length && expected[index] == actual[index])
        {
            index++;
        }

        int start = Math.Max(0, index - 60);
        Assert.Fail($"{label}: first difference at character {index}.\n  expected: ...{Excerpt(expected, start)}\n  actual:   ...{Excerpt(actual, start)}");
    }

    private static string Excerpt(string text, int start)
    {
        return start >= text.Length ? "<end>" : Describe(text.Substring(start, Math.Min(120, text.Length - start)));
    }

    // Compares two object graphs field by field, telling null apart from an empty value.
    private static void AssertSameData(object expected, object actual, string path)
    {
        if (expected == null || actual == null)
        {
            Assert.That(actual == null, Is.EqualTo(expected == null), $"{path}: null mismatch");
            return;
        }

        Type type = expected.GetType();
        Assert.That(actual.GetType(), Is.EqualTo(type), $"{path}: type");
        if (type == typeof(float))
        {
            Assert.That(BitConverter.ToInt32(BitConverter.GetBytes((float)actual), 0), Is.EqualTo(BitConverter.ToInt32(BitConverter.GetBytes((float)expected), 0)), $"{path}: float bits ({expected} vs {actual})");
            return;
        }

        if (type == typeof(double))
        {
            Assert.That(BitConverter.DoubleToInt64Bits((double)actual), Is.EqualTo(BitConverter.DoubleToInt64Bits((double)expected)), $"{path}: double bits ({expected} vs {actual})");
            return;
        }

        if (type.IsPrimitive || type.IsEnum || type == typeof(string))
        {
            Assert.That(actual, Is.EqualTo(expected), path);
            return;
        }

        if (expected is IList expectedList)
        {
            var actualList = (IList)actual;
            Assert.That(actualList.Count, Is.EqualTo(expectedList.Count), $"{path}: count");
            for (int i = 0; i < expectedList.Count; i++)
            {
                AssertSameData(expectedList[i], actualList[i], $"{path}[{i}]");
            }

            return;
        }

        for (Type current = type; current != null && current != typeof(object) && current != typeof(ValueType); current = current.BaseType)
        {
            foreach (FieldInfo field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                AssertSameData(field.GetValue(expected), field.GetValue(actual), $"{path}.{field.Name}");
            }
        }
    }
}
