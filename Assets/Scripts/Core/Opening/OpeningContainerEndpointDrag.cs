using System.Collections.Generic;
using UnityEngine;

// Pure rules for dragging an outer vertex of an opening container: the span before and after the drag, how short
// the container may get, and which wall to select once the drag ends.
public static class OpeningContainerEndpointDrag
{
    // The span at plane height and its direction. Fails when the span is shorter than minimumWallLength.
    public static bool TryGetSpan(
        Vector3 start,
        Vector3 end,
        float planeHeight,
        float minimumWallLength,
        out Vector3 spanStart,
        out Vector3 spanEnd,
        out Vector3 direction)
    {
        spanStart = start;
        spanEnd = end;
        spanStart.y = planeHeight;
        spanEnd.y = planeHeight;
        direction = spanEnd - spanStart;
        direction.y = 0f;
        float length = direction.magnitude;
        if (length < minimumWallLength)
        {
            return false;
        }

        direction /= length;
        return true;
    }

    // XZ length of the span once the dragged end moves to movedPoint and the other end stays.
    public static float DraggedLength(Vector3 spanStart, Vector3 spanEnd, bool isDraggingStart, Vector3 movedPoint)
    {
        Vector3 fixedPoint = isDraggingStart ? spanEnd : spanStart;
        Vector3 delta = isDraggingStart ? fixedPoint - movedPoint : movedPoint - fixedPoint;
        delta.y = 0f;
        return delta.magnitude;
    }

    // New span for a dragged outer end: rejected below minimumWallLength, pushed out to minimumContainerLength.
    public static bool TryResolveDraggedSpan(
        Vector3 spanStart,
        Vector3 spanEnd,
        bool isDraggingStart,
        Vector3 movedPoint,
        float minimumWallLength,
        float minimumContainerLength,
        out Vector3 newStart,
        out Vector3 newEnd)
    {
        Vector3 fixedPoint = isDraggingStart ? spanEnd : spanStart;
        newStart = spanStart;
        newEnd = spanEnd;
        Vector3 newDirection = movedPoint - fixedPoint;
        newDirection.y = 0f;
        float newLength = newDirection.magnitude;
        if (newLength < minimumWallLength)
        {
            return false;
        }

        if (newLength < minimumContainerLength)
        {
            movedPoint = PolylineXZ.PointAtDistanceToward(fixedPoint, movedPoint, minimumContainerLength);
        }

        newStart = isDraggingStart ? movedPoint : fixedPoint;
        newEnd = isDraggingStart ? fixedPoint : movedPoint;
        return true;
    }

    // Length the container needs, measured from its fixed end, so that every opening keeps minimumWallLength
    // before the dragged end. Opening centers are distances along the container of length spanLength.
    public static float MinimumLengthForOpenings(
        IReadOnlyList<OpeningData> openings,
        float spanLength,
        bool isDraggingStart,
        float minimumWallLength)
    {
        float requiredLength = minimumWallLength;
        if (openings == null)
        {
            return requiredLength;
        }

        for (int i = 0; i < openings.Count; i++)
        {
            float halfWidth = openings[i].width * 0.5f;
            float farEdge = isDraggingStart
                ? spanLength - (openings[i].centerDistance - halfWidth)
                : openings[i].centerDistance + halfWidth;
            requiredLength = Mathf.Max(requiredLength, farEdge + minimumWallLength);
        }

        return requiredLength;
    }

    // Shortest container that still holds every opening with a wall of at least wallLength before, between and
    // after them. A split point dragged along the line may carry openings over to the neighbour, so it is not held
    // to the openings' positions, only to this.
    public static float MinimumLengthToHoldOpenings(IReadOnlyList<OpeningData> openings, float wallLength)
    {
        int count = openings != null ? openings.Count : 0;
        float requiredLength = wallLength * (count + 1);
        for (int i = 0; i < count; i++)
        {
            requiredLength += openings[i].width;
        }

        return requiredLength;
    }

    // MinimumLengthToHoldOpenings for only the openings still on the container's side of the dragged split point,
    // splitDistance along the drag-start span. With a plain wall beyond the split point, the openings it has passed
    // go over to that wall when the drag ends and need no room here.
    public static float MinimumLengthToHoldOpeningsPast(
        IReadOnlyList<OpeningData> openings,
        float splitDistance,
        bool isDraggingStart,
        float wallLength)
    {
        int count = 0;
        float widths = 0f;
        int openingCount = openings != null ? openings.Count : 0;
        for (int i = 0; i < openingCount; i++)
        {
            if (IsPassedBySplitPoint(openings[i].centerDistance, splitDistance, isDraggingStart))
            {
                continue;
            }

            count++;
            widths += openings[i].width;
        }

        return widths + wallLength * (count + 1);
    }

    // The rule the repartition on release uses: an opening whose center the dragged outer end has gone past moves
    // over to the wall beyond it.
    public static bool IsPassedBySplitPoint(float centerDistance, float splitDistance, bool isDraggingStart)
    {
        return isDraggingStart ? centerDistance < splitDistance : centerDistance > splitDistance;
    }

    // True when the other outer end is a split point, so the drag continues along the straight split line.
    public static bool ContinuesThroughOppositeSplitPoint(OpeningContainerData container, int draggedVertexId)
    {
        if (draggedVertexId <= 0)
        {
            return false;
        }

        if (draggedVertexId == container.OuterStartVertexId)
        {
            return container.OuterEndSplitPoint;
        }

        if (draggedVertexId == container.OuterEndVertexId)
        {
            return container.OuterStartSplitPoint;
        }

        return false;
    }

    public static bool IsDraggingOuterSplitPoint(OpeningContainerData container, int draggedVertexId)
    {
        return (draggedVertexId == container.OuterStartVertexId && container.OuterStartSplitPoint) ||
               (draggedVertexId == container.OuterEndVertexId && container.OuterEndSplitPoint);
    }

    // Distance along the container of the wall to select after a drag: the dragged outer end, otherwise the
    // projection of the released point, clamped to the container.
    public static float PreferredSelectionDistance(OpeningContainerData container, int draggedVertexId, Vector3 releasedPoint)
    {
        float preferredDistance = Vector3.Dot(releasedPoint - container.WallStart, container.WallDirection);
        if (draggedVertexId == container.OuterStartVertexId)
        {
            preferredDistance = 0f;
        }
        else if (draggedVertexId == container.OuterEndVertexId)
        {
            preferredDistance = container.WallLength;
        }

        return Mathf.Clamp(preferredDistance, 0f, container.WallLength);
    }
}
