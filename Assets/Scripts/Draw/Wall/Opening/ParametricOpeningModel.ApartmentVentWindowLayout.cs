using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyApartmentVentWindowLayout(Vector3 targetSize)
    {
        EnsureApartmentVentWindowBladeParts(ApartmentVentWindowOpeningLayout.ResolveBladeCount(targetSize, MinimumSize));
        placements.Clear();
        ApartmentVentWindowOpeningLayout.Build(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }

    private void EnsureApartmentVentWindowBladeParts(int requiredBladeCount)
    {
        int existingCount = CountApartmentVentWindowBladeParts();
        if (existingCount >= requiredBladeCount)
        {
            return;
        }

        PartState sourcePart = FindPart(ApartmentVentWindowOpeningLayout.BladeName(0));
        if (sourcePart == null || sourcePart.Transform == null)
        {
            return;
        }

        for (int i = existingCount; i < requiredBladeCount; i++)
        {
            Transform clone = Instantiate(sourcePart.Transform.gameObject, sourcePart.Transform.parent).transform;
            clone.name = ApartmentVentWindowOpeningLayout.BladeName(i);
            clone.gameObject.SetActive(true);
            parts.Add(new PartState(clone, authoredSize, ApartmentVentWindowProfile, false));
        }
    }

    private int CountApartmentVentWindowBladeParts()
    {
        int count = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] != null &&
                parts[i].Transform != null &&
                parts[i].Transform.name.StartsWith("Stretch_LouverBlade_", System.StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }
}
