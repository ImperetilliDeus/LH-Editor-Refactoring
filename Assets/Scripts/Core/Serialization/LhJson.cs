using System;

// JSON text for the work state and the viewer export, identical to what UnityEngine.JsonUtility produces and
// accepts for these DTOs, so desktop and web read and write the same files. LhJsonCompatibilityTests compares
// both serializers in Unity.
public static class LhJson
{
    public static string ToJson(object value, bool prettyPrint)
    {
        return LhJsonWriter.Write(value, prettyPrint);
    }

    public static T FromJson<T>(string json)
    {
        return (T)FromJson(json, typeof(T));
    }

    public static object FromJson(string json, Type type)
    {
        if (type == null)
        {
            throw new ArgumentNullException(nameof(type));
        }

        return LhJsonReader.Read(json, type);
    }
}
