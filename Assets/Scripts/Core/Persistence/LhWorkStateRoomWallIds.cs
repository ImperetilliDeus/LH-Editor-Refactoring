using System.Collections.Generic;

// How a saved room follows walls that were replaced by others (a wall split at a point, or a container and its
// neighbour repartitioned), as Room.ReplaceWallReferences does in the editor: a room that used a removed wall uses
// the walls that replace it instead, in its wall ids and, when walls are chosen by hand, its manual selection; a
// removed wall excluded from baseboards hands the exclusion to its replacements.
public static class LhWorkStateRoomWallIds
{
    public static void Replace(List<LhWorkRoomDto> rooms, IReadOnlyCollection<string> removedIds, IReadOnlyList<string> addedIds)
    {
        if (rooms == null)
        {
            return;
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            Replace(rooms[i], removedIds, addedIds);
        }
    }

    public static void Replace(LhWorkRoomDto room, IReadOnlyCollection<string> removedIds, IReadOnlyList<string> addedIds)
    {
        if (room == null || removedIds == null || removedIds.Count == 0)
        {
            return;
        }

        room.wallIds ??= new List<string>();
        room.manualWallIds ??= new List<string>();
        room.baseboardExcludedWallIds ??= new List<string>();

        bool usedInWallIds = ContainsAny(room.wallIds, removedIds);
        bool usedByRoom = usedInWallIds || ContainsAny(room.manualWallSelectionEnabled ? room.manualWallIds : room.wallIds, removedIds);
        if (usedInWallIds)
        {
            RoomData.ReplaceWallIds(room.wallIds, removedIds, addedIds, true);
        }

        if (usedByRoom && room.manualWallSelectionEnabled)
        {
            RoomData.ReplaceWallIds(room.manualWallIds, removedIds, addedIds, false);
        }

        RoomData.ReplaceWallIds(room.baseboardExcludedWallIds, removedIds, addedIds, true);
    }

    private static bool ContainsAny(List<string> ids, IReadOnlyCollection<string> removedIds)
    {
        foreach (string removed in removedIds)
        {
            if (!string.IsNullOrWhiteSpace(removed) && ids.Contains(removed))
            {
                return true;
            }
        }

        return false;
    }
}
