using System;
using System.Collections.Generic;
using UnityEngine;

// A wall line a point can snap onto.
public struct WallSnapSegment
{
    public Vector3 start;
    public Vector3 end;
}

// Snap settings; SampleScene's SnapManager holds the editor's values.
public struct WallSnapSettings
{
    public float GridSize;
    public float HandleDragGridSize;
    public float HandleSnapDistance;
    public float WallSegmentSnapDistance;
    public bool EnableHandleSnap;
    public bool EnableWallSegmentSnap;
    public bool PreferWallSegmentSnap;
}

// Which snaps the pressed modifier keys turn on, already resolved by the caller.
public struct WallSnapModifiers
{
    // Wall drawing grid snap (Alt in the editor).
    public bool Grid;
    // Handle drag grid snap.
    public bool HandleDragGrid;
    // Axis lock against the anchor (Shift).
    public bool Axis;
    // Snapping to vertices and wall lines while dragging (Ctrl); wall drawing also needs it for vertices.
    public bool Handle;
}

public struct WallSnapResult
{
    public Vector3 Point;
    public bool ByWallSegment;
    public bool ByHandlePoint;
}

// Where a drawn or dragged wall point snaps to (SnapManager's rules). Vertex candidates are compared by XZ
// distance unless the caller supplies its own finder (the editor can measure in screen pixels).
public static class WallSnapRules
{
    // Finds the vertex candidate to snap to; metric compares two points when a vertex and a wall line both qualify.
    public delegate bool PointSnapFinder(Vector3 current, IReadOnlyList<Vector3> candidates, float maxDistanceSqr, out Vector3 snap);

    public static Vector3 ApplyGrid(Vector3 point, float size)
    {
        point.x = Mathf.Round(point.x / size) * size;
        point.z = Mathf.Round(point.z / size) * size;
        return point;
    }

    // Keeps whichever of the X or Z offset from the anchor is larger and drops the other.
    public static Vector3 ApplyAxisLock(Vector3 rawPoint, Vector3 anchorPoint)
    {
        Vector3 snapped = rawPoint;
        Vector3 delta = rawPoint - anchorPoint;
        if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.z))
        {
            snapped.z = anchorPoint.z;
        }
        else
        {
            snapped.x = anchorPoint.x;
        }

        return snapped;
    }

    // Axis lock, then grid: what every snap starts from.
    public static Vector3 BasePoint(Vector3 rawPoint, Vector3 anchorPoint, bool axis, bool grid, float gridSize)
    {
        Vector3 snapped = axis ? ApplyAxisLock(rawPoint, anchorPoint) : rawPoint;
        return grid ? ApplyGrid(snapped, gridSize) : snapped;
    }

    // A point while drawing a wall: grid wins outright; otherwise the nearest wall line, or with the handle
    // modifier the nearest vertex, with the wall line preferred when both qualify.
    public static WallSnapResult SnapWallDrawPoint(
        Vector3 rawPoint,
        Vector3 anchorPoint,
        WallSnapModifiers modifiers,
        WallSnapSettings settings,
        IReadOnlyList<Vector3> vertexCandidates,
        IReadOnlyList<WallSnapSegment> segmentCandidates,
        PointSnapFinder findPointSnap = null,
        Func<Vector3, Vector3, float> metric = null)
    {
        Vector3 basePoint = BasePoint(rawPoint, anchorPoint, modifiers.Axis, modifiers.Grid, settings.GridSize);
        var result = new WallSnapResult { Point = basePoint };
        if (modifiers.Grid)
        {
            return result;
        }

        bool canPointSnap = modifiers.Handle && settings.EnableHandleSnap && vertexCandidates != null && vertexCandidates.Count > 0;
        bool canSegmentSnap = settings.EnableWallSegmentSnap && segmentCandidates != null && segmentCandidates.Count > 0;
        return Choose(basePoint, basePoint, canPointSnap, canSegmentSnap, settings, vertexCandidates, segmentCandidates, findPointSnap, metric, false);
    }

    // A handle being dragged: the handle grid wins outright; without the handle modifier only the axis lock.
    public static WallSnapResult SnapHandleDragPoint(
        Vector3 rawPoint,
        Vector3 anchorPoint,
        WallSnapModifiers modifiers,
        WallSnapSettings settings,
        IReadOnlyList<Vector3> vertexCandidates,
        IReadOnlyList<WallSnapSegment> segmentCandidates,
        PointSnapFinder findPointSnap = null,
        Func<Vector3, Vector3, float> metric = null)
    {
        if (modifiers.HandleDragGrid)
        {
            return new WallSnapResult { Point = ApplyGrid(rawPoint, settings.HandleDragGridSize) };
        }

        if (!modifiers.Handle)
        {
            return new WallSnapResult { Point = BasePoint(rawPoint, anchorPoint, modifiers.Axis, false, settings.GridSize) };
        }

        return SnapHandlePoint(rawPoint, anchorPoint, modifiers, settings, vertexCandidates, segmentCandidates, findPointSnap, metric);
    }

    // Vertices and wall lines are searched around the raw point, and only X and Z of the result replace the
    // axis-locked and gridded point.
    public static WallSnapResult SnapHandlePoint(
        Vector3 rawPoint,
        Vector3 anchorPoint,
        WallSnapModifiers modifiers,
        WallSnapSettings settings,
        IReadOnlyList<Vector3> vertexCandidates,
        IReadOnlyList<WallSnapSegment> segmentCandidates,
        PointSnapFinder findPointSnap = null,
        Func<Vector3, Vector3, float> metric = null)
    {
        Vector3 basePoint = BasePoint(rawPoint, anchorPoint, modifiers.Axis, modifiers.Grid, settings.GridSize);
        if (!modifiers.Handle)
        {
            return new WallSnapResult { Point = basePoint };
        }

        bool canPointSnap = settings.EnableHandleSnap && vertexCandidates != null && vertexCandidates.Count > 0;
        bool canSegmentSnap = settings.EnableWallSegmentSnap && segmentCandidates != null && segmentCandidates.Count > 0;
        return Choose(basePoint, rawPoint, canPointSnap, canSegmentSnap, settings, vertexCandidates, segmentCandidates, findPointSnap, metric, true);
    }

    // The nearest candidate by XZ distance within the limit; a later candidate wins a tie.
    public static bool TryClosestPoint(Vector3 current, IReadOnlyList<Vector3> candidates, float maxDistanceSqr, out Vector3 snap)
    {
        snap = Vector3.zero;
        float closest = maxDistanceSqr;
        bool found = false;
        for (int i = 0; i < candidates.Count; i++)
        {
            float dx = current.x - candidates[i].x;
            float dz = current.z - candidates[i].z;
            float distanceSqr = dx * dx + dz * dz;
            if (distanceSqr > closest)
            {
                continue;
            }

            closest = distanceSqr;
            snap = candidates[i];
            found = true;
        }

        return found;
    }

    public static bool TryClosestSegmentPoint(Vector3 current, IReadOnlyList<WallSnapSegment> segments, float maxDistanceSqr, out Vector3 snap)
    {
        snap = Vector3.zero;
        float closest = maxDistanceSqr;
        bool found = false;
        for (int i = 0; i < segments.Count; i++)
        {
            Vector3 candidate = SegmentXZ.ClosestPoint(current, segments[i].start, segments[i].end);
            float dx = current.x - candidate.x;
            float dz = current.z - candidate.z;
            float distanceSqr = dx * dx + dz * dz;
            if (distanceSqr > closest)
            {
                continue;
            }

            closest = distanceSqr;
            snap = candidate;
            found = true;
        }

        return found;
    }

    private static WallSnapResult Choose(
        Vector3 basePoint,
        Vector3 searchPoint,
        bool canPointSnap,
        bool canSegmentSnap,
        WallSnapSettings settings,
        IReadOnlyList<Vector3> vertexCandidates,
        IReadOnlyList<WallSnapSegment> segmentCandidates,
        PointSnapFinder findPointSnap,
        Func<Vector3, Vector3, float> metric,
        bool keepBaseHeight)
    {
        var result = new WallSnapResult { Point = basePoint };
        if (!canPointSnap && !canSegmentSnap)
        {
            return result;
        }

        Vector3 pointSnap = Vector3.zero;
        Vector3 segmentSnap = Vector3.zero;
        float pointMaxSqr = settings.HandleSnapDistance * settings.HandleSnapDistance;
        float segmentMaxSqr = settings.WallSegmentSnapDistance * settings.WallSegmentSnapDistance;
        bool hasPoint = canPointSnap && (findPointSnap ?? new PointSnapFinder(TryClosestPoint))(searchPoint, vertexCandidates, pointMaxSqr, out pointSnap);
        bool hasSegment = canSegmentSnap && TryClosestSegmentPoint(searchPoint, segmentCandidates, segmentMaxSqr, out segmentSnap);
        if (!hasPoint && !hasSegment)
        {
            return result;
        }

        bool chooseSegment = !hasPoint && hasSegment;
        if (hasPoint && hasSegment)
        {
            Func<Vector3, Vector3, float> measure = metric ?? new Func<Vector3, Vector3, float>(FlatDistanceSqr);
            chooseSegment = settings.PreferWallSegmentSnap || measure(searchPoint, segmentSnap) < measure(searchPoint, pointSnap);
        }

        Vector3 chosen = chooseSegment ? segmentSnap : pointSnap;
        if (keepBaseHeight)
        {
            result.Point.x = chosen.x;
            result.Point.z = chosen.z;
        }
        else
        {
            result.Point = chosen;
        }

        result.ByWallSegment = chooseSegment;
        result.ByHandlePoint = hasPoint && !chooseSegment;
        return result;
    }

    private static float FlatDistanceSqr(Vector3 from, Vector3 to)
    {
        float dx = from.x - to.x;
        float dz = from.z - to.z;
        return dx * dx + dz * dz;
    }
}
