using System.Collections.Generic;
using UnityEngine;

// Whether a piece of furniture stands in a room: placement, save, load and export all use this on the room's
// boundary vertices (the placement offset only lifts the floor and is not part of the outline). Saved data has no
// bounds, so repairing a loaded file tests the point only (LhWorkStateFurnitureRooms).
public static class FurnitureRoomMembership
{
    // The whole bounds footprint or the pivot point lies inside.
    public static bool ContainsFurniture(IReadOnlyList<Vector3> footprint, Bounds bounds, Vector3 position)
    {
        return PolygonXZ.ContainsBoundsFootprint(bounds, footprint) || PolygonXZ.ContainsPoint(position, footprint);
    }
}
