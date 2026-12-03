using System;
using System.Collections.Generic;
using UnityEngine;

// Tool defaults for a new door or window and the side-wall setting, all in world units.
public struct OpeningEditDefaults
{
    public float DoorWidth;
    public float DoorHeight;
    public float DoorDepth;
    public float DoorBottomOffset;
    public float WindowWidth;
    public float WindowHeight;
    public float WindowDepth;
    public float WindowBottomOffset;
    public float MinimumSideWall;
    public float MinimumSegmentLength;
}

// What editing a door or window on a wall line does to its data: adding one, typing a size, changing its model and
// flipping its front. The editor's opening panel and the web edit session both go through these rules; the
// numeric limits themselves are OpeningLayoutService's and OpeningNewSizeRules'.
public static class OpeningEditRules
{
    // Whether a catalog entry is the model an opening names: by type key or, for older files, by display name.
    public static bool MatchesCatalogEntry(
        OpeningPlacementType entryType,
        string entryTypeKey,
        string entryDisplayName,
        OpeningPlacementType type,
        string typeKey)
    {
        if (string.IsNullOrWhiteSpace(typeKey) || entryType != type)
        {
            return false;
        }

        return string.Equals(entryTypeKey, typeKey, StringComparison.Ordinal) ||
               string.Equals(entryDisplayName, typeKey, StringComparison.Ordinal);
    }

    // A new opening: the default or catalog size, put in the free stretch closest to the wall's middle. Fails when
    // no height is left under the wall top or no stretch is long enough.
    public static bool TryCreate(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> sortedOpenings,
        OpeningPlacementType type,
        string typeKey,
        OpeningSizeDefinition? definition,
        OpeningEditDefaults defaults,
        out OpeningData opening)
    {
        opening = default;
        bool isDoor = type == OpeningPlacementType.Door;
        if (!OpeningNewSizeRules.TryResolve(
                container,
                isDoor ? defaults.DoorWidth : defaults.WindowWidth,
                isDoor ? defaults.DoorHeight : defaults.WindowHeight,
                isDoor ? defaults.DoorDepth : defaults.WindowDepth,
                isDoor ? defaults.DoorBottomOffset : defaults.WindowBottomOffset,
                definition.HasValue,
                definition ?? default,
                defaults.MinimumSegmentLength,
                out float width,
                out float height,
                out float depth,
                out float bottomY))
        {
            return false;
        }

        float minimumSideWall = Mathf.Max(defaults.MinimumSideWall, defaults.MinimumSegmentLength);
        if (!OpeningLayoutService.TryResolveNewOpeningSpan(
                container,
                sortedOpenings,
                width,
                minimumSideWall,
                defaults.MinimumSegmentLength,
                out float centerDistance,
                out width))
        {
            return false;
        }

        opening.Initialize(
            type,
            isDoor ? typeKey : string.Empty,
            isDoor ? string.Empty : typeKey,
            false,
            false,
            centerDistance,
            width,
            height,
            depth,
            bottomY);
        return true;
    }

    // A new opening over a known stretch of the wall (a gap found in a drawing): the default or catalog height,
    // depth and bottom as for TryCreate, the given width (a reference-sized model keeps its own) and centre, kept on
    // the wall and clear of the other openings. Fails when no height or no width is left.
    public static bool TryCreateAt(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> sortedOpenings,
        OpeningPlacementType type,
        string typeKey,
        OpeningSizeDefinition? definition,
        OpeningEditDefaults defaults,
        float centerDistance,
        float desiredWidth,
        out OpeningData opening)
    {
        opening = default;
        bool isDoor = type == OpeningPlacementType.Door;
        if (!OpeningNewSizeRules.TryResolve(
                container,
                desiredWidth,
                isDoor ? defaults.DoorHeight : defaults.WindowHeight,
                isDoor ? defaults.DoorDepth : defaults.WindowDepth,
                isDoor ? defaults.DoorBottomOffset : defaults.WindowBottomOffset,
                definition.HasValue,
                definition ?? default,
                defaults.MinimumSegmentLength,
                out float width,
                out float height,
                out float depth,
                out float bottomY))
        {
            return false;
        }

        float minimumSideWall = Mathf.Max(defaults.MinimumSideWall, defaults.MinimumSegmentLength);
        OpeningSizeLimits? limits = definition.HasValue ? definition.Value.sizeLimits : (OpeningSizeLimits?)null;
        float center = OpeningLayoutService.ClampCenterDistance(container, sortedOpenings, -1, width, centerDistance, minimumSideWall);
        width = OpeningLayoutService.ClampWidth(container, sortedOpenings, -1, center, width, minimumSideWall, defaults.MinimumSegmentLength, limits);
        if (width <= defaults.MinimumSegmentLength)
        {
            return false;
        }

        opening.Initialize(
            type,
            isDoor ? typeKey : string.Empty,
            isDoor ? string.Empty : typeKey,
            false,
            false,
            center,
            width,
            height,
            depth,
            bottomY);
        return true;
    }

    // A typed width, kept clear of the neighbours and wall ends around the fixed center. The opening itself, at
    // index in openings (or -1 when it is not listed), is not its own neighbour. Refused when nothing wider than a
    // wall piece is left.
    public static bool TryResolveWidth(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> openings,
        int index,
        float centerDistance,
        float desiredWidth,
        float minimumSideWall,
        float minimumSegmentLength,
        OpeningSizeLimits? limits,
        out float width)
    {
        width = OpeningLayoutService.ClampWidth(
            container,
            openings,
            index,
            centerDistance,
            desiredWidth,
            minimumSideWall,
            minimumSegmentLength,
            limits);
        return width > minimumSegmentLength;
    }

    // A typed height, kept under the wall top. Refused when nothing taller than a wall piece is left.
    public static bool TryResolveHeight(
        OpeningContainerData container,
        float desiredHeight,
        float bottomY,
        float minimumSegmentLength,
        OpeningSizeLimits? limits,
        out float height)
    {
        height = OpeningLayoutService.ClampHeight(container, desiredHeight, bottomY, minimumSegmentLength, limits);
        return height > minimumSegmentLength;
    }

    // A typed depth: never thicker than the wall, also after the catalog limits.
    public static float ResolveDepth(float wallThickness, float desiredDepth, OpeningSizeLimits? limits)
    {
        float depth = Mathf.Min(desiredDepth, wallThickness);
        if (limits.HasValue)
        {
            depth = limits.Value.ClampDepth(depth);
            depth = Mathf.Min(depth, wallThickness);
        }

        return depth;
    }

    // A typed height above the wall bottom: the opening is kept inside the wall, then its height is fitted under
    // the wall top again.
    public static void ResolveBottomOffset(
        OpeningContainerData container,
        float openingHeight,
        float bottomOffset,
        float minimumSegmentLength,
        OpeningSizeLimits? limits,
        out float bottomY,
        out float height)
    {
        bottomY = OpeningLayoutService.ClampBottomY(container, openingHeight, container.WallBottomY + bottomOffset);
        height = OpeningLayoutService.ClampHeight(container, openingHeight, bottomY, minimumSegmentLength, limits);
    }

    // An opening after its model changed to typeKey; index is where it sits in openings (-1 when not listed), so
    // it is not its own neighbour. Models that only look right at their reference size take it (and the catalog
    // bottom height) without checking the neighbours; others keep their size, fitted to the new model's limits and
    // the wall, each part only when something usable is left, and move to the catalog bottom height when it has one.
    public static OpeningData ChangeModel(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> openings,
        int index,
        OpeningData opening,
        string typeKey,
        OpeningSizeDefinition? definition,
        float minimumSideWall,
        float minimumSegmentLength)
    {
        opening.SetDoorTypeKey(typeKey);
        opening.SetWindowTypeKey(typeKey);
        OpeningSizeLimits? limits = definition.HasValue ? definition.Value.sizeLimits : (OpeningSizeLimits?)null;

        if (definition.HasValue && OpeningNewSizeRules.UsesReferenceSize(definition.Value, minimumSegmentLength))
        {
            Vector3 referenceSize = definition.Value.referenceSize;
            opening.width = referenceSize.x;
            opening.height = referenceSize.y;
            opening.depth = Mathf.Min(referenceSize.z, container.WallThickness);
            if (definition.Value.useDefaultBottomOffset)
            {
                ResolveBottomOffset(
                    container,
                    opening.height,
                    definition.Value.ResolveBottomOffset(0f),
                    minimumSegmentLength,
                    limits,
                    out opening.bottomY,
                    out opening.height);
            }

            return opening;
        }

        float width = OpeningLayoutService.ClampWidth(
            container,
            openings,
            index,
            opening.centerDistance,
            opening.width,
            minimumSideWall,
            minimumSegmentLength,
            limits);
        if (width > minimumSegmentLength)
        {
            opening.width = width;
        }

        if (definition.HasValue && definition.Value.useDefaultBottomOffset)
        {
            opening.bottomY = OpeningLayoutService.ClampBottomY(
                container,
                opening.height,
                container.WallBottomY + definition.Value.ResolveBottomOffset(0f));
        }

        float height = OpeningLayoutService.ClampHeight(container, opening.height, opening.bottomY, minimumSegmentLength, limits);
        if (height > minimumSegmentLength)
        {
            opening.height = height;
        }

        if (limits.HasValue)
        {
            float depth = Mathf.Min(limits.Value.ClampDepth(opening.depth), container.WallThickness);
            if (depth > minimumSegmentLength)
            {
                opening.depth = depth;
            }
        }

        return opening;
    }

    // Flipping sets the explicit mode opposite to the front shown now; it never returns to Auto.
    public static OpeningFacingMode FlippedMode(bool currentlyFlipped)
    {
        return currentlyFlipped ? OpeningFacingMode.Normal : OpeningFacingMode.Flipped;
    }

    // Where along the wall a dragged point falls, before ClampCenterDistance keeps the opening on the wall.
    public static float ProjectCenterDistance(OpeningContainerData container, Vector3 point)
    {
        return Vector3.Dot(point - container.WallStart, container.WallDirection);
    }
}
