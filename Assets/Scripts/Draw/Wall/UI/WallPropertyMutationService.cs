using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class WallPropertyMutationService
{
    public void RefreshAfterEdit(
        GameObject selectedWall,
        HandleManager handleManager,
        WallSelectionManager wallSelectionManager,
        Action markTopViewDirty,
        Action<bool> updateInputFieldValues)
    {
        handleManager?.RefreshRegisteredWalls();
        RoomTopologyEvents.RequestRefreshAll();
        markTopViewDirty?.Invoke();
        updateInputFieldValues?.Invoke(true);

        if (selectedWall != null && wallSelectionManager != null)
        {
            wallSelectionManager.SetSelectedWall(selectedWall);
        }
    }

    public void ApplyContainerHeight(
        WallOpeningContainer container,
        float targetHeightUnits,
        WallOpeningPlacementManager wallOpeningPlacementManager,
        HandleManager handleManager,
        Action markTopViewDirty,
        Action<bool> updateInputFieldValues,
        bool refreshInputFields)
    {
        if (container == null || wallOpeningPlacementManager == null)
        {
            return;
        }

        container.SetWallHeightKeepingBottom(targetHeightUnits);
        wallOpeningPlacementManager.RebuildOpeningContainer(container);
        wallOpeningPlacementManager.SelectPreferredWallForContainer(container, container.WallLength * 0.5f);

        handleManager?.RefreshRegisteredWalls();
        RoomTopologyEvents.RequestRefreshAll();
        markTopViewDirty?.Invoke();
        if (refreshInputFields)
        {
            updateInputFieldValues?.Invoke(true);
        }
    }

    public bool TryApplyContainerHeightFromSelectedWall(
        Wall selectedWallComponent,
        float targetHeightUnits,
        WallOpeningPlacementManager wallOpeningPlacementManager,
        HandleManager handleManager,
        Action markTopViewDirty,
        Action<bool> updateInputFieldValues)
    {
        if (selectedWallComponent == null || wallOpeningPlacementManager == null)
        {
            return false;
        }

        WallOpeningContainer container = selectedWallComponent.GetComponentInParent<WallOpeningContainer>();
        if (container == null)
        {
            return false;
        }

        ApplyContainerHeight(
            container,
            targetHeightUnits,
            wallOpeningPlacementManager,
            handleManager,
            markTopViewDirty,
            updateInputFieldValues,
            true);
        return true;
    }

    public void ApplyContainerThickness(
        WallOpeningContainer container,
        float targetThicknessUnits,
        WallOpeningPlacementManager wallOpeningPlacementManager,
        HandleManager handleManager,
        Action markTopViewDirty,
        Action<bool> updateInputFieldValues,
        bool refreshInputFields)
    {
        if (container == null || wallOpeningPlacementManager == null)
        {
            return;
        }

        container.SetWallThickness(targetThicknessUnits);
        wallOpeningPlacementManager.RebuildOpeningContainer(container);
        wallOpeningPlacementManager.SelectPreferredWallForContainer(container, container.WallLength * 0.5f);

        handleManager?.RefreshRegisteredWalls();
        RoomTopologyEvents.RequestRefreshAll();
        markTopViewDirty?.Invoke();
        if (refreshInputFields)
        {
            updateInputFieldValues?.Invoke(true);
        }
    }

    public bool TryApplyContainerThicknessFromSelectedWall(
        Wall selectedWallComponent,
        float targetThicknessUnits,
        WallOpeningPlacementManager wallOpeningPlacementManager,
        HandleManager handleManager,
        Action markTopViewDirty,
        Action<bool> updateInputFieldValues)
    {
        if (selectedWallComponent == null || wallOpeningPlacementManager == null)
        {
            return false;
        }

        WallOpeningContainer container = selectedWallComponent.GetComponentInParent<WallOpeningContainer>();
        if (container == null)
        {
            return false;
        }

        ApplyContainerThickness(
            container,
            targetThicknessUnits,
            wallOpeningPlacementManager,
            handleManager,
            markTopViewDirty,
            updateInputFieldValues,
            true);
        return true;
    }

    public void ApplyWallHeight(
        GameObject selectedWall,
        Wall selectedWallComponent,
        float targetHeightUnits,
        WallLengthDisplay wallLengthDisplay,
        Action refreshAfterEdit)
    {
        if (selectedWall == null || selectedWallComponent == null)
        {
            return;
        }

        Transform wallTransform = selectedWall.transform;
        Vector3 scale = wallTransform.localScale;
        Vector3 position = wallTransform.position;
        position.y = WallPropertyRules.CenterYKeepingBottom(position.y, scale.y, targetHeightUnits);
        scale.y = targetHeightUnits;
        wallTransform.localScale = scale;
        wallTransform.position = position;

        selectedWallComponent.SyncEndpointsFromTransform(selectedWallComponent.Data.startPoint.y);
        selectedWallComponent.RefreshLengthDisplay(wallLengthDisplay, false);

        refreshAfterEdit?.Invoke();
    }

    public void ApplyWallThickness(
        GameObject selectedWall,
        Wall selectedWallComponent,
        float targetThicknessUnits,
        WallLengthDisplay wallLengthDisplay,
        Action refreshAfterEdit)
    {
        if (selectedWall == null || selectedWallComponent == null)
        {
            return;
        }

        Vector3 scale = selectedWall.transform.localScale;
        scale.x = targetThicknessUnits;
        selectedWall.transform.localScale = scale;

        selectedWallComponent.SyncEndpointsFromTransform(selectedWallComponent.Data.startPoint.y);
        selectedWallComponent.RefreshLengthDisplay(wallLengthDisplay, false);

        refreshAfterEdit?.Invoke();
    }

    public void ApplyWallLength(
        Wall selectedWallComponent,
        float targetLengthUnits,
        bool keepsStartFixed,
        float minimumWallLength,
        WallLengthDisplay wallLengthDisplay,
        List<Wall> resizeAffectedWalls,
        Action<int, List<Wall>> collectWallsSharingVertex,
        Action refreshAfterEdit)
    {
        ApplyWallLengthWithoutRefresh(
            selectedWallComponent,
            targetLengthUnits,
            keepsStartFixed,
            minimumWallLength,
            wallLengthDisplay,
            resizeAffectedWalls,
            collectWallsSharingVertex);
        refreshAfterEdit?.Invoke();
    }

    public bool TryApplyContainerLengthFromSelectedWall(
        Wall selectedWallComponent,
        float targetLengthUnits,
        bool keepsStartFixed,
        float minimumWallLength,
        WallLengthDisplay wallLengthDisplay,
        WallOpeningPlacementManager wallOpeningPlacementManager,
        HandleManager handleManager,
        Action markTopViewDirty,
        Action<bool> updateInputFieldValues,
        List<Wall> resizeAffectedWalls,
        Action<int, List<Wall>> collectWallsSharingVertex)
    {
        if (selectedWallComponent == null || wallOpeningPlacementManager == null)
        {
            return false;
        }

        WallOpeningContainer container = selectedWallComponent.GetComponentInParent<WallOpeningContainer>();
        if (container == null)
        {
            return false;
        }

        WallOpening[] openings = container.GetComponentsInChildren<WallOpening>(true);
        var openingData = new List<OpeningData>(openings.Length);
        for (int i = 0; i < openings.Length; i++)
        {
            if (openings[i] != null)
            {
                openingData.Add(openings[i].Data);
            }
        }

        if (!WallPropertyRules.TryResolveContainerLength(
                container.Data,
                openingData,
                targetLengthUnits,
                keepsStartFixed,
                wallOpeningPlacementManager.MinimumSideWallUnits,
                out Vector3 newStart,
                out Vector3 newEnd,
                out float openingShift))
        {
            updateInputFieldValues?.Invoke(true);
            return true;
        }

        int movedVertexId = keepsStartFixed ? container.OuterEndVertexId : container.OuterStartVertexId;
        Vector3 movedPoint = keepsStartFixed ? newEnd : newStart;
        collectWallsSharingVertex?.Invoke(movedVertexId, resizeAffectedWalls);
        for (int i = resizeAffectedWalls.Count - 1; i >= 0; i--)
        {
            Wall wall = resizeAffectedWalls[i];
            if (wall == null)
            {
                resizeAffectedWalls.RemoveAt(i);
                continue;
            }

            if (wall.GetComponentInParent<WallOpeningContainer>() == container)
            {
                resizeAffectedWalls.RemoveAt(i);
                continue;
            }
        }

        container.SetWallSpan(newStart, newEnd);

        for (int i = 0; i < openings.Length; i++)
        {
            WallOpening opening = openings[i];
            if (opening == null)
            {
                continue;
            }

            opening.SetCenterDistance(opening.CenterDistance + openingShift);
        }

        wallOpeningPlacementManager.RebuildOpeningContainer(container);
        wallOpeningPlacementManager.SelectPreferredWallForContainer(container, targetLengthUnits * 0.5f);
        if (resizeAffectedWalls.Count > 0)
        {
            WallGeometryService.ApplyVertexMove(
                resizeAffectedWalls,
                movedVertexId,
                movedPoint,
                movedPoint.y,
                minimumWallLength,
                wallLengthDisplay);
        }

        handleManager?.RefreshRegisteredWalls();
        RoomTopologyEvents.RequestRefreshAll();
        markTopViewDirty?.Invoke();
        updateInputFieldValues?.Invoke(true);

        return true;
    }

    public void ApplyWallLengthWithoutRefresh(
        Wall selectedWallComponent,
        float targetLengthUnits,
        bool keepsStartFixed,
        float minimumWallLength,
        WallLengthDisplay wallLengthDisplay,
        List<Wall> resizeAffectedWalls,
        Action<int, List<Wall>> collectWallsSharingVertex)
    {
        if (selectedWallComponent == null)
        {
            return;
        }

        Vector3 startPoint = selectedWallComponent.Data.startPoint;
        if (!WallPropertyRules.TryResolveLength(
                startPoint,
                selectedWallComponent.Data.endPoint,
                targetLengthUnits,
                keepsStartFixed,
                out Vector3 targetStartPoint,
                out Vector3 targetEndPoint))
        {
            return;
        }

        int movedVertexId = keepsStartFixed ? selectedWallComponent.EndVertexId : selectedWallComponent.StartVertexId;
        Vector3 movedPoint = keepsStartFixed ? targetEndPoint : targetStartPoint;

        if (movedVertexId > 0)
        {
            collectWallsSharingVertex?.Invoke(movedVertexId, resizeAffectedWalls);
            WallGeometryService.ApplyVertexMove(
                resizeAffectedWalls,
                movedVertexId,
                movedPoint,
                startPoint.y,
                minimumWallLength,
                wallLengthDisplay);
            return;
        }

        selectedWallComponent.TryApplyCurrentProfileAndRefresh(
            targetStartPoint,
            targetEndPoint,
            minimumWallLength,
            wallLengthDisplay,
            false);
    }
}
