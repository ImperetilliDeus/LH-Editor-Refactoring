using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    [Tooltip("Center-to-center spacing of railing vertical bars in model local units. 0 uses the authored bar spacing.")]
    [SerializeField] private float railingBarPitch;

    // Railing bars beyond the authored ones, named without the Fixed_/Stretch_ prefix so the part cache never
    // treats them as authored parts; kept and switched off when fewer are needed.
    private readonly List<Transform> generatedRailingBars = new List<Transform>();

    private List<ParametricPartSource> CollectSources()
    {
        var sources = new List<ParametricPartSource>(parts.Count);
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] != null && parts[i].Transform != null)
            {
                sources.Add(parts[i].Source);
            }
        }

        return sources;
    }

    // Writes what the size decided: the transforms it set (a part the layout hides keeps its last one, and railing
    // bars switched off keep the stretched one), then the parts it switches on or off.
    private void ApplyPoses(List<ParametricPartPose> poses)
    {
        var posed = new HashSet<Transform>();
        for (int i = 0; i < poses.Count; i++)
        {
            ParametricPartPose pose = poses[i];
            Transform target = ResolvePoseTransform(pose);
            if (target == null)
            {
                continue;
            }

            posed.Add(target);
            if (pose.TransformSet)
            {
                target.localPosition = pose.Position;
                target.localScale = pose.Scale;
                target.localRotation = ResolvePoseRotation(pose, target);
            }

            if (pose.VisibilitySet)
            {
                target.gameObject.SetActive(pose.Active);
            }
        }

        generatedRailingBars.RemoveAll(bar => bar == null);
        for (int i = 0; i < generatedRailingBars.Count; i++)
        {
            if (!posed.Contains(generatedRailingBars[i]))
            {
                generatedRailingBars[i].gameObject.SetActive(false);
            }
        }
    }

    // An authored or copied part by name, or a generated railing bar, copied from its source part when missing.
    private Transform ResolvePoseTransform(ParametricPartPose pose)
    {
        PartState part = FindPart(pose.Name);
        if (part != null)
        {
            return part.Transform;
        }

        if (!pose.Name.StartsWith(ParametricOpeningSolver.GeneratedRailingBarPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        generatedRailingBars.RemoveAll(bar => bar == null);
        Transform existing = generatedRailingBars.Find(bar => string.Equals(bar.name, pose.Name, StringComparison.Ordinal));
        if (existing != null)
        {
            return existing;
        }

        PartState source = FindPart(pose.Source);
        if (source == null || source.Transform == null)
        {
            return null;
        }

        GameObject clone = Instantiate(source.Transform.gameObject, source.Transform.parent);
        clone.name = pose.Name;
        generatedRailingBars.Add(clone.transform);
        return clone.transform;
    }

    private Quaternion ResolvePoseRotation(ParametricPartPose pose, Transform target)
    {
        switch (pose.Rotation)
        {
            case ParametricPartRotation.Identity:
                return Quaternion.identity;
            case ParametricPartRotation.Euler:
                return Quaternion.Euler(pose.EulerAngles);
            default:
                PartState source = FindPart(pose.Source);
                return source != null ? source.LocalRotation : target.localRotation;
        }
    }

    // The louver blades the vent layouts need, copied before sizing from the first blade as it is now.
    private void EnsureCopiedParts(Vector3 targetSize)
    {
        if (string.Equals(profileKey, ApartmentVentWindowProfile, StringComparison.Ordinal))
        {
            EnsureApartmentVentWindowBladeParts(ApartmentVentWindowOpeningLayout.ResolveBladeCount(targetSize, MinimumSize));
        }
        else if (string.Equals(profileKey, ApartmentVentWindowSplitProfile, StringComparison.Ordinal))
        {
            int bladeCount = ApartmentVentWindowSplitOpeningLayout.ResolveBladeCount(targetSize);
            EnsureApartmentVentWindowSplitBladeParts(ApartmentVentWindowSplitGeometry.UpperBladePrefix, bladeCount);
            EnsureApartmentVentWindowSplitBladeParts(ApartmentVentWindowSplitGeometry.LowerBladePrefix, bladeCount);
        }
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
