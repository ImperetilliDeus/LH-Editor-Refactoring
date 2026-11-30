using System.Collections.Generic;
using UnityEngine;

public partial class WallOpeningPlacementManager
{
    private const string SegmentGroupName = "Segments";
    private const string SegmentObjectName = "Segment";

    private void RemoveLayout(OpeningLayoutSnapshot snapshot)
    {
        if (wallRoot == null)
        {
            return;
        }

        if (snapshot.hasContainer)
        {
            RemoveContainerLayout(snapshot.layoutName);
            return;
        }

        RemoveStandaloneLayout(snapshot.wallSnapshot);
    }

    private void RemoveContainerLayout(string layoutName)
    {
        Transform container = wallRoot.Find(layoutName);
        if (container == null)
        {
            return;
        }

        ClearContainerWallRegistrations(container);

        DestroyContainerObject(container);
    }

    private void DestroyContainerObject(Transform container)
    {
        if (container == null)
        {
            return;
        }

        DestroyLayoutObject(container.gameObject);
    }

    // Deactivate first so the object leaves active queries this frame even when Destroy is deferred in Play mode.
    private static void DestroyLayoutObject(GameObject target)
    {
        target.SetActive(false);
        DestroyOwnedObject(target);
    }

    private void ClearContainerWallRegistrations(Transform container)
    {
        WallHierarchyUtility.CollectWalls(container, cachedWalls);
        for (int i = 0; i < cachedWalls.Count; i++)
        {
            if (cachedWalls[i] == null)
            {
                continue;
            }

            cachedWalls[i].ClearLengthDisplay(wallLengthDisplay);
            if (handleManager != null)
            {
                handleManager.UnregisterWall(cachedWalls[i].gameObject);
            }
        }
    }

    private void RemoveStandaloneLayout(WallStateSnapshot wallSnapshot)
    {
        Wall wall = OpeningWallLookup.FindMatchingStandaloneWall(wallRoot, cachedWalls, wallSnapshot);
        if (wall == null)
        {
            return;
        }

        if (handleManager != null)
        {
            handleManager.UnregisterWall(wall.gameObject);
        }

        wall.ClearLengthDisplay(wallLengthDisplay);
        DestroyWallObject(wall);
    }

    private bool HasOtherOpenings(WallOpeningContainer container, WallOpening excludedOpening)
    {
        if (container == null)
        {
            return false;
        }

        WallOpening[] openings = container.GetComponentsInChildren<WallOpening>(true);
        for (int i = 0; i < openings.Length; i++)
        {
            WallOpening opening = openings[i];
            if (opening != null && opening != excludedOpening)
            {
                return true;
            }
        }

        return false;
    }

    private GameObject RestoreContainerIfEmpty(WallOpeningContainer container)
    {
        if (container == null)
        {
            return null;
        }

        if (!IsContainerEmpty(container))
        {
            return null;
        }

        WallStateSnapshot wallSnapshot = OpeningContainerSnapshotBuilder.BuildWallSnapshot(container);
        RemoveLayout(CaptureLayoutSnapshot(container));
        GameObject restoredWall = RestoreWallFromSnapshot(wallSnapshot);

        RefreshAfterEmptyContainerRestore();
        return restoredWall;
    }

    private bool IsContainerEmpty(WallOpeningContainer container)
    {
        CollectOpenings(container, cachedOpenings);
        return cachedOpenings.Count == 0;
    }

    private void RefreshAfterEmptyContainerRestore()
    {
        RoomTopologyEvents.RequestRefreshAll();
        RefreshHandleRegistry();

        MarkMarkerVisualsDirty();
    }

    private GameObject CreateRestoredWall(WallStateSnapshot snapshot)
    {
        if (wallRoot == null)
        {
            return null;
        }

        GameObject wallObject = WallObjectFactory.CreateWallObject(
            snapshot.name,
            wallRoot,
            GetCubeMesh(),
            snapshot.visualState);
        if (!WallObjectFactory.ConfigureWall(
                wallObject,
                snapshot.wallData,
                snapshot.startVertexId,
                snapshot.endVertexId,
                snapshot.suppressStartHandle,
                snapshot.suppressEndHandle,
                snapshot.startSplitPoint,
                snapshot.endSplitPoint,
                MinimumWallSegmentLength,
                wallLengthDisplay,
                false))
        {
            DestroyOwnedObject(wallObject);
            return null;
        }
        return wallObject;
    }

    private Transform GetOrCreateOpeningContainer(Wall selectedWall)
    {
        if (selectedWall == null)
        {
            return null;
        }

        // Container segments live under a "Segments" child, so the container is not always the direct parent.
        WallOpeningContainer existingContainer = selectedWall.GetComponentInParent<WallOpeningContainer>(true);
        if (existingContainer != null)
        {
            return existingContainer.transform;
        }

        WallOpeningContainer container = CreateOpeningContainerFromWall(selectedWall);
        RemoveOriginalWallAfterContainerCreation(selectedWall);
        return container.transform;
    }

    private WallOpeningContainer CreateOpeningContainerFromWall(Wall selectedWall)
    {
        WallGeometryData geometry = CaptureGeometry(selectedWall);
        WallOpeningContainer container = OpeningContainerFactory.Create(
            selectedWall.name,
            wallRoot,
            geometry.wallStart,
            geometry.wallEnd,
            geometry.wallThickness,
            geometry.wallHeight,
            geometry.centerY,
            geometry.visualState,
            geometry.outerStartVertexId,
            geometry.outerEndVertexId,
            selectedWall.SuppressStartHandle,
            selectedWall.SuppressEndHandle,
            selectedWall.IsStartSplitPoint,
            selectedWall.IsEndSplitPoint,
            true);
        ApplyPersistentWallId(container, selectedWall);
        container.SetTextureCode(selectedWall.Data != null ? selectedWall.Data.TextureCode : string.Empty);
        return container;
    }

    private void RemoveOriginalWallAfterContainerCreation(Wall selectedWall)
    {
        if (handleManager != null)
        {
            handleManager.UnregisterWall(selectedWall.gameObject);
        }

        pendingRoomRefreshRemovedWalls.Add(selectedWall);

        selectedWall.ClearLengthDisplay(wallLengthDisplay);
        DestroyWallObject(selectedWall);
    }

    private static void ApplyPersistentWallId(WallOpeningContainer container, Wall selectedWall)
    {
        if (container == null || selectedWall == null || selectedWall.Data == null)
        {
            return;
        }

        container.SetPersistentWallId(selectedWall.Data.id);
    }

    private void DestroyWallObject(Wall wall)
    {
        if (wall == null)
        {
            return;
        }

        DestroyLayoutObject(wall.gameObject);
    }

    private void SplitContainerWallSegment(WallOpeningContainer container, Wall selectedSegment)
    {
        if (container == null || selectedSegment == null || wallRoot == null)
        {
            return;
        }

        Vector3 segmentMidpoint = (selectedSegment.Data.startPoint + selectedSegment.Data.endPoint) * 0.5f;
        if (!OpeningContainerSplitPlanner.TryGetSplitDistance(
                container.Data,
                segmentMidpoint,
                MinimumWallSegmentLength,
                out float splitDistance))
        {
            return;
        }

        SplitContainerWallAtDistance(container, selectedSegment, splitDistance);
    }

    private void SplitContainerWallSegment(WallOpeningContainer container, Vector3 worldPoint)
    {
        if (container == null || wallRoot == null)
        {
            return;
        }

        if (!OpeningContainerSplitPlanner.TryGetSplitDistance(
                container.Data,
                worldPoint,
                MinimumWallSegmentLength,
                out float splitDistance))
        {
            return;
        }

        SplitContainerWallAtDistance(container, container, splitDistance);
    }

    private void SplitContainerWallAtDistance(WallOpeningContainer container, Object logContext, float splitDistance)
    {
        CollectOpenings(container, cachedOpenings);
        cachedOpenings.Sort((a, b) => a.CenterDistance.CompareTo(b.CenterDistance));
        CollectOpeningData(cachedOpenings, null, cachedOpeningData);

        if (OpeningContainerSplitPlanner.SplitDistanceOverlapsOpeningSpan(cachedOpeningData, splitDistance))
        {
            Debug.LogWarning("Wall split point overlaps an opening span.", logContext);
            return;
        }

        OpeningLayoutSnapshot sourceSnapshot = CaptureLayoutSnapshot(container);
        List<OpeningData> leftOpenings = new List<OpeningData>();
        List<OpeningData> rightOpenings = new List<OpeningData>();
        OpeningContainerSplitPlanner.PartitionOpeningsForSplit(
            cachedOpeningData,
            splitDistance,
            leftOpenings,
            rightOpenings);

        List<Wall> removedWalls = CollectContainerLayoutWalls(container);
        RemoveLayout(sourceSnapshot);

        Vector3 splitPoint = container.WallStart + container.WallDirection * splitDistance;
        List<Wall> createdWalls = new List<Wall>();
        CreateSplitLayouts(container, sourceSnapshot, splitPoint, leftOpenings, rightOpenings, createdWalls);

        RequestSplitContainerTopologyRefresh(removedWalls, createdWalls);
        RefreshHandleRegistry();

        SelectClosestVisibleWallAfterContainerSplit(splitPoint, createdWalls);
    }

    private static List<Wall> CollectContainerLayoutWalls(WallOpeningContainer container)
    {
        List<Wall> walls = new List<Wall>();
        if (container == null)
        {
            return walls;
        }

        Wall[] containerWalls = container.GetComponentsInChildren<Wall>(true);
        for (int i = 0; i < containerWalls.Length; i++)
        {
            if (containerWalls[i] != null)
            {
                walls.Add(containerWalls[i]);
            }
        }

        return walls;
    }

    private static void RequestSplitContainerTopologyRefresh(List<Wall> removedWalls, List<Wall> createdWalls)
    {
        if (removedWalls != null && removedWalls.Count > 0 && createdWalls != null && createdWalls.Count > 0)
        {
            RoomTopologyEvents.RequestRefreshForWallReplacement(removedWalls, createdWalls);
            return;
        }

        RoomTopologyEvents.RequestRefreshAll();
    }

    private void SelectClosestVisibleWallAfterContainerSplit(Vector3 splitPoint, List<Wall> createdWalls)
    {
        if (wallSelectionManager == null)
        {
            return;
        }

        Wall replacementWall = FindClosestVisibleWallToPoint(createdWalls, splitPoint);
        if (replacementWall != null)
        {
            wallSelectionManager.SetSelectedWall(replacementWall.gameObject);
        }
    }

    private static Wall FindClosestVisibleWallToPoint(List<Wall> walls, Vector3 splitPoint)
    {
        if (walls == null || walls.Count == 0)
        {
            return null;
        }

        Wall closestWall = null;
        float closestDistanceSqr = float.PositiveInfinity;
        for (int i = 0; i < walls.Count; i++)
        {
            Wall wall = walls[i];
            if (wall == null ||
                !wall.gameObject.activeInHierarchy ||
                WallHierarchyUtility.IsHiddenOpeningBaseSegment(wall))
            {
                continue;
            }

            Vector3 midpoint = (wall.Data.startPoint + wall.Data.endPoint) * 0.5f;
            midpoint.y = splitPoint.y;
            float distanceSqr = (midpoint - splitPoint).sqrMagnitude;
            if (distanceSqr >= closestDistanceSqr)
            {
                continue;
            }

            closestDistanceSqr = distanceSqr;
            closestWall = wall;
        }

        return closestWall;
    }

    private void CreateSplitLayouts(
        WallOpeningContainer container,
        OpeningLayoutSnapshot sourceSnapshot,
        Vector3 splitPoint,
        List<OpeningData> leftOpenings,
        List<OpeningData> rightOpenings,
        List<Wall> createdWalls = null)
    {
        OpeningContainerSplitPlanner.PlanSplit(container.Data, splitPoint, leftOpenings, rightOpenings, out WallSplitSide left, out WallSplitSide right);
        CreateSplitContainerLayout(sourceSnapshot, container.name + "_A", left, createdWalls);
        CreateSplitContainerLayout(sourceSnapshot, container.name + "_B", right, createdWalls);
    }

    public bool TryRepartitionContainerWithAdjacentWallAtSplit(
        WallOpeningContainer container,
        OpeningLayoutSnapshot containerStartSnapshot,
        Wall adjacentWall,
        OpeningLayoutSnapshot adjacentCurrentSnapshot,
        int splitVertexId,
        Vector3 splitPoint)
    {
        if (container == null ||
            adjacentWall == null ||
            !containerStartSnapshot.hasContainer ||
            adjacentCurrentSnapshot.hasContainer ||
            containerStartSnapshot.openings == null ||
            containerStartSnapshot.openings.Length == 0)
        {
            return false;
        }

        bool draggingStart = splitVertexId == containerStartSnapshot.outerStartVertexId;
        bool draggingEnd = splitVertexId == containerStartSnapshot.outerEndVertexId;
        if (!draggingStart && !draggingEnd)
        {
            return false;
        }

        if (!TryResolveAdjacentSplitEndpoint(adjacentWall, splitVertexId, out WallEndInfo adjacentOuterEnd))
        {
            return false;
        }

        OpeningContainerData baselineContainer = container.Data;
        baselineContainer.SetWallSpan(containerStartSnapshot.wallStart, containerStartSnapshot.wallEnd);
        baselineContainer.SetOuterVertexIds(containerStartSnapshot.outerStartVertexId, containerStartSnapshot.outerEndVertexId);
        if (!OpeningContainerSplitPlanner.TryPlanRepartition(
                container.Data,
                baselineContainer,
                containerStartSnapshot.openings,
                adjacentOuterEnd,
                splitVertexId,
                splitPoint,
                MinimumWallSegmentLength,
                out WallSplitSide left,
                out WallSplitSide right))
        {
            return false;
        }

        OpeningLayoutSnapshot currentContainerSnapshot = CaptureLayoutSnapshot(container);
        RemoveLayout(currentContainerSnapshot);
        RemoveLayout(adjacentCurrentSnapshot);

        CreateSplitContainerLayout(containerStartSnapshot, containerStartSnapshot.layoutName + "_A", left);
        CreateSplitContainerLayout(containerStartSnapshot, containerStartSnapshot.layoutName + "_B", right);

        RoomTopologyEvents.RequestRefreshAll();
        MarkMarkerVisualsDirty();
        RefreshHandleRegistry();
        return true;
    }

    private static bool TryResolveAdjacentSplitEndpoint(Wall adjacentWall, int splitVertexId, out WallEndInfo adjacentOuterEnd)
    {
        adjacentOuterEnd = default;
        if (adjacentWall == null)
        {
            return false;
        }

        if (adjacentWall.StartVertexId == splitVertexId)
        {
            adjacentOuterEnd = new WallEndInfo
            {
                point = adjacentWall.Data.endPoint,
                vertexId = adjacentWall.EndVertexId,
                suppressHandle = adjacentWall.SuppressEndHandle,
                splitPoint = adjacentWall.IsEndSplitPoint,
            };
            return true;
        }

        if (adjacentWall.EndVertexId == splitVertexId)
        {
            adjacentOuterEnd = new WallEndInfo
            {
                point = adjacentWall.Data.startPoint,
                vertexId = adjacentWall.StartVertexId,
                suppressHandle = adjacentWall.SuppressStartHandle,
                splitPoint = adjacentWall.IsStartSplitPoint,
            };
            return true;
        }

        return false;
    }

    private void CreateSplitContainerLayout(
        OpeningLayoutSnapshot sourceSnapshot,
        string layoutName,
        WallSplitSide side,
        List<Wall> createdWalls = null)
    {
        Vector3 startPoint = side.start;
        Vector3 endPoint = side.end;
        int startVertexId = side.startVertexId;
        int endVertexId = side.endVertexId;
        bool suppressStartHandle = side.suppressStartHandle;
        bool suppressEndHandle = side.suppressEndHandle;
        bool startSplitPoint = side.startSplitPoint;
        bool endSplitPoint = side.endSplitPoint;
        List<OpeningData> openings = side.openings;
        float length = Vector3.Distance(startPoint, endPoint);
        if (length <= MinimumWallSegmentLength)
        {
            return;
        }

        if (openings == null || openings.Count == 0)
        {
            CreateStandaloneSplitWallLayout(
                layoutName,
                sourceSnapshot,
                startPoint,
                endPoint,
                startVertexId,
                endVertexId,
                suppressStartHandle,
                suppressEndHandle,
                startSplitPoint,
                endSplitPoint,
                createdWalls);
            return;
        }

        CreatePopulatedSplitOpeningContainer(
            layoutName,
            sourceSnapshot,
            startPoint,
            endPoint,
            startVertexId,
            endVertexId,
            suppressStartHandle,
            suppressEndHandle,
            startSplitPoint,
            endSplitPoint,
            openings,
            createdWalls);
    }

    private void CreatePopulatedSplitOpeningContainer(
        string layoutName,
        OpeningLayoutSnapshot sourceSnapshot,
        Vector3 startPoint,
        Vector3 endPoint,
        int startVertexId,
        int endVertexId,
        bool suppressStartHandle,
        bool suppressEndHandle,
        bool startSplitPoint,
        bool endSplitPoint,
        List<OpeningData> openings,
        List<Wall> createdWalls = null)
    {
        WallOpeningContainer nextContainer = CreateSplitOpeningContainer(
            layoutName,
            sourceSnapshot,
            startPoint,
            endPoint,
            startVertexId,
            endVertexId,
            suppressStartHandle,
            suppressEndHandle,
            startSplitPoint,
            endSplitPoint);

        for (int i = 0; i < openings.Count; i++)
        {
            CreateOpeningFromSnapshot(nextContainer, openings[i]);
        }

        RebuildContainer(nextContainer, false);
        AddWallsToList(nextContainer.GetComponentsInChildren<Wall>(true), createdWalls);
    }

    private void CreateStandaloneSplitWallLayout(
        string layoutName,
        OpeningLayoutSnapshot sourceSnapshot,
        Vector3 startPoint,
        Vector3 endPoint,
        int startVertexId,
        int endVertexId,
        bool suppressStartHandle,
        bool suppressEndHandle,
        bool startSplitPoint,
        bool endSplitPoint,
        List<Wall> createdWalls = null)
    {
        GameObject wallObject = CreateStandaloneWallSegment(
            layoutName,
            startPoint,
            endPoint,
            sourceSnapshot.wallThickness,
            sourceSnapshot.wallHeight,
            sourceSnapshot.centerY,
            startVertexId,
            endVertexId,
            suppressStartHandle,
            suppressEndHandle,
            startSplitPoint,
            endSplitPoint,
            sourceSnapshot.visualState);
        Wall createdWall = wallObject != null ? wallObject.GetComponent<Wall>() : null;
        if (createdWall != null)
        {
            createdWall.Data.TextureCode = sourceSnapshot.textureCode ?? string.Empty;
        }

        AddWallToList(createdWall, createdWalls);
    }

    private static void AddWallsToList(Wall[] walls, List<Wall> results)
    {
        if (walls == null || results == null)
        {
            return;
        }

        for (int i = 0; i < walls.Length; i++)
        {
            AddWallToList(walls[i], results);
        }
    }

    private static void AddWallToList(Wall wall, List<Wall> results)
    {
        if (wall != null && results != null && !results.Contains(wall))
        {
            results.Add(wall);
        }
    }

    private GameObject CreateStandaloneWallSegment(
        string segmentName,
        Vector3 startPoint,
        Vector3 endPoint,
        float thickness,
        float height,
        float centerY,
        int startVertexId,
        int endVertexId,
        bool suppressStartHandle,
        bool suppressEndHandle,
        bool startSplitPoint,
        bool endSplitPoint,
        WallVisualState visualState)
    {
        return geometryFactory.CreateStandaloneWallSegment(
            wallRoot,
            GetCubeMesh(),
            wallLengthDisplay,
            handleManager,
            DestroyOwnedObject,
            segmentName,
            startPoint,
            endPoint,
            thickness,
            height,
            centerY,
            startVertexId,
            endVertexId,
            suppressStartHandle,
            suppressEndHandle,
            startSplitPoint,
            endSplitPoint,
            visualState,
            MinimumWallSegmentLength);
    }

    private WallOpeningContainer CreateSplitOpeningContainer(
        string layoutName,
        OpeningLayoutSnapshot sourceSnapshot,
        Vector3 startPoint,
        Vector3 endPoint,
        int startVertexId,
        int endVertexId,
        bool suppressStartHandle,
        bool suppressEndHandle,
        bool startSplitPoint,
        bool endSplitPoint)
    {
        WallOpeningContainer container = OpeningContainerFactory.Create(
            layoutName,
            wallRoot,
            startPoint,
            endPoint,
            sourceSnapshot.wallThickness,
            sourceSnapshot.wallHeight,
            sourceSnapshot.centerY,
            sourceSnapshot.visualState,
            startVertexId,
            endVertexId,
            suppressStartHandle,
            suppressEndHandle,
            startSplitPoint,
            endSplitPoint,
            true);
        container.SetTextureCode(sourceSnapshot.textureCode);
        return container;
    }

    private WallGeometryData CaptureGeometry(Wall wall)
    {
        Vector3 wallStart = wall.Data.startPoint;
        Vector3 wallEnd = wall.Data.endPoint;
        float wallHeight = wall.transform.localScale.y;
        return new WallGeometryData
        {
            wallStart = wallStart,
            wallEnd = wallEnd,
            wallHeight = wallHeight,
            wallThickness = wall.transform.localScale.x,
            centerY = wall.transform.position.y,
            outerStartVertexId = wall.StartVertexId,
            outerEndVertexId = wall.EndVertexId,
            visualState = WallVisualState.Capture(wall.gameObject),
        };
    }

    private Transform CreateWallSegment(
        Transform parent,
        string segmentName,
        Vector3 startPoint,
        Vector3 endPoint,
        float thickness,
        float height,
        float centerY,
        int startVertexId,
        int endVertexId,
        bool suppressStartHandle,
        bool suppressEndHandle,
        WallVisualState visualState,
        bool hideBaseWallVisual,
        bool startSplitPoint,
        bool endSplitPoint)
    {
        Vector3 direction = endPoint - startPoint;
        direction.y = 0f;
        if (direction.magnitude < MinimumWallSegmentLength)
        {
            return null;
        }

        GameObject wallObject = WallObjectFactory.CreateWallObject(
            string.IsNullOrWhiteSpace(segmentName) ? SegmentObjectName : segmentName,
            parent,
            GetCubeMesh(),
            visualState);
        bool applied = WallObjectFactory.ConfigureWall(
            wallObject,
            new WallData(startPoint, endPoint, thickness, height, centerY),
            startVertexId,
            endVertexId,
            suppressStartHandle,
            suppressEndHandle,
            startSplitPoint,
            endSplitPoint,
            MinimumWallSegmentLength,
            wallLengthDisplay,
            false);

        if (!applied)
        {
            DestroyOwnedObject(wallObject);
            return null;
        }

        if (hideBaseWallVisual)
        {
            ApplyHiddenBaseWallVisual(wallObject);
        }

        if (handleManager != null)
        {
            handleManager.RegisterWall(wallObject);
        }

        return wallObject.transform;
    }

    private static void ApplyHiddenBaseWallVisual(GameObject wallObject)
    {
        MeshRenderer renderer = wallObject.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = null;
            renderer.enabled = false;
        }

        Wall wallComponent = wallObject.GetComponent<Wall>();
        wallComponent?.SetTopMaterial(null);
    }

    private Transform GetOrCreateSegmentsRoot(WallOpeningContainer container)
    {
        if (container == null)
        {
            return null;
        }

        Transform existing = container.transform.Find(SegmentGroupName);
        if (existing != null)
        {
            return existing;
        }

        return CreateSegmentsRoot(container);
    }

    private static Transform CreateSegmentsRoot(WallOpeningContainer container)
    {
        GameObject segmentsObject = new GameObject(SegmentGroupName);
        segmentsObject.transform.SetParent(container.transform, false);
        segmentsObject.transform.localPosition = Vector3.zero;
        segmentsObject.transform.localRotation = Quaternion.identity;
        segmentsObject.transform.localScale = Vector3.one;
        LayerUtility.ApplyLayer(segmentsObject, LayerUtility.WallLayerName, false);
        return segmentsObject.transform;
    }

}
