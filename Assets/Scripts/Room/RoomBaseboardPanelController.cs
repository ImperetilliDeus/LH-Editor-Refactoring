using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Drives the room panel's baseboard mode dropdown: follow the room type, or force baseboards on or off.
[RequireComponent(typeof(RoomAuthoringPanelManager))]
[DisallowMultipleComponent]
public class RoomBaseboardPanelController : MonoBehaviour
{
    private static readonly BaseboardMode[] ModeOrder = { BaseboardMode.Auto, BaseboardMode.ForceOn, BaseboardMode.ForceOff };

    [SerializeField] private RoomAuthoringPanelManager roomAuthoringPanelManager;
    [SerializeField] private RoomManager roomManager;
    [SerializeField] private BaseboardManager baseboardManager;
    [SerializeField] private TMP_Dropdown baseboardModeDropdown;
    [SerializeField] private string baseboardModeDropdownName = "_BaseboardModeDropdown";

    [Header("Labels")]
    [SerializeField] private string autoIncludedLabel = "자동 (생성)";
    [SerializeField] private string autoExcludedLabel = "자동 (제외)";
    [SerializeField] private string forceOnLabel = "켜기";
    [SerializeField] private string forceOffLabel = "끄기";

    private readonly List<string> optionLabels = new List<string>(ModeOrder.Length);
    private Room currentRoom;

    private void Awake()
    {
        ResolveReferences();
        BindEvents();
        currentRoom = roomAuthoringPanelManager != null ? roomAuthoringPanelManager.SelectedRoom : null;
        Refresh();
    }

    private void OnDestroy()
    {
        UnbindEvents();
    }

    private void ResolveReferences()
    {
        if (roomAuthoringPanelManager == null)
        {
            roomAuthoringPanelManager = GetComponent<RoomAuthoringPanelManager>();
        }

        LayerUtility.ResolveObject(ref roomManager);
        LayerUtility.ResolveObject(ref baseboardManager);
        if (baseboardModeDropdown == null)
        {
            // The dropdown is usually a labelled row copied from the room type row, with the TMP_Dropdown on a child.
            Transform target = LayerUtility.FindTransformByName(baseboardModeDropdownName, true);
            if (target != null)
            {
                baseboardModeDropdown = target.GetComponentInChildren<TMP_Dropdown>(true);
            }
        }
    }

    private void BindEvents()
    {
        if (roomAuthoringPanelManager != null)
        {
            roomAuthoringPanelManager.SelectedRoomChanged -= HandleSelectedRoomChanged;
            roomAuthoringPanelManager.SelectedRoomChanged += HandleSelectedRoomChanged;
        }

        if (roomManager != null)
        {
            roomManager.RoomsChanged -= Refresh;
            roomManager.RoomsChanged += Refresh;
        }

        if (baseboardModeDropdown != null)
        {
            baseboardModeDropdown.onValueChanged.RemoveListener(HandleModeDropdownChanged);
            baseboardModeDropdown.onValueChanged.AddListener(HandleModeDropdownChanged);
        }
    }

    private void UnbindEvents()
    {
        if (roomAuthoringPanelManager != null)
        {
            roomAuthoringPanelManager.SelectedRoomChanged -= HandleSelectedRoomChanged;
        }

        if (roomManager != null)
        {
            roomManager.RoomsChanged -= Refresh;
        }

        if (baseboardModeDropdown != null)
        {
            baseboardModeDropdown.onValueChanged.RemoveListener(HandleModeDropdownChanged);
        }
    }

    private void HandleSelectedRoomChanged(Room room)
    {
        currentRoom = room;
        Refresh();
    }

    private void HandleModeDropdownChanged(int optionIndex)
    {
        if (currentRoom == null || roomManager == null || optionIndex < 0 || optionIndex >= ModeOrder.Length)
        {
            return;
        }

        roomManager.UpdateRoomBaseboard(currentRoom, ModeOrder[optionIndex], currentRoom.BaseboardExcludedWallIds);
    }

    // The Auto option names what the room type decides, so switching the type shows the effect without reopening the list.
    private void Refresh()
    {
        if (baseboardModeDropdown == null)
        {
            return;
        }

        bool hasRoom = currentRoom != null;
        bool autoIncluded = hasRoom && baseboardManager != null && baseboardManager.IsRoomTypeEligible(currentRoom);
        optionLabels.Clear();
        optionLabels.Add(autoIncluded ? autoIncludedLabel : autoExcludedLabel);
        optionLabels.Add(forceOnLabel);
        optionLabels.Add(forceOffLabel);
        if (!HasSameOptions())
        {
            baseboardModeDropdown.ClearOptions();
            baseboardModeDropdown.AddOptions(optionLabels);
        }

        int index = hasRoom ? System.Array.IndexOf(ModeOrder, currentRoom.BaseboardMode) : 0;
        baseboardModeDropdown.SetValueWithoutNotify(Mathf.Max(0, index));
        baseboardModeDropdown.RefreshShownValue();
        baseboardModeDropdown.interactable = hasRoom;
    }

    private bool HasSameOptions()
    {
        List<TMP_Dropdown.OptionData> options = baseboardModeDropdown.options;
        if (options == null || options.Count != optionLabels.Count)
        {
            return false;
        }

        for (int i = 0; i < options.Count; i++)
        {
            if (options[i] == null || !string.Equals(options[i].text, optionLabels[i], System.StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
