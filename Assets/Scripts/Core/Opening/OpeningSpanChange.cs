using System.Collections.Generic;
using UnityEngine;

// How far a span change moved the wall and which ends moved; Reposition takes these.
public struct OpeningSpanPlan
{
    public Vector3 Start;
    public Vector3 End;
    public float OldLength;
    public float NewLength;
    public bool MovedStart;
    public bool MovedEnd;
    public bool Translated;
}

// Where a wall's openings go when its length changes during a drag: each opening keeps its place relative to
// the end that did not move (LinearSpan.ResolveCenterAfterSpanChange), measured from the drag-start layout, and is
// then kept on the wall with at least sideWall of wall beside it.
public static class OpeningSpanChange
{
    // The edge pieces must stay placeable even where the side wall rule allows none (see GeometryTolerance).
    public static float SideWall(float minimumSideWall)
    {
        return System.Math.Max(minimumSideWall, GeometryTolerance.MinimumWallLength + GeometryTolerance.WallPieceLayoutMargin);
    }

    // openings: the wall's openings in their stored order, updated in place; they are visited by position along the
    // wall and paired with baselineSorted, the drag-start openings sorted the same way. Each clamp sees the openings
    // already moved before it.
    public static void Reposition(
        OpeningContainerData container,
        List<OpeningData> openings,
        IReadOnlyList<OpeningData> baselineSorted,
        float oldLength,
        float newLength,
        bool movedStart,
        bool movedEnd,
        bool translated,
        float sideWall)
    {
        var order = new List<int>(openings.Count);
        for (int i = 0; i < openings.Count; i++)
        {
            order.Add(i);
        }

        order.Sort((left, right) => openings[left].centerDistance.CompareTo(openings[right].centerDistance));
        int count = System.Math.Min(baselineSorted != null ? baselineSorted.Count : 0, order.Count);
        for (int i = 0; i < count; i++)
        {
            int index = order[i];
            float desired = LinearSpan.ResolveCenterAfterSpanChange(
                baselineSorted[i].centerDistance,
                oldLength,
                newLength,
                movedStart,
                movedEnd,
                translated);
            OpeningData opening = openings[index];
            opening.centerDistance = OpeningLayoutService.ClampCenterDistance(container, openings, index, opening.width, desired, sideWall);
            openings[index] = opening;
        }
    }

    // The span a drag gives a wall with openings (WallOpeningPlacementManager.ApplyContainerSpanFromExternalDrag).
    // baseline is the wall as the drag found it, with its drag-start span and end flags; a single moved end is
    // kept clear of the drag-start openings, unless constrainsSplitEnd is false (a rescaled split chain, which places
    // every wall itself). False when either length is not above minimumSegmentLength, and the wall must stay as it is.
    public static bool TryPlanSpan(
        OpeningContainerData baseline,
        IReadOnlyList<OpeningData> baselineOpenings,
        Vector3 newStart,
        Vector3 newEnd,
        float minimumSegmentLength,
        out OpeningSpanPlan plan,
        bool constrainsSplitEnd = true)
    {
        plan = default;
        Vector3 baselineStart = baseline.WallStart;
        Vector3 baselineEnd = baseline.WallEnd;
        plan.OldLength = Vector3.Distance(baselineStart, baselineEnd);
        if (plan.OldLength <= minimumSegmentLength || Vector3.Distance(newStart, newEnd) <= minimumSegmentLength)
        {
            return false;
        }

        plan.MovedStart = (newStart - baselineStart).sqrMagnitude > 0.000001f;
        plan.MovedEnd = (newEnd - baselineEnd).sqrMagnitude > 0.000001f;
        Vector3 startDelta = newStart - baselineStart;
        Vector3 endDelta = newEnd - baselineEnd;
        plan.Translated = plan.MovedStart && plan.MovedEnd && (startDelta - endDelta).sqrMagnitude <= 0.000001f;

        if (constrainsSplitEnd && plan.MovedStart != plan.MovedEnd)
        {
            int draggedVertexId = plan.MovedStart ? baseline.OuterStartVertexId : baseline.OuterEndVertexId;
            if (OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
                    baseline,
                    baselineOpenings ?? System.Array.Empty<OpeningData>(),
                    draggedVertexId,
                    plan.MovedStart ? newStart : newEnd,
                    minimumSegmentLength,
                    out Vector3 constrainedPoint))
            {
                if (plan.MovedStart)
                {
                    newStart = constrainedPoint;
                }
                else
                {
                    newEnd = constrainedPoint;
                }
            }
        }

        plan.Start = newStart;
        plan.End = newEnd;
        plan.NewLength = Vector3.Distance(newStart, newEnd);
        return plan.NewLength > minimumSegmentLength;
    }
}
