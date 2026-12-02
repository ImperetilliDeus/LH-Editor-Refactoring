using System;
using UnityEngine;

// Size and bottom height of a newly placed door or window: the tool defaults, replaced by the catalog reference
// size for models that only look right at it, then clamped to the catalog limits and the wall.
public static class OpeningNewSizeRules
{
    public static bool UsesReferenceSize(OpeningSizeDefinition definition, float minimumWallSegmentLength)
    {
        return definition.useParametricModel &&
               IsReferenceSizedProfile(definition.parametricProfileKey) &&
               definition.referenceSize.x > minimumWallSegmentLength &&
               definition.referenceSize.y > minimumWallSegmentLength &&
               definition.referenceSize.z > minimumWallSegmentLength;
    }

    // Default sizes and the bottom offset are in world units. Fails when no height is left under the wall top.
    public static bool TryResolve(
        OpeningContainerData container,
        float defaultWidth,
        float defaultHeight,
        float defaultDepth,
        float defaultBottomOffset,
        bool hasDefinition,
        OpeningSizeDefinition definition,
        float minimumWallSegmentLength,
        out float openingWidth,
        out float openingHeight,
        out float openingDepth,
        out float openingBottomY)
    {
        openingWidth = defaultWidth;
        openingHeight = defaultHeight;
        openingDepth = Mathf.Min(defaultDepth, container.WallThickness);
        openingBottomY = container.WallBottomY + defaultBottomOffset;

        if (hasDefinition)
        {
            if (UsesReferenceSize(definition, minimumWallSegmentLength))
            {
                openingWidth = definition.referenceSize.x;
                openingHeight = definition.referenceSize.y;
                openingDepth = Mathf.Min(definition.referenceSize.z, container.WallThickness);
            }

            openingBottomY = container.WallBottomY + definition.ResolveBottomOffset(defaultBottomOffset);
            openingWidth = definition.sizeLimits.ClampWidth(openingWidth);
            openingHeight = definition.sizeLimits.ClampHeight(openingHeight);
            openingDepth = Mathf.Min(definition.sizeLimits.ClampDepth(openingDepth), container.WallThickness);
        }

        float maxAllowedHeight = container.WallTopY - openingBottomY;
        openingHeight = Mathf.Min(openingHeight, maxAllowedHeight);
        return openingHeight > 0.01f;
    }

    private static bool IsReferenceSizedProfile(string profileKey)
    {
        return string.Equals(profileKey, ParametricOpeningProfileKeys.ApartmentVentWindow, StringComparison.Ordinal) ||
               string.Equals(profileKey, ParametricOpeningProfileKeys.ApartmentVentWindowType2, StringComparison.Ordinal) ||
               string.Equals(profileKey, ParametricOpeningProfileKeys.ApartmentVentWindowSplit, StringComparison.Ordinal) ||
               string.Equals(profileKey, ParametricOpeningProfileKeys.ElevationSplitWindow, StringComparison.Ordinal) ||
               string.Equals(profileKey, ParametricOpeningProfileKeys.PantryDoubleSwing, StringComparison.Ordinal) ||
               string.Equals(profileKey, ParametricOpeningProfileKeys.TripleSlidingPartition, StringComparison.Ordinal) ||
               string.Equals(profileKey, ParametricOpeningProfileKeys.IvoryEntranceKeypad, StringComparison.Ordinal);
    }
}
