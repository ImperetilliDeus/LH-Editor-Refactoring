using System;
using System.Collections;
using System.Reflection;
using System.Text;

// Writes the text JsonUtility.ToJson writes. Null strings are written as "", null lists and arrays as [], and
// null objects as a freshly constructed instance, because Unity's serializer has no null for these.
internal sealed class LhJsonWriter
{
    private const int MaxDepth = 64;
    private const string Indent = "    ";
    private const char ReplacementCharacter = (char)0xFFFD;

    private readonly StringBuilder builder = new StringBuilder();
    private readonly bool prettyPrint;
    private int depth;

    private LhJsonWriter(bool prettyPrint)
    {
        this.prettyPrint = prettyPrint;
    }

    public static string Write(object value, bool prettyPrint)
    {
        if (value == null)
        {
            return string.Empty;
        }

        Type type = value.GetType();
        if (!JsonSerializableFields.IsSerializableObject(type))
        {
            throw new ArgumentException($"{type.Name} is not a [Serializable] class or struct.");
        }

        var writer = new LhJsonWriter(prettyPrint);
        writer.WriteObject(value);
        return writer.builder.ToString();
    }

    private void WriteObject(object value)
    {
        if (++depth > MaxDepth)
        {
            throw new InvalidOperationException("JSON nesting is too deep; the type graph probably refers to itself.");
        }

        FieldInfo[] fields = JsonSerializableFields.Get(value.GetType());
        builder.Append('{');
        for (int i = 0; i < fields.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            NewLine();
            WriteString(fields[i].Name);
            builder.Append(prettyPrint ? ": " : ":");
            WriteValue(fields[i].FieldType, fields[i].GetValue(value));
        }

        depth--;
        if (fields.Length > 0)
        {
            NewLine();
        }

        builder.Append('}');
    }

    private void WriteValue(Type type, object value)
    {
        if (type == typeof(string))
        {
            WriteString((string)value ?? string.Empty);
        }
        else if (type == typeof(float))
        {
            JsonNumberFormat.AppendFloat(builder, (float)value);
        }
        else if (type == typeof(double))
        {
            JsonNumberFormat.AppendDouble(builder, (double)value);
        }
        else if (type == typeof(bool))
        {
            builder.Append((bool)value ? "true" : "false");
        }
        else if (type.IsEnum)
        {
            WriteInteger(Enum.GetUnderlyingType(type), value);
        }
        else if (type.IsPrimitive)
        {
            WriteInteger(type, value);
        }
        else if (type.IsArray || JsonSerializableFields.IsList(type))
        {
            WriteArray(JsonSerializableFields.GetElementType(type), (IList)value);
        }
        else
        {
            WriteObject(value ?? Activator.CreateInstance(type, true));
        }
    }

    private void WriteInteger(Type type, object value)
    {
        if (type == typeof(ulong) || type == typeof(uint) || type == typeof(ushort) || type == typeof(byte) || type == typeof(char))
        {
            JsonNumberFormat.AppendInteger(builder, Convert.ToUInt64(value));
        }
        else
        {
            JsonNumberFormat.AppendInteger(builder, Convert.ToInt64(value));
        }
    }

    private void WriteArray(Type elementType, IList values)
    {
        builder.Append('[');
        int count = values != null ? values.Count : 0;
        depth++;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            NewLine();
            WriteValue(elementType, values[i]);
        }

        depth--;
        if (count > 0)
        {
            NewLine();
        }

        builder.Append(']');
    }

    private void NewLine()
    {
        if (!prettyPrint)
        {
            return;
        }

        builder.Append('\n');
        for (int i = 0; i < depth; i++)
        {
            builder.Append(Indent);
        }
    }

    // JsonUtility hands strings to the native side as UTF-8: a NUL ends the string, a high surrogate always
    // consumes the next code unit, and a broken pair becomes U+FFFD.
    private void WriteString(string value)
    {
        builder.Append('"');
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c == '\0')
            {
                break;
            }

            if (char.IsHighSurrogate(c))
            {
                if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    builder.Append(c);
                    builder.Append(value[i + 1]);
                }
                else
                {
                    builder.Append(ReplacementCharacter);
                }

                i++;
                continue;
            }

            if (char.IsLowSurrogate(c))
            {
                builder.Append(ReplacementCharacter);
                continue;
            }

            switch (c)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\b':
                    builder.Append("\\b");
                    break;
                case '\f':
                    builder.Append("\\f");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (c < 0x20)
                    {
                        builder.Append("\\u00");
                        builder.Append(((int)c).ToString("X2"));
                    }
                    else
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        builder.Append('"');
    }
}
