using System.Collections.Generic;
using UnityEngine;

internal sealed class WallOpeningLayoutRebuildController
{
    private const float EndpointMatchThresholdSqr = 0.0001f;

    private readonly List<OpeningData> openingData = new List<OpeningData>();
    private readonly List<OpeningWallSegmentPlan> segmentPlans = new List<OpeningWallSegmentPlan>();

    public void RebuildContainer(
        WallOpeningContainer container,
        List<Wall> pendingRoomRefreshRemovedWalls,
        List<Wall> cachedWalls,
        List<WallOpening> cachedOpenings,
        System.Action<WallOpeningContainer, List<WallOpening>> collectOpenings,
        System.Action<WallOpeningContainer, List<Wall>, bool> clearGeneratedContainerVisuals,
        System.Func<WallOpeningContainer, Transform> getSegmentsRoot,
        System.Func<Transform, string, Vector3, Vector3, float, float, float, int, int, bool, bool, WallVisualState, bool, bool, bool, Transform> createWallSegment,
        System.Action<WallOpeningContainer, WallOpening, int, Transform> updateOpeningVisual,
        System.Action<WallOpeningContainer, WallOpening> placeOpeningOutsideWall,
        System.Action<Transform, List<Wall>, bool> collectWalls,
        System.Action<List<Wall>, List<Wall>> requestRefreshForWallReplacement,
        System.Action markMarkerVisualsDirty,
        bool isDragging)
    {
        if (container == null)
        {
            return;
        }

        List<Wall> removedWalls = new List<Wall>();
        if (pendingRoomRefreshRemovedWalls != null && pendingRoomRefreshRemovedWalls.Count > 0)
        {
            removedWalls.AddRange(pendingRoomRefreshRemovedWalls);
            pendingRoomRefreshRemovedWalls.Clear();
        }

        collectWalls?.Invoke(container.transform, cachedWalls, true);
        for (int i = 0; i < cachedWalls.Count; i++)
        {
            Wall wall = cachedWalls[i];
            if (wall != null)
            {
                removedWalls.Add(wall);
            }
        }

        collectOpenings?.Invoke(container, cachedOpenings);
        cachedOpenings.Sort((a, b) => a.CenterDistance.CompareTo(b.CenterDistance));
        for (int i = 0; i < cachedOpenings.Count; i++)
        {
            WallOpening opening = cachedOpenings[i];
            if (opening == null)
            {
                continue;
            }

            if (opening.transform.parent != container.transform)
            {
                opening.transform.SetParent(container.transform, true);
            }
        }

        string textureCode = ResolveTextureCode(container, removedWalls);
        clearGeneratedContainerVisuals?.Invoke(container, cachedWalls, isDragging);
        Transform segmentsRoot = getSegmentsRoot != null ? getSegmentsRoot(container) : container.transform;

        float wallLength = container.Data.WallLength;
        for (int i = cachedOpenings.Count - 1; i >= 0; i--)
        {
            if (cachedOpenings[i] != null && OpeningSegmentPlanner.LiesOutsideWall(cachedOpenings[i].Data, wallLength))
            {
                placeOpeningOutsideWall?.Invoke(container, cachedOpenings[i]);
                cachedOpenings.RemoveAt(i);
            }
        }

        openingData.Clear();
        for (int i = 0; i < cachedOpenings.Count; i++)
        {
            openingData.Add(cachedOpenings[i].Data);
        }

        OpeningSegmentPlanner.PlanRebuild(container.Data, openingData, segmentPlans);
        for (int i = 0; i < segmentPlans.Count; i++)
        {
            OpeningWallSegmentPlan plan = segmentPlans[i];
            Transform segment = createWallSegment?.Invoke(
                segmentsRoot,
                "Segment",
                plan.start,
                plan.end,
                container.WallThickness,
                container.WallHeight,
                container.CenterY,
                plan.startVertexId,
                plan.endVertexId,
                plan.suppressStartHandle,
                plan.suppressEndHandle,
                container.VisualState,
                plan.isOpeningSpan,
                plan.startSplitPoint,
                plan.endSplitPoint);

            Wall segmentWall = segment != null ? segment.GetComponent<Wall>() : null;
            if (segmentWall != null)
            {
                segmentWall.Data.TextureCode = textureCode;
            }

            if (plan.isOpeningSpan)
            {
                updateOpeningVisual?.Invoke(container, cachedOpenings[plan.openingIndex], plan.openingIndex, segment);
            }
        }

        SyncContainerOuterMetadata(container, cachedWalls, collectWalls);

        if (!isDragging && removedWalls.Count > 0)
        {
            collectWalls?.Invoke(container.transform, cachedWalls, true);
            requestRefreshForWallReplacement?.Invoke(removedWalls, cachedWalls);
        }

        markMarkerVisualsDirty?.Invoke();
    }

    private static string ResolveTextureCode(WallOpeningContainer container, List<Wall> replacedWalls)
    {
        if (!string.IsNullOrWhiteSpace(container.TextureCode))
        {
            return container.TextureCode;
        }

        for (int i = 0; i < replacedWalls.Count; i++)
        {
            Wall wall = replacedWalls[i];
            if (wall != null && wall.Data != null && !string.IsNullOrWhiteSpace(wall.Data.TextureCode))
            {
                container.SetTextureCode(wall.Data.TextureCode);
                return wall.Data.TextureCode;
            }
        }

        return string.Empty;
    }

    private static void SyncContainerOuterMetadata(
        WallOpeningContainer container,
        List<Wall> cachedWalls,
        System.Action<Transform, List<Wall>, bool> collectWalls)
    {
        if (container == null || cachedWalls == null)
        {
            return;
        }

        collectWalls?.Invoke(container.transform, cachedWalls, true);

        Wall startWall = null;
        Wall endWall = null;
        for (int i = 0; i < cachedWalls.Count; i++)
        {
            Wall wall = cachedWalls[i];
            if (wall == null)
            {
                continue;
            }

            if (startWall == null &&
                ArePointsNearXZ(wall.Data.startPoint, container.WallStart))
            {
                startWall = wall;
            }

            if (endWall == null &&
                ArePointsNearXZ(wall.Data.endPoint, container.WallEnd))
            {
                endWall = wall;
            }

            if (startWall != null && endWall != null)
            {
                break;
            }
        }

        int startVertexId = startWall != null ? startWall.StartVertexId : container.OuterStartVertexId;
        int endVertexId = endWall != null ? endWall.EndVertexId : container.OuterEndVertexId;
        bool startSplitPoint = startWall != null ? startWall.IsStartSplitPoint : container.OuterStartSplitPoint;
        bool endSplitPoint = endWall != null ? endWall.IsEndSplitPoint : container.OuterEndSplitPoint;

        container.SetOuterVertexIds(startVertexId, endVertexId);
        container.SetOuterSplitPointFlags(startSplitPoint, endSplitPoint);
    }

    private static bool ArePointsNearXZ(Vector3 left, Vector3 right)
    {
        float dx = left.x - right.x;
        float dz = left.z - right.z;
        return dx * dx + dz * dz <= EndpointMatchThresholdSqr;
    }
}
