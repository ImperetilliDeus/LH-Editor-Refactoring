using System.Collections.Generic;
using UnityEngine;

// Pure rules for dragging along split wall lines: the segment a split point may slide on, and the new span of a
// chain element once its vertices have moved.
public static class LinearSplitChainPlanner
{
    private const float CollinearDotThreshold = 0.999f;

    // The element whose direction the split point slides along: a container whose outer split point is dragged
    // wins, otherwise the first element that has the vertex. -1 when none has it.
    public static int ResolvePrimarySplitDragIndex(int vertexId, IReadOnlyList<LinearChainElementData> elements)
    {
        for (int i = 0; i < elements.Count; i++)
        {
            if (elements[i].isContainer && elements[i].IsSplitPointVertex(vertexId))
            {
                return i;
            }
        }

        for (int i = 0; i < elements.Count; i++)
        {
            if (elements[i].ContainsVertexId(vertexId))
            {
                return i;
            }
        }

        return -1;
    }

    // Covers the primary element and every collinear element at the vertex. Fails when the primary element or the
    // covered range is too short.
    public static bool TryGetSplitPointDragSegment(
        int vertexId,
        IReadOnlyList<LinearChainElementData> elements,
        float minimumWallLength,
        float planeHeight,
        out Vector3 segmentStart,
        out Vector3 segmentEnd)
    {
        segmentStart = Vector3.zero;
        segmentEnd = Vector3.zero;
        int primaryIndex = ResolvePrimarySplitDragIndex(vertexId, elements);
        if (primaryIndex < 0)
        {
            return false;
        }

        LinearChainElementData primaryElement = elements[primaryIndex];
        Vector3 axis = primaryElement.endPoint - primaryElement.startPoint;
        axis.y = 0f;
        float axisLength = axis.magnitude;
        if (axisLength <= minimumWallLength)
        {
            return false;
        }

        axis /= axisLength;
        Vector3 origin = primaryElement.startPoint;
        origin.y = planeHeight;
        float minDistance = 0f;
        float maxDistance = axisLength;

        for (int i = 0; i < elements.Count; i++)
        {
            LinearChainElementData element = elements[i];
            if (!element.ContainsVertexId(vertexId))
            {
                continue;
            }

            Vector3 direction = element.endPoint - element.startPoint;
            direction.y = 0f;
            float length = direction.magnitude;
            if (length <= minimumWallLength)
            {
                continue;
            }

            direction /= length;
            if (Mathf.Abs(Vector3.Dot(direction, axis)) < CollinearDotThreshold)
            {
                continue;
            }

            float startDistance = Vector3.Dot(element.startPoint - origin, axis);
            float endDistance = Vector3.Dot(element.endPoint - origin, axis);
            minDistance = Mathf.Min(minDistance, startDistance, endDistance);
            maxDistance = Mathf.Max(maxDistance, startDistance, endDistance);
        }

        if (maxDistance - minDistance <= minimumWallLength * 2f)
        {
            return false;
        }

        segmentStart = origin + axis * minDistance;
        segmentEnd = origin + axis * maxDistance;
        segmentStart.y = planeHeight;
        segmentEnd.y = planeHeight;
        return true;
    }

    // Maps a chain step (first vertex to second vertex) onto the element's own start/end order.
    public static bool TryResolveSpan(
        LinearChainElementData element,
        int firstVertexId,
        int secondVertexId,
        Vector3 firstPoint,
        Vector3 secondPoint,
        out Vector3 startPoint,
        out Vector3 endPoint)
    {
        bool forward = element.startVertexId == firstVertexId && element.endVertexId == secondVertexId;
        bool reverse = element.startVertexId == secondVertexId && element.endVertexId == firstVertexId;
        startPoint = forward ? firstPoint : reverse ? secondPoint : Vector3.zero;
        endPoint = forward ? secondPoint : reverse ? firstPoint : Vector3.zero;
        return forward || reverse;
    }

    // The element's span with every end at vertexId moved to point.
    public static void MoveVertex(
        LinearChainElementData element,
        int vertexId,
        Vector3 point,
        out Vector3 startPoint,
        out Vector3 endPoint)
    {
        startPoint = element.startVertexId == vertexId ? point : element.startPoint;
        endPoint = element.endVertexId == vertexId ? point : element.endPoint;
    }
}
