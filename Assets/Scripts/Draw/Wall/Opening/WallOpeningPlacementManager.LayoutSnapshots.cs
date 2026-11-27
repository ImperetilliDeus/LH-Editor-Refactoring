using System.Collections.Generic;
using UnityEngine;

public partial class WallOpeningPlacementManager
{
    private void CreateOpeningOnSelectedWall(OpeningPlacementType type)
    {
        if (!CanEditOpenings())
        {
            return;
        }

        Wall selectedWall = GetSelectedWallComponent();
        if (selectedWall == null)
        {
            return;
        }

        Transform containerTransform = GetOrCreateOpeningContainer(selectedWall);
        WallOpeningContainer container = containerTransform != null ? containerTransform.GetComponent<WallOpeningContainer>() : null;
        if (container == null)
        {
            return;
        }

        if (!ResolveNewOpeningDimensions(
                type,
                container,
                out float openingWidth,
                out float openingHeight,
                out float openingDepth,
                out float openingBottomY))
        {
            return;
        }

        if (!TryResolveNewOpeningSpan(container, openingWidth, out float centerDistance, out openingWidth))
        {
            return;
        }

        WallOpening opening = CreateInitializedOpening(
            container,
            type,
            centerDistance,
            openingWidth,
            openingHeight,
            openingDepth,
            openingBottomY);

        FinalizeCreatedOpening(container, opening);
    }

    private void FinalizeCreatedOpening(
        WallOpeningContainer container,
        WallOpening opening)
    {
        SelectOpening(opening);
        RebuildContainer(container, false);
        RefreshSelectedWallForContainer(container, opening.CenterDistance);

        RefreshHandleRegistry();
    }

    private WallOpening CreateInitializedOpening(
        WallOpeningContainer container,
        OpeningPlacementType type,
        float centerDistance,
        float openingWidth,
        float openingHeight,
        float openingDepth,
        float openingBottomY)
    {
        GameObject openingObject = new GameObject(type == OpeningPlacementType.Door ? "Door" : "Window");
        openingObject.transform.SetParent(container.transform, false);
        LayerUtility.ApplyLayer(
            openingObject,
            type == OpeningPlacementType.Door ? LayerUtility.DoorLayerName : LayerUtility.WindowLayerName,
            false);

        WallOpening opening = openingObject.AddComponent<WallOpening>();
        opening.Initialize(
            this,
            container,
            type,
            type == OpeningPlacementType.Door ? GetCurrentDoorTypeKey() : string.Empty,
            type == OpeningPlacementType.Window ? GetCurrentWindowTypeKey() : string.Empty,
            false,
            false,
            centerDistance,
            openingWidth,
            openingHeight,
            openingDepth,
            openingBottomY);
        return opening;
    }

    private bool ResolveNewOpeningDimensions(
        OpeningPlacementType type,
        WallOpeningContainer container,
        out float openingWidth,
        out float openingHeight,
        out float openingDepth,
        out float openingBottomY)
    {
        openingWidth = 0f;
        openingHeight = 0f;
        openingDepth = 0f;
        openingBottomY = 0f;
        if (container == null)
        {
            return false;
        }

        bool isDoor = type == OpeningPlacementType.Door;
        string typeKey = isDoor ? GetCurrentDoorTypeKey() : GetCurrentWindowTypeKey();
        bool hasDefinition = TryGetOpeningTypeDefinition(type, typeKey, out OpeningTypeCatalogItem definition);
        return OpeningNewSizeRules.TryResolve(
            container.Data,
            MillimetersToUnits(isDoor ? defaultDoorWidthMillimeters : defaultWindowWidthMillimeters),
            MillimetersToUnits(isDoor ? defaultDoorHeightMillimeters : defaultWindowHeightMillimeters),
            MillimetersToUnits(isDoor ? defaultDoorDepthMillimeters : defaultWindowDepthMillimeters),
            MillimetersToUnits(isDoor ? defaultDoorBottomOffsetMillimeters : defaultWindowBottomOffsetMillimeters),
            hasDefinition,
            hasDefinition ? definition.SizeDefinition : default,
            MinimumWallSegmentLength,
            out openingWidth,
            out openingHeight,
            out openingDepth,
            out openingBottomY);
    }

    private static bool ShouldUseReferenceSizeForNewOpening(OpeningTypeCatalogItem definition)
    {
        return definition != null &&
               OpeningNewSizeRules.UsesReferenceSize(definition.SizeDefinition, MinimumWallSegmentLength);
    }

    private bool TryResolveNewOpeningSpan(
        WallOpeningContainer container,
        float desiredWidth,
        out float centerDistance,
        out float resolvedWidth)
    {
        centerDistance = 0f;
        resolvedWidth = 0f;
        if (container == null)
        {
            return false;
        }

        float minimumSideWall = Mathf.Max(MillimetersToUnits(minimumSideWallMillimeters), MinimumWallSegmentLength);
        CollectOpenings(container, cachedOpenings);
        cachedOpenings.Sort((a, b) => a.CenterDistance.CompareTo(b.CenterDistance));
        CollectOpeningData(cachedOpenings, null, cachedOpeningData);
        return OpeningLayoutService.TryResolveNewOpeningSpan(
            container.Data,
            cachedOpeningData,
            desiredWidth,
            minimumSideWall,
            MinimumWallSegmentLength,
            out centerDistance,
            out resolvedWidth);
    }

    public OpeningLayoutSnapshot CaptureLayoutSnapshot(Wall wall)
    {
        if (wall == null)
        {
            return default;
        }

        WallOpeningContainer container = wall.GetComponentInParent<WallOpeningContainer>();
        if (container != null)
        {
            return CaptureLayoutSnapshot(container);
        }

        return CreateLayoutSnapshotFromWall(wall);
    }

    public OpeningLayoutSnapshot CaptureLayoutSnapshot(WallOpeningContainer container)
    {
        if (container == null)
        {
            return default;
        }

        CollectOpenings(container, cachedOpenings);
        cachedOpenings.Sort((a, b) => a.CenterDistance.CompareTo(b.CenterDistance));
        OpeningData[] openingSnapshots = CaptureOpeningSnapshots(cachedOpenings);

        return CreateLayoutSnapshotFromContainer(container, openingSnapshots);
    }

    private static OpeningLayoutSnapshot CreateLayoutSnapshotFromWall(Wall wall)
    {
        return new OpeningLayoutSnapshot
        {
            hasContainer = false,
            layoutName = wall.name,
            wallSnapshot = WallStateSnapshot.Capture(wall.gameObject),
        };
    }

    private static OpeningLayoutSnapshot CreateLayoutSnapshotFromContainer(
        WallOpeningContainer container,
        OpeningData[] openingSnapshots)
    {
        return new OpeningLayoutSnapshot
        {
            hasContainer = true,
            layoutName = container.name,
            wallStart = container.WallStart,
            wallEnd = container.WallEnd,
            wallThickness = container.WallThickness,
            wallHeight = container.WallHeight,
            centerY = container.CenterY,
            visualState = container.VisualState,
            outerStartVertexId = container.OuterStartVertexId,
            outerEndVertexId = container.OuterEndVertexId,
            suppressOuterStartHandle = container.SuppressOuterStartHandle,
            suppressOuterEndHandle = container.SuppressOuterEndHandle,
            outerStartSplitPoint = container.OuterStartSplitPoint,
            outerEndSplitPoint = container.OuterEndSplitPoint,
            textureCode = container.TextureCode,
            openings = openingSnapshots,
        };
    }

    private static OpeningData[] CaptureOpeningSnapshots(List<WallOpening> openings)
    {
        OpeningData[] openingSnapshots = new OpeningData[openings.Count];
        for (int i = 0; i < openings.Count; i++)
        {
            WallOpening opening = openings[i];
            openingSnapshots[i] = opening.Data;
        }

        return openingSnapshots;
    }

    public void ApplyLayoutSnapshot(OpeningLayoutSnapshot target, OpeningLayoutSnapshot current)
    {
        RemoveLayout(current);
        RemoveLayout(target);

        if (!target.hasContainer)
        {
            if (!CanRestoreWallFromSnapshot(target.wallSnapshot))
            {
                return;
            }

            RestoreWallFromSnapshot(target.wallSnapshot);

            return;
        }

        int openingCount = target.openings != null ? target.openings.Length : 0;
        if (openingCount == 0)
        {
            RestoreWallFromEmptyContainerSnapshot(target);

            return;
        }

        RestoreContainerLayoutFromSnapshot(target, openingCount);
    }

    private GameObject RestoreWallFromEmptyContainerSnapshot(OpeningLayoutSnapshot layoutSnapshot)
    {
        return RestoreWallFromSnapshot(OpeningContainerSnapshotBuilder.BuildWallSnapshot(layoutSnapshot));
    }

    private void RestoreContainerLayoutFromSnapshot(
        OpeningLayoutSnapshot layoutSnapshot,
        int openingCount)
    {
        WallOpeningContainer container = CreateContainerFromSnapshot(layoutSnapshot);
        RestoreOpeningsFromSnapshot(container, layoutSnapshot.openings, openingCount);

        RebuildContainer(container, false);
    }

    private static bool CanRestoreWallFromSnapshot(WallStateSnapshot wallSnapshot)
    {
        return wallSnapshot.wallObject != null || !string.IsNullOrEmpty(wallSnapshot.name);
    }

    private GameObject RestoreWallFromSnapshot(WallStateSnapshot wallSnapshot)
    {
        GameObject restoredWall = CreateRestoredWall(wallSnapshot);
        if (restoredWall != null && handleManager != null)
        {
            handleManager.RegisterWall(restoredWall);
        }

        return restoredWall;
    }

    private WallOpeningContainer CreateContainerFromSnapshot(OpeningLayoutSnapshot layoutSnapshot)
    {
        return OpeningContainerFactory.Create(layoutSnapshot, wallRoot, false);
    }

    private void RestoreOpeningsFromSnapshot(
        WallOpeningContainer container,
        OpeningData[] openingSnapshots,
        int openingCount)
    {
        for (int i = 0; i < openingCount; i++)
        {
            CreateOpeningFromSnapshot(container, openingSnapshots[i]);
        }
    }

    private WallOpening CreateOpeningFromSnapshot(
        WallOpeningContainer container,
        OpeningData openingSnapshot)
    {
        GameObject openingObject = CreateOpeningObjectFromSnapshot(container, openingSnapshot);
        WallOpening opening = openingObject.AddComponent<WallOpening>();
        opening.Initialize(
            this,
            container,
            openingSnapshot.type,
            openingSnapshot.doorTypeKey,
            openingSnapshot.windowTypeKey,
            openingSnapshot.doorOpensRight,
            openingSnapshot.doorVerticalFlip,
            openingSnapshot.centerDistance,
            openingSnapshot.width,
            openingSnapshot.height,
            openingSnapshot.depth,
            openingSnapshot.bottomY);
        opening.SetFacingMode(openingSnapshot.facingMode);
        return opening;
    }

    private static GameObject CreateOpeningObjectFromSnapshot(
        WallOpeningContainer container,
        OpeningData openingSnapshot)
    {
        GameObject openingObject = new GameObject(openingSnapshot.type == OpeningPlacementType.Door ? "Door" : "Window");
        openingObject.transform.SetParent(container.transform, false);
        LayerUtility.ApplyLayer(
            openingObject,
            openingSnapshot.type == OpeningPlacementType.Door ? LayerUtility.DoorLayerName : LayerUtility.WindowLayerName,
            false);
        return openingObject;
    }

    public void RebuildOpeningContainer(WallOpeningContainer container)
    {
        RebuildContainer(container, false);
    }

    public void SelectPreferredWallForContainer(WallOpeningContainer container, float preferredDistance)
    {
        RefreshSelectedWallForContainer(container, preferredDistance);
    }
}
