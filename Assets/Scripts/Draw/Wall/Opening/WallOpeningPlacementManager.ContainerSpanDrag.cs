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
        bool keepPassedOpeningsInPlace = false)
    {
        if (container == null || !baselineSnapshot.hasContainer)
        {
            return;
        }

        RestoreContainerSpanDragSnapshotSettings(container, baselineSnapshot);

        float oldLength = Vector3.Distance(baselineSnapshot.wallStart, baselineSnapshot.wallEnd);
        float newLength = Vector3.Distance(newStart, newEnd);
        if (!HasValidContainerSpanLength(oldLength) || !HasValidContainerSpanLength(newLength))
        {
            return;
        }

        bool movedStart = HasContainerSpanEndpointMoved(newStart, baselineSnapshot.wallStart);
        bool movedEnd = HasContainerSpanEndpointMoved(newEnd, baselineSnapshot.wallEnd);
        bool translated = IsContainerSpanTranslated(newStart, newEnd, baselineSnapshot, movedStart, movedEnd);

        ApplyContainerSpanEndpointConstraints(container, baselineSnapshot, ref newStart, ref newEnd, movedStart, movedEnd);

        newLength = Vector3.Distance(newStart, newEnd);
        if (!HasValidContainerSpanLength(newLength))
        {
            return;
        }

        container.SetWallSpan(newStart, newEnd);
        RepositionOpeningsAfterContainerSpanChange(
            container,
            baselineSnapshot,
            oldLength,
            newLength,
            movedStart,
            movedEnd,
            translated,
            keepPassedOpeningsInPlace);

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
        float wallLength = container.Data.WallLength;
        for (int i = cachedOpenings.Count - 1; i >= 0; i--)
        {
            if (OpeningSegmentPlanner.LiesOutsideWall(cachedOpenings[i].Data, wallLength))
            {
                PlaceOpeningOutsideWall(container, cachedOpenings[i]);
                cachedOpenings.RemoveAt(i);
            }
        }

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
        bool translated,
        bool keepPassedOpeningsInPlace)
    {
        bool oneEndMoved = movedStart != movedEnd;
        // A list of its own: ClampOpeningCenterAfterSpanChange refills cachedOpenings in hierarchy order on every call.
        CollectOpenings(container, spanChangeOpenings);
        spanChangeOpenings.Sort((a, b) => a.CenterDistance.CompareTo(b.CenterDistance));

        int openingCount = Mathf.Min(
            baselineSnapshot.openings != null ? baselineSnapshot.openings.Length : 0,
            spanChangeOpenings.Count);
        for (int i = 0; i < openingCount; i++)
        {
            WallOpening opening = spanChangeOpenings[i];
            OpeningData openingSnapshot = baselineSnapshot.openings[i];
            float nextCenterDistance = LinearSpan.ResolveCenterAfterSpanChange(
                openingSnapshot.centerDistance,
                oldLength,
                newLength,
                movedStart,
                movedEnd,
                translated);

            // With one end moved, the unclamped center is the opening's drag-start place on the wall line. One the
            // dragged end has gone past moves to the plain wall beyond it on release, so it stays there meanwhile.
            if (keepPassedOpeningsInPlace &&
                oneEndMoved &&
                OpeningContainerEndpointDrag.IsPassedBySplitPoint(nextCenterDistance, movedStart ? 0f : newLength, movedStart))
            {
                opening.SetCenterDistance(nextCenterDistance);
                continue;
            }

            opening.SetCenterDistance(ClampOpeningCenterAfterSpanChange(container, opening, nextCenterDistance));
        }
    }

    // Puts openings a split point drag left outside the wall back inside it, for when they cannot move over to the
    // neighbouring wall after all.
    public void ReturnOpeningsOutsideWall(WallOpeningContainer container)
    {
        if (container == null)
        {
            return;
        }

        CollectOpenings(container, spanChangeOpenings);
        float wallLength = container.Data.WallLength;
        for (int i = 0; i < spanChangeOpenings.Count; i++)
        {
            WallOpening opening = spanChangeOpenings[i];
            if (OpeningSegmentPlanner.LiesOutsideWall(opening.Data, wallLength))
            {
                opening.SetCenterDistance(ClampOpeningCenterAfterSpanChange(container, opening, opening.CenterDistance));
            }
        }
    }

    // Like ClampOpeningCenterDistance, but keeps at least a minimum wall piece beside every opening even when the
    // side wall rule allows none: a piece of length zero cannot be placed, and the container would be rebuilt
    // without it.
    private float ClampOpeningCenterAfterSpanChange(WallOpeningContainer container, WallOpening opening, float desiredDistance)
    {
        CollectOpenings(container, cachedOpenings);
        int targetIndex = CollectOpeningData(cachedOpenings, opening, cachedOpeningData);
        return OpeningLayoutService.ClampCenterDistance(
            container.Data,
            cachedOpeningData,
            targetIndex,
            opening.Width,
            desiredDistance,
            Mathf.Max(MinimumSideWallUnits, MinimumWallSegmentLength + GeometryTolerance.WallPieceLayoutMargin));
    }

    private static void RestoreContainerSpanDragSnapshotSettings(
        WallOpeningContainer container,
        OpeningLayoutSnapshot baselineSnapshot)
    {
        container.SetOuterSplitPointFlags(baselineSnapshot.outerStartSplitPoint, baselineSnapshot.outerEndSplitPoint);
        container.SetHandleSuppression(baselineSnapshot.suppressOuterStartHandle, baselineSnapshot.suppressOuterEndHandle);
    }

    private static bool HasContainerSpanEndpointMoved(Vector3 currentPoint, Vector3 baselinePoint)
    {
        return (currentPoint - baselinePoint).sqrMagnitude > 0.000001f;
    }

    private static bool HasValidContainerSpanLength(float spanLength)
    {
        return spanLength > MinimumWallSegmentLength;
    }

    // Only one moved end is constrained, against the baseline openings and span.
    private void ApplyContainerSpanEndpointConstraints(
        WallOpeningContainer container,
        OpeningLayoutSnapshot baselineSnapshot,
        ref Vector3 newStart,
        ref Vector3 newEnd,
        bool movedStart,
        bool movedEnd)
    {
        if (movedStart == movedEnd)
        {
            return;
        }

        int draggedVertexId = movedStart ? container.OuterStartVertexId : container.OuterEndVertexId;
        Vector3 desiredPoint = movedStart ? newStart : newEnd;
        if (!TryConstrainContainerOuterSplitPointFromBaseline(
                container,
                baselineSnapshot,
                draggedVertexId,
                desiredPoint,
                out Vector3 constrainedPoint))
        {
            return;
        }

        if (movedStart)
        {
            newStart = constrainedPoint;
        }
        else
        {
            newEnd = constrainedPoint;
        }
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

    private static bool IsContainerSpanTranslated(
        Vector3 newStart,
        Vector3 newEnd,
        OpeningLayoutSnapshot baselineSnapshot,
        bool movedStart,
        bool movedEnd)
    {
        Vector3 startDelta = newStart - baselineSnapshot.wallStart;
        Vector3 endDelta = newEnd - baselineSnapshot.wallEnd;
        return movedStart && movedEnd && (startDelta - endDelta).sqrMagnitude <= 0.000001f;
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
