using System.Collections.Generic;
using UnityEngine;

public partial class WallOpeningPlacementManager
{
    public void ApplyContainerSpanFromExternalDrag(
        WallOpeningContainer container,
        Vector3 newStart,
        Vector3 newEnd,
        OpeningLayoutSnapshot baselineSnapshot,
        bool rebuildDuringDrag = true,
        bool keepsSpan = false)
    {
        if (container == null || !baselineSnapshot.hasContainer)
        {
            return;
        }

        RestoreContainerSpanDragSnapshotSettings(container, baselineSnapshot);

        OpeningContainerData baselineData = container.Data;
        baselineData.SetWallSpan(baselineSnapshot.wallStart, baselineSnapshot.wallEnd);
        if (!OpeningSpanChange.TryPlanSpan(baselineData, baselineSnapshot.openings, newStart, newEnd, MinimumWallSegmentLength, out OpeningSpanPlan plan, !keepsSpan))
        {
            return;
        }

        newStart = plan.Start;
        float newLength = plan.NewLength;
        container.SetWallSpan(plan.Start, plan.End);
        RepositionOpeningsAfterContainerSpanChange(
            container,
            baselineSnapshot,
            plan.OldLength,
            plan.NewLength,
            plan.MovedStart,
            plan.MovedEnd,
            plan.Translated);

        if (rebuildDuringDrag || !TryUpdateContainerSpanDragPreview(container))
        {
            RebuildContainer(container, true);
        }
        else
        {
            MarkMarkerVisualsDirty();
        }

        RefreshSelectedWallAfterContainerSpanDrag(container, newStart, newLength, baselineSnapshot);
    }

    private bool TryUpdateContainerSpanDragPreview(WallOpeningContainer container)
    {
        if (container == null)
        {
            return false;
        }

        CollectOpenings(container, cachedOpenings);
        cachedOpenings.Sort((a, b) => a.CenterDistance.CompareTo(b.CenterDistance));

        WallHierarchyUtility.CollectWalls(container.transform, cachedWalls, true);
        int expectedSegmentCount = cachedOpenings.Count * 2 + 1;
        if (cachedWalls.Count != expectedSegmentCount)
        {
            return false;
        }

        SortWallsByContainerDistance(container, cachedWalls);
        CollectOpeningData(cachedOpenings, null, cachedOpeningData);
        if (!OpeningSegmentPlanner.TryPlanPreview(container.Data, cachedOpeningData, MinimumWallSegmentLength, cachedPreviewSegments))
        {
            return false;
        }

        if (cachedPreviewSegments.Count != cachedWalls.Count)
        {
            return false;
        }

        for (int i = 0; i < cachedWalls.Count; i++)
        {
            Wall wall = cachedWalls[i];
            if (wall == null)
            {
                return false;
            }

            OpeningWallSegmentPlan segment = cachedPreviewSegments[i];
            wall.SetVertexIds(segment.startVertexId, segment.endVertexId);
            wall.SetHandleSuppressed(segment.suppressStartHandle, segment.suppressEndHandle);
            wall.SetSplitPointFlags(segment.startSplitPoint, segment.endSplitPoint);
            if (!wall.TryApplyCurrentProfileAndRefresh(
                    segment.start,
                    segment.end,
                    MinimumWallSegmentLength,
                    wallLengthDisplay,
                    true))
            {
                return false;
            }
        }

        for (int i = 0; i < cachedOpenings.Count; i++)
        {
            int openingSegmentIndex = i * 2 + 1;
            Transform segmentRoot = openingSegmentIndex >= 0 && openingSegmentIndex < cachedWalls.Count
                ? cachedWalls[openingSegmentIndex].transform
                : null;
            UpdateOpeningFacing(container, cachedOpenings[i]);
            OpeningVisualTransformBuilder.Apply(container, cachedOpenings[i], segmentRoot);
        }

        return true;
    }

    private static void SortWallsByContainerDistance(WallOpeningContainer container, List<Wall> walls)
    {
        if (container == null || walls == null)
        {
            return;
        }

        Vector3 startPoint = container.WallStart;
        Vector3 direction = container.WallDirection;
        walls.Sort((left, right) =>
        {
            float leftDistance = GetWallMidDistance(left, startPoint, direction);
            float rightDistance = GetWallMidDistance(right, startPoint, direction);
            return leftDistance.CompareTo(rightDistance);
        });
    }

    private static float GetWallMidDistance(Wall wall, Vector3 startPoint, Vector3 direction)
    {
        if (wall == null || wall.Data == null)
        {
            return float.MaxValue;
        }

        return SegmentXZ.MidpointDistanceAlong(wall.Data.startPoint, wall.Data.endPoint, startPoint, direction);
    }

    private void RepositionOpeningsAfterContainerSpanChange(
        WallOpeningContainer container,
        OpeningLayoutSnapshot baselineSnapshot,
        float oldLength,
        float newLength,
        bool movedStart,
        bool movedEnd,
        bool translated)
    {
        CollectOpenings(container, spanChangeOpenings);
        CollectOpeningData(spanChangeOpenings, null, cachedOpeningData);
        OpeningSpanChange.Reposition(
            container.Data,
            cachedOpeningData,
            baselineSnapshot.openings,
            oldLength,
            newLength,
            movedStart,
            movedEnd,
            translated,
            OpeningSpanChange.SideWall(MinimumSideWallUnits));
        for (int i = 0; i < spanChangeOpenings.Count; i++)
        {
            spanChangeOpenings[i].SetCenterDistance(cachedOpeningData[i].centerDistance);
        }
    }

    // Like ClampOpeningCenterDistance, but keeps at least a minimum wall piece beside every opening even when the
    // side wall rule allows none: a piece of length zero cannot be placed, and the container would be rebuilt
    // without it.
    private static void RestoreContainerSpanDragSnapshotSettings(
        WallOpeningContainer container,
        OpeningLayoutSnapshot baselineSnapshot)
    {
        container.SetOuterSplitPointFlags(baselineSnapshot.outerStartSplitPoint, baselineSnapshot.outerEndSplitPoint);
        container.SetHandleSuppression(baselineSnapshot.suppressOuterStartHandle, baselineSnapshot.suppressOuterEndHandle);
    }

    private void RefreshSelectedWallAfterContainerSpanDrag(
        WallOpeningContainer container,
        Vector3 newStart,
        float newLength,
        OpeningLayoutSnapshot baselineSnapshot)
    {
        if (wallSelectionManager == null || wallSelectionManager.SelectedWall != null)
        {
            return;
        }

        // After clearing selection during drag, re-select the appropriate segment.
        bool startDragged = (newStart - baselineSnapshot.wallStart).sqrMagnitude > 0.001f;
        float preferredDistance = startDragged ? 0f : newLength;
        RefreshSelectedWallForContainer(container, preferredDistance);
    }

    internal bool TryConstrainContainerOuterSplitPointDrag(
        WallOpeningContainer container,
        int draggedVertexId,
        Vector3 desiredPoint,
        out Vector3 constrainedPoint)
    {
        constrainedPoint = desiredPoint;
        return container != null &&
            TryConstrainContainerOuterSplitPointFromBaseline(
                container,
                CaptureLayoutSnapshot(container),
                draggedVertexId,
                desiredPoint,
                out constrainedPoint);
    }

    // Judges the dragged outer end against the span and openings of the baseline, not the live container that
    // earlier frames of the same drag have already moved.
    internal bool TryConstrainContainerOuterSplitPointFromBaseline(
        WallOpeningContainer container,
        OpeningLayoutSnapshot baselineSnapshot,
        int draggedVertexId,
        Vector3 desiredPoint,
        out Vector3 constrainedPoint)
    {
        constrainedPoint = desiredPoint;
        if (container == null || !baselineSnapshot.hasContainer)
        {
            return false;
        }

        OpeningContainerData baselineData = container.Data;
        baselineData.SetWallSpan(baselineSnapshot.wallStart, baselineSnapshot.wallEnd);
        return OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            baselineData,
            baselineSnapshot.openings ?? System.Array.Empty<OpeningData>(),
            draggedVertexId,
            desiredPoint,
            MinimumWallSegmentLength,
            out constrainedPoint);
    }

}
