using System.Collections.Generic;

public partial class WallOpeningPlacementManager
{
    private float ClampOpeningCenterDistance(
        WallOpeningContainer container,
        WallOpening targetOpening,
        float desiredDistance,
        float overrideWidth = -1f)
    {
        if (container == null)
        {
            return desiredDistance;
        }

        float minimumSideWall = MillimetersToUnits(minimumSideWallMillimeters);
        CollectOpenings(container, cachedOpenings);
        int targetIndex = CollectOpeningData(cachedOpenings, targetOpening, cachedOpeningData);
        float targetWidth = overrideWidth > 0f ? overrideWidth : (targetOpening != null ? targetOpening.Width : 0f);
        return OpeningLayoutService.ClampCenterDistance(
            container.Data,
            cachedOpeningData,
            targetIndex,
            targetWidth,
            desiredDistance,
            minimumSideWall);
    }

    private bool TryResolveOpeningWidth(WallOpeningContainer container, WallOpening targetOpening, float desiredWidth, out float width)
    {
        CollectOpenings(container, cachedOpenings);
        int targetIndex = CollectOpeningData(cachedOpenings, targetOpening, cachedOpeningData);
        TryGetOpeningTypeDefinition(targetOpening, out OpeningTypeCatalogItem definition);
        return OpeningEditRules.TryResolveWidth(
            container.Data,
            cachedOpeningData,
            targetIndex,
            targetOpening.CenterDistance,
            desiredWidth,
            MillimetersToUnits(minimumSideWallMillimeters),
            MinimumWallSegmentLength,
            ResolveSizeLimits(definition),
            out width);
    }

    private bool TryResolveOpeningHeight(WallOpeningContainer container, WallOpening targetOpening, float desiredHeight, out float height)
    {
        TryGetOpeningTypeDefinition(targetOpening, out OpeningTypeCatalogItem definition);
        return OpeningEditRules.TryResolveHeight(
            container.Data,
            desiredHeight,
            targetOpening.BottomY,
            MinimumWallSegmentLength,
            ResolveSizeLimits(definition),
            out height);
    }

    // Copies the openings' data in list order; returns the index of target in output, or -1.
    private static int CollectOpeningData(List<WallOpening> openings, WallOpening target, List<OpeningData> output)
    {
        output.Clear();
        int targetIndex = -1;
        for (int i = 0; i < openings.Count; i++)
        {
            WallOpening opening = openings[i];
            if (opening == null)
            {
                continue;
            }

            if (opening == target)
            {
                targetIndex = output.Count;
            }

            output.Add(opening.Data);
        }

        return targetIndex;
    }

    private static OpeningSizeLimits? ResolveSizeLimits(OpeningTypeCatalogItem definition)
    {
        return definition != null ? definition.SizeLimits : (OpeningSizeLimits?)null;
    }

    private bool TryParsePositiveMillimeters(string inputText, out float value)
    {
        bool parsed = UnitDisplayUtility.TryParseMillimeters(inputText, out value);
        return parsed && value > 0f;
    }
}
