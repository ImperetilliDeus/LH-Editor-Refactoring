using System.Collections.Generic;
using UnityEngine;

// Where an entrance gets a threshold stone: along the parts of its outline with no wall that meet another room's
// floor. Apartments mark that change of flooring with a step or a stone strip; the viewer cannot step the floor,
// so a strip a little above it, running from the boundary into the entrance, marks it instead and covers the band
// where the two room outlines usually overlap. Edges under a wall (with or without a door in it) and open edges
// with no room beyond them get none.
public static class EntranceThresholdLayoutXZ
{
    // An edge part counts as meeting another room when the edge line, or a line this far either side of it,
    // runs inside that room: outlines drawn a few centimetres apart or overlapping both count.
    public const float NeighbourReach = 0.5f;

    // Strips shorter than this (3 cm) are dropped.
    public const float MinimumStripLength = 0.3f;

    private const float ParallelSineTolerance = 0.17f;
    private const float LineEpsilon = 0.0001f;

    public static void BuildStrips(
        IReadOnlyList<Vector3> entrancePolygon,
        IReadOnlyList<IReadOnlyList<Vector3>> otherRoomPolygons,
        IReadOnlyList<BaseboardWallInput> walls,
        List<BaseboardRun> results)
    {
        if (results == null || entrancePolygon == null || entrancePolygon.Count < 3 || otherRoomPolygons == null || otherRoomPolygons.Count == 0)
        {
            return;
        }

        List<Vector3> outline = CounterClockwise(entrancePolygon);
        var covered = new List<Vector2>();
        var open = new List<Vector2>();
        var touching = new List<Vector2>();
        var pieces = new List<Vector2>();
        for (int i = 0; i < outline.Count; i++)
        {
            Vector3 a = outline[i];
            Vector3 b = outline[(i + 1) % outline.Count];
            Vector3 edge = b - a;
            float length = edge.magnitude;
            if (length < MinimumStripLength)
            {
                continue;
            }

            Vector3 direction = edge / length;
            CollectWallCover(a, direction, length, walls, covered);
            open.Clear();
            BaseboardLayoutXZ.SubtractSpans(0f, length, covered, open);
            if (open.Count == 0)
            {
                continue;
            }

            CollectNeighbourSpans(a, direction, length, otherRoomPolygons, touching);
            Vector3 inward = -WallSideXZ.RightNormal(direction);
            for (int j = 0; j < open.Count; j++)
            {
                pieces.Clear();
                Intersect(open[j], touching, pieces);
                for (int k = 0; k < pieces.Count; k++)
                {
                    Vector2 piece = pieces[k];
                    if (piece.y - piece.x < MinimumStripLength)
                    {
                        continue;
                    }

                    results.Add(new BaseboardRun(
                        string.Empty,
                        WallSide.None,
                        a + direction * piece.x,
                        a + direction * piece.y,
                        inward,
                        a.y));
                }
            }
        }
    }

    private static List<Vector3> CounterClockwise(IReadOnlyList<Vector3> polygon)
    {
        var outline = new List<Vector3>(polygon.Count);
        for (int i = 0; i < polygon.Count; i++)
        {
            outline.Add(new Vector3(polygon[i].x, 0f, polygon[i].z));
        }

        if (PolygonXZ.SignedArea(outline) < 0f)
        {
            outline.Reverse();
        }

        return outline;
    }

    // Spans of the edge (0..length) that a wall runs along, matched as the baseboard layout matches them; door and
    // window spans count as covered too.
    private static void CollectWallCover(Vector3 a, Vector3 direction, float length, IReadOnlyList<BaseboardWallInput> walls, List<Vector2> covered)
    {
        covered.Clear();
        if (walls == null)
        {
            return;
        }

        for (int i = 0; i < walls.Count; i++)
        {
            BaseboardWallInput wall = walls[i];
            Vector3 wallStart = new Vector3(wall.Start.x, 0f, wall.Start.z);
            Vector3 wallVector = new Vector3(wall.End.x, 0f, wall.End.z) - wallStart;
            float wallLength = wallVector.magnitude;
            if (wallLength < GeometryTolerance.MinimumWallLength)
            {
                continue;
            }

            Vector3 wallDirection = wallVector / wallLength;
            float sine = direction.x * wallDirection.z - direction.z * wallDirection.x;
            if (Mathf.Abs(sine) > ParallelSineTolerance)
            {
                continue;
            }

            Vector3 wallRight = WallSideXZ.RightNormal(wallDirection);
            Vector3 b = a + direction * length;
            float projectedA = Vector3.Dot(a - wallStart, wallDirection);
            float projectedB = Vector3.Dot(b - wallStart, wallDirection);
            float projectedSpan = projectedB - projectedA;
            float from = Mathf.Max(0f, Mathf.Min(projectedA, projectedB));
            float to = Mathf.Min(wallLength, Mathf.Max(projectedA, projectedB));
            if (Mathf.Abs(projectedSpan) < GeometryTolerance.MinimumWallLength || to - from < GeometryTolerance.MinimumWallLength)
            {
                continue;
            }

            float offsetA = Vector3.Dot(a - wallStart, wallRight);
            float offsetB = Vector3.Dot(b - wallStart, wallRight);
            float matchDistance = Mathf.Max(0f, wall.Thickness * 0.5f) + BaseboardLayoutXZ.WallMatchMargin;
            if (Mathf.Abs(Mathf.Lerp(offsetA, offsetB, (from - projectedA) / projectedSpan)) > matchDistance
                || Mathf.Abs(Mathf.Lerp(offsetA, offsetB, (to - projectedA) / projectedSpan)) > matchDistance)
            {
                continue;
            }

            float edgeFrom = (from - projectedA) / projectedSpan * length;
            float edgeTo = (to - projectedA) / projectedSpan * length;
            covered.Add(new Vector2(Mathf.Min(edgeFrom, edgeTo), Mathf.Max(edgeFrom, edgeTo)));
        }
    }

    // Spans of the edge where it, or a line NeighbourReach either side of it, lies inside another room.
    private static void CollectNeighbourSpans(Vector3 a, Vector3 direction, float length, IReadOnlyList<IReadOnlyList<Vector3>> rooms, List<Vector2> spans)
    {
        spans.Clear();
        Vector3 outward = WallSideXZ.RightNormal(direction);
        var breaks = new List<float>();
        for (int r = 0; r < rooms.Count; r++)
        {
            IReadOnlyList<Vector3> room = rooms[r];
            if (room == null || room.Count < 3)
            {
                continue;
            }

            for (int side = -1; side <= 1; side++)
            {
                Vector3 start = a + outward * (side * NeighbourReach);
                breaks.Clear();
                breaks.Add(0f);
                breaks.Add(length);
                AddPolygonCrossings(start, direction, length, room, breaks);
                breaks.Sort();
                for (int k = 0; k + 1 < breaks.Count; k++)
                {
                    float from = breaks[k];
                    float to = breaks[k + 1];
                    if (to - from > LineEpsilon && PolygonXZ.ContainsPoint(start + direction * ((from + to) * 0.5f), room))
                    {
                        spans.Add(new Vector2(from, to));
                    }
                }
            }
        }

        Merge(spans);
    }

    private static void AddPolygonCrossings(Vector3 start, Vector3 direction, float length, IReadOnlyList<Vector3> polygon, List<float> breaks)
    {
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector3 p = polygon[i];
            Vector3 edge = polygon[(i + 1) % polygon.Count] - p;
            float denominator = direction.x * edge.z - direction.z * edge.x;
            if (Mathf.Abs(denominator) < LineEpsilon)
            {
                continue;
            }

            Vector3 delta = p - start;
            float along = (delta.x * edge.z - delta.z * edge.x) / denominator;
            float onEdge = (delta.x * direction.z - delta.z * direction.x) / denominator;
            if (along > 0f && along < length && onEdge >= 0f && onEdge <= 1f)
            {
                breaks.Add(along);
            }
        }
    }

    private static void Merge(List<Vector2> spans)
    {
        spans.Sort((left, right) => left.x.CompareTo(right.x));
        int write = 0;
        for (int i = 0; i < spans.Count; i++)
        {
            if (write > 0 && spans[i].x <= spans[write - 1].y + LineEpsilon)
            {
                spans[write - 1] = new Vector2(spans[write - 1].x, Mathf.Max(spans[write - 1].y, spans[i].y));
            }
            else
            {
                spans[write++] = spans[i];
            }
        }

        spans.RemoveRange(write, spans.Count - write);
    }

    private static void Intersect(Vector2 span, List<Vector2> others, List<Vector2> output)
    {
        for (int i = 0; i < others.Count; i++)
        {
            float from = Mathf.Max(span.x, others[i].x);
            float to = Mathf.Min(span.y, others[i].y);
            if (to > from)
            {
                output.Add(new Vector2(from, to));
            }
        }
    }
}
