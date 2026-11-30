using System.Collections.Generic;
using UnityEngine;

public partial class WallOpeningPlacementManager
{
    public void BeginSplitPointPlacementMode()
    {
        if (!CanEditOpenings())
        {
            return;
        }

        splitPointPlacementMode = true;
        splitPointPlacementAwaitingPointerRelease = true;
        SetOpeningDetailMenuVisible(false);
    }

    private void CancelSplitPointPlacementMode()
    {
        splitPointPlacementMode = false;
        splitPointPlacementAwaitingPointerRelease = false;
    }

    private void SplitWallAtPoint(Wall selectedWallComponent, Vector3 worldPoint)
    {
        if (!CanEditOpenings() || selectedWallComponent == null || wallRoot == null)
        {
            return;
        }

        WallOpeningContainer selectedContainer = selectedWallComponent.GetComponentInParent<WallOpeningContainer>();
        if (selectedContainer != null)
        {
            SplitContainerWallSegment(selectedContainer, worldPoint);
            return;
        }

        SplitStandaloneWallAtPoint(selectedWallComponent, worldPoint);
    }

    private void SplitStandaloneWallAtPoint(Wall selectedWallComponent, Vector3 worldPoint)
    {
        if (selectedWallComponent == null)
        {
            return;
        }

        Vector3 startPoint = selectedWallComponent.Data.startPoint;
        Vector3 endPoint = selectedWallComponent.Data.endPoint;
        if (!SegmentXZ.TryProjectInteriorPoint(startPoint, endPoint, worldPoint, MinimumWallSegmentLength, out Vector3 splitPoint))
        {
            return;
        }

        EnsureWallRoot();

        WallVisualState visualState = WallVisualState.Capture(selectedWallComponent.gameObject);
        float thickness = selectedWallComponent.transform.localScale.x;
        float height = selectedWallComponent.transform.localScale.y;
        float centerY = selectedWallComponent.transform.position.y;

        OpeningContainerData line = default;
        line.Initialize(
            startPoint,
            endPoint,
            thickness,
            height,
            centerY,
            selectedWallComponent.StartVertexId,
            selectedWallComponent.EndVertexId,
            selectedWallComponent.SuppressStartHandle,
            selectedWallComponent.SuppressEndHandle,
            selectedWallComponent.IsStartSplitPoint,
            selectedWallComponent.IsEndSplitPoint);
        OpeningContainerSplitPlanner.PlanSplit(line, splitPoint, null, null, out WallSplitSide left, out WallSplitSide right);

        GameObject firstWall = CreateStandaloneWallSegment(
            $"{selectedWallComponent.name}_A",
            left.start,
            left.end,
            thickness,
            height,
            centerY,
            left.startVertexId,
            left.endVertexId,
            left.suppressStartHandle,
            left.suppressEndHandle,
            left.startSplitPoint,
            left.endSplitPoint,
            visualState);

        if (firstWall == null)
        {
            return;
        }

        GameObject secondWall = CreateStandaloneWallSegment(
            $"{selectedWallComponent.name}_B",
            right.start,
            right.end,
            thickness,
            height,
            centerY,
            right.startVertexId,
            right.endVertexId,
            right.suppressStartHandle,
            right.suppressEndHandle,
            right.startSplitPoint,
            right.endSplitPoint,
            visualState);

        if (secondWall == null)
        {
            DestroyCreatedStandaloneSplitWall(firstWall);
            return;
        }

        List<Wall> createdWalls = CollectCreatedStandaloneSplitWalls(firstWall, secondWall);
        for (int i = 0; i < createdWalls.Count; i++)
        {
            createdWalls[i].Data.TextureCode = selectedWallComponent.Data.TextureCode;
        }

        UnregisterStandaloneSplitSourceWall(selectedWallComponent);

        Wall removedWall = selectedWallComponent;
        RemoveStandaloneSplitSourceWall(selectedWallComponent);

        RequestStandaloneSplitTopologyRefresh(removedWall, createdWalls);

        RefreshHandleRegistry();

        SelectStandaloneSplitFirstWall(firstWall);
    }

    private void RefreshHandleRegistry()
    {
        handleManager?.RefreshRegisteredWalls();
    }

    private Wall ResolveDefaultSplitSegment(WallOpeningContainer container)
    {
        if (container == null)
        {
            return null;
        }

        Wall[] walls = container.GetComponentsInChildren<Wall>(true);
        Wall bestWall = null;
        float bestLength = 0f;
        for (int i = 0; i < walls.Length; i++)
        {
            Wall wall = walls[i];
            if (!CanUseWallAsDefaultSplitSegment(container, wall, out float length))
            {
                continue;
            }

            if (length <= bestLength)
            {
                continue;
            }

            bestLength = length;
            bestWall = wall;
        }

        return bestWall;
    }

    private static bool CanUseWallAsDefaultSplitSegment(WallOpeningContainer container, Wall wall, out float length)
    {
        length = 0f;
        if (container == null || wall == null || WallHierarchyUtility.IsHiddenOpeningBaseSegment(wall))
        {
            return false;
        }

        Vector3 startPoint = wall.Data.startPoint;
        Vector3 endPoint = wall.Data.endPoint;
        length = Vector3.Distance(startPoint, endPoint);
        if (length <= MinimumWallSegmentLength * 2f)
        {
            return false;
        }

        Vector3 midpoint = (startPoint + endPoint) * 0.5f;
        float splitDistance = Vector3.Dot(midpoint - container.WallStart, container.WallDirection);
        return LinearSpan.IsInterior(splitDistance, container.WallLength, MinimumWallSegmentLength);
    }

    private void SelectStandaloneSplitFirstWall(GameObject firstWall)
    {
        if (wallSelectionManager != null)
        {
            wallSelectionManager.SetSelectedWall(firstWall);
        }
    }

    private static void RequestStandaloneSplitTopologyRefresh(Wall removedWall, List<Wall> createdWalls)
    {
        if (createdWalls.Count > 0)
        {
            RoomTopologyEvents.RequestRefreshForWallReplacement(new[] { removedWall }, createdWalls);
        }
    }

    private void RemoveStandaloneSplitSourceWall(Wall selectedWallComponent)
    {
        selectedWallComponent.ClearLengthDisplay(wallLengthDisplay);
        DestroyOwnedObject(selectedWallComponent.gameObject);
    }

    private void UnregisterStandaloneSplitSourceWall(Wall selectedWallComponent)
    {
        if (handleManager != null)
        {
            handleManager.UnregisterWall(selectedWallComponent.gameObject);
        }
    }

    private static List<Wall> CollectCreatedStandaloneSplitWalls(GameObject firstWall, GameObject secondWall)
    {
        Wall firstWallComponent = firstWall.GetComponent<Wall>();
        Wall secondWallComponent = secondWall.GetComponent<Wall>();
        List<Wall> createdWalls = new List<Wall>();
        if (firstWallComponent != null)
        {
            createdWalls.Add(firstWallComponent);
        }

        if (secondWallComponent != null)
        {
            createdWalls.Add(secondWallComponent);
        }

        return createdWalls;
    }

    private void DestroyCreatedStandaloneSplitWall(GameObject wallObject)
    {
        if (handleManager != null)
        {
            handleManager.UnregisterWall(wallObject);
        }

        DestroyOwnedObject(wallObject);
    }
}
