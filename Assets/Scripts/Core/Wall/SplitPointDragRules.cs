using System;
using System.Collections.Generic;
using UnityEngine;

// A wall end at the dragged split point: a plain wall, or a container seen through its outer ends together with
// how it was when the drag started.
public struct SplitDragElement
{
    // The element's ends now.
    public LinearChainElementData data;
    public bool isContainer;
    // Containers only: false when the drag-start state is unknown.
    public bool hasBaseline;
    // Containers only: the container with its drag-start span.
    public OpeningContainerData baseline;
    public IReadOnlyList<OpeningData> baselineOpenings;
}

// Dragging a split point along its wall line: where the point may go and whether a frame is taken. Containers are
// measured from their drag-start state, so holding the pointer still does not keep shrinking them.
public static class SplitPointDragRules
{
    // The limit a constraint pushes the point onto; float error there must not reject the frame.
    public const float LengthTolerance = 0.0001f;

    // Keeps the point out of the openings of every container at it, and each container long enough for its
    // openings.
    public static Vector3 Constrain(
        int vertexId,
        IReadOnlyList<SplitDragElement> elements,
        Vector3 desiredPoint,
        float minimumWallLength,
        float planeY)
    {
        Vector3 constrainedPoint = desiredPoint;
        for (int i = 0; i < elements.Count; i++)
        {
            SplitDragElement element = elements[i];
            if (!element.isContainer || !element.hasBaseline)
            {
                continue;
            }

            if (!OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
                    element.baseline,
                    element.baselineOpenings ?? Array.Empty<OpeningData>(),
                    vertexId,
                    constrainedPoint,
                    minimumWallLength,
                    out Vector3 nextPoint))
            {
                continue;
            }

            constrainedPoint = nextPoint;

            bool isDraggingStart = vertexId == element.baseline.OuterStartVertexId;
            bool isDraggingEnd = vertexId == element.baseline.OuterEndVertexId;
            if (!isDraggingStart && !isDraggingEnd)
            {
                continue;
            }

            if (!OpeningContainerEndpointDrag.TryGetSpan(
                    element.baseline.WallStart,
                    element.baseline.WallEnd,
                    planeY,
                    minimumWallLength,
                    out Vector3 oldStart,
                    out Vector3 oldEnd,
                    out _))
            {
                continue;
            }

            float minimumContainerLength = MinimumContainerLength(element, vertexId, isDraggingStart, oldStart, oldEnd, minimumWallLength);
            if (OpeningContainerEndpointDrag.TryResolveDraggedSpan(
                    oldStart,
                    oldEnd,
                    isDraggingStart,
                    constrainedPoint,
                    minimumWallLength,
                    minimumContainerLength,
                    out Vector3 newStart,
                    out Vector3 newEnd))
            {
                Vector3 movedPoint = isDraggingStart ? newStart : newEnd;
                movedPoint.y = constrainedPoint.y;
                constrainedPoint = movedPoint;
            }
        }

        return constrainedPoint;
    }

    // Whether moving the vertex to the point leaves every container long enough for its openings and every plain
    // wall longer than the minimum. A refused frame leaves the walls where the last taken frame put them.
    public static bool CanApply(
        int vertexId,
        IReadOnlyList<SplitDragElement> elements,
        Vector3 desiredPoint,
        float minimumWallLength,
        float planeY)
    {
        if (elements == null || elements.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < elements.Count; i++)
        {
            SplitDragElement element = elements[i];
            Vector3 startPoint = element.data.startPoint;
            Vector3 endPoint = element.data.endPoint;
            if (element.data.startVertexId == vertexId)
            {
                startPoint = desiredPoint;
            }
            else if (element.data.endVertexId == vertexId)
            {
                endPoint = desiredPoint;
            }
            else
            {
                continue;
            }

            if (element.isContainer)
            {
                bool isDraggingStart = vertexId == element.baseline.OuterStartVertexId;
                bool isDraggingEnd = vertexId == element.baseline.OuterEndVertexId;
                if (!isDraggingStart && !isDraggingEnd)
                {
                    continue;
                }

                if (!element.hasBaseline ||
                    !OpeningContainerEndpointDrag.TryGetSpan(
                        element.baseline.WallStart,
                        element.baseline.WallEnd,
                        planeY,
                        minimumWallLength,
                        out Vector3 oldStart,
                        out Vector3 oldEnd,
                        out _))
                {
                    return false;
                }

                float newLength = OpeningContainerEndpointDrag.DraggedLength(
                    oldStart,
                    oldEnd,
                    isDraggingStart,
                    isDraggingStart ? startPoint : endPoint);
                float minimumContainerLength = MinimumContainerLength(element, vertexId, isDraggingStart, oldStart, oldEnd, minimumWallLength);
                if (newLength < minimumContainerLength - LengthTolerance)
                {
                    return false;
                }

                continue;
            }

            Vector3 flatDirection = endPoint - startPoint;
            flatDirection.y = 0f;
            if (flatDirection.magnitude < minimumWallLength)
            {
                return false;
            }
        }

        return true;
    }

    // An outer split point may pass openings, which move to the neighbour on release, so the container only has to
    // hold them; any other end may not pass the drag-start openings.
    public static float MinimumContainerLength(
        SplitDragElement element,
        int vertexId,
        bool isDraggingStart,
        Vector3 oldStart,
        Vector3 oldEnd,
        float minimumWallLength)
    {
        return OpeningContainerEndpointDrag.IsDraggingOuterSplitPoint(element.baseline, vertexId)
            ? OpeningContainerEndpointDrag.MinimumLengthToHoldOpenings(
                element.baselineOpenings,
                minimumWallLength + GeometryTolerance.WallPieceLayoutMargin)
            : OpeningContainerEndpointDrag.MinimumLengthForOpenings(
                element.baselineOpenings,
                Vector3.Distance(oldStart, oldEnd),
                isDraggingStart,
                minimumWallLength);
    }
}
