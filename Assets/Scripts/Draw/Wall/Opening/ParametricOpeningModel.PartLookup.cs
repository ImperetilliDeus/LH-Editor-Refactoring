using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private readonly List<ParametricPartPlacement> placements = new List<ParametricPartPlacement>();

    // Writes the placements in order: missing names are skipped, a hidden part is only deactivated, and the
    // rotation is the part's original one unless the placement resets it.
    private void ApplyPlacements(List<ParametricPartPlacement> partPlacements)
    {
        for (int i = 0; i < partPlacements.Count; i++)
        {
            ParametricPartPlacement placement = partPlacements[i];
            PartState part = FindPart(placement.name);
            if (part == null || part.Transform == null)
            {
                continue;
            }

            if (ParametricPartVisibility.Keep != placement.visibility)
            {
                bool active = ParametricPartVisibility.Show == placement.visibility;
                part.Transform.gameObject.SetActive(active);
                if (!active)
                {
                    continue;
                }
            }

            part.Transform.localPosition = placement.position;
            part.Transform.localScale = ResolveScaleForSize(part, placement.size);
            part.Transform.localRotation = ResolvePlacementRotation(placement, part);
        }
    }

    private static Quaternion ResolvePlacementRotation(ParametricPartPlacement placement, PartState part)
    {
        switch (placement.rotation)
        {
            case ParametricPartRotation.Identity:
                return Quaternion.identity;
            case ParametricPartRotation.Euler:
                return Quaternion.Euler(placement.eulerAngles);
            default:
                return part.LocalRotation;
        }
    }

    private void ApplyKnownPart(string partName, Vector3 localPosition, Vector3 localSize)
    {
        PartState part = FindPart(partName);
        if (part == null || part.Transform == null)
        {
            return;
        }

        part.Transform.localPosition = localPosition;
        part.Transform.localScale = ResolveScaleForSize(part, localSize);
        part.Transform.localRotation = part.LocalRotation;
    }

    private PartState FindPart(string partName)
    {
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] != null && parts[i].Transform != null && string.Equals(parts[i].Transform.name, partName, StringComparison.Ordinal))
            {
                return parts[i];
            }
        }

        return null;
    }
}
