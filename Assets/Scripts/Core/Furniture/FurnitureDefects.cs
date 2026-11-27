using System;
using System.Collections.Generic;

// Rules for furniture defect code lists. Copies never share entries with their source, skip null entries and turn
// null fields into empty strings.
public static class FurnitureDefects
{
    public static FurnitureDefectCatalogEntry Normalized(FurnitureDefectCatalogEntry entry)
    {
        return Create(entry.mntnCd, entry.locCd, entry.mtrlCd);
    }

    public static FurnitureDefectCatalogEntry Create(string mntnCd, string locCd, string mtrlCd)
    {
        return new FurnitureDefectCatalogEntry
        {
            mntnCd = mntnCd ?? string.Empty,
            locCd = locCd ?? string.Empty,
            mtrlCd = mtrlCd ?? string.Empty,
        };
    }

    // Clears target, then adds a normalized copy of every non-null source entry.
    public static void CopyInto(IEnumerable<FurnitureDefectCatalogEntry> source, List<FurnitureDefectCatalogEntry> target)
    {
        target.Clear();
        if (source == null)
        {
            return;
        }

        foreach (FurnitureDefectCatalogEntry entry in source)
        {
            if (entry != null)
            {
                target.Add(Normalized(entry));
            }
        }
    }

    public static List<FurnitureDefectCatalogEntry> Clone(IEnumerable<FurnitureDefectCatalogEntry> source)
    {
        List<FurnitureDefectCatalogEntry> results = new List<FurnitureDefectCatalogEntry>();
        CopyInto(source, results);
        return results;
    }

    // The first non-blank location code, or empty.
    public static string FirstLocationCode(IEnumerable<FurnitureDefectCatalogEntry> defects)
    {
        if (defects == null)
        {
            return string.Empty;
        }

        foreach (FurnitureDefectCatalogEntry defect in defects)
        {
            if (defect != null && !string.IsNullOrWhiteSpace(defect.locCd))
            {
                return defect.locCd;
            }
        }

        return string.Empty;
    }

    // Copies with the maintenance code replaced by the room code.
    public static List<FurnitureDefectCatalogEntry> WithRoomCode(IReadOnlyList<FurnitureDefectCatalogEntry> defects, string roomCode)
    {
        List<FurnitureDefectCatalogEntry> results = new List<FurnitureDefectCatalogEntry>();
        for (int i = 0; i < defects.Count; i++)
        {
            FurnitureDefectCatalogEntry defect = defects[i];
            if (defect != null)
            {
                results.Add(Create(roomCode, defect.locCd, defect.mtrlCd));
            }
        }

        return results;
    }

    // Saved and exported maintenance code: the containing room's code when it has one, else the stored code.
    public static string ExportMntnCd(string roomCode, string storedMntnCd)
    {
        return !string.IsNullOrWhiteSpace(roomCode) ? roomCode : storedMntnCd ?? string.Empty;
    }

    public static bool MatchesMaterial(FurnitureDefectCatalogEntry entry, string locCd, string mtrlCd)
    {
        return entry != null &&
               string.Equals(entry.locCd, locCd, StringComparison.Ordinal) &&
               string.Equals(entry.mtrlCd, mtrlCd, StringComparison.Ordinal);
    }

    // Removes every entry with the same location and material, then appends a normalized copy when selected.
    public static void Toggle(List<FurnitureDefectCatalogEntry> defects, FurnitureDefectCatalogEntry entry, bool selected)
    {
        for (int i = defects.Count - 1; i >= 0; i--)
        {
            if (MatchesMaterial(defects[i], entry.locCd, entry.mtrlCd))
            {
                defects.RemoveAt(i);
            }
        }

        if (selected)
        {
            defects.Add(Normalized(entry));
        }
    }
}
