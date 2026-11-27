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

    // Length the container needs so that the given inner vertex stays minimumWallLength away from the dragged end.
    // The outer vertex on the dragged side only needs minimumWallLength.
    public static float MinimumLengthForPoint(
        Vector3 point,
        int vertexId,
        bool isDraggingStart,
        int outerStartVertexId,
        int outerEndVertexId,
        Vector3 oldStart,
        Vector3 oldEnd,
        Vector3 oldDirection,
        float minimumWallLength,
        float planeHeight)
    {
        point.y = planeHeight;

        if (isDraggingStart)
        {
            if (vertexId == outerStartVertexId)
            {
                return minimumWallLength;
            }

            float distanceFromEnd = Vector3.Dot(oldEnd - point, oldDirection);
            return distanceFromEnd + minimumWallLength;
        }

        if (vertexId == outerEndVertexId)
        {
            return minimumWallLength;
        }

        float distanceFromStart = Vector3.Dot(point - oldStart, oldDirection);
        return distanceFromStart + minimumWallLength;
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
