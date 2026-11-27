using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// Which fields JsonUtility serializes, and in what order: public or [SerializeField] instance fields that are
// not [NonSerialized], readonly or const, base class first, each class in declaration order. Fields whose type
// JsonUtility would skip are skipped as well.
internal static class JsonSerializableFields
{
    private static readonly Dictionary<Type, FieldInfo[]> Cache = new Dictionary<Type, FieldInfo[]>();

    public static FieldInfo[] Get(Type type)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(type, out FieldInfo[] cached))
            {
                return cached;
            }

            var hierarchy = new List<Type>();
            for (Type current = type; current != null && current != typeof(object) && current != typeof(ValueType); current = current.BaseType)
            {
                hierarchy.Insert(0, current);
            }

            var fields = new List<FieldInfo>();
            foreach (Type declaring in hierarchy)
            {
                foreach (FieldInfo field in declaring.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (IsSerialized(field))
                    {
                        fields.Add(field);
                    }
                }
            }

            FieldInfo[] result = fields.ToArray();
            Cache[type] = result;
            return result;
        }
    }

    public static bool IsSerializableObject(Type type)
    {
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type.IsArray || IsList(type))
        {
            return false;
        }

        return (type.IsClass || type.IsValueType) && type.IsDefined(typeof(SerializableAttribute), false);
    }

    public static bool IsList(Type type)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>);
    }

    public static Type GetElementType(Type collectionType)
    {
        return collectionType.IsArray ? collectionType.GetElementType() : collectionType.GetGenericArguments()[0];
    }

    public static bool IsSupported(Type type)
    {
        if (IsValue(type))
        {
            return true;
        }

        if (type.IsArray || IsList(type))
        {
            Type element = GetElementType(type);
            return IsValue(element) || IsSerializableObject(element);
        }

        return IsSerializableObject(type);
    }

    public static bool IsValue(Type type)
    {
        return type.IsPrimitive || type.IsEnum || type == typeof(string);
    }

    private static bool IsSerialized(FieldInfo field)
    {
        if (field.IsStatic || field.IsLiteral || field.IsInitOnly || field.IsNotSerialized)
        {
            return false;
        }

        if (!field.IsPublic && !field.IsDefined(typeof(SerializeField), false))
        {
            return false;
        }

        if (field.FieldType.Namespace != null && field.FieldType.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal))
        {
            throw new NotSupportedException($"Field '{field.DeclaringType?.Name}.{field.Name}' has Unity type {field.FieldType.Name}; JSON DTOs must use plain fields.");
        }

        return IsSupported(field.FieldType);
    }
}
