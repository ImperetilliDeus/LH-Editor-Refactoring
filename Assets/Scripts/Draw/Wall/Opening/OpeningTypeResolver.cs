using System;
using System.Collections.Generic;

internal static class OpeningTypeResolver
{
    public static bool TryFindDefinition(
        OpeningTypeCatalog catalog,
        OpeningPlacementType openingType,
        string typeKey,
        out OpeningTypeCatalogItem definition)
    {
        definition = null;
        if (catalog == null || string.IsNullOrWhiteSpace(typeKey))
        {
            return false;
        }

        IReadOnlyList<OpeningTypeCatalogItem> items = catalog.Items;
        if (items == null)
        {
            return false;
        }

        for (int i = 0; i < items.Count; i++)
        {
            OpeningTypeCatalogItem item = items[i];
            if (item != null &&
                OpeningEditRules.MatchesCatalogEntry(item.OpeningType, item.TypeKey, item.DisplayName, openingType, typeKey))
            {
                definition = item;
                return true;
            }
        }

        return false;
    }

    public static string ResolveTypeKey(WallOpening opening)
    {
        if (opening == null)
        {
            return string.Empty;
        }

        return opening.Type == OpeningPlacementType.Door
            ? opening.DoorTypeKey
            : opening.WindowTypeKey;
    }
}
