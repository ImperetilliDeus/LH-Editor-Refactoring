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
}
