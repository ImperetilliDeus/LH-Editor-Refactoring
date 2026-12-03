using System;
using System.Collections.Generic;
using UnityEngine;
using static ParametricOpeningProfiles;

public sealed partial class ParametricOpeningModel : MonoBehaviour
{
    public const string BalconyRailingWindowProfile = ParametricOpeningProfileKeys.BalconyRailingWindow;
    public const string SingleEntranceDoorProfile = ParametricOpeningProfileKeys.SingleEntranceDoor;
    public const string EntranceDoorLocksetProfile = ParametricOpeningProfileKeys.EntranceDoorLockset;
    public const string EntranceDoorSidePanelProfile = ParametricOpeningProfileKeys.EntranceDoorSidePanel;
    public const string WhiteOneSlidingDoorProfile = ParametricOpeningProfileKeys.WhiteOneSlidingDoor;
    public const string WhiteSwingDoorProfile = ParametricOpeningProfileKeys.WhiteSwingDoor;
    public const string WhiteGlassFrameDoorProfile = ParametricOpeningProfileKeys.WhiteGlassFrameDoor;
    public const string WhiteTwoPanelWindowProfile = ParametricOpeningProfileKeys.WhiteTwoPanelWindow;
    public const string ApartmentVentWindowProfile = ParametricOpeningProfileKeys.ApartmentVentWindow;
    public const string ApartmentVentWindowType2Profile = ParametricOpeningProfileKeys.ApartmentVentWindowType2;
    public const string ApartmentVentWindowSplitProfile = ParametricOpeningProfileKeys.ApartmentVentWindowSplit;
    public const string ElevationSplitWindowProfile = ParametricOpeningProfileKeys.ElevationSplitWindow;
    public const string PantryDoubleSwingProfile = ParametricOpeningProfileKeys.PantryDoubleSwing;
    public const string TripleSlidingPartitionProfile = ParametricOpeningProfileKeys.TripleSlidingPartition;
    public const string IvoryEntranceKeypadProfile = ParametricOpeningProfileKeys.IvoryEntranceKeypad;

    private const float MinimumSize = 0.0001f;
    [SerializeField] private Vector3 authoredSize = new Vector3(1.8f, 2.1f, 0.14f);
    [SerializeField] private bool preferAuthoredSizeWhenCatalogReferenceIsDefault = true;
    [SerializeField] private string profileKey = string.Empty;

    private readonly List<PartState> parts = new List<PartState>();
    private bool cached;
    private bool usesBlenderLocalAxes;
    private bool cachedUsesBlenderLocalAxes;
    private string cachedProfileKey = string.Empty;

    public static bool HasParametricParts(Transform root)
    {
        if (root == null)
        {
            return false;
        }

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            string childName = children[i] != null ? children[i].name : string.Empty;
            if (IsParametricPartName(childName))
            {
                return true;
            }
        }

        return false;
    }

    public void ApplyOpeningSize(Vector3 targetSize, Vector3 referenceSize)
    {
        ApplyOpeningSize(targetSize, referenceSize, false, profileKey);
    }

    // Sizes the instance's parts for the opening (width, height, depth) with ParametricOpeningSolver. The parts
    // are cached once per profile from the prefab as it was, louver blades are copied from the first blade as it
    // is now when there are too few, and only what the size decides is written: parts the layout leaves alone, and
    // the visibility of parts it does not show or hide, stay as they are.
    public void ApplyOpeningSize(
        Vector3 targetSize,
        Vector3 referenceSize,
        bool useBlenderLocalAxes,
        string parametricProfileKey)
    {
        profileKey = NormalizeProfileKey(parametricProfileKey);
        Vector3 effectiveReferenceSize = ResolveReferenceSize(referenceSize);
        usesBlenderLocalAxes = useBlenderLocalAxes;

        EnsureCached(profileKey, usesBlenderLocalAxes);
        if (parts.Count == 0)
        {
            return;
        }

        ApplyProfileMaterials(profileKey);
        EnsureCopiedParts(ClampSize(ToRootLocalSize(ToModelLocalSize(targetSize))));
        ApplyPoses(ParametricOpeningSolver.Solve(
            profileKey,
            usesBlenderLocalAxes,
            transform.localScale,
            railingBarPitch,
            CollectSources(),
            targetSize,
            effectiveReferenceSize));
    }

    private static bool IsParametricPartName(string partName)
    {
        return !string.IsNullOrEmpty(partName) &&
               (partName.StartsWith("Fixed_", StringComparison.Ordinal) ||
                partName.StartsWith("Stretch_", StringComparison.Ordinal));
    }

}
