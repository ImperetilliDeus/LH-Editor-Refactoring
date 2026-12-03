using System.Collections.Generic;
using UnityEngine;

public enum WallDrawSnapKind
{
    None,
    // On an existing wall end.
    Vertex,
    // On an existing wall's centre line.
    Wall,
    // Lined up with another wall end along x or z.
    Align,
    // Level or plumb with the line's start.
    Axis,
    Grid,
}

// A dashed guide from a reference point to the snapped point, so the person sees what the point lined up with.
public readonly struct WallSnapGuide
{
    public WallSnapGuide(Vector3 from, Vector3 to)
    {
        From = from;
        To = to;
    }

    public Vector3 From { get; }
    public Vector3 To { get; }
}

public sealed class WallDrawSnapResult
{
    public Vector3 Point;
    public WallDrawSnapKind Kind;
    public readonly List<WallSnapGuide> Guides = new List<WallSnapGuide>();
}

// Where a click lands while drawing walls, snapping without modifier keys (the web drawing tool): an existing wall end
// first, then (with a line start) level or plumb with the start, where that line crosses a wall or lines up with
// another wall end; without the level or plumb line, a wall's centre line and then lining up with wall ends in x and
// z. Everything is searched within radius of the pointer, which the caller sizes in screen pixels so snapping feels
// the same at any zoom. axisLock keeps the point level or plumb with the start whatever else is near. alignOnly
// holds points to line up with but never land on, such as the far ends of the walls on a dragged corner (landing on
// one would shrink that wall to nothing).
public static class WallDrawSnap
{
    // Points this close (world units, 1 mm) count as the same; the line start is never a snap target.
    private const float SamePointTolerance = 0.01f;

    public static WallDrawSnapResult Snap(
        Vector3 raw,
        Vector3? anchor,
        IReadOnlyList<Vector3> vertices,
        IReadOnlyList<WallSnapSegment> walls,
        float radius,
        bool axisLock,
        IReadOnlyList<Vector3> alignOnly = null)
    {
        var result = new WallDrawSnapResult { Point = raw, Kind = WallDrawSnapKind.None };
        IReadOnlyList<Vector3> alignTargets = Combine(vertices, alignOnly);
        float radiusSqr = radius * radius;
        if (!axisLock && TryNearestVertex(raw, vertices, anchor, radiusSqr, out Vector3 vertex))
        {
            result.Point = new Vector3(vertex.x, raw.y, vertex.z);
            result.Kind = WallDrawSnapKind.Vertex;
            return result;
        }

        if (anchor.HasValue)
        {
            Vector3 start = anchor.Value;
            bool horizontal = Mathf.Abs(raw.z - start.z) <= Mathf.Abs(raw.x - start.x);
            float offAxis = horizontal ? Mathf.Abs(raw.z - start.z) : Mathf.Abs(raw.x - start.x);
            if (axisLock || offAxis <= radius)
            {
                Vector3 onAxis = horizontal ? new Vector3(raw.x, raw.y, start.z) : new Vector3(start.x, raw.y, raw.z);
                result.Guides.Add(new WallSnapGuide(start, onAxis));
                if (TryAxisVertex(onAxis, start, horizontal, vertices, radiusSqr, out Vector3 axisVertex))
                {
                    result.Point = new Vector3(axisVertex.x, raw.y, axisVertex.z);
                    result.Kind = WallDrawSnapKind.Vertex;
                    result.Guides[0] = new WallSnapGuide(start, result.Point);
                    return result;
                }

                if (TryAxisCrossing(onAxis, start, horizontal, walls, radius, out Vector3 crossing))
                {
                    result.Point = crossing;
                    result.Kind = WallDrawSnapKind.Wall;
                    result.Guides[0] = new WallSnapGuide(start, crossing);
                    return result;
                }

                if (TryAlign(onAxis, horizontal, start, alignTargets, radius, out Vector3 aligned, out Vector3 reference)
                    && !LandsOn(aligned, alignOnly))
                {
                    result.Point = aligned;
                    result.Kind = WallDrawSnapKind.Align;
                    result.Guides[0] = new WallSnapGuide(start, aligned);
                    result.Guides.Add(new WallSnapGuide(reference, aligned));
                    return result;
                }

                result.Point = onAxis;
                result.Kind = WallDrawSnapKind.Axis;
                return result;
            }
        }

        if (walls != null && walls.Count > 0 && WallSnapRules.TryClosestSegmentPoint(raw, walls, radiusSqr, out Vector3 onWall))
        {
            result.Point = new Vector3(onWall.x, raw.y, onWall.z);
            result.Kind = WallDrawSnapKind.Wall;
            return result;
        }

        Vector3 point = raw;
        bool alignedX = TryAlign(point, true, anchor, alignTargets, radius, out point, out Vector3 referenceX);
        bool alignedZ = TryAlign(point, false, anchor, alignTargets, radius, out point, out Vector3 referenceZ);
        if ((alignedX || alignedZ) && !LandsOn(point, alignOnly))
        {
            result.Point = point;
            result.Kind = WallDrawSnapKind.Align;
            if (alignedX)
            {
                result.Guides.Add(new WallSnapGuide(referenceX, point));
            }

            if (alignedZ)
            {
                result.Guides.Add(new WallSnapGuide(referenceZ, point));
            }
        }

        return result;
    }

    // The nearest wall end other than the line's own start.
    private static bool TryNearestVertex(Vector3 point, IReadOnlyList<Vector3> vertices, Vector3? anchor, float radiusSqr, out Vector3 vertex)
    {
        vertex = Vector3.zero;
        if (vertices == null)
        {
            return false;
        }

        float best = radiusSqr;
        bool found = false;
        foreach (Vector3 candidate in vertices)
        {
            if (anchor.HasValue && SameXZ(candidate, anchor.Value))
            {
                continue;
            }

            float distanceSqr = DistanceSqrXZ(point, candidate);
            if (distanceSqr <= best)
            {
                best = distanceSqr;
                vertex = candidate;
                found = true;
            }
        }

        return found;
    }

    // A wall end lying on the level or plumb line through the start, near the pointer.
    private static bool TryAxisVertex(Vector3 onAxis, Vector3 start, bool horizontal, IReadOnlyList<Vector3> vertices, float radiusSqr, out Vector3 vertex)
    {
        vertex = Vector3.zero;
        if (vertices == null)
        {
            return false;
        }

        float best = radiusSqr;
        bool found = false;
        foreach (Vector3 candidate in vertices)
        {
            float offLine = horizontal ? candidate.z - start.z : candidate.x - start.x;
            if (SameXZ(candidate, start) || Mathf.Abs(offLine) > SamePointTolerance)
            {
                continue;
            }

            float distanceSqr = DistanceSqrXZ(onAxis, candidate);
            if (distanceSqr <= best)
            {
                best = distanceSqr;
                vertex = candidate;
                found = true;
            }
        }

        return found;
    }

    // Where the level or plumb line through the start crosses a wall's centre line, near the pointer.
    private static bool TryAxisCrossing(Vector3 onAxis, Vector3 start, bool horizontal, IReadOnlyList<WallSnapSegment> walls, float radius, out Vector3 crossing)
    {
        crossing = onAxis;
        if (walls == null)
        {
            return false;
        }

        float best = radius;
        bool found = false;
        foreach (WallSnapSegment wall in walls)
        {
            float a = horizontal ? wall.start.z : wall.start.x;
            float b = horizontal ? wall.end.z : wall.end.x;
            float level = horizontal ? start.z : start.x;
            if (Mathf.Abs(b - a) <= SamePointTolerance)
            {
                continue;
            }

            float t = (level - a) / (b - a);
            if (t < 0f || t > 1f)
            {
                continue;
            }

            float along = horizontal
                ? wall.start.x + (wall.end.x - wall.start.x) * t
                : wall.start.z + (wall.end.z - wall.start.z) * t;
            float distance = Mathf.Abs(along - (horizontal ? onAxis.x : onAxis.z));
            if (distance <= best)
            {
                best = distance;
                crossing = horizontal ? new Vector3(along, onAxis.y, start.z) : new Vector3(start.x, onAxis.y, along);
                found = true;
            }
        }

        return found;
    }

    // With alignX, moves the point's x onto the nearest wall end's x within radius (lining up along a horizontal
    // line); otherwise its z. The line's own start does not count.
    private static bool TryAlign(Vector3 point, bool alignX, Vector3? anchor, IReadOnlyList<Vector3> vertices, float radius, out Vector3 aligned, out Vector3 reference)
    {
        aligned = point;
        reference = point;
        if (vertices == null)
        {
            return false;
        }

        float best = radius;
        bool found = false;
        foreach (Vector3 candidate in vertices)
        {
            if (anchor.HasValue && SameXZ(candidate, anchor.Value))
            {
                continue;
            }

            float distance = alignX ? Mathf.Abs(point.x - candidate.x) : Mathf.Abs(point.z - candidate.z);
            if (distance <= best)
            {
                best = distance;
                reference = candidate;
                aligned = alignX ? new Vector3(candidate.x, point.y, point.z) : new Vector3(point.x, point.y, candidate.z);
                found = true;
            }
        }

        return found;
    }

    // Whether lining up put the point right on a point it may only line up with.
    private static bool LandsOn(Vector3 point, IReadOnlyList<Vector3> alignOnly)
    {
        if (alignOnly == null)
        {
            return false;
        }

        foreach (Vector3 candidate in alignOnly)
        {
            if (SameXZ(point, candidate))
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<Vector3> Combine(IReadOnlyList<Vector3> vertices, IReadOnlyList<Vector3> alignOnly)
    {
        if (alignOnly == null || alignOnly.Count == 0)
        {
            return vertices;
        }

        var combined = new List<Vector3>(alignOnly);
        if (vertices != null)
        {
            combined.AddRange(vertices);
        }

        return combined;
    }

    private static bool SameXZ(Vector3 a, Vector3 b)
    {
        return DistanceSqrXZ(a, b) <= SamePointTolerance * SamePointTolerance;
    }

    private static float DistanceSqrXZ(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }
}
