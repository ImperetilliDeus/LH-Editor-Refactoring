using System;
using System.Collections.Generic;
using UnityEngine;

// Which rooms get baseboards and which parts of a wall stay bare, shared by the editor's baseboard settings and
// input collector and by the web editing session.
public static class BaseboardRules
{
    public static bool IsRoomEligible(BaseboardMode mode, string roomTypeKey, IReadOnlyList<string> excludedKeywords)
    {
        if (BaseboardMode.ForceOn == mode)
        {
            return true;
        }

        if (BaseboardMode.ForceOff == mode)
        {
            return false;
        }

        // A room whose type has not been chosen yet stays bare until someone types it.
        if (string.IsNullOrWhiteSpace(roomTypeKey))
        {
            return false;
        }

        return FindExcludingKeyword(roomTypeKey, excludedKeywords) == null;
    }

    // Returns the first keyword the room type name contains, or null when none does.
    // An entrance gets threshold stones. The room type decides; a room with no type yet is judged by its name.
    public static bool IsEntrance(string roomTypeKey, string roomName, IReadOnlyList<string> entranceKeywords)
    {
        return MatchesRoomLabel(roomTypeKey, roomName, entranceKeywords);
    }

    // A room such as a bathroom gets a door sill under each of its doors, judged like an entrance.
    public static bool HasDoorSill(string roomTypeKey, string roomName, IReadOnlyList<string> doorSillKeywords)
    {
        return MatchesRoomLabel(roomTypeKey, roomName, doorSillKeywords);
    }

    private static bool MatchesRoomLabel(string roomTypeKey, string roomName, IReadOnlyList<string> keywords)
    {
        string label = string.IsNullOrWhiteSpace(roomTypeKey) ? roomName : roomTypeKey;
        return FindExcludingKeyword(label, keywords) != null;
    }

    // The span a door fills along the wall (x = from, y = to, as distances from the wall start).
    public static Vector2 DoorSpan(float centerDistance, float width)
    {
        return CutSpan(centerDistance, width, 0f);
    }

    public static string FindExcludingKeyword(string roomTypeKey, IReadOnlyList<string> excludedKeywords)
    {
        if (string.IsNullOrWhiteSpace(roomTypeKey) || excludedKeywords == null)
        {
            return null;
        }

        for (int i = 0; i < excludedKeywords.Count; i++)
        {
            string keyword = excludedKeywords[i];
            if (!string.IsNullOrWhiteSpace(keyword)
                && roomTypeKey.IndexOf(keyword.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return keyword.Trim();
            }
        }

        return null;
    }

    // A door always cuts the baseboard; a window does when its sill is below the baseboard top.
    public static bool ShouldCutOpening(bool isDoor, float openingBottomY, float wallBottomY, float baseboardHeight)
    {
        return isDoor || openingBottomY - wallBottomY < baseboardHeight;
    }

    // The bare span along the wall (x = from, y = to, as distances from the wall start) for an opening.
    public static Vector2 CutSpan(float centerDistance, float width, float doorCutMargin)
    {
        float halfWidth = width * 0.5f + Mathf.Max(0f, doorCutMargin);
        return new Vector2(centerDistance - halfWidth, centerDistance + halfWidth);
    }
}
