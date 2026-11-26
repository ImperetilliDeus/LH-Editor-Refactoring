using UnityEngine;

// The single place that turns a work state into .lhscene text and back, so the serializer can change in one spot.
public static class LhWorkStateJson
{
    public static string ToJson(LhWorkStateDto state, bool prettyPrint)
    {
        return JsonUtility.ToJson(state, prettyPrint);
    }

    public static LhWorkStateDto FromJson(string json)
    {
        return JsonUtility.FromJson<LhWorkStateDto>(json);
    }
}
