using System;
using System.Collections.Generic;

// Room types whose walls get a finish of their own, such as tiles in bathrooms, and the wall texture code it uses.
[Serializable]
public class WallFinishRule
{
    public List<string> roomTypeKeywords = new List<string>();
    public string textureCode = string.Empty;

    public WallFinishRule()
    {
    }

    public WallFinishRule(string textureCode, params string[] roomTypeKeywords)
    {
        this.textureCode = textureCode ?? string.Empty;
        this.roomTypeKeywords = new List<string>(roomTypeKeywords ?? Array.Empty<string>());
    }
}

// Which wall finish a room gets, from its type: the first rule with a keyword in the type (or, with no type yet, the
// room name) wins. Rooms that match no rule keep the walls' own material.
public static class WallFinishRules
{
    public static List<WallFinishRule> Defaults()
    {
        return new List<WallFinishRule>
        {
            new WallFinishRule("W007", "욕실", "화장실"),
            new WallFinishRule("W003", "발코니", "실외기실", "세탁실"),
        };
    }

    public static string FinishTextureCode(string roomTypeKey, string roomName, IReadOnlyList<WallFinishRule> rules)
    {
        if (rules == null)
        {
            return string.Empty;
        }

        string label = string.IsNullOrWhiteSpace(roomTypeKey) ? roomName : roomTypeKey;
        for (int i = 0; i < rules.Count; i++)
        {
            WallFinishRule rule = rules[i];
            if (rule != null
                && !string.IsNullOrWhiteSpace(rule.textureCode)
                && BaseboardRules.FindExcludingKeyword(label, rule.roomTypeKeywords) != null)
            {
                return rule.textureCode.Trim();
            }
        }

        return string.Empty;
    }
}
