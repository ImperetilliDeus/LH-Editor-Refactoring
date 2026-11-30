using System.Collections.Generic;
using UnityEngine;

// A room's editable labels, as the room panel shows them.
public struct RoomMetadata
{
    public string Name;
    public string TypeKey;
    public string RoomCode;
    public string NativeCode;
    public string FloorTextureCode;
    public string CeilingTextureCode;
}

// What drawing, picking, moving and relabelling a hand-drawn room does, shared by the editor's room tools and the
// web edit session. Polygon checks are RoomPolygonValidationUtility's and PolygonUtility's.
public static class RoomEditRules
{
    public const float MinimumArea = 0.0001f;
    public const float EquivalentPolygonEpsilon = 0.01f;

    // A drawn outline made ready for a room: cleaned up and checked. equivalentIndex is the first existing outline
    // that is the same polygon (the editor then selects that room instead of adding one), or -1.
    public static bool TryPreparePolygon(
        IReadOnlyList<Vector3> vertices,
        float minimumEdgeLength,
        IReadOnlyList<IReadOnlyList<Vector3>> existingPolygons,
        out List<Vector3> sanitized,
        out int equivalentIndex)
    {
        equivalentIndex = -1;
        sanitized = PolygonUtility.CreateSanitizedPolygonCopy(vertices);
        if (!RoomPolygonValidationUtility.IsValidPolygon(sanitized, minimumEdgeLength, MinimumArea))
        {
            return false;
        }

        if (existingPolygons != null)
        {
            for (int i = 0; i < existingPolygons.Count; i++)
            {
                if (existingPolygons[i] != null && PolygonUtility.ArePolygonsEquivalent(existingPolygons[i], sanitized, EquivalentPolygonEpsilon))
                {
                    equivalentIndex = i;
                    break;
                }
            }
        }

        return true;
    }

    // While drawing: a click within closeDistance of the first point closes an outline of three or more points.
    public static bool ShouldClosePolygon(IReadOnlyList<Vector3> draft, Vector3 point, float closeDistance)
    {
        if (draft == null || draft.Count < 3)
        {
            return false;
        }

        Vector3 delta = point - draft[0];
        delta.y = 0f;
        return delta.sqrMagnitude <= closeDistance * closeDistance;
    }

    // While drawing: a click closer than the minimum edge to the last point adds nothing.
    public static bool CanAppendVertex(IReadOnlyList<Vector3> draft, Vector3 point, float minimumEdgeLength)
    {
        if (draft == null || draft.Count == 0)
        {
            return true;
        }

        Vector3 delta = point - draft[draft.Count - 1];
        delta.y = 0f;
        return delta.sqrMagnitude >= minimumEdgeLength * minimumEdgeLength;
    }

    // The room a click picks: of the outlines holding the point, the one with the smallest area; -1 for none.
    public static int PickRoom(Vector3 point, IReadOnlyList<IReadOnlyList<Vector3>> polygons)
    {
        int best = -1;
        float bestArea = float.MaxValue;
        if (polygons == null)
        {
            return best;
        }

        for (int i = 0; i < polygons.Count; i++)
        {
            IReadOnlyList<Vector3> polygon = polygons[i];
            if (polygon == null || polygon.Count < 3 || !RoomCreateGeometryService.IsPointInsidePolygonXZ(point, polygon))
            {
                continue;
            }

            float area = Mathf.Abs(PolygonXZ.SignedArea(polygon));
            if (area >= bestArea)
            {
                continue;
            }

            bestArea = area;
            best = i;
        }

        return best;
    }

    // A dragged room: every corner moves by the flat offset between where the drag started and where it is now.
    public static List<Vector3> Translate(IReadOnlyList<Vector3> vertices, Vector3 dragStart, Vector3 dragPoint)
    {
        Vector3 delta = dragPoint - dragStart;
        delta.y = 0f;
        var moved = new List<Vector3>(vertices.Count);
        for (int i = 0; i < vertices.Count; i++)
        {
            moved.Add(vertices[i] + delta);
        }

        return moved;
    }

    // A dragged corner; false (and nothing to apply) when the outline would no longer be a valid room.
    public static bool TryMoveVertex(
        IReadOnlyList<Vector3> vertices,
        int index,
        Vector3 point,
        float minimumEdgeLength,
        out List<Vector3> moved)
    {
        moved = new List<Vector3>(vertices);
        if (index >= 0 && index < moved.Count)
        {
            moved[index] = point;
        }

        if (moved.Count < 3 || !RoomPolygonValidationUtility.IsValidPolygon(moved, minimumEdgeLength, MinimumArea))
        {
            moved = null;
            return false;
        }

        return true;
    }

    // Choosing a room type writes that type's code over the room code; an unknown type keeps the code.
    public static string CodeAfterTypeChange(string currentCode, bool typeFound, int typeCode)
    {
        return typeFound ? typeCode.ToString() : currentCode;
    }

    // RoomManager.UpdateRoomMetadata: a null code keeps the current one, a missing name or type becomes empty, and
    // a blank texture code falls back to the default.
    public static RoomMetadata ResolveMetadata(
        RoomMetadata current,
        string name,
        string typeKey,
        string roomCode,
        string nativeCode,
        string floorTextureCode,
        string ceilingTextureCode,
        string defaultFloorTextureCode,
        string defaultCeilingTextureCode)
    {
        return new RoomMetadata
        {
            Name = name ?? string.Empty,
            TypeKey = typeKey ?? string.Empty,
            RoomCode = roomCode ?? current.RoomCode ?? string.Empty,
            NativeCode = nativeCode ?? current.NativeCode ?? string.Empty,
            FloorTextureCode = RoomTextureCodes.Effective(floorTextureCode ?? current.FloorTextureCode, defaultFloorTextureCode),
            CeilingTextureCode = RoomTextureCodes.Effective(ceilingTextureCode ?? current.CeilingTextureCode, defaultCeilingTextureCode),
        };
    }

    // The two faces of a wall line, half its thickness to either side; the line itself when it has no thickness.
    public static void AddWallFaceSegments(WallSnapSegment centerLine, float halfThickness, Vector3 right, List<WallSnapSegment> segments)
    {
        if (halfThickness <= 0.0001f)
        {
            segments.Add(centerLine);
            return;
        }

        Vector3 faceOffset = right * halfThickness;
        segments.Add(new WallSnapSegment { start = centerLine.start + faceOffset, end = centerLine.end + faceOffset });
        segments.Add(new WallSnapSegment { start = centerLine.start - faceOffset, end = centerLine.end - faceOffset });
    }

    // A room corner dragged with Shift lands on the closest wall face. The editor's distance limit never applies
    // (any face counts once one exists); kept as it is, see docs/code-reduction-roadmap.md section 8.
    public static bool TryClosestWallFacePoint(Vector3 point, IReadOnlyList<WallSnapSegment> segments, float snapDistance, out Vector3 snapPoint)
    {
        snapPoint = Vector3.zero;
        if (segments == null || segments.Count == 0)
        {
            return false;
        }

        float closestDistanceSqr = float.MaxValue;
        bool found = false;
        for (int i = 0; i < segments.Count; i++)
        {
            Vector3 candidate = SegmentXZ.ClosestPoint(point, segments[i].start, segments[i].end);
            float dx = point.x - candidate.x;
            float dz = point.z - candidate.z;
            float distanceSqr = dx * dx + dz * dz;
            if (distanceSqr >= closestDistanceSqr)
            {
                continue;
            }

            closestDistanceSqr = distanceSqr;
            snapPoint = candidate;
            found = true;
        }

        if (!found)
        {
            return false;
        }

        if (snapDistance > 0f)
        {
            return closestDistanceSqr <= snapDistance * snapDistance || segments.Count > 0;
        }

        return true;
    }
}
