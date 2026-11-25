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
    // A room edge matches a wall when it lies within half the wall thickness plus this margin of the centerline,
    // so rooms drawn on the centerline, on either face, or slightly off still find their walls.
    public const float WallMatchMargin = 0.05f;

    // About one degree.
    private const float ParallelSineTolerance = 0.0175f;
    private const float CornerTouchTolerance = WallMatchMargin;
    private const float CornerTurnEpsilon = 0.0001f;

    // Guards against near-parallel neighbours whose face lines meet far from the corner.
    private const float MaximumCornerAdjustment = 1f;

    private sealed class PendingRun
    {
        public string WallId;
        public WallSide Side;
        public Vector3 Start;
        public Vector3 End;
        public Vector3 Direction;
        public Vector3 Inward;
        public float BottomY;
        public float EdgeStart;
        public float EdgeEnd;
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
        float[] edgeLengths = new float[edgeCount];
        List<Vector2> intervals = new List<Vector2>();
        for (int i = 0; i < edgeCount; i++)
        {
            Vector3 a = Flatten(ccwPolygon[i]);
            Vector3 b = Flatten(ccwPolygon[(i + 1) % edgeCount]);
            edgeLengths[i] = Vector3.Distance(a, b);
            edgeRuns[i] = new List<PendingRun>();
            CollectEdgeRuns(a, b, walls, excludedWallIds, intervals, edgeRuns[i]);
            edgeRuns[i].Sort((left, right) => left.EdgeStart.CompareTo(right.EdgeStart));
        }

        float thickness = Mathf.Max(0f, boardThickness);
        for (int i = 0; i < edgeCount; i++)
        {
            JoinCorner(edgeRuns[i], edgeRuns[(i + 1) % edgeCount], edgeLengths[i], thickness);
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
        Vector3 edgeMid = (a + b) * 0.5f;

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
            if (Mathf.Abs(Vector3.Dot(edgeMid - wallStart, wallRight)) > halfThickness + WallMatchMargin)
            {
                continue;
            }

            float projectedA = Vector3.Dot(a - wallStart, wallDirection);
            float projectedB = Vector3.Dot(b - wallStart, wallDirection);
            float from = Mathf.Max(0f, Mathf.Min(projectedA, projectedB));
            float to = Mathf.Min(wallLength, Mathf.Max(projectedA, projectedB));
            if (to - from < GeometryTolerance.MinimumWallLength)
            {
                continue;
            }

            WallSide side = Vector3.Dot(inward, wallRight) >= 0f ? WallSide.Right : WallSide.Left;
            Vector3 faceNormal = WallSide.Right == side ? wallRight : -wallRight;
            Vector3 faceOrigin = wallStart + faceNormal * halfThickness;
            bool alongWall = Vector3.Dot(edgeDirection, wallDirection) >= 0f;
            Vector3 runDirection = alongWall ? wallDirection : -wallDirection;

            intervals.Clear();
            SubtractSpans(from, to, wall.CutSpans, intervals);
            for (int j = 0; j < intervals.Count; j++)
            {
                Vector3 p0 = faceOrigin + wallDirection * intervals[j].x;
                Vector3 p1 = faceOrigin + wallDirection * intervals[j].y;
                Vector3 runStart = alongWall ? p0 : p1;
                Vector3 runEnd = alongWall ? p1 : p0;
                output.Add(new PendingRun
                {
                    WallId = wall.WallId,
                    Side = side,
                    Start = runStart,
                    End = runEnd,
                    Direction = runDirection,
                    Inward = faceNormal,
                    BottomY = wall.BottomY,
                    EdgeStart = Vector3.Dot(runStart - a, edgeDirection),
                    EdgeEnd = Vector3.Dot(runEnd - a, edgeDirection),
                });
            }
        }
    }

    // Meets the run arriving at a polygon vertex with the run leaving it so the boards neither gap nor overlap.
    private static void JoinCorner(
        List<PendingRun> incomingRuns,
        List<PendingRun> outgoingRuns,
        float incomingEdgeLength,
        float boardThickness)
    {
        if (incomingRuns.Count == 0 || outgoingRuns.Count == 0)
        {
            return;
        }

        PendingRun incoming = incomingRuns[incomingRuns.Count - 1];
        PendingRun outgoing = outgoingRuns[0];
        if (incoming == outgoing
            || incoming.EdgeEnd < incomingEdgeLength - CornerTouchTolerance
            || outgoing.EdgeStart > CornerTouchTolerance)
        {
            return;
        }

        float turn = incoming.Direction.x * outgoing.Direction.z - incoming.Direction.z * outgoing.Direction.x;
        if (Mathf.Abs(turn) < CornerTurnEpsilon
            || !TryIntersectLines(incoming.Start, incoming.Direction, outgoing.Start, outgoing.Direction, out Vector3 corner)
            || Vector3.Distance(corner, incoming.End) > MaximumCornerAdjustment
            || Vector3.Distance(corner, outgoing.Start) > MaximumCornerAdjustment)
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
