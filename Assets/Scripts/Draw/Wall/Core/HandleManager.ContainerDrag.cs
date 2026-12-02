using UnityEngine;

public partial class HandleManager
{
    private bool TryApplyOpeningContainerEndpointDrag(VertexGroup group, Vector3 newPoint)
    {
        if (group == null || group.endpoints.Count == 0)
        {
            return false;
        }

        WallOpeningContainer container = null;
        for (int i = 0; i < group.endpoints.Count; i++)
        {
            Wall sourceWall = group.endpoints[i]?.entry?.wallComponent;
            if (sourceWall == null)
            {
                continue;
            }

            WallOpeningContainer candidateContainer = sourceWall.GetComponentInParent<WallOpeningContainer>();
            if (candidateContainer == null)
            {
                continue;
            }

            bool isOuterVertex = group.vertexId > 0 &&
                (group.vertexId == candidateContainer.OuterStartVertexId || group.vertexId == candidateContainer.OuterEndVertexId);
            if (!isOuterVertex)
            {
                continue;
            }

            container = candidateContainer;
            break;
        }

        if (container == null)
        {
            return false;
        }

        bool isDraggingStart = group.vertexId > 0 && group.vertexId == container.OuterStartVertexId;
        bool isDraggingEnd = group.vertexId > 0 && group.vertexId == container.OuterEndVertexId;
        if (!isDraggingStart && !isDraggingEnd)
        {
            return false;
        }

        OpeningLayoutSnapshot containerSnapshot = GetDragStartLayoutSnapshot(container);
        if (wallOpeningPlacementManager == null || !containerSnapshot.hasContainer)
        {
            return false;
        }

        if (TryApplyContainerOuterLinearChainDrag(container, group.vertexId, newPoint, out Vector3 chainOuterPoint))
        {
            if (draggingGroup == group &&
                group.vertexId > 0 &&
                groupsByVertexId.TryGetValue(group.vertexId, out VertexGroup rebuiltDraggingGroup))
            {
                draggingGroup = rebuiltDraggingGroup;
                group = rebuiltDraggingGroup;
            }

            MoveOtherWallsAtGroup(group, container, chainOuterPoint);
            return true;
        }

        if (!OpeningContainerEndpointDrag.TryGetSpan(
                containerSnapshot.wallStart,
                containerSnapshot.wallEnd,
                dragPlaneHeight,
                minimumWallLength,
                out Vector3 oldStart,
                out Vector3 oldEnd,
                out _))
        {
            return false;
        }

        float minimumContainerLength = GetMinimumContainerLengthForEndpointDrag(
            containerSnapshot,
            isDraggingStart,
            oldStart,
            oldEnd);
        if (!OpeningContainerEndpointDrag.TryResolveDraggedSpan(
                oldStart,
                oldEnd,
                isDraggingStart,
                newPoint,
                minimumWallLength,
                minimumContainerLength,
                out Vector3 newStart,
                out Vector3 newEnd))
        {
            return false;
        }

        // Releasing the drag rebuilds the container (FinalizeDraggedOpeningContainers); until then its pieces are moved.
        wallOpeningPlacementManager.ApplyContainerSpanFromExternalDrag(container, newStart, newEnd, containerSnapshot, rebuildDuringDrag: false);
        if (draggingGroup == group &&
            group.vertexId > 0 &&
            groupsByVertexId.TryGetValue(group.vertexId, out VertexGroup rebuiltGroup))
        {
            draggingGroup = rebuiltGroup;
            group = rebuiltGroup;
        }

        Vector3 appliedOuterPoint = isDraggingStart ? newStart : newEnd;
        MoveOtherWallsAtGroup(group, container, appliedOuterPoint);
        return true;
    }

    // The other walls at the group follow the container's new outer end: containers from their drag-start span,
    // plain walls by moving their end (rescaling a split chain they lead into).
    private void MoveOtherWallsAtGroup(VertexGroup group, WallOpeningContainer container, Vector3 appliedOuterPoint)
    {
        affectedOpeningContainers.Clear();
        affectedWallComponents.Clear();
        for (int i = 0; i < group.endpoints.Count; i++)
        {
            EndpointRef endpointRef = group.endpoints[i];
            Wall wall = endpointRef?.entry?.wallComponent;
            if (wall == null)
            {
                continue;
            }

            WallOpeningContainer connectedContainer = wall.GetComponentInParent<WallOpeningContainer>();
            if (connectedContainer == container)
            {
                continue;
            }

            if (connectedContainer != null)
            {
                affectedOpeningContainers.Add(connectedContainer);
                continue;
            }

            if (!affectedWallComponents.Contains(wall))
            {
                affectedWallComponents.Add(wall);
            }
        }

        foreach (WallOpeningContainer affectedContainer in affectedOpeningContainers)
        {
            if (affectedContainer == null || wallOpeningPlacementManager == null)
            {
                continue;
            }

            OpeningLayoutSnapshot snapshot = GetDragStartLayoutSnapshot(affectedContainer);
            if (!snapshot.hasContainer)
            {
                continue;
            }

            Vector3 nextStart = snapshot.wallStart;
            Vector3 nextEnd = snapshot.wallEnd;
            if (group.vertexId == affectedContainer.OuterStartVertexId)
            {
                nextStart = appliedOuterPoint;
            }

            if (group.vertexId == affectedContainer.OuterEndVertexId)
            {
                nextEnd = appliedOuterPoint;
            }

            nextStart.y = dragPlaneHeight;
            nextEnd.y = dragPlaneHeight;
            wallOpeningPlacementManager.ApplyContainerSpanFromExternalDrag(affectedContainer, nextStart, nextEnd, snapshot, rebuildDuringDrag: false);
        }

        if (affectedWallComponents.Count > 0 &&
            !TryApplySplitPointChainEndpointDrag(group.vertexId, affectedWallComponents, appliedOuterPoint, out _))
        {
            WallGeometryService.ApplyVertexMove(
                affectedWallComponents,
                group.vertexId,
                appliedOuterPoint,
                dragPlaneHeight,
                minimumWallLength,
                wallLengthDisplay);
        }
    }

    private bool TryApplyContainerOuterLinearChainDrag(
        WallOpeningContainer container,
        int draggedVertexId,
        Vector3 draggedPoint,
        out Vector3 appliedOuterPoint)
    {
        appliedOuterPoint = draggedPoint;
        if (container == null || !OpeningContainerEndpointDrag.ContinuesThroughOppositeSplitPoint(container.Data, draggedVertexId))
        {
            return false;
        }

        LinearChainElement containerElement = new LinearChainElement
        {
            container = container,
            startVertexId = container.OuterStartVertexId,
            endVertexId = container.OuterEndVertexId,
            startPoint = container.WallStart,
            endPoint = container.WallEnd,
        };

        if (!TryBuildLinearSplitChainFromElement(draggedVertexId, containerElement, splitChainElements, splitChainVertexIds, splitChainPoints))
        {
            return false;
        }

        if (!TryApplyLinearSplitChainKeepingDraggedEndpoint(splitChainElements, splitChainVertexIds, splitChainPoints, draggedPoint))
        {
            return false;
        }

        appliedOuterPoint = splitChainPoints.Count > 0 ? splitChainPoints[0] : draggedPoint;
        return true;
    }

    // The drag-start openings decide the limit, so holding the pointer still does not keep shrinking the wall.
    private float GetMinimumContainerLengthForEndpointDrag(
        OpeningLayoutSnapshot baseline,
        bool isDraggingStart,
        Vector3 oldStart,
        Vector3 oldEnd)
    {
        return OpeningContainerEndpointDrag.MinimumLengthForOpenings(
            baseline.openings,
            Vector3.Distance(oldStart, oldEnd),
            isDraggingStart,
            minimumWallLength);
    }

    // The container as the drag found it, so every frame is measured from the same state. Captured now when the
    // drag did not record it.
    private OpeningLayoutSnapshot GetDragStartLayoutSnapshot(WallOpeningContainer container)
    {
        if (container == null || wallOpeningPlacementManager == null)
        {
            return default;
        }

        return dragStartOpeningLayoutSnapshots.TryGetValue(container, out OpeningLayoutSnapshot snapshot)
            ? snapshot
            : wallOpeningPlacementManager.CaptureLayoutSnapshot(container);
    }
}
