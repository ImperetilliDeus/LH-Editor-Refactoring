using System;
using System.Collections.Generic;

// What the furniture defect panel offers and what ticking an entry stores, shared by the editor's panel and the web
// edit session. The code list is the LH server's (LhDefectCodeService in the editor, a committed snapshot in the
// web version).
public static class FurnitureDefectRules
{
    // The entries for an install location: the codes at that location with a material, the first of each material.
    public static List<LhDefectMaterialCode> Options(LhDefectMaterialCodeList codes, string location)
    {
        var options = new List<LhDefectMaterialCode>();
        if (codes?.mtrlList == null || string.IsNullOrWhiteSpace(location))
        {
            return options;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < codes.mtrlList.Count; i++)
        {
            LhDefectMaterialCode code = codes.mtrlList[i];
            if (code == null ||
                !string.Equals(code.mblLocCd, location, StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(code.mblMtrlCd) ||
                !seen.Add(code.mblMtrlCd))
            {
                continue;
            }

            options.Add(code);
        }

        return options;
    }

    public static string Label(LhDefectMaterialCode option)
    {
        return !string.IsNullOrWhiteSpace(option.mblMtrlCdNm) ? option.mblMtrlCdNm : option.mblMtrlCd;
    }

    public static bool IsSelected(IReadOnlyList<FurnitureDefectCatalogEntry> defects, LhDefectMaterialCode option)
    {
        if (defects == null || option == null)
        {
            return false;
        }

        for (int i = 0; i < defects.Count; i++)
        {
            if (FurnitureDefects.MatchesMaterial(defects[i], option.mblLocCd, option.mblMtrlCd))
            {
                return true;
            }
        }

        return false;
    }

    // The defect a ticked entry stores: a blank location becomes the selected one, and a placed piece in a room with
    // a code takes that code as the maintenance code.
    public static FurnitureDefectCatalogEntry EntryFor(LhDefectMaterialCode option, string location, string roomCode)
    {
        FurnitureDefectCatalogEntry entry = option.ToFurnitureDefectEntry();
        entry.locCd = string.IsNullOrWhiteSpace(entry.locCd) ? location : entry.locCd;
        if (!string.IsNullOrWhiteSpace(roomCode))
        {
            entry.mntnCd = roomCode;
        }

        return entry;
    }

    // The location a catalog piece starts at before it is placed: its first default defect's, else the first option.
    public static string PendingLocation(IEnumerable<FurnitureDefectCatalogEntry> itemDefects)
    {
        return FurniturePlacementRules.InitialLocation(FurnitureDefects.FirstLocationCode(itemDefects));
    }
}
