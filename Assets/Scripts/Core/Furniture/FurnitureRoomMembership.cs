using System.Collections.Generic;
using UnityEngine;

// Room footprint tests for furniture. The callers differ on purpose (placement adds the room's placement offset,
// save/export uses the raw boundary, saved-data repair tests the point only); see docs/code-reduction-roadmap.md.
public static class FurnitureRoomMembership
{
    // Boundary vertices moved by the placement offset. Fails for fewer than three vertices.
    public static bool TryBuildFootprint(IReadOnlyList<Vector3> vertices, Vector3 placementOffset, List<Vector3> results)
    {
        results.Clear();
        if (vertices == null || vertices.Count < 3)
        {
            return false;
        }

        for (int i = 0; i < vertices.Count; i++)
        {
            results.Add(vertices[i] + placementOffset);
        }

        return results.Count >= 3;
    }

    // Save/export rule: the whole bounds footprint or the pivot point lies inside.
    public static bool ContainsFurniture(IReadOnlyList<Vector3> footprint, Bounds bounds, Vector3 position)
    {
        return PolygonXZ.ContainsBoundsFootprint(bounds, footprint) || PolygonXZ.ContainsPoint(position, footprint);
    }
}
