using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

// Reads JSON into objects the way JsonUtility.FromJson does for the files it writes. The text is parsed fully
// first, so malformed input throws before any object is touched. Then, for every object that is read:
// - fields missing from the JSON keep their value, except that null lists and null objects get a new empty
//   instance (null strings and arrays stay null);
// - a JSON null gives "" for strings, an empty list or array, and an object read from {};
// - an existing object is filled in place, so its missing fields keep their values;
// - when a name appears twice, the first value wins; unknown names are ignored.
// Values of the wrong JSON type are converted on a best-effort basis; JsonUtility's exact results for those
// are not reproduced, and files this project writes never contain them. Numbers are parsed exactly; JsonUtility
// reads extreme double values such as 5e-324 less precisely (as 0), which no DTO here can hold since they have
// no double fields. Float fields read identically.
internal static class LhJsonReader
{
    public static object Read(string json, Type type)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        object root = new Parser(json).ParseDocument();
        if (!(root is JsonObject rootObject))
        {
            throw new ArgumentException("JSON must represent an object type.");
        }

        object target = Activator.CreateInstance(type, true);
        return Populate(target, rootObject);
    }

    private sealed class JsonObject
    {
        public readonly List<KeyValuePair<string, object>> Members = new List<KeyValuePair<string, object>>();

        public bool TryGet(string name, out object value)
        {
            for (int i = 0; i < Members.Count; i++)
            {
                if (string.Equals(Members[i].Key, name, StringComparison.Ordinal))
                {
                    value = Members[i].Value;
                    return true;
                }
            }

            value = null;
            return false;
        }
    }

    private sealed class JsonNumber
    {
        public readonly string Text;

        public JsonNumber(string text)
        {
            Text = text;
        }

        public bool IsInteger => Text.IndexOfAny(new[] { '.', 'e', 'E' }) < 0;
    }

    private static readonly object JsonNull = new object();

    private static object Populate(object target, JsonObject json)
    {
        foreach (FieldInfo field in JsonSerializableFields.Get(target.GetType()))
        {
            if (json.TryGet(field.Name, out object value))
            {
                field.SetValue(target, Convert(field.FieldType, field.GetValue(target), value));
            }
            else if (field.GetValue(target) == null && (JsonSerializableFields.IsList(field.FieldType) || (!field.FieldType.IsValueType && JsonSerializableFields.IsSerializableObject(field.FieldType))))
            {
                field.SetValue(target, Activator.CreateInstance(field.FieldType, true));
            }
        }

        return target;
    }

    private static object Convert(Type type, object current, object value)
    {
        if (type == typeof(string))
        {
            return ToText(value);
        }

        if (type == typeof(bool))
        {
            return ToBoolean(value);
        }

        if (type.IsEnum)
        {
            return Enum.ToObject(type, ToInteger(Enum.GetUnderlyingType(type), value));
        }

        if (type == typeof(float))
        {
            return (float)ToDouble(value);
        }

        if (type == typeof(double))
        {
            return ToDouble(value);
        }

        if (type.IsPrimitive)
        {
            return ToInteger(type, value);
        }

        if (type.IsArray || JsonSerializableFields.IsList(type))
        {
            return ToCollection(type, current, value);
        }

        if (value is JsonObject obj)
        {
            return Populate(current ?? Activator.CreateInstance(type, true), obj);
        }

        if (value == JsonNull)
        {
            return Populate(current ?? Activator.CreateInstance(type, true), new JsonObject());
        }

        return current;
    }

    private static object ToCollection(Type type, object current, object value)
    {
        if (!(value is List<object> items))
        {
            if (value == JsonNull)
            {
                items = new List<object>();
            }
            else
            {
                return current;
            }
        }

        Type elementType = JsonSerializableFields.GetElementType(type);
        IList result = type.IsArray
            ? (IList)Array.CreateInstance(elementType, items.Count)
            : (IList)Activator.CreateInstance(type, true);
        for (int i = 0; i < items.Count; i++)
        {
            object element = Convert(elementType, null, items[i]);
            if (type.IsArray)
            {
                result[i] = element;
            }
            else
            {
                result.Add(element);
            }
        }

        return result;
    }

    private static string ToText(object value)
    {
        switch (value)
        {
            case string text:
                return text;
            case JsonNumber number:
                return number.IsInteger && long.TryParse(number.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long integer)
                    ? integer.ToString(CultureInfo.InvariantCulture)
                    : ParseDouble(number.Text).ToString("F6", CultureInfo.InvariantCulture);
            case bool flag:
                return flag ? "true" : "false";
            default:
                return string.Empty;
        }
    }

    private static bool ToBoolean(object value)
    {
        switch (value)
        {
            case bool flag:
                return flag;
            case JsonNumber number:
                return ParseDouble(number.Text) != 0;
            case string text:
                return string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "1", StringComparison.Ordinal);
            default:
                return false;
        }
    }

    private static double ToDouble(object value)
    {
        switch (value)
        {
            case JsonNumber number:
                return ParseDouble(number.Text);
            case string text:
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : 0;
            default:
                return 0;
        }
    }

    private static object ToInteger(Type type, object value)
    {
        long signed = 0;
        ulong unsigned = 0;
        switch (value)
        {
            case JsonNumber number when number.IsInteger:
                if (number.Text.StartsWith("-", StringComparison.Ordinal))
                {
                    long.TryParse(number.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out signed);
                    unsigned = unchecked((ulong)signed);
                }
                else
                {
                    ulong.TryParse(number.Text, NumberStyles.None, CultureInfo.InvariantCulture, out unsigned);
                    signed = unchecked((long)unsigned);
                }

                break;
            case JsonNumber number:
                // JsonUtility converts a fractional number through a 32-bit integer, also for 64-bit fields.
                double truncated = Math.Truncate(ParseDouble(number.Text));
                int narrow = truncated >= int.MinValue && truncated <= int.MaxValue ? (int)truncated : 0;
                signed = type == typeof(long) || type == typeof(ulong) ? unchecked((uint)narrow) : narrow;
                unsigned = unchecked((ulong)signed);
                break;
            case string text:
                long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out signed);
                unsigned = unchecked((ulong)signed);
                break;
        }

        unchecked
        {
            if (type == typeof(int))
            {
                return (int)signed;
            }

            if (type == typeof(long))
            {
                return signed;
            }

            if (type == typeof(short))
            {
                return (short)signed;
            }

            if (type == typeof(sbyte))
            {
                return (sbyte)signed;
            }

            if (type == typeof(uint))
            {
                return (uint)unsigned;
            }

            if (type == typeof(ulong))
            {
                return unsigned;
            }

            if (type == typeof(ushort))
            {
                return (ushort)unsigned;
            }

            if (type == typeof(byte))
            {
                return (byte)unsigned;
            }

            if (type == typeof(char))
            {
                return (char)unsigned;
            }
        }

        throw new NotSupportedException($"Unsupported JSON field type {type.Name}.");
    }

    private static double ParseDouble(string text)
    {
        double value;
        try
        {
            value = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        catch (OverflowException)
        {
            value = double.PositiveInfinity;
        }

        if (double.IsInfinity(value))
        {
            throw new ArgumentException("JSON parse error: Number too big to be stored in double.");
        }

        return value;
    }

    // Strict JSON (RFC 8259): no comments, trailing commas, NaN or unescaped control characters.
    private sealed class Parser
    {
        private readonly string text;
        private int position;

        public Parser(string text)
        {
            this.text = text;
        }

        public object ParseDocument()
        {
            SkipWhitespace();
            if (position >= text.Length)
            {
                throw Error("The document is empty.");
            }

            object value = ParseValue();
            SkipWhitespace();
            if (position < text.Length)
            {
                throw Error("The document root must not be followed by other values.");
            }

            return value;
        }

        private object ParseValue()
        {
            SkipWhitespace();
            if (position >= text.Length)
            {
                throw Error("Invalid value.");
            }

            char c = text[position];
            switch (c)
            {
                case '{':
                    return ParseObject();
                case '[':
                    return ParseArray();
                case '"':
                    return ParseString();
                case 't':
                    ExpectLiteral("true");
                    return true;
                case 'f':
                    ExpectLiteral("false");
                    return false;
                case 'n':
                    ExpectLiteral("null");
                    return JsonNull;
                default:
                    if (c == '-' || (c >= '0' && c <= '9'))
                    {
                        return ParseNumber();
                    }

                    throw Error("Invalid value.");
            }
        }

        private JsonObject ParseObject()
        {
            var result = new JsonObject();
            position++;
            SkipWhitespace();
            if (Peek() == '}')
            {
                position++;
                return result;
            }

            while (true)
            {
                SkipWhitespace();
                if (Peek() != '"')
                {
                    throw Error("Missing a name for object member.");
                }

                string name = ParseString();
                SkipWhitespace();
                if (Peek() != ':')
                {
                    throw Error("Missing a colon after a name of object member.");
                }

                position++;
                result.Members.Add(new KeyValuePair<string, object>(name, ParseValue()));
                SkipWhitespace();
                char next = Peek();
                position++;
                if (next == '}')
                {
                    return result;
                }

                if (next != ',')
                {
                    throw Error("Missing a comma or '}' after an object member.");
                }
            }
        }

        private List<object> ParseArray()
        {
            var result = new List<object>();
            position++;
            SkipWhitespace();
            if (Peek() == ']')
            {
                position++;
                return result;
            }

            while (true)
            {
                result.Add(ParseValue());
                SkipWhitespace();
                char next = Peek();
                position++;
                if (next == ']')
                {
                    return result;
                }

                if (next != ',')
                {
                    throw Error("Missing a comma or ']' after an array element.");
                }
            }
        }

        private string ParseString()
        {
            var builder = new StringBuilder();
            position++;
            while (true)
            {
                if (position >= text.Length)
                {
                    throw Error("Missing a closing quotation mark in string.");
                }

                char c = text[position++];
                if (c == '"')
                {
                    return builder.ToString();
                }

                if (c < 0x20)
                {
                    throw Error("Invalid encoding in string.");
                }

                if (c != '\\')
                {
                    builder.Append(c);
                    continue;
                }

                if (position >= text.Length)
                {
                    throw Error("Invalid escape character in string.");
                }

                char escape = text[position++];
                switch (escape)
                {
                    case '"':
                    case '\\':
                    case '/':
                        builder.Append(escape);
                        break;
                    case 'b':
                        builder.Append('\b');
                        break;
                    case 'f':
                        builder.Append('\f');
                        break;
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 'r':
                        builder.Append('\r');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    case 'u':
                        char unit = ParseHex4();
                        if (char.IsHighSurrogate(unit))
                        {
                            if (position + 1 >= text.Length || text[position] != '\\' || text[position + 1] != 'u')
                            {
                                throw Error("The surrogate pair in string is invalid.");
                            }

                            position += 2;
                            char low = ParseHex4();
                            if (!char.IsLowSurrogate(low))
                            {
                                throw Error("The surrogate pair in string is invalid.");
                            }

                            builder.Append(unit);
                            builder.Append(low);
                        }
                        else if (char.IsLowSurrogate(unit))
                        {
                            throw Error("The surrogate pair in string is invalid.");
                        }
                        else
                        {
                            builder.Append(unit);
                        }

                        break;
                    default:
                        throw Error("Invalid escape character in string.");
                }
            }
        }

        private char ParseHex4()
        {
            if (position + 4 > text.Length ||
                !int.TryParse(text.Substring(position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code))
            {
                throw Error("Incorrect hex digit after \\u escape in string.");
            }

            position += 4;
            return (char)code;
        }

        private JsonNumber ParseNumber()
        {
            int start = position;
            if (Peek() == '-')
            {
                position++;
            }

            if (Peek() == '0')
            {
                position++;
            }
            else if (IsDigit(Peek()))
            {
                SkipDigits();
            }
            else
            {
                throw Error("Invalid value.");
            }

            if (Peek() == '.')
            {
                position++;
                if (!IsDigit(Peek()))
                {
                    throw Error("Missing fraction part in number.");
                }

                SkipDigits();
            }

            if (Peek() == 'e' || Peek() == 'E')
            {
                position++;
                if (Peek() == '+' || Peek() == '-')
                {
                    position++;
                }

                if (!IsDigit(Peek()))
                {
                    throw Error("Missing exponent in number.");
                }

                SkipDigits();
            }

            string number = text.Substring(start, position - start);
            ParseDouble(number);
            return new JsonNumber(number);
        }

        private void SkipDigits()
        {
            while (IsDigit(Peek()))
            {
                position++;
            }
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        private void ExpectLiteral(string literal)
        {
            if (string.CompareOrdinal(text, position, literal, 0, literal.Length) != 0)
            {
                throw Error("Invalid value.");
            }

            position += literal.Length;
        }

        private char Peek()
        {
            return position < text.Length ? text[position] : '\0';
        }

        private void SkipWhitespace()
        {
            while (position < text.Length)
            {
                char c = text[position];
                if (c != ' ' && c != '\t' && c != '\n' && c != '\r')
                {
                    return;
                }

                position++;
            }
        }

        private ArgumentException Error(string message)
        {
            return new ArgumentException($"JSON parse error: {message}");
        }
    }
}
