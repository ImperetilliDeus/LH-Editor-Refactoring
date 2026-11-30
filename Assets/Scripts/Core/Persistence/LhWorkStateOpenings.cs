// How a saved opening becomes an opening: its type and the catalog key it uses.
public static class LhWorkStateOpenings
{
    // Anything but "Window" is a door.
    public static OpeningPlacementType ResolveType(string value)
    {
        return string.Equals(value, OpeningPlacementType.Window.ToString(), System.StringComparison.Ordinal)
            ? OpeningPlacementType.Window
            : OpeningPlacementType.Door;
    }

    // The key of the opening's own type: a non-blank prefabKey wins over the type-specific key. The other key is
    // blank.
    public static string ResolveTypeKey(
        OpeningPlacementType openingType,
        LhWorkOpeningDto openingDto,
        bool doorKey)
    {
        if (openingDto == null)
        {
            return string.Empty;
        }

        if (doorKey && openingType == OpeningPlacementType.Door)
        {
            return !string.IsNullOrWhiteSpace(openingDto.prefabKey)
                ? openingDto.prefabKey
                : openingDto.doorTypeKey ?? string.Empty;
        }

        if (!doorKey && openingType == OpeningPlacementType.Window)
        {
            return !string.IsNullOrWhiteSpace(openingDto.prefabKey)
                ? openingDto.prefabKey
                : openingDto.windowTypeKey ?? string.Empty;
        }

        return string.Empty;
    }

    // A saved opening as the editor loads it.
    public static OpeningData ToOpeningData(LhWorkOpeningDto openingDto)
    {
        OpeningPlacementType type = ResolveType(openingDto.type);
        OpeningData opening = default;
        opening.Initialize(
            type,
            ResolveTypeKey(type, openingDto, true),
            ResolveTypeKey(type, openingDto, false),
            openingDto.doorOpensRight,
            openingDto.doorVerticalFlip,
            openingDto.centerDistance,
            openingDto.width,
            openingDto.height,
            openingDto.depth,
            openingDto.bottomY);
        opening.facingMode = OpeningFacing.FromStoredValue(openingDto.facingMode);
        return opening;
    }

    // An opening as the editor saves it.
    public static LhWorkOpeningDto ToDto(OpeningData opening)
    {
        return new LhWorkOpeningDto
        {
            type = opening.type.ToString(),
            doorTypeKey = opening.doorTypeKey ?? string.Empty,
            windowTypeKey = opening.windowTypeKey ?? string.Empty,
            prefabKey = LhWorkStateAssembler.OpeningPrefabKey(opening),
            doorOpensRight = opening.doorOpensRight,
            doorVerticalFlip = opening.doorVerticalFlip,
            facingMode = (int)opening.facingMode,
            centerDistance = opening.centerDistance,
            width = opening.width,
            height = opening.height,
            depth = opening.depth,
            bottomY = opening.bottomY,
        };
    }
}
