// The single place that turns a work state into .lhscene text and back. LhJson writes and reads exactly what
// UnityEngine.JsonUtility did, so existing files keep their bytes.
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
}
