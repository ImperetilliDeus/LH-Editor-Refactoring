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

    private float ClampOpeningWidth(WallOpeningContainer container, WallOpening targetOpening, float desiredWidth)
    {
        if (container == null || targetOpening == null)
        {
            return desiredWidth;
        }

        CollectOpenings(container, cachedOpenings);
        int targetIndex = CollectOpeningData(cachedOpenings, targetOpening, cachedOpeningData);
        TryGetOpeningTypeDefinition(targetOpening, out OpeningTypeCatalogItem definition);
        return OpeningLayoutService.ClampWidth(
            container.Data,
            cachedOpeningData,
            targetIndex,
            targetOpening.CenterDistance,
            desiredWidth,
            MillimetersToUnits(minimumSideWallMillimeters),
            MinimumWallSegmentLength,
            ResolveSizeLimits(definition));
    }

    private float ClampOpeningHeight(WallOpeningContainer container, WallOpening targetOpening, float desiredHeight, float bottomY)
    {
        if (container == null)
        {
            return desiredHeight;
        }

        TryGetOpeningTypeDefinition(targetOpening, out OpeningTypeCatalogItem definition);
        return OpeningLayoutService.ClampHeight(
            container.Data,
            desiredHeight,
            bottomY,
            MinimumWallSegmentLength,
            ResolveSizeLimits(definition));
    }

    private float ClampOpeningBottomY(WallOpeningContainer container, WallOpening targetOpening, float desiredBottomY)
    {
        if (container == null || targetOpening == null)
        {
            return desiredBottomY;
        }

        return OpeningLayoutService.ClampBottomY(container.Data, targetOpening.Height, desiredBottomY);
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
