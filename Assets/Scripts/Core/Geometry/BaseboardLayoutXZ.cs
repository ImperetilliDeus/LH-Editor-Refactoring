using System.Collections.Generic;
using UnityEngine;

// A door or window in a wall: its span along the wall (distances from the wall start) and its world heights.
public readonly struct WallOpeningSpan
{
    public WallOpeningSpan(float from, float to, float bottomY, float topY, bool isDoor)
    {
        From = from;
        To = to;
        BottomY = bottomY;
        TopY = topY;
        IsDoor = isDoor;
    }

    public float From { get; }
    public float To { get; }
    public float BottomY { get; }
    public float TopY { get; }
    public bool IsDoor { get; }

    public static WallOpeningSpan FromCenter(float centerDistance, float width, float bottomY, float height, bool isDoor)
    {
        float halfWidth = Mathf.Max(0f, width) * 0.5f;
        return new WallOpeningSpan(centerDistance - halfWidth, centerDistance + halfWidth, bottomY, bottomY + Mathf.Max(0f, height), isDoor);
    }
}

// A straight wall as seen by the baseboard layout: its centerline, thickness and the spans along it that stay bare.
public readonly struct BaseboardWallInput
{
    public BaseboardWallInput(
        string wallId,
        Vector3 start,
        Vector3 end,
        float thickness,
        float bottomY,
        IReadOnlyList<Vector2> cutSpans,
        IReadOnlyList<WallOpeningSpan> openings = null,
        float topY = 0f)
    {
        WallId = wallId ?? string.Empty;
        Start = start;
        End = end;
        Thickness = thickness;
        BottomY = bottomY;
        CutSpans = cutSpans;
        Openings = openings;
        TopY = topY;
    }

    public string WallId { get; }
    public Vector3 Start { get; }
    public Vector3 End { get; }
    public float Thickness { get; }
    public float BottomY { get; }

    // World height of the wall top; not above BottomY when the caller left it out.
    public float TopY { get; }

    // Distances from Start (x = from, y = to) where no baseboard is placed, such as doors and floor-level windows.
    public IReadOnlyList<Vector2> CutSpans { get; }

    // The wall's doors and windows, without the baseboard cut margin.
    public IReadOnlyList<WallOpeningSpan> Openings { get; }

    // The same wall with nothing cut out of its baseboard, so its face runs on unbroken.
    public BaseboardWallInput WithoutCuts()
    {
        return new BaseboardWallInput(WallId, Start, End, Thickness, BottomY, null, Openings, TopY);
    }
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

    // A wall counts as standing inside the room when points this far past the match band lie in the room on both
    // sides, so a room drawn on a boundary wall's far face does not turn that wall into an interior one.
    private const float InteriorProbeClearance = 0.05f;

    // Boards and walls that only touch along an edge do not count as overlapping.
    private const float OverlapEpsilon = 0.0005f;

    // Float noise allowance for clipping. It must stay tiny: whatever a clip leaves out stays as overlap.
    private const float ClipEpsilon = 0.00001f;

    // Wall ends closer than this count as one joint, as walls sharing a vertex do in the editor.
    private const float EndpointJoinTolerance = 0.05f;

    private enum WallEndKind
    {
        // The interior stretch stops in the middle of the wall, where the room outline crosses it.
        None,

        // Another wall continues from this end, so the boards run on until they meet it.
        Joined,

        // The end stands free inside the room, so the boards wrap around its end face.
        Free,

        // The end sits on the room outline with nothing beyond, so the boards stop flush with it.
        Open,
    }

    // A long thin rectangle in XZ: a centerline from Origin along Axis, widened by HalfWidth on both sides.
    private readonly struct Strip
    {
        public Strip(string wallId, Vector3 origin, Vector3 axis, float length, float halfWidth)
        {
            WallId = wallId;
            Origin = origin;
            Axis = axis;
            Length = length;
            HalfWidth = halfWidth;
        }

        public string WallId { get; }
        public Vector3 Origin { get; }
        public Vector3 Axis { get; }
        public float Length { get; }
        public float HalfWidth { get; }
    }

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

        // The stretch the run covers before corner joins and end reaches; a piece left only in the reach,
        // past another wall, would poke out on that wall's far side.
        public Vector3 CoreStart;
        public Vector3 CoreEnd;

        // How far the wall is drawn past its centerline end where the run reaches that end, or 0 elsewhere.
        public float StartReach;
        public float EndReach;
        public bool JoinedAtStart;
        public bool JoinedAtEnd;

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
        ComputeEndReaches(walls, out float[] startReaches, out float[] endReaches);
        List<Strip> wallStrips = new List<Strip>(walls.Count);
        for (int i = 0; i < walls.Count; i++)
        {
            wallStrips.Add(CreateWallStrip(walls[i], startReaches[i], endReaches[i]));
        }

        List<PendingRun>[] edgeRuns = new List<PendingRun>[edgeCount];
        List<Vector2> intervals = new List<Vector2>();
        for (int i = 0; i < edgeCount; i++)
        {
            Vector3 a = Flatten(ccwPolygon[i]);
            Vector3 b = Flatten(ccwPolygon[(i + 1) % edgeCount]);
            edgeRuns[i] = new List<PendingRun>();
            CollectEdgeRuns(a, b, walls, excludedWallIds, startReaches, endReaches, intervals, edgeRuns[i]);
            edgeRuns[i].Sort((left, right) => left.EdgeStart.CompareTo(right.EdgeStart));
        }

        float thickness = Mathf.Max(0f, boardThickness);
        for (int i = 0; i < edgeCount; i++)
        {
            JoinCorner(edgeRuns[i], edgeRuns[(i + 1) % edgeCount], thickness);
        }

        // Boundary runs go first so they keep any spot an interior run would also cover.
        List<PendingRun> pending = new List<PendingRun>();
        for (int i = 0; i < edgeCount; i++)
        {
            for (int j = 0; j < edgeRuns[i].Count; j++)
            {
                PendingRun run = edgeRuns[i][j];

                // An end no corner join claimed runs on to where the wall is drawn to, which covers the end cap
                // the editor adds where this wall meets another one at the room's edge.
                if (!run.JoinedAtStart)
                {
                    run.Start -= run.Direction * run.StartReach;
                }

                if (!run.JoinedAtEnd)
                {
                    run.End += run.Direction * run.EndReach;
                }

                pending.Add(run);
            }
        }

        List<Vector3> polygon = new List<Vector3>(edgeCount);
        for (int i = 0; i < edgeCount; i++)
        {
            polygon.Add(Flatten(ccwPolygon[i]));
        }

        CollectInteriorWallRuns(polygon, walls, excludedWallIds, thickness, startReaches, endReaches, wallStrips, intervals, pending);
        EmitWithoutOverlaps(pending, wallStrips, thickness, results);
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
        float[] startReaches,
        float[] endReaches,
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
                float startReach = startUncut ? WallEndReach(startOnWall, wallLength, startReaches[i], endReaches[i]) : 0f;
                float endReach = endUncut ? WallEndReach(endOnWall, wallLength, startReaches[i], endReaches[i]) : 0f;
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
                    CoreStart = runStart,
                    CoreEnd = runEnd,
                    StartReach = startReach,
                    EndReach = endReach,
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

        incoming.JoinedAtEnd = true;
        outgoing.JoinedAtStart = true;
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

    // Walls with the room on both faces, such as a short wall jutting in from the outline, never border a room edge,
    // so they get runs on both faces here, plus a board across any end that stands free in the room.
    private static void CollectInteriorWallRuns(
        List<Vector3> polygon,
        IReadOnlyList<BaseboardWallInput> walls,
        ICollection<string> excludedWallIds,
        float boardThickness,
        float[] startReaches,
        float[] endReaches,
        List<Strip> wallStrips,
        List<Vector2> intervals,
        List<PendingRun> output)
    {
        List<float> breaks = new List<float>();
        List<Vector2> interiorSpans = new List<Vector2>();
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

            Vector3 direction = wallVector / wallLength;
            Vector3 right = WallSideXZ.RightNormal(direction);
            float halfThickness = Mathf.Max(0f, wall.Thickness * 0.5f);
            float probeOffset = halfThickness + WallMatchMargin + InteriorProbeClearance;
            Vector3 rightProbeStart = wallStart + right * probeOffset;
            Vector3 leftProbeStart = wallStart - right * probeOffset;

            breaks.Clear();
            breaks.Add(0f);
            breaks.Add(wallLength);
            AddPolygonCrossings(rightProbeStart, direction, wallLength, polygon, breaks);
            AddPolygonCrossings(leftProbeStart, direction, wallLength, polygon, breaks);
            breaks.Sort();

            interiorSpans.Clear();
            for (int j = 0; j + 1 < breaks.Count; j++)
            {
                float from = breaks[j];
                float to = breaks[j + 1];
                if (to - from < GeometryTolerance.MinimumWallLength)
                {
                    continue;
                }

                float middle = (from + to) * 0.5f;
                if (!PolygonXZ.ContainsPoint(rightProbeStart + direction * middle, polygon)
                    || !PolygonXZ.ContainsPoint(leftProbeStart + direction * middle, polygon))
                {
                    continue;
                }

                int last = interiorSpans.Count - 1;
                if (last >= 0 && interiorSpans[last].y >= from - GeometryTolerance.MinimumWallLength)
                {
                    interiorSpans[last] = new Vector2(interiorSpans[last].x, to);
                }
                else
                {
                    interiorSpans.Add(new Vector2(from, to));
                }
            }

            for (int j = 0; j < interiorSpans.Count; j++)
            {
                Vector2 span = interiorSpans[j];
                WallEndKind startKind = span.x <= GeometryTolerance.MinimumWallLength
                    ? ClassifyWallEnd(wallStart, -direction, halfThickness, boardThickness, i, wallStrips, polygon)
                    : WallEndKind.None;
                WallEndKind endKind = span.y >= wallLength - GeometryTolerance.MinimumWallLength
                    ? ClassifyWallEnd(wallStart + direction * wallLength, direction, halfThickness, boardThickness, i, wallStrips, polygon)
                    : WallEndKind.None;
                float from = span.x - FaceReach(startKind, startReaches[i], boardThickness);
                float to = span.y + FaceReach(endKind, endReaches[i], boardThickness);

                AddInteriorFaceRuns(wall, wallStart, direction, right, halfThickness, from, to, span, intervals, output);
                AddInteriorFaceRuns(wall, wallStart, direction, -right, halfThickness, from, to, span, intervals, output);
                if (WallEndKind.Free == startKind)
                {
                    output.Add(CreateEndCapRun(wall, wallStart - direction * startReaches[i], -direction, halfThickness));
                }

                if (WallEndKind.Free == endKind)
                {
                    output.Add(CreateEndCapRun(
                        wall,
                        wallStart + direction * (wallLength + endReaches[i]),
                        direction,
                        halfThickness));
                }
            }
        }
    }

    private static WallEndKind ClassifyWallEnd(
        Vector3 endPoint,
        Vector3 outward,
        float halfThickness,
        float boardThickness,
        int wallIndex,
        List<Strip> wallStrips,
        List<Vector3> polygon)
    {
        Vector3 joinProbe = endPoint + outward * (halfThickness * 0.5f + OverlapEpsilon);
        for (int i = 0; i < wallStrips.Count; i++)
        {
            if (i != wallIndex && IsInside(wallStrips[i], joinProbe))
            {
                return WallEndKind.Joined;
            }
        }

        Vector3 capProbe = endPoint + outward * (halfThickness + Mathf.Max(boardThickness, GeometryTolerance.MinimumWallLength) * 0.5f);
        return PolygonXZ.ContainsPoint(capProbe, polygon) ? WallEndKind.Free : WallEndKind.Open;
    }

    // How far the face boards run past the wall's centerline end: to where the wall is drawn, plus the board
    // thickness to reach the corner square that the next board or the end cap leaves open.
    private static float FaceReach(WallEndKind kind, float wallReach, float boardThickness)
    {
        switch (kind)
        {
            case WallEndKind.Joined:
            case WallEndKind.Free:
                return wallReach + boardThickness;
            case WallEndKind.Open:
                return wallReach;
            default:
                return 0f;
        }
    }

    // The reach of the wall end at distance onWall along it, or 0 when that point is not one of its ends.
    private static float WallEndReach(float onWall, float wallLength, float startReach, float endReach)
    {
        if (onWall <= GeometryTolerance.MinimumWallLength)
        {
            return startReach;
        }

        return onWall >= wallLength - GeometryTolerance.MinimumWallLength ? endReach : 0f;
    }

    // How far each wall is drawn past its centerline ends, as the editor's wall view does: at least half its
    // thickness, and at an end shared with another wall, far enough to fill the joint up to that wall's far face.
    private static void ComputeEndReaches(IReadOnlyList<BaseboardWallInput> walls, out float[] startReaches, out float[] endReaches)
    {
        startReaches = new float[walls.Count];
        endReaches = new float[walls.Count];
        for (int i = 0; i < walls.Count; i++)
        {
            float halfThickness = Mathf.Max(0f, walls[i].Thickness * 0.5f);
            startReaches[i] = halfThickness;
            endReaches[i] = halfThickness;
            if (!TryGetAxis(walls[i], out Vector3 start, out Vector3 end, out Vector3 direction))
            {
                continue;
            }

            for (int j = 0; j < walls.Count; j++)
            {
                if (j == i || !TryGetAxis(walls[j], out Vector3 otherStart, out Vector3 otherEnd, out Vector3 otherDirection))
                {
                    continue;
                }

                float otherHalf = Mathf.Max(0f, walls[j].Thickness * 0.5f);
                startReaches[i] = Mathf.Max(startReaches[i], JoinReach(start, direction, halfThickness, otherStart, otherEnd, otherDirection, otherHalf));
                endReaches[i] = Mathf.Max(endReaches[i], JoinReach(end, -direction, halfThickness, otherStart, otherEnd, otherDirection, otherHalf));
            }
        }
    }

    // Mirrors WallTopologyService.CalculateJoinExtension for two walls sharing an end point.
    private static float JoinReach(
        Vector3 sharedPoint,
        Vector3 intoWall,
        float halfThickness,
        Vector3 otherStart,
        Vector3 otherEnd,
        Vector3 otherDirection,
        float otherHalfThickness)
    {
        Vector3 intoOther;
        if ((otherStart - sharedPoint).sqrMagnitude <= EndpointJoinTolerance * EndpointJoinTolerance)
        {
            intoOther = otherDirection;
        }
        else if ((otherEnd - sharedPoint).sqrMagnitude <= EndpointJoinTolerance * EndpointJoinTolerance)
        {
            intoOther = -otherDirection;
        }
        else
        {
            return 0f;
        }

        Vector3 normal = new Vector3(-intoWall.z, 0f, intoWall.x);
        Vector3 otherNormal = new Vector3(-intoOther.z, 0f, intoOther.x);
        float best = otherHalfThickness;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 origin = sharedPoint + normal * (sign * halfThickness);
            for (int otherSign = -1; otherSign <= 1; otherSign += 2)
            {
                Vector3 otherOrigin = sharedPoint + otherNormal * (otherSign * otherHalfThickness);
                float denominator = intoWall.x * intoOther.z - intoWall.z * intoOther.x;
                if (Mathf.Abs(denominator) <= CornerTurnEpsilon)
                {
                    continue;
                }

                Vector3 delta = otherOrigin - origin;
                float distance = (delta.x * intoOther.z - delta.z * intoOther.x) / denominator;
                float otherDistance = (delta.x * intoWall.z - delta.z * intoWall.x) / denominator;
                if (distance >= 0f && otherDistance >= 0f)
                {
                    best = Mathf.Max(best, distance);
                }
            }
        }

        return best;
    }

    private static bool TryGetAxis(BaseboardWallInput wall, out Vector3 start, out Vector3 end, out Vector3 direction)
    {
        start = Flatten(wall.Start);
        end = Flatten(wall.End);
        Vector3 vector = end - start;
        float length = vector.magnitude;
        direction = length >= GeometryTolerance.MinimumWallLength ? vector / length : Vector3.zero;
        return length >= GeometryTolerance.MinimumWallLength;
    }

    private static void AddInteriorFaceRuns(
        BaseboardWallInput wall,
        Vector3 wallStart,
        Vector3 wallDirection,
        Vector3 faceNormal,
        float halfThickness,
        float from,
        float to,
        Vector2 interiorSpan,
        List<Vector2> intervals,
        List<PendingRun> output)
    {
        Vector3 faceOrigin = wallStart + faceNormal * halfThickness;

        // Walk each face with the room on the left, as the outline runs do.
        Vector3 runDirection = WallSideXZ.RightNormal(faceNormal);
        bool alongWall = Vector3.Dot(runDirection, wallDirection) >= 0f;
        WallSide side = Vector3.Dot(faceNormal, WallSideXZ.RightNormal(wallDirection)) >= 0f ? WallSide.Right : WallSide.Left;

        intervals.Clear();
        SubtractSpans(from, to, wall.CutSpans, intervals);
        for (int i = 0; i < intervals.Count; i++)
        {
            float coreFrom = Mathf.Max(intervals[i].x, interiorSpan.x);
            float coreTo = Mathf.Min(intervals[i].y, interiorSpan.y);
            if (coreTo - coreFrom < GeometryTolerance.MinimumWallLength)
            {
                continue;
            }

            Vector3 p0 = faceOrigin + wallDirection * intervals[i].x;
            Vector3 p1 = faceOrigin + wallDirection * intervals[i].y;
            Vector3 core0 = faceOrigin + wallDirection * coreFrom;
            Vector3 core1 = faceOrigin + wallDirection * coreTo;
            output.Add(new PendingRun
            {
                WallId = wall.WallId,
                Side = side,
                Start = alongWall ? p0 : p1,
                End = alongWall ? p1 : p0,
                Direction = alongWall ? wallDirection : -wallDirection,
                Inward = faceNormal,
                BottomY = wall.BottomY,
                HalfWallThickness = halfThickness,
                CoreStart = alongWall ? core0 : core1,
                CoreEnd = alongWall ? core1 : core0,
            });
        }
    }

    private static PendingRun CreateEndCapRun(BaseboardWallInput wall, Vector3 faceCenter, Vector3 outward, float halfThickness)
    {
        Vector3 runDirection = WallSideXZ.RightNormal(outward);
        Vector3 start = faceCenter - runDirection * halfThickness;
        Vector3 end = faceCenter + runDirection * halfThickness;
        return new PendingRun
        {
            WallId = wall.WallId,
            Side = WallSide.None,
            Start = start,
            End = end,
            Direction = runDirection,
            Inward = outward,
            BottomY = wall.BottomY,
            HalfWallThickness = halfThickness,
            CoreStart = start,
            CoreEnd = end,
        };
    }

    // Cuts each run where its board would sit inside another wall or on top of a board placed before it,
    // then emits the remaining pieces in order.
    private static void EmitWithoutOverlaps(
        List<PendingRun> pending,
        List<Strip> wallStrips,
        float boardThickness,
        List<BaseboardRun> results)
    {
        float halfBoard = boardThickness * 0.5f;
        List<Strip> placedBoards = new List<Strip>();
        List<Vector2> pieces = new List<Vector2>();
        for (int i = 0; i < pending.Count; i++)
        {
            PendingRun run = pending[i];
            float length = Vector3.Dot(run.End - run.Start, run.Direction);
            if (length < GeometryTolerance.MinimumWallLength)
            {
                continue;
            }

            // The board's own centerline stands in for the board: it is inside a wall or another board exactly
            // where the two overlap.
            Vector3 boardLineStart = run.Start + run.Inward * halfBoard;
            pieces.Clear();
            pieces.Add(new Vector2(0f, length));
            for (int j = 0; j < wallStrips.Count; j++)
            {
                if (!string.Equals(wallStrips[j].WallId, run.WallId, System.StringComparison.Ordinal)
                    && TryClipLine(boardLineStart, run.Direction, length, wallStrips[j], out Vector2 inside))
                {
                    RemoveSpan(pieces, inside);
                }
            }

            for (int j = 0; j < placedBoards.Count && halfBoard > 0f; j++)
            {
                if (TryClipLine(boardLineStart, run.Direction, length, placedBoards[j], out Vector2 inside))
                {
                    RemoveSpan(pieces, inside);
                }
            }

            float coreFrom = Vector3.Dot(run.CoreStart - run.Start, run.Direction);
            float coreTo = Vector3.Dot(run.CoreEnd - run.Start, run.Direction);
            for (int j = 0; j < pieces.Count; j++)
            {
                if (pieces[j].y - pieces[j].x < GeometryTolerance.MinimumWallLength
                    || pieces[j].y <= coreFrom + OverlapEpsilon
                    || pieces[j].x >= coreTo - OverlapEpsilon)
                {
                    continue;
                }

                Vector3 start = run.Start + run.Direction * pieces[j].x;
                Vector3 end = run.Start + run.Direction * pieces[j].y;
                results.Add(new BaseboardRun(run.WallId, run.Side, start, end, run.Inward, run.BottomY));
                if (halfBoard > 0f)
                {
                    placedBoards.Add(new Strip(
                        run.WallId,
                        start + run.Inward * halfBoard,
                        run.Direction,
                        pieces[j].y - pieces[j].x,
                        halfBoard));
                }
            }
        }
    }

    // A wall's body as drawn: its centerline widened to its thickness and run on past each end by its reach there.
    private static Strip CreateWallStrip(BaseboardWallInput wall, float startReach, float endReach)
    {
        if (!TryGetAxis(wall, out Vector3 start, out Vector3 end, out Vector3 axis))
        {
            return new Strip(wall.WallId, start, Vector3.right, 0f, 0f);
        }

        float length = Vector3.Distance(start, end);
        float halfThickness = Mathf.Max(0f, wall.Thickness * 0.5f);
        return new Strip(wall.WallId, start - axis * startReach, axis, length + startReach + endReach, halfThickness);
    }

    private static bool IsInside(Strip strip, Vector3 point)
    {
        if (strip.Length <= 0f)
        {
            return false;
        }

        Vector3 local = point - strip.Origin;
        float along = Vector3.Dot(local, strip.Axis);
        float across = Vector3.Dot(local, WallSideXZ.RightNormal(strip.Axis));
        return along > OverlapEpsilon
            && along < strip.Length - OverlapEpsilon
            && Mathf.Abs(across) < strip.HalfWidth - OverlapEpsilon;
    }

    // The part of the segment start + direction * [0, length] strictly inside the strip, as distances along it.
    private static bool TryClipLine(Vector3 start, Vector3 direction, float length, Strip strip, out Vector2 inside)
    {
        inside = Vector2.zero;
        if (strip.Length <= 0f || strip.HalfWidth <= ClipEpsilon)
        {
            return false;
        }

        Vector3 local = start - strip.Origin;
        Vector3 across = WallSideXZ.RightNormal(strip.Axis);
        float from = 0f;
        float to = length;
        if (!ClipRange(Vector3.Dot(local, strip.Axis), Vector3.Dot(direction, strip.Axis), 0f, strip.Length, ref from, ref to)
            || !ClipRange(Vector3.Dot(local, across), Vector3.Dot(direction, across), -strip.HalfWidth + ClipEpsilon, strip.HalfWidth - ClipEpsilon, ref from, ref to))
        {
            return false;
        }

        inside = new Vector2(from, to);
        return true;
    }

    // Narrows [from, to] to the distances s where min < value + rate * s < max.
    private static bool ClipRange(float value, float rate, float min, float max, ref float from, ref float to)
    {
        if (Mathf.Abs(rate) < 0.000001f)
        {
            return value > min && value < max && from < to;
        }

        float a = (min - value) / rate;
        float b = (max - value) / rate;
        from = Mathf.Max(from, Mathf.Min(a, b));
        to = Mathf.Min(to, Mathf.Max(a, b));
        return to - from > ClipEpsilon;
    }

    private static void RemoveSpan(List<Vector2> pieces, Vector2 span)
    {
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            Vector2 piece = pieces[i];
            if (span.y <= piece.x || span.x >= piece.y)
            {
                continue;
            }

            pieces.RemoveAt(i);
            if (span.y < piece.y)
            {
                pieces.Insert(i, new Vector2(span.y, piece.y));
            }

            if (span.x > piece.x)
            {
                pieces.Insert(i, new Vector2(piece.x, span.x));
            }
        }
    }

    // Adds the distances along start + direction * [0, length] where the line crosses an edge of the polygon.
    private static void AddPolygonCrossings(Vector3 start, Vector3 direction, float length, List<Vector3> polygon, List<float> breaks)
    {
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector3 a = polygon[i];
            Vector3 edge = polygon[(i + 1) % polygon.Count] - a;
            float denominator = direction.x * edge.z - direction.z * edge.x;
            if (Mathf.Abs(denominator) < CornerTurnEpsilon)
            {
                continue;
            }

            Vector3 delta = a - start;
            float along = (delta.x * edge.z - delta.z * edge.x) / denominator;
            float onEdge = (delta.x * direction.z - delta.z * direction.x) / denominator;
            if (along > 0f && along < length && onEdge >= 0f && onEdge <= 1f)
            {
                breaks.Add(along);
            }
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
