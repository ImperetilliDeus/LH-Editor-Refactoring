using System.Collections.Generic;
using UnityEngine;

public partial class WallOpeningPlacementManager
{
    private void BindVisualEvents()
    {
        EditorVisualEvents.OpeningMarkerRefreshRequested -= HandleOpeningMarkerRefreshRequested;
        EditorVisualEvents.OpeningMarkerRefreshRequested += HandleOpeningMarkerRefreshRequested;
        WallRegistry.RegistryChanged -= MarkMarkerGeometryCheckPending;
        WallRegistry.RegistryChanged += MarkMarkerGeometryCheckPending;
    }

    private void UnbindVisualEvents()
    {
        EditorVisualEvents.OpeningMarkerRefreshRequested -= HandleOpeningMarkerRefreshRequested;
        WallRegistry.RegistryChanged -= MarkMarkerGeometryCheckPending;
    }

    private void HandleOpeningMarkerRefreshRequested()
    {
        MarkMarkerVisualsDirty();
    }

    private void MarkMarkerGeometryCheckPending()
    {
        markerGeometryCheckPending = true;
    }

    public void MarkMarkerVisualsDirty()
    {
        markerVisualsDirty = true;
        markerGeometryCheckPending = true;
    }

    public void RefreshRestoredOpeningVisuals()
    {
        MarkMarkerVisualsDirty();
        markerViews.RefreshAll();
    }

    // Hides or shows the markers of a container's openings while a wall handle drag reshapes it.
    public void SetContainerMarkersHidden(WallOpeningContainer container, bool hidden)
    {
        if (container == null)
        {
            return;
        }

        CollectOpenings(container, cachedOpenings);
        for (int i = 0; i < cachedOpenings.Count; i++)
        {
            cachedOpenings[i].SetMarkerHidden(hidden);
        }
    }

    private void UpdateOpeningVisual(WallOpeningContainer container, WallOpening opening, int index, Transform segmentRoot)
    {
        UpdateOpeningFacing(container, opening);
        Transform parent = OpeningVisualTransformBuilder.Apply(container, opening, segmentRoot);
        opening.name = opening.Type == OpeningPlacementType.Door ? $"Door_{index}" : $"Window_{index}";

        bool hasModelPrefab = TryGetOpeningTypeDefinition(opening, out OpeningTypeCatalogItem definition) && definition.ModelPrefab != null;
        bool hidePlaceholderVisual = hasModelPrefab;
        OpeningPlaceholderVisualBuilder.Apply(
            opening,
            GetCubeMesh(),
            GetOpeningMaterial(opening.Type),
            hidePlaceholderVisual);
        OpeningModelPrefabApplier.Apply(opening, hasModelPrefab ? definition : null);

        CreateFillerSegment(parent, $"{opening.name}_BottomFill", container, opening, opening.BottomY - container.WallBottomY, container.WallBottomY);
        CreateFillerSegment(
            parent,
            $"{opening.name}_TopFill",
            container,
            opening,
            container.WallTopY - (opening.BottomY + opening.Height),
            opening.BottomY + opening.Height);

        opening.EnsureMarker(previewCanvas, mainCamera);
    }

    private void UpdateOpeningDragPreview(WallOpeningContainer container, WallOpening opening)
    {
        if (container == null || opening == null)
        {
            return;
        }

        UpdateOpeningFacing(container, opening);
        OpeningVisualTransformBuilder.Apply(container, opening, null);
        MarkMarkerVisualsDirty();
    }

    private void ClearGeneratedContainerVisuals(WallOpeningContainer container, List<Wall> wallsInContainer = null, bool isDragging = false)
    {
        if (container == null)
        {
            return;
        }

        List<Wall> walls = wallsInContainer;
        if (walls == null)
        {
            WallHierarchyUtility.CollectWalls(container.transform, cachedWalls);
            walls = cachedWalls;
        }

        for (int i = 0; i < walls.Count; i++)
        {
            if (walls[i] == null)
            {
                continue;
            }

            ClearSelectedGeneratedWallDuringDrag(walls[i], isDragging);

            walls[i].ClearLengthDisplay(wallLengthDisplay);

            if (isDragging)
            {
                MoveWallToDeactivatedHolderForDrag(walls[i]);
            }
            else
            {
                DestroyGeneratedWall(walls[i]);
            }
        }

        for (int i = container.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = container.transform.GetChild(i);
            if (child == null)
            {
                continue;
            }

            if (ShouldPreserveContainerChildDuringVisualClear(child))
            {
                continue;
            }

            DestroyOwnedObject(child.gameObject);
        }
    }

    private void ClearSelectedGeneratedWallDuringDrag(Wall wall, bool isDragging)
    {
        if (isDragging && wallSelectionManager != null && wallSelectionManager.SelectedWall == wall.gameObject)
        {
            wallSelectionManager.SetSelectedWallPreservingOpeningSelection(null);
        }
    }

    private static bool ShouldPreserveContainerChildDuringVisualClear(Transform child)
    {
        return child.GetComponent<WallOpening>() != null
            || child.GetComponentInChildren<WallOpening>(true) != null
            || child.name == SegmentGroupName;
    }

    private void MoveWallToDeactivatedHolderForDrag(Wall wall)
    {
        if (handleManager != null)
        {
            handleManager.UnregisterWall(wall.gameObject);
        }

        WallSelectionUIProxy selectionProxy = wall.GetComponent<WallSelectionUIProxy>();
        if (selectionProxy != null)
        {
            selectionProxy.DestroyUI();
            DestroyOwnedObject(selectionProxy);
        }

        wall.transform.SetParent(deactivatedWallsHolder, false);
    }

    private void DestroyGeneratedWall(Wall wall)
    {
        if (handleManager != null)
        {
            handleManager.UnregisterWall(wall.gameObject);
        }

        DestroyOwnedObject(wall.gameObject);
    }

    private void CreateFillerSegment(
        Transform parent,
        string fillerName,
        WallOpeningContainer container,
        WallOpening opening,
        float segmentHeight,
        float segmentBottomY)
    {
        geometryFactory.CreateFillerSegment(
            parent,
            GetCubeMesh(),
            fillerName,
            container,
            opening,
            segmentHeight,
            segmentBottomY);
    }

    private void EnsureCachedResources()
    {
        visualResources.EnsureCachedResources();
    }

    private Mesh GetCubeMesh()
    {
        return visualResources.GetCubeMesh();
    }

    private Material GetOpeningMaterial(OpeningPlacementType type)
    {
        return visualResources.GetOpeningMaterial(type);
    }
}
