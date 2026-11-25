using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Baseboard mode of the wall list: shows only the walls the room's baseboard runs along, and each toggle
// switches the baseboard on that wall's face toward the room instead of the wall's room membership.
public partial class RoomWallAuthoringPanelController
{
    [Header("Baseboard")]
    [SerializeField] private BaseboardManager baseboardManager;
    [SerializeField] private Toggle baseboardListToggle;
    [SerializeField] private string baseboardListToggleName = "_BaseboardListToggle";

    private readonly HashSet<string> baseboardCandidateIds = new HashSet<string>();
    private readonly HashSet<string> baseboardExcludedIds = new HashSet<string>();
    private bool isBaseboardListMode;

    public bool IsBaseboardListMode => isBaseboardListMode;

    public void SetBaseboardListMode(bool enabled)
    {
        if (baseboardListToggle != null)
        {
            baseboardListToggle.SetIsOnWithoutNotify(enabled);
        }

        if (isBaseboardListMode == enabled)
        {
            return;
        }

        isBaseboardListMode = enabled;
        ReloadSelectionFromRoom();
        UpdatePanelState();
        NotifyHighlightStateChanged();
    }

    private void ResolveBaseboardUiReferences()
    {
        if (baseboardListToggle == null && menuRoot != null)
        {
            Transform target = LayerUtility.FindChildByName(menuRoot, baseboardListToggleName);
            if (target != null)
            {
                baseboardListToggle = target.GetComponentInChildren<Toggle>(true);
            }
        }
    }

    private void BindBaseboardEvents()
    {
        if (baseboardListToggle == null)
        {
            return;
        }

        baseboardListToggle.onValueChanged.RemoveListener(SetBaseboardListMode);
        baseboardListToggle.onValueChanged.AddListener(SetBaseboardListMode);
        baseboardListToggle.SetIsOnWithoutNotify(isBaseboardListMode);
    }

    private void UnbindBaseboardEvents()
    {
        if (baseboardListToggle != null)
        {
            baseboardListToggle.onValueChanged.RemoveListener(SetBaseboardListMode);
        }
    }

    private void ReloadBaseboardState()
    {
        baseboardCandidateIds.Clear();
        baseboardExcludedIds.Clear();
        if (!isBaseboardListMode || currentRoom == null)
        {
            return;
        }

        if (baseboardManager != null)
        {
            baseboardManager.CollectCandidateWallIds(currentRoom, baseboardCandidateIds);
        }

        IReadOnlyList<string> excludedIds = currentRoom.BaseboardExcludedWallIds;
        for (int i = 0; i < excludedIds.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(excludedIds[i]))
            {
                baseboardExcludedIds.Add(excludedIds[i]);
            }
        }
    }

    private void FilterItemsForBaseboardList()
    {
        if (isBaseboardListMode)
        {
            wallItems.RemoveAll(item => !ContainsAnyId(baseboardCandidateIds, item.wallIds));
        }
    }

    // The toggle state of a row: room membership normally, "has a baseboard" in baseboard mode.
    private bool IsItemOn(WallListItem item)
    {
        if (item == null)
        {
            return false;
        }

        return isBaseboardListMode
            ? !ContainsAnyId(baseboardExcludedIds, item.wallIds)
            : HasAnyIdSelected(item.wallIds);
    }

    private void HandleBaseboardToggleChanged(WallListItem item, bool hasBaseboard)
    {
        if (currentRoom == null || roomManager == null || item.wallIds.Count == 0)
        {
            return;
        }

        List<string> nextExcludedIds = new List<string>();
        IReadOnlyList<string> excludedIds = currentRoom.BaseboardExcludedWallIds;
        for (int i = 0; i < excludedIds.Count; i++)
        {
            if (!item.wallIds.Contains(excludedIds[i]))
            {
                nextExcludedIds.Add(excludedIds[i]);
            }
        }

        // The first id of a row is the container's persistent id or the standalone wall's id, which stays stable
        // when an opening rebuilds the container's segments.
        if (!hasBaseboard)
        {
            nextExcludedIds.Add(item.wallIds[0]);
        }

        // RoomsChanged rebuilds the list, the highlights and the baseboard meshes.
        roomManager.UpdateRoomBaseboard(currentRoom, currentRoom.BaseboardMode, nextExcludedIds);
    }

    private bool IsWallBaseboardOnForAuthoring(Wall wall)
    {
        WallListItem item = FindWallItemForWall(wall);
        return item != null && IsItemOn(item);
    }

    private string BuildBaseboardStatusText()
    {
        int onCount = 0;
        for (int i = 0; i < wallItems.Count; i++)
        {
            if (IsItemOn(wallItems[i]))
            {
                onCount++;
            }
        }

        string status = $"Baseboard on {onCount} / {wallItems.Count} walls.";
        if (baseboardManager == null)
        {
            return status + " BaseboardManager is missing from the scene.";
        }

        return baseboardManager.IsRoomEligible(currentRoom)
            ? status
            : status + " This room gets no baseboard; check its baseboard mode or room type.";
    }

    private static bool ContainsAnyId(HashSet<string> ids, List<string> candidates)
    {
        if (ids == null || ids.Count == 0 || candidates == null)
        {
            return false;
        }

        for (int i = 0; i < candidates.Count; i++)
        {
            if (ids.Contains(candidates[i]))
            {
                return true;
            }
        }

        return false;
    }
}
