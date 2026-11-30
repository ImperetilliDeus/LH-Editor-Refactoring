using System;
using System.Collections.Generic;
using UnityEngine;

public struct LhWorkStateFurnitureRoomFixes
{
    public int RoomNameFixes;
    public int DefectCodeFixes;
    public int UnresolvedFurniture;
}

// Re-checks which saved room each placed piece of furniture stands in, using the saved room outlines, and
// rewrites its room name and defect room codes to match. Saving and loading both run it.
public static class LhWorkStateFurnitureRooms
{
    // resolveRoomCode turns a saved room into its room code (an explicit code, else its room type's code).
    public static LhWorkStateFurnitureRoomFixes Normalize(LhWorkStateDto state, Func<LhWorkRoomDto, string> resolveRoomCode)
    {
        var fixes = new LhWorkStateFurnitureRoomFixes();
        if (state == null || state.rooms == null || state.furniture == null)
        {
            return fixes;
        }

        for (int i = 0; i < state.furniture.Count; i++)
        {
            LhWorkFurnitureDto furniture = state.furniture[i];
            if (furniture == null || !furniture.isPlaced)
            {
                continue;
            }

            LhWorkRoomDto room = ResolveRoom(furniture.position.ToVector3(), furniture.roomName, state.rooms);
            if (room == null)
            {
                fixes.UnresolvedFurniture++;
                continue;
            }

            string roomName = room.name ?? string.Empty;
            if (!string.Equals(furniture.roomName ?? string.Empty, roomName, StringComparison.Ordinal))
            {
                fixes.RoomNameFixes++;
                furniture.roomName = roomName;
            }

            string roomCode = resolveRoomCode != null ? resolveRoomCode(room) : string.Empty;
            if (string.IsNullOrWhiteSpace(roomCode) || furniture.defects == null)
            {
                continue;
            }

            for (int defectIndex = 0; defectIndex < furniture.defects.Count; defectIndex++)
            {
                LhWorkFurnitureDefectDto defect = furniture.defects[defectIndex];
                if (defect != null && !string.Equals(defect.mntnCd ?? string.Empty, roomCode, StringComparison.Ordinal))
                {
                    fixes.DefectCodeFixes++;
                    defect.mntnCd = roomCode;
                }
            }
        }

        return fixes;
    }

    // Same rule as FurnitureRoomResolver, applied to saved data: the saved room wins while it still contains
    // the furniture, otherwise the first containing room. Saved furniture has no bounds, so only the position is tested.
    public static LhWorkRoomDto ResolveRoom(Vector3 position, string currentRoomName, IReadOnlyList<LhWorkRoomDto> rooms)
    {
        if (!string.IsNullOrEmpty(currentRoomName))
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                LhWorkRoomDto room = rooms[i];
                if (room != null &&
                    string.Equals(room.name ?? string.Empty, currentRoomName, StringComparison.Ordinal) &&
                    ContainsPoint(room.boundaryVertices, position))
                {
                    return room;
                }
            }
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            LhWorkRoomDto room = rooms[i];
            if (room != null && ContainsPoint(room.boundaryVertices, position))
            {
                return room;
            }
        }

        return null;
    }

    private static bool ContainsPoint(IReadOnlyList<LhWorkVector3Dto> vertices, Vector3 point)
    {
        if (vertices == null || vertices.Count < 3)
        {
            return false;
        }

        var polygon = new List<Vector3>(vertices.Count);
        for (int i = 0; i < vertices.Count; i++)
        {
            polygon.Add(vertices[i].ToVector3());
        }

        return PolygonXZ.ContainsPoint(point, polygon);
    }
}
