using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void EnsureApartmentVentWindowSplitBladeParts(string prefix, int requiredCount)
    {
        int existingCount = CountApartmentVentWindowSplitBladeParts(prefix);
        if (existingCount >= requiredCount)
        {
            return;
        }

        PartState sourcePart = FindPart(ApartmentVentWindowSplitGeometry.BladeName(prefix, 0));
        if (sourcePart == null || sourcePart.Transform == null)
        {
            return;
        }

        for (int i = existingCount; i < requiredCount; i++)
        {
            Transform clone = Instantiate(sourcePart.Transform.gameObject, sourcePart.Transform.parent).transform;
            clone.name = ApartmentVentWindowSplitGeometry.BladeName(prefix, i);
            clone.gameObject.SetActive(true);
            parts.Add(new PartState(clone));
        }
    }

    private int CountApartmentVentWindowSplitBladeParts(string prefix)
    {
        int count = 0;
        while (FindPart(ApartmentVentWindowSplitGeometry.BladeName(prefix, count)) != null)
        {
            count++;
        }

        return count;
    }
}
