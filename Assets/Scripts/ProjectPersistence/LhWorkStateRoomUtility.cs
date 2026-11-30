using System.Collections.Generic;
using UnityEngine;

// Room-polygon helpers shared by the work-state builder and loader, operating on saved DTOs. The rules live in
// LhWorkStateFurnitureRooms; this adds the room-type catalog lookup and the log line.
internal static class LhWorkStateRoomUtility
{
    public static void NormalizeFurnitureRoomsBySavedPolygons(LhWorkStateDto state, string logTag)
    {
        if (state == null || state.rooms == null || state.furniture == null)
        {
            return;
        }

        LhWorkStateFurnitureRoomFixes fixes = LhWorkStateFurnitureRooms.Normalize(state, ResolveRoomCode);
        Debug.Log(
            $"[{logTag}] furniture room normalization complete: " +
            $"furniture={state.furniture.Count}, roomNameFixes={fixes.RoomNameFixes}, " +
            $"defectCodeFixes={fixes.DefectCodeFixes}, unresolvedFurniture={fixes.UnresolvedFurniture}");
    }

    public static LhWorkRoomDto ResolveFurnitureRoomDto(Vector3 position, string currentRoomName, IReadOnlyList<LhWorkRoomDto> rooms)
    {
        return LhWorkStateFurnitureRooms.ResolveRoom(position, currentRoomName, rooms);
    }

    public static string ResolveRoomCode(LhWorkRoomDto room)
    {
        return room != null ? RoomCodeResolver.Resolve(room.roomCode, room.roomTypeKey) : string.Empty;
    }
}
