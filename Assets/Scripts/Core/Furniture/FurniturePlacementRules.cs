using System;
using System.Collections.Generic;
using UnityEngine;

// What placing and editing a piece of furniture decides, shared by the editor's placement tool and the web edit
// session: the install locations offered, a new piece's scale and position, the room it belongs to, whether the
// placement is allowed, and the room code its defects carry. The arithmetic itself is FurniturePlacementMath's.
public static class FurniturePlacementRules
{
    public const string WallLocationCode = "2";
    public const string CeilingLocationCode = "1";
    public const string FloorLocationCode = "3";

    // The install locations the defect panel offers, in its order.
    public static LhDefectLocationCodeOption[] LocationOptions()
    {
        return new[]
        {
            new LhDefectLocationCodeOption { code = WallLocationCode, displayName = "벽" },
            new LhDefectLocationCodeOption { code = CeilingLocationCode, displayName = "천장" },
            new LhDefectLocationCodeOption { code = FloorLocationCode, displayName = "바닥" },
        };
    }

    // The location the panel shows: the current one when it is offered, else the first option.
    public static string InitialLocation(string currentLocation)
    {
        LhDefectLocationCodeOption[] options = LocationOptions();
        for (int i = 0; i < options.Length; i++)
        {
            if (string.Equals(options[i].code, currentLocation, StringComparison.Ordinal))
            {
                return currentLocation;
            }
        }

        return options[0].code;
    }

    // A new piece takes the prefab's own scale times the catalog multiplier; a multiplier of about 1 leaves it.
    public static Vector3 ScaleForNewPiece(Vector3 rootScale, float scaleMultiplier)
    {
        return Mathf.Approximately(scaleMultiplier, 1f) ? rootScale : rootScale * scaleMultiplier;
    }

    // Where the pivot goes for a pointer on the floor: the pointer plus the catalog offset, on the grid if it is on.
    // The height is settled afterwards by resting the bounds on the floor (FurniturePlacementMath.RestOnSurfaceY).
    public static Vector3 PlacementPosition(Vector3 pointerPoint, Vector3 placementOffset, bool snapToGrid, float gridSize)
    {
        return FurniturePlacementMath.SnapToGrid(pointerPoint + placementOffset, snapToGrid, gridSize);
    }

    // The height the bounds rest on: the floor under the pointer, the tool's offset and the catalog offset.
    public static float SurfaceY(float floorY, float placementYOffset, Vector3 placementOffset)
    {
        return floorY + placementYOffset + placementOffset.y;
    }

    // While placing, the room under the pointer wins over the room the bounds fall in.
    public static T PlacementRoom<T>(T pointerRoom, T boundsRoom) where T : class
    {
        return pointerRoom ?? boundsRoom;
    }

    // On commit, the room the shared membership rule gives, else the room the preview showed.
    public static T CommitRoom<T>(T resolvedRoom, T previewRoom) where T : class
    {
        return resolvedRoom ?? previewRoom;
    }

    // A placement needs a floor under the pointer, a room, and nothing in the way.
    public static bool IsValidPlacement(bool hasSurface, bool hasRoom, bool overlaps)
    {
        return hasSurface && hasRoom && !overlaps;
    }

    // The defects with the room's code as their maintenance code; unchanged when the room has no code.
    public static List<FurnitureDefectCatalogEntry> DefectsForRoom(IReadOnlyList<FurnitureDefectCatalogEntry> defects, string roomCode)
    {
        if (defects == null || string.IsNullOrWhiteSpace(roomCode))
        {
            return null;
        }

        return FurnitureDefects.WithRoomCode(defects, roomCode);
    }
}
