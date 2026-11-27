using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    // Clones run before any part is written: the upper and lower source blades are not touched by the layout
    // writes that used to come first, so the clones and their snapshots are the same.
    private void ApplyApartmentVentWindowSplitLayout(Vector3 targetSize)
    {
        int bladeCount = ApartmentVentWindowSplitOpeningLayout.ResolveBladeCount(targetSize);
        EnsureApartmentVentWindowSplitBladeParts(ApartmentVentWindowSplitGeometry.UpperBladePrefix, bladeCount);
        EnsureApartmentVentWindowSplitBladeParts(ApartmentVentWindowSplitGeometry.LowerBladePrefix, bladeCount);
        placements.Clear();
        ApartmentVentWindowSplitOpeningLayout.Build(
            targetSize,
            MinimumSize,
            CountApartmentVentWindowSplitBladeParts(ApartmentVentWindowSplitGeometry.UpperBladePrefix),
            CountApartmentVentWindowSplitBladeParts(ApartmentVentWindowSplitGeometry.LowerBladePrefix),
            placements);
        ApplyPlacements(placements);
    }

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
            parts.Add(new PartState(clone, authoredSize, ApartmentVentWindowSplitProfile, false));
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
