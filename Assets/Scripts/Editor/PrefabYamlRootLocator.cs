using System.Text.RegularExpressions;

// Finds the root GameObject of a prefab saved as text YAML without loading it in Unity,
// so viewer-project copies can be referenced by the right local file id.
public static class PrefabYamlRootLocator
{
    // YAML document order is not guaranteed, so the first GameObject is often a child part.
    // The root is the GameObject whose Transform has no parent.
    public static bool TryFindRootGameObjectFileId(string prefabText, out long fileId)
    {
        fileId = 0L;
        if (string.IsNullOrEmpty(prefabText))
        {
            return false;
        }

        MatchCollection transforms = Regex.Matches(
            prefabText,
            @"(?ms)^--- !u!(?:4|224) &-?\d+\r?\n(?:Rect)?Transform:.*?(?=^--- |\z)");
        foreach (Match transform in transforms)
        {
            if (!Regex.IsMatch(transform.Value, @"(?m)^\s*m_Father: \{fileID: 0\}"))
            {
                continue;
            }

            Match gameObjectMatch = Regex.Match(transform.Value, @"(?m)^\s*m_GameObject: \{fileID: (?<fileId>-?\d+)\}");
            if (gameObjectMatch.Success &&
                long.TryParse(gameObjectMatch.Groups["fileId"].Value, out fileId))
            {
                return true;
            }
        }

        fileId = 0L;
        return false;
    }
}
