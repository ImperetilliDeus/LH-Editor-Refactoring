using System.Collections.Generic;
using UnityEngine;

// A wall as the room finder needs it: its centre line and the vertex ids its ends share with other walls (zero or
// less when unknown; the graph then matches ends by position).
public struct RoomAutoWall
{
    public Vector3 Start;
    public Vector3 End;
    public int StartVertexId;
    public int EndVertexId;
}

// Finds the areas the walls close off, as room outlines on the wall centre lines (where the editor's rooms lie).
// Door openings leave gaps, so first every wall end that touches nothing is carried on along its wall, up to
// maxClosure, to the first wall it meets; these closing lines only bound rooms and never become walls.
// Each group of touching walls goes through RoomBoundaryGraph on its own, which splits the walls where they cross
// or a T stem meets its host; every face is an outline except the group's outside and faces under minimumArea.
// Groups are kept apart because the graph drops its largest face as the outside, which for two separate rooms
// would be one of the rooms.
public static class RoomAutoDetect
{
    private const float BoundaryTolerance = 0.01f;
    // Wall ends this close to another wall touch it (RoomBoundaryGraph's vertex snap).
    private const float TouchDistance = 0.12f;
    // A closing line may end on a wall end this far to the side of its line (a wall that steps in thickness).
    private const float LateralTolerance = 1f;

    private sealed class WallTag
    {
    }

    private sealed class BoundaryTag
    {
    }

    // Outlines counter-clockwise seen from above, ordered from the top left of the plan (largest Z, then smallest X).
    public static List<List<Vector3>> FindEnclosedOutlines(IReadOnlyList<RoomAutoWall> walls, float minimumArea, float maxClosure = 0f)
    {
        var outlines = new List<List<Vector3>>();
        if (walls == null || walls.Count < 3)
        {
            return outlines;
        }

        var bounded = new List<RoomAutoWall>(walls);
        if (maxClosure > 0f)
        {
            bounded.AddRange(FindClosures(walls, maxClosure));
        }

        foreach (List<RoomAutoWall> group in TouchingGroups(bounded))
        {
            AppendGroupOutlines(group, minimumArea, outlines);
        }

        outlines.Sort(CompareTopLeft);
        return outlines;
    }

    private static void AppendGroupOutlines(List<RoomAutoWall> walls, float minimumArea, List<List<Vector3>> outlines)
    {
        if (walls.Count < 3)
        {
            return;
        }

        var tag = new WallTag();
        var segments = new List<RoomBoundaryGraph<WallTag, BoundaryTag>.Segment>(walls.Count);
        foreach (RoomAutoWall wall in walls)
        {
            segments.Add(new RoomBoundaryGraph<WallTag, BoundaryTag>.Segment
            {
                start = Flat(wall.Start),
                end = Flat(wall.End),
                startVertexId = wall.StartVertexId,
                endVertexId = wall.EndVertexId,
                wall = tag,
            });
        }

        RoomPlanarGraph<WallTag, BoundaryTag> graph = RoomBoundaryGraph<WallTag, BoundaryTag>.BuildPlanarGraph(segments);
        if (graph == null)
        {
            return;
        }

        var faces = new List<List<Vector3>>();
        var insidePoints = new List<Vector3>();
        foreach (RoomPlanarGraph<WallTag, BoundaryTag>.Face face in graph.Faces)
        {
            if (face != null && face.Vertices.Count >= 3 && TryGetInteriorPoint(face.Vertices, out Vector3 inside))
            {
                faces.Add(new List<Vector3>(face.Vertices));
                insidePoints.Add(inside);
            }
        }

        for (int i = 0; i < faces.Count; i++)
        {
            if (Mathf.Abs(PolygonXZ.SignedArea(faces[i])) < minimumArea || ContainsAnotherFace(i, faces, insidePoints))
            {
                continue;
            }

            List<Vector3> outline = faces[i];
            if (PolygonXZ.SignedArea(outline) < 0f)
            {
                outline.Reverse();
            }

            outlines.Add(outline);
        }
    }

    // The lines that close door openings: from each free wall end along its wall to the first wall ahead, either
    // across its body or at an end lying on the line within LateralTolerance.
    public static List<RoomAutoWall> FindClosures(IReadOnlyList<RoomAutoWall> walls, float maxClosure)
    {
        var closures = new List<RoomAutoWall>();
        if (walls == null)
        {
            return closures;
        }

        for (int i = 0; i < walls.Count; i++)
        {
            for (int side = 0; side < 2; side++)
            {
                Vector3 end = Flat(side == 0 ? walls[i].Start : walls[i].End);
                Vector3 other = Flat(side == 0 ? walls[i].End : walls[i].Start);
                Vector3 direction = end - other;
                if (direction.sqrMagnitude < BoundaryTolerance * BoundaryTolerance || !IsFree(end, i, walls))
                {
                    continue;
                }

                direction = direction.normalized;
                if (TryFindClosureTarget(end, direction, i, walls, maxClosure, out Vector3 target) && !HasClosure(closures, end, target))
                {
                    closures.Add(new RoomAutoWall { Start = end, End = target });
                }
            }
        }

        return closures;
    }

    private static bool IsFree(Vector3 end, int index, IReadOnlyList<RoomAutoWall> walls)
    {
        float touch = TouchDistance * TouchDistance;
        for (int j = 0; j < walls.Count; j++)
        {
            if (j != index && SegmentXZ.DistancePointToSegmentSqr(end, Flat(walls[j].Start), Flat(walls[j].End)) <= touch)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryFindClosureTarget(Vector3 origin, Vector3 direction, int index, IReadOnlyList<RoomAutoWall> walls, float maxClosure, out Vector3 target)
    {
        target = origin;
        float best = maxClosure;
        bool found = false;
        var normal = new Vector3(-direction.z, 0f, direction.x);
        for (int j = 0; j < walls.Count; j++)
        {
            if (j == index)
            {
                continue;
            }

            Vector3 a = Flat(walls[j].Start);
            Vector3 b = Flat(walls[j].End);
            Vector3 edge = b - a;
            float denominator = Cross2(direction, edge);
            if (Mathf.Abs(denominator) > 1e-6f)
            {
                Vector3 offset = a - origin;
                float distance = Cross2(offset, edge) / denominator;
                float along = Cross2(offset, direction) / denominator;
                if (distance > TouchDistance && distance <= best && along >= -BoundaryTolerance && along <= 1f + BoundaryTolerance)
                {
                    best = distance;
                    target = origin + direction * distance;
                    found = true;
                }
            }

            foreach (Vector3 point in new[] { a, b })
            {
                Vector3 offset = point - origin;
                float distance = Vector3.Dot(offset, direction);
                if (distance > TouchDistance && distance <= best && Mathf.Abs(Vector3.Dot(offset, normal)) <= LateralTolerance)
                {
                    best = distance;
                    target = point;
                    found = true;
                }
            }
        }

        return found;
    }

    private static bool HasClosure(List<RoomAutoWall> closures, Vector3 a, Vector3 b)
    {
        float tolerance = TouchDistance * TouchDistance;
        foreach (RoomAutoWall closure in closures)
        {
            if (((closure.Start - a).sqrMagnitude <= tolerance && (closure.End - b).sqrMagnitude <= tolerance)
                || ((closure.Start - b).sqrMagnitude <= tolerance && (closure.End - a).sqrMagnitude <= tolerance))
            {
                return true;
            }
        }

        return false;
    }

    private static float Cross2(Vector3 a, Vector3 b)
    {
        return a.x * b.z - a.z * b.x;
    }

    // Walls joined through shared vertex ids, touching ends or crossings.
    private static List<List<RoomAutoWall>> TouchingGroups(IReadOnlyList<RoomAutoWall> walls)
    {
        var parent = new int[walls.Count];
        for (int i = 0; i < parent.Length; i++)
        {
            parent[i] = i;
        }

        for (int i = 0; i < walls.Count; i++)
        {
            for (int j = i + 1; j < walls.Count; j++)
            {
                if (Touch(walls[i], walls[j]))
                {
                    parent[Root(parent, i)] = Root(parent, j);
                }
            }
        }

        var groups = new Dictionary<int, List<RoomAutoWall>>();
        var order = new List<int>();
        for (int i = 0; i < walls.Count; i++)
        {
            int root = Root(parent, i);
            if (!groups.TryGetValue(root, out List<RoomAutoWall> group))
            {
                group = new List<RoomAutoWall>();
                groups[root] = group;
                order.Add(root);
            }

            group.Add(walls[i]);
        }

        var result = new List<List<RoomAutoWall>>(order.Count);
        foreach (int root in order)
        {
            result.Add(groups[root]);
        }

        return result;
    }

    private static int Root(int[] parent, int index)
    {
        while (parent[index] != index)
        {
            parent[index] = parent[parent[index]];
            index = parent[index];
        }

        return index;
    }

    private static bool Touch(RoomAutoWall a, RoomAutoWall b)
    {
        if (SharesVertex(a.StartVertexId, b) || SharesVertex(a.EndVertexId, b))
        {
            return true;
        }

        float touch = TouchDistance * TouchDistance;
        Vector3 a0 = Flat(a.Start);
        Vector3 a1 = Flat(a.End);
        Vector3 b0 = Flat(b.Start);
        Vector3 b1 = Flat(b.End);
        return SegmentXZ.DistancePointToSegmentSqr(a0, b0, b1) <= touch
            || SegmentXZ.DistancePointToSegmentSqr(a1, b0, b1) <= touch
            || SegmentXZ.DistancePointToSegmentSqr(b0, a0, a1) <= touch
            || SegmentXZ.DistancePointToSegmentSqr(b1, a0, a1) <= touch
            || Cross(a0, a1, b0) * Cross(a0, a1, b1) < 0f && Cross(b0, b1, a0) * Cross(b0, b1, a1) < 0f;
    }

    private static bool SharesVertex(int vertexId, RoomAutoWall other)
    {
        return vertexId > 0 && (vertexId == other.StartVertexId || vertexId == other.EndVertexId);
    }

    private static float Cross(Vector3 origin, Vector3 a, Vector3 b)
    {
        return (a.x - origin.x) * (b.z - origin.z) - (a.z - origin.z) * (b.x - origin.x);
    }

    private static Vector3 Flat(Vector3 point)
    {
        return new Vector3(point.x, 0f, point.z);
    }

    // A point strictly inside a simple polygon: the middle of the first inside stretch of a horizontal line through
    // the widest gap between the vertices' Z values, so it never passes through a vertex. Concave outlines work.
    public static bool TryGetInteriorPoint(IReadOnlyList<Vector3> polygon, out Vector3 point)
    {
        point = default;
        if (polygon == null || polygon.Count < 3)
        {
            return false;
        }

        var zs = new List<float>(polygon.Count);
        foreach (Vector3 vertex in polygon)
        {
            zs.Add(vertex.z);
        }

        zs.Sort();
        float bestGap = 0f;
        float lineZ = 0f;
        for (int i = 1; i < zs.Count; i++)
        {
            float gap = zs[i] - zs[i - 1];
            if (gap > bestGap)
            {
                bestGap = gap;
                lineZ = (zs[i] + zs[i - 1]) * 0.5f;
            }
        }

        if (bestGap <= BoundaryTolerance)
        {
            return false;
        }

        var crossings = new List<float>();
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector3 a = polygon[i];
            Vector3 b = polygon[(i + 1) % polygon.Count];
            if ((a.z < lineZ) != (b.z < lineZ))
            {
                crossings.Add(a.x + (lineZ - a.z) / (b.z - a.z) * (b.x - a.x));
            }
        }

        crossings.Sort();
        for (int i = 0; i + 1 < crossings.Count; i += 2)
        {
            if (crossings[i + 1] - crossings[i] > BoundaryTolerance)
            {
                point = new Vector3((crossings[i] + crossings[i + 1]) * 0.5f, 0f, lineZ);
                return true;
            }
        }

        return false;
    }

    // The outside of a group of walls holds the inside of every room in it; a room holds no other face.
    private static bool ContainsAnotherFace(int index, List<List<Vector3>> faces, List<Vector3> insidePoints)
    {
        for (int i = 0; i < faces.Count; i++)
        {
            if (i != index && PolygonXZ.ContainsPoint(insidePoints[i], faces[index]))
            {
                return true;
            }
        }

        return false;
    }

    private static int CompareTopLeft(List<Vector3> a, List<Vector3> b)
    {
        Vector3 cornerA = TopLeft(a);
        Vector3 cornerB = TopLeft(b);
        int byZ = cornerB.z.CompareTo(cornerA.z);
        return byZ != 0 ? byZ : cornerA.x.CompareTo(cornerB.x);
    }

    private static Vector3 TopLeft(List<Vector3> outline)
    {
        float maxZ = float.MinValue;
        float minX = float.MaxValue;
        foreach (Vector3 vertex in outline)
        {
            maxZ = Mathf.Max(maxZ, vertex.z);
            minX = Mathf.Min(minX, vertex.x);
        }

        return new Vector3(minX, 0f, maxZ);
    }
}
