using System.IO;

// The single place that turns a work state into .lhscene text and back. LhJson writes and reads exactly what
// UnityEngine.JsonUtility did, and LhJsonText stores it as UTF-8 with a byte order mark, so existing files keep
// their bytes.
public static class LhWorkStateJson
{
    public static string ToJson(LhWorkStateDto state, bool prettyPrint)
    {
        return LhJson.ToJson(state, prettyPrint);
    }

    public static LhWorkStateDto FromJson(string json)
    {
        return LhJson.FromJson<LhWorkStateDto>(json);
    }

    public static void Write(Stream stream, LhWorkStateDto state, bool prettyPrint)
    {
        LhJsonText.Write(stream, ToJson(state, prettyPrint));
    }

    public static LhWorkStateDto Read(Stream stream)
    {
        return FromJson(LhJsonText.Read(stream));
    }
}
