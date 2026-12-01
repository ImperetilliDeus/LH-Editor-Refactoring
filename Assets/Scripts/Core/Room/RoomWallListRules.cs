using System.Collections.Generic;

// The room wall list: one row per logical wall (an opening container's persistent id and its segment ids, or a
// standalone wall's id). A row is in the room when any of its ids is, and has a baseboard unless any of its ids is
// excluded.
public static class RoomWallListRules
{
    public static bool IsMember(ICollection<string> roomWallIds, IReadOnlyList<string> rowIds)
    {
        if (roomWallIds == null || roomWallIds.Count == 0 || rowIds == null)
        {
            return false;
        }

        for (int i = 0; i < rowIds.Count; i++)
        {
            if (roomWallIds.Contains(rowIds[i]))
            {
                return true;
            }
        }

        return false;
    }

    // Adds or removes every id of the row; a list never gets the same id twice.
    public static void ToggleMember(ICollection<string> roomWallIds, IReadOnlyList<string> rowIds, bool isMember)
    {
        if (roomWallIds == null || rowIds == null)
        {
            return;
        }

        for (int i = 0; i < rowIds.Count; i++)
        {
            string wallId = rowIds[i];
            if (string.IsNullOrWhiteSpace(wallId))
            {
                continue;
            }

            if (!isMember)
            {
                roomWallIds.Remove(wallId);
            }
            else if (!roomWallIds.Contains(wallId))
            {
                roomWallIds.Add(wallId);
            }
        }
    }

    public static bool HasBaseboard(ICollection<string> excludedWallIds, IReadOnlyList<string> rowIds)
    {
        return !IsMember(excludedWallIds, rowIds);
    }

    // The room's exclusions after switching the row's baseboard: every id of the row leaves the list, and switching
    // it off adds the row's first id, the container's persistent id or the standalone wall's id, which stays stable
    // when an opening rebuilds the container's segments.
    public static List<string> ToggledExclusions(IReadOnlyList<string> excludedWallIds, IReadOnlyList<string> rowIds, bool hasBaseboard)
    {
        var next = new List<string>();
        if (excludedWallIds != null)
        {
            for (int i = 0; i < excludedWallIds.Count; i++)
            {
                if (rowIds == null || !Contains(rowIds, excludedWallIds[i]))
                {
                    next.Add(excludedWallIds[i]);
                }
            }
        }

        if (!hasBaseboard && rowIds != null && rowIds.Count > 0)
        {
            next.Add(rowIds[0]);
        }

        return next;
    }

    // How many of the other rooms hold any id of the row.
    public static int CountRoomsHolding(IEnumerable<IReadOnlyList<string>> roomsWallIds, IReadOnlyList<string> rowIds)
    {
        if (roomsWallIds == null || rowIds == null || rowIds.Count == 0)
        {
            return 0;
        }

        int count = 0;
        foreach (IReadOnlyList<string> roomIds in roomsWallIds)
        {
            if (roomIds == null || roomIds.Count == 0)
            {
                continue;
            }

            for (int i = 0; i < rowIds.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(rowIds[i]) && Contains(roomIds, rowIds[i]))
                {
                    count++;
                    break;
                }
            }
        }

        return count;
    }

    private static bool Contains(IReadOnlyList<string> ids, string candidate)
    {
        for (int i = 0; i < ids.Count; i++)
        {
            if (ids[i] == candidate)
            {
                return true;
            }
        }

        return false;
    }
}
