using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;

// Runs in Unity and in core/LH.Core.Tests, so the web build writes and reads the same text as the desktop.
// LhJsonCompatibilityTests compares LhJson with JsonUtility itself; these cases pin the text directly.
public class LhJsonTests
{
    [Serializable]
    public class FloatHolder
    {
        public float value;
    }

    [Serializable]
    public class Item
    {
        public string name = "item";
        public List<int> numbers = new List<int>();
    }

    [Serializable]
    public struct Pair
    {
        public float x;
        public float y;
    }

    [Serializable]
    public class Document
    {
        public int version = 1;
        public string title;
        public bool flag;
        public Pair point;
        public List<Item> items = new List<Item>();
        public Item single;
        public List<string> tags;
        [NonSerialized] public int ignored = 4;
        public static int StaticValue = 5;
        public readonly int readOnly = 6;
        public int Property { get; set; }
    }

    [TestCase(0x41AF1731u, "21.886323928833009")]
    [TestCase(0xC10E338Au, "-8.887582778930664")]
    [TestCase(0x3E674702u, "0.22585681080818177")]
    [TestCase(0x4102E200u, "8.18017578125")]
    [TestCase(0x420C4418u, "35.066497802734378")]
    [TestCase(0x41100000u, "9.0")]
    [TestCase(0x41DA234Du, "27.267236709594728")]
    [TestCase(0x415A3C1Eu, "13.639677047729493")]
    [TestCase(0xBEA41B80u, "-0.3205223083496094")]
    [TestCase(0x343BCB90u, "1.748978775140131e-7")]
    [TestCase(0x41DA234Au, "27.267230987548829")]
    [TestCase(0xC050F32Bu, "-3.2648417949676515")]
    [TestCase(0x3E8E6C1Du, "0.27816858887672427")]
    [TestCase(0x41200000u, "10.0")]
    [TestCase(0xC1820831u, "-16.253999710083009")]
    [TestCase(0xBC23D70Au, "-0.009999999776482582")]
    [TestCase(0x3ED8860Cu, "0.42289769649505618")]
    [TestCase(0x3C699CFFu, "0.01425862219184637")]
    [TestCase(0xC22B38A8u, "-42.805328369140628")]
    [TestCase(0x00000000u, "0.0")]
    [TestCase(0x80000000u, "0.0")]
    [TestCase(0x7FC00000u, "NaN")]
    [TestCase(0x7F800000u, "Infinity")]
    [TestCase(0xFF800000u, "-Infinity")]
    [TestCase(0x7F7FFFFFu, "3.4028234663852887e38")]
    [TestCase(0x00000001u, "1.401298464324817e-45")]
    [TestCase(0x60AD78ECu, "100000002004087730000.0")]
    [TestCase(0x3727C5ACu, "0.000009999999747378752")]
    // Ends at the tenth fractional digit, where Unity's rounding reads past its power-of-ten table.
    [TestCase(0x3662DDB9u, "0.0000033805683870014037")]
    public void Float_IsWrittenLikeJsonUtility(uint bits, string expected)
    {
        var holder = new FloatHolder { value = BitConverter.ToSingle(BitConverter.GetBytes(bits), 0) };

        Assert.That(LhJson.ToJson(holder, false), Is.EqualTo("{\"value\":" + expected + "}"));
    }

    [Test]
    public void Double_IsWrittenFromItsOwnDigits()
    {
        Assert.That(LhJson.ToJson(new DoubleHolder { value = 0.1 }, false), Is.EqualTo("{\"value\":0.1}"));
        Assert.That(LhJson.ToJson(new DoubleHolder { value = 1e300 }, false), Is.EqualTo("{\"value\":1e300}"));
        Assert.That(LhJson.ToJson(new DoubleHolder { value = 61251683072.181308 }, false), Is.EqualTo("{\"value\":61251683072.181307}"));
    }

    [Serializable]
    public class DoubleHolder
    {
        public double value;
    }

    [Test]
    public void PrettyPrint_UsesFourSpacesAndLineFeeds()
    {
        var document = new Document { title = "plan", point = new Pair { x = 1f, y = -0.5f } };
        document.items.Add(new Item { numbers = new List<int> { 1, 2 } });
        document.items.Add(new Item());

        string expected = string.Join("\n", new[]
        {
            "{",
            "    \"version\": 1,",
            "    \"title\": \"plan\",",
            "    \"flag\": false,",
            "    \"point\": {",
            "        \"x\": 1.0,",
            "        \"y\": -0.5",
            "    },",
            "    \"items\": [",
            "        {",
            "            \"name\": \"item\",",
            "            \"numbers\": [",
            "                1,",
            "                2",
            "            ]",
            "        },",
            "        {",
            "            \"name\": \"item\",",
            "            \"numbers\": []",
            "        }",
            "    ],",
            "    \"single\": {",
            "        \"name\": \"item\",",
            "        \"numbers\": []",
            "    },",
            "    \"tags\": []",
            "}",
        });
        Assert.That(LhJson.ToJson(document, true), Is.EqualTo(expected));
    }

    [Test]
    public void Compact_WritesNullsAsDefaultsAndSkipsNonSerializedMembers()
    {
        var document = new Document { title = null, single = null, tags = new List<string> { null, "a" } };

        Assert.That(LhJson.ToJson(document, false), Is.EqualTo(
            "{\"version\":1,\"title\":\"\",\"flag\":false,\"point\":{\"x\":0.0,\"y\":0.0},\"items\":[],\"single\":{\"name\":\"item\",\"numbers\":[]},\"tags\":[\"\",\"a\"]}"));
        Assert.That(LhJson.ToJson(null, true), Is.EqualTo(string.Empty));
    }

    [Test]
    public void Strings_AreEscapedLikeJsonUtility()
    {
        var item = new Item { name = "q\"b\\s/\n\t" + (char)1 + (char)0x7F + (char)0xD55C + "x" + (char)0 + "cut" };

        Assert.That(LhJson.ToJson(item, false), Is.EqualTo("{\"name\":\"q\\\"b\\\\s/\\n\\t\\u0001" + (char)0x7F + (char)0xD55C + "x\",\"numbers\":[]}"));
        Assert.That(LhJson.ToJson(new Item { name = "a" + (char)0xD800 + "b" }, false), Is.EqualTo("{\"name\":\"a" + (char)0xFFFD + "\",\"numbers\":[]}"));
    }

    [Test]
    public void Read_FillsPresentFieldsAndKeepsOrCreatesTheRest()
    {
        var document = LhJson.FromJson<Document>("{ \"title\": \"a\\u00e9\", \"flag\": true, \"point\": {\"x\": 2.5}, \"unknown\": [1, {\"z\": null}], \"title\": \"second\" }");

        Assert.That(document.version, Is.EqualTo(1));
        Assert.That(document.title, Is.EqualTo("a" + (char)0xE9));
        Assert.That(document.flag, Is.True);
        Assert.That(document.point.x, Is.EqualTo(2.5f));
        Assert.That(document.items, Is.Empty);
        Assert.That(document.single, Is.Not.Null, "a missing object field gets a new instance");
        Assert.That(document.tags, Is.Not.Null.And.Empty, "a missing list field gets a new list");
    }

    [Test]
    public void Read_TreatsJsonNullAsEmptyValue()
    {
        var document = LhJson.FromJson<Document>("{\"title\":null,\"items\":null,\"single\":null,\"tags\":[null]}");

        Assert.That(document.title, Is.EqualTo(string.Empty));
        Assert.That(document.items, Is.Not.Null.And.Empty);
        Assert.That(document.single, Is.Not.Null);
        Assert.That(document.single.name, Is.EqualTo("item"));
        Assert.That(document.tags, Is.EqualTo(new[] { string.Empty }));
    }

    [Test]
    public void Read_RoundTripsFloatsBitForBit()
    {
        var random = new Random(7);
        byte[] bytes = new byte[4];
        for (int i = 0; i < 20000; i++)
        {
            random.NextBytes(bytes);
            float value = BitConverter.ToSingle(bytes, 0);
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                continue;
            }

            var read = LhJson.FromJson<FloatHolder>(LhJson.ToJson(new FloatHolder { value = value }, false));
            Assert.That(BitConverter.ToInt32(BitConverter.GetBytes(read.value), 0), Is.EqualTo(BitConverter.ToInt32(bytes, 0)), $"{value:R}");
        }
    }

    [Test]
    public void Read_RejectsMalformedJsonAndReturnsNullForEmptyText()
    {
        Assert.That(LhJson.FromJson<Document>(string.Empty), Is.Null);
        foreach (string json in new[] { " ", "null", "[]", "{", "{\"a\":}", "{\"a\":1,}", "{\"a\":1}x", "{\"a\":NaN}", "{\"a\":\"\\uD800\"}" })
        {
            Assert.Throws<ArgumentException>(() => LhJson.FromJson<Document>(json), json);
        }
    }
    [Test]
    public void Text_IsWrittenAsUtf8WithByteOrderMarkAndLeavesTheStreamOpen()
    {
        string text = "{\"name\": \"" + (char)0xD55C + "\"}";
        var stream = new MemoryStream();

        LhJsonText.Write(stream, text);

        byte[] expected = new byte[] { 0xEF, 0xBB, 0xBF }.Append(new UTF8Encoding(false).GetBytes(text));
        Assert.That(stream.ToArray(), Is.EqualTo(expected));
        Assert.That(stream.CanWrite, Is.True);
    }

    [Test]
    public void Text_IsReadWithOrWithoutByteOrderMark()
    {
        string text = "{\"name\": \"" + (char)0xD55C + "\"}";
        byte[] withoutBom = new UTF8Encoding(false).GetBytes(text);
        byte[] withBom = new byte[] { 0xEF, 0xBB, 0xBF }.Append(withoutBom);
        byte[] utf16 = new byte[] { 0xFF, 0xFE }.Append(Encoding.Unicode.GetBytes(text));

        Assert.That(LhJsonText.Read(new MemoryStream(withBom)), Is.EqualTo(text));
        Assert.That(LhJsonText.Read(new MemoryStream(withoutBom)), Is.EqualTo(text));
        Assert.That(LhJsonText.Read(new MemoryStream(utf16)), Is.EqualTo(text));
    }

    [Test]
    public void WorkState_RoundTripsThroughAStream()
    {
        LhWorkStateDto state = LhWorkStateDto.CreateEmpty();
        state.walls.Add(new LhWorkWallDto { id = "w1", name = "wall01", thickness = 0.2f });
        var stream = new MemoryStream();

        LhWorkStateJson.Write(stream, state, true);
        stream.Position = 0;
        LhWorkStateDto read = LhWorkStateJson.Read(stream);

        Assert.That(read.walls.Count, Is.EqualTo(1));
        Assert.That(read.walls[0].id, Is.EqualTo("w1"));
        Assert.That(LhWorkStateJson.ToJson(read, true), Is.EqualTo(LhWorkStateJson.ToJson(state, true)));
    }
}

internal static class LhJsonTestBytes
{
    public static byte[] Append(this byte[] first, byte[] second)
    {
        byte[] result = new byte[first.Length + second.Length];
        Buffer.BlockCopy(first, 0, result, 0, first.Length);
        Buffer.BlockCopy(second, 0, result, first.Length, second.Length);
        return result;
    }
}
