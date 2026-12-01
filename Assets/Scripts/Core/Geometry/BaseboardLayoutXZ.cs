using System.Collections.Generic;
using UnityEngine;

// A straight wall as seen by the baseboard layout: its centerline, thickness and the spans along it that stay bare.
public readonly struct BaseboardWallInput
{
    public BaseboardWallInput(
        string wallId,
        Vector3 start,
        Vector3 end,
        float thickness,
        float bottomY,
        IReadOnlyList<Vector2> cutSpans)
    {
        WallId = wallId ?? string.Empty;
        Start = start;
        End = end;
        Thickness = thickness;
        BottomY = bottomY;
        CutSpans = cutSpans;
    }

    public string WallId { get; }
    public Vector3 Start { get; }
    public Vector3 End { get; }
    public float Thickness { get; }
    public float BottomY { get; }

    // Distances from Start (x = from, y = to) where no baseboard is placed, such as doors and floor-level windows.
    public IReadOnlyList<Vector2> CutSpans { get; }
}

// One straight baseboard piece lying on a wall face; Start to End runs counter-clockwise around the room.
public readonly struct BaseboardRun
{
    public BaseboardRun(string wallId, WallSide side, Vector3 start, Vector3 end, Vector3 inwardNormal, float bottomY)
    {
        WallId = wallId ?? string.Empty;
        Side = side;
        Start = start;
        End = end;
        InwardNormal = inwardNormal;
        BottomY = bottomY;
    }

    public string WallId { get; }

    // The wall face the run sits on, relative to the wall's own drawing direction.
    public WallSide Side { get; }

    public Vector3 Start { get; }
    public Vector3 End { get; }

    // Unit XZ normal pointing from the wall face into the room.
    public Vector3 InwardNormal { get; }

    public float BottomY { get; }
    public float Length => Vector3.Distance(Start, End);
}

// Lays baseboard runs along the wall faces that bound a room polygon.
public static class BaseboardLayoutXZ
{
    // A room edge matches a wall when, along their overlap, it stays within half the wall thickness plus this margin
    // of the centerline, so rooms drawn on the centerline, on either face, or slightly off still find their walls.
    public const float WallMatchMargin = 0.2f;

    // About ten degrees: hand-drawn room edges are often a little skewed against the wall they follow.
    private const float ParallelSineTolerance = 0.17f;
    private const float CornerTurnEpsilon = 0.0001f;

    private sealed class PendingRun
    {
        public string WallId;
        public WallSide Side;
        public Vector3 Start;
        public Vector3 End;
        public Vector3 Direction;
        public Vector3 Inward;
        public float BottomY;
        public float HalfWallThickness;
        public float EdgeStart;

        // Whether the run reaches the polygon vertex at that end, rather than stopping at a cut or the wall's end.
        public bool TouchesEdgeStart;
        public bool TouchesEdgeEnd;
    }

    // The ids of the walls whose face toward the room can carry a baseboard, ignoring any exclusions.
    public static void CollectCandidateWallIds(
        IReadOnlyList<Vector3> ccwPolygon,
        IReadOnlyList<BaseboardWallInput> walls,
        float boardThickness,
        ICollection<string> results)
    {
        results.Clear();
        var runs = new List<BaseboardRun>();
        BuildRuns(ccwPolygon, walls, null, boardThickness, runs);
        for (int i = 0; i < runs.Count; i++)
        {
            if (!results.Contains(runs[i].WallId))
            {
                results.Add(runs[i].WallId);
            }
        }
    }

    // Appends the runs for one room to results. The polygon must be counter-clockwise in XZ, as RoomData keeps it.
    public static void BuildRuns(
        IReadOnlyList<Vector3> ccwPolygon,
        IReadOnlyList<BaseboardWallInput> walls,
        ICollection<string> excludedWallIds,
        float boardThickness,
        List<BaseboardRun> results)
    {
        if (results == null || ccwPolygon == null || ccwPolygon.Count < 3 || walls == null || walls.Count == 0)
        {
            return;
        }

        int edgeCount = ccwPolygon.Count;
        List<PendingRun>[] edgeRuns = new List<PendingRun>[edgeCount];
        List<Vector2> intervals = new List<Vector2>();
        for (int i = 0; i < edgeCount; i++)
        {
            Vector3 a = Flatten(ccwPolygon[i]);
            Vector3 b = Flatten(ccwPolygon[(i + 1) % edgeCount]);
            edgeRuns[i] = new List<PendingRun>();
            CollectEdgeRuns(a, b, walls, excludedWallIds, intervals, edgeRuns[i]);
            edgeRuns[i].Sort((left, right) => left.EdgeStart.CompareTo(right.EdgeStart));
        }

        float thickness = Mathf.Max(0f, boardThickness);
        for (int i = 0; i < edgeCount; i++)
        {
            JoinCorner(edgeRuns[i], edgeRuns[(i + 1) % edgeCount], thickness);
        }

        for (int i = 0; i < edgeCount; i++)
        {
            List<PendingRun> runs = edgeRuns[i];
            for (int j = 0; j < runs.Count; j++)
            {
                PendingRun run = runs[j];
                if (Vector3.Dot(run.End - run.Start, run.Direction) < GeometryTolerance.MinimumWallLength)
                {
                    continue;
                }

                results.Add(new BaseboardRun(run.WallId, run.Side, run.Start, run.End, run.Inward, run.BottomY));
            }
        }
    }

    // Removes cut spans from [from, to] and appends the remaining pieces, in ascending order, to output.
    public static void SubtractSpans(float from, float to, IReadOnlyList<Vector2> cutSpans, List<Vector2> output)
    {
        if (output == null || to - from <= 0f)
        {
            return;
        }

        if (cutSpans == null || cutSpans.Count == 0)
        {
            output.Add(new Vector2(from, to));
            return;
        }

        List<Vector2> cuts = new List<Vector2>(cutSpans.Count);
        for (int i = 0; i < cutSpans.Count; i++)
        {
            Vector2 span = cutSpans[i];
            float cutFrom = Mathf.Min(span.x, span.y);
            float cutTo = Mathf.Max(span.x, span.y);
            if (cutTo > from && cutFrom < to)
            {
                cuts.Add(new Vector2(cutFrom, cutTo));
            }
        }

        cuts.Sort((left, right) => left.x.CompareTo(right.x));
        float cursor = from;
        for (int i = 0; i < cuts.Count; i++)
        {
            if (cuts[i].x > cursor)
            {
                output.Add(new Vector2(cursor, cuts[i].x));
            }

            cursor = Mathf.Max(cursor, cuts[i].y);
            if (cursor >= to)
            {
                return;
            }
        }

        output.Add(new Vector2(cursor, to));
    }

    private static void CollectEdgeRuns(
        Vector3 a,
        Vector3 b,
        IReadOnlyList<BaseboardWallInput> walls,
        ICollection<string> excludedWallIds,
        List<Vector2> intervals,
        List<PendingRun> output)
    {
        Vector3 edge = b - a;
        float edgeLength = edge.magnitude;
        if (edgeLength < GeometryTolerance.MinimumWallLength)
        {
            return;
        }

        Vector3 edgeDirection = edge / edgeLength;
        Vector3 inward = -WallSideXZ.RightNormal(edgeDirection);

        for (int i = 0; i < walls.Count; i++)
        {
            BaseboardWallInput wall = walls[i];
            if (excludedWallIds != null && !string.IsNullOrEmpty(wall.WallId) && excludedWallIds.Contains(wall.WallId))
            {
                continue;
            }

            Vector3 wallStart = Flatten(wall.Start);
            Vector3 wallVector = Flatten(wall.End) - wallStart;
            float wallLength = wallVector.magnitude;
            if (wallLength < GeometryTolerance.MinimumWallLength)
            {
                continue;
            }

            Vector3 wallDirection = wallVector / wallLength;
            float sine = edgeDirection.x * wallDirection.z - edgeDirection.z * wallDirection.x;
            if (Mathf.Abs(sine) > ParallelSineTolerance)
            {
                continue;
            }

            Vector3 wallRight = WallSideXZ.RightNormal(wallDirection);
            float halfThickness = Mathf.Max(0f, wall.Thickness * 0.5f);
            float projectedA = Vector3.Dot(a - wallStart, wallDirection);
            float projectedB = Vector3.Dot(b - wallStart, wallDirection);
            float projectedSpan = projectedB - projectedA;
            float from = Mathf.Max(0f, Mathf.Min(projectedA, projectedB));
            float to = Mathf.Min(wallLength, Mathf.Max(projectedA, projectedB));
            if (Mathf.Abs(projectedSpan) < GeometryTolerance.MinimumWallLength
                || to - from < GeometryTolerance.MinimumWallLength)
            {
                continue;
            }

            // Check the edge's distance from the centerline at both ends of the overlap, so a skewed edge
            // matches only where it actually runs along the wall.
            float offsetA = Vector3.Dot(a - wallStart, wallRight);
            float offsetB = Vector3.Dot(b - wallStart, wallRight);
            float offsetAtFrom = Mathf.Lerp(offsetA, offsetB, (from - projectedA) / projectedSpan);
            float offsetAtTo = Mathf.Lerp(offsetA, offsetB, (to - projectedA) / projectedSpan);
            float matchDistance = halfThickness + WallMatchMargin;
            if (Mathf.Abs(offsetAtFrom) > matchDistance || Mathf.Abs(offsetAtTo) > matchDistance)
            {
                continue;
            }

            // A run end counts as reaching the vertex when it was not cut short and lies within the wall band of it.
            float cornerReach = halfThickness + WallMatchMargin;
            float edgeStartOnWall = projectedA;
            float edgeEndOnWall = projectedB;

            WallSide side = Vector3.Dot(inward, wallRight) >= 0f ? WallSide.Right : WallSide.Left;
            Vector3 faceNormal = WallSide.Right == side ? wallRight : -wallRight;
            Vector3 faceOrigin = wallStart + faceNormal * halfThickness;
            bool alongWall = Vector3.Dot(edgeDirection, wallDirection) >= 0f;
            Vector3 runDirection = alongWall ? wallDirection : -wallDirection;

            intervals.Clear();
            SubtractSpans(from, to, wall.CutSpans, intervals);
            for (int j = 0; j < intervals.Count; j++)
            {
                Vector2 piece = intervals[j];
                Vector3 p0 = faceOrigin + wallDirection * piece.x;
                Vector3 p1 = faceOrigin + wallDirection * piece.y;
                Vector3 runStart = alongWall ? p0 : p1;
                Vector3 runEnd = alongWall ? p1 : p0;
                float startOnWall = alongWall ? piece.x : piece.y;
                float endOnWall = alongWall ? piece.y : piece.x;
                bool startUncut = alongWall ? piece.x == from : piece.y == to;
                bool endUncut = alongWall ? piece.y == to : piece.x == from;
                output.Add(new PendingRun
                {
                    WallId = wall.WallId,
                    Side = side,
                    Start = runStart,
                    End = runEnd,
                    Direction = runDirection,
                    Inward = faceNormal,
                    BottomY = wall.BottomY,
                    HalfWallThickness = halfThickness,
                    EdgeStart = Vector3.Dot(runStart - a, edgeDirection),
                    TouchesEdgeStart = startUncut && Mathf.Abs(startOnWall - edgeStartOnWall) <= cornerReach,
                    TouchesEdgeEnd = endUncut && Mathf.Abs(endOnWall - edgeEndOnWall) <= cornerReach,
                });
            }
        }
    }

    // Meets the run arriving at a polygon vertex with the run leaving it so the boards neither gap nor overlap.
    private static void JoinCorner(List<PendingRun> incomingRuns, List<PendingRun> outgoingRuns, float boardThickness)
    {
        if (incomingRuns.Count == 0 || outgoingRuns.Count == 0)
        {
            return;
        }

        PendingRun incoming = incomingRuns[incomingRuns.Count - 1];
        PendingRun outgoing = outgoingRuns[0];
        if (incoming == outgoing || !incoming.TouchesEdgeEnd || !outgoing.TouchesEdgeStart)
        {
            return;
        }

        // The face lines meet about half a wall thickness from where each run stops; anything much farther means
        // the neighbours are nearly parallel and joining them would stretch a board across the room.
        float maximumAdjustment =
            2f * (incoming.HalfWallThickness + outgoing.HalfWallThickness + WallMatchMargin) + boardThickness;
        float turn = incoming.Direction.x * outgoing.Direction.z - incoming.Direction.z * outgoing.Direction.x;
        if (Mathf.Abs(turn) < CornerTurnEpsilon
            || !TryIntersectLines(incoming.Start, incoming.Direction, outgoing.Start, outgoing.Direction, out Vector3 corner)
            || Vector3.Distance(corner, incoming.End) > maximumAdjustment
            || Vector3.Distance(corner, outgoing.Start) > maximumAdjustment)
        {
            return;
        }

        if (turn > 0f)
        {
            // Left turn on a counter-clockwise outline: an inside corner. The incoming board fills the corner square.
            incoming.End = corner;
            outgoing.Start = corner + outgoing.Direction * boardThickness;
        }
        else
        {
            // Right turn: the wall juts into the room, so the incoming board wraps past the corner by its thickness.
            incoming.End = corner + incoming.Direction * boardThickness;
            outgoing.Start = corner;
        }
    }

    private static bool TryIntersectLines(Vector3 p, Vector3 r, Vector3 q, Vector3 s, out Vector3 intersection)
    {
        intersection = p;
        float denominator = r.x * s.z - r.z * s.x;
        if (Mathf.Abs(denominator) < CornerTurnEpsilon)
        {
            return false;
        }

        Vector3 delta = q - p;
        float t = (delta.x * s.z - delta.z * s.x) / denominator;
        intersection = p + r * t;
        return true;
    }

    private static Vector3 Flatten(Vector3 point)
    {
        return new Vector3(point.x, 0f, point.z);
    }
}
