using System;
using System.Collections.Generic;
using UnityEngine;
using static ParametricOpeningProfiles;

// One authored part of a parametric door or window prefab (a direct child named Fixed_* or Stretch_*), as it is in
// the prefab: local position and scale, whether it is switched on, and its own mesh's bounds size when it has one.
public struct ParametricPartSource
{
    public string Name;
    public Vector3 LocalPosition;
    public Vector3 LocalScale;
    public bool Active;
    public bool HasMesh;
    public Vector3 MeshSize;
}

// Where a part ends up for an opening size. Source is the authored part it shows: itself, or the part a louver
// blade or railing bar was copied from. Rotation Original means the source's authored rotation. VisibilitySet and
// TransformSet tell what the size decided: a part the layout leaves alone keeps its authored values here, and the
// editor, which resizes one instance again and again, leaves it as it is.
public sealed class ParametricPartPose
{
    public string Name = string.Empty;
    public string Source = string.Empty;
    public bool Active;
    public bool VisibilitySet;
    public bool TransformSet;
    public Vector3 Position;
    public Vector3 Scale;
    public ParametricPartRotation Rotation;
    public Vector3 EulerAngles;
}

// The part transforms of a parametric door or window model for an opening size, from its parts alone:
// ParametricOpeningModel.ApplyOpeningSize writes them to the prefab instance, and the web poses the exported model
// with them. The steps are the editor's: part snapshots (stretch rules, anchors, authored part sizes or mesh
// bounds), the profile's layout written in order, louver blades copied from the first blade when there are too few
// (the editor copies them itself first, from the blade as it is, and passes them in), and for profiles without a
// layout the generic stretch and the railing bars. Sizes are the opening's (width, height, depth).
public static class ParametricOpeningSolver
{
    public const float MinimumSize = 0.0001f;
    public const string GeneratedRailingBarPrefix = "Generated_Railing_Vertical_Bar_";
    private const string LouverBladePrefix = "Stretch_LouverBlade_";

    private sealed class Part
    {
        public ParametricPartSource Source;
        public string SourceName;
        public ParametricPartSnapshot Snapshot;
        public ParametricPartPose Pose;
    }

    public static List<ParametricPartPose> Solve(
        string profileKey,
        bool usesBlenderLocalAxes,
        Vector3 rootScale,
        float railingBarPitch,
        IReadOnlyList<ParametricPartSource> sources,
        Vector3 targetSize,
        Vector3 referenceSize)
    {
        string profile = NormalizeProfileKey(profileKey);
        Vector3 targetLocal = ToRootLocal(ToModelLocal(targetSize, usesBlenderLocalAxes), rootScale);
        Vector3 referenceLocal = ToRootLocal(ToModelLocal(Clamp(referenceSize), usesBlenderLocalAxes), rootScale);
        Vector3 safeReference = Clamp(referenceLocal);
        Vector3 safeTarget = Clamp(targetLocal);

        var parts = new List<Part>();
        foreach (ParametricPartSource source in sources ?? Array.Empty<ParametricPartSource>())
        {
            if (!string.IsNullOrEmpty(source.Name))
            {
                parts.Add(NewPart(source, source.Name, safeReference, profile, usesBlenderLocalAxes));
            }
        }

        if (parts.Count == 0)
        {
            return new List<ParametricPartPose>();
        }

        var placements = new List<ParametricPartPlacement>();
        if (IsSingleEntranceDoorProfile(profile))
        {
            EntranceDoorOpeningLayout.BuildSingleEntranceDoor(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.WhiteOneSlidingDoor))
        {
            WhiteDoorOpeningLayout.BuildOneSlidingDoor(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.WhiteSwingDoor))
        {
            WhiteDoorOpeningLayout.BuildSwingDoor(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.WhiteGlassFrameDoor))
        {
            WhiteDoorOpeningLayout.BuildGlassFrameDoor(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.WhiteTwoPanelWindow))
        {
            WhiteWindowOpeningLayout.BuildTwoPanelWindow(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.ApartmentVentWindow))
        {
            int blades = ApartmentVentWindowOpeningLayout.ResolveBladeCount(safeTarget, MinimumSize);
            int existing = parts.FindAll(part => part.Pose.Name.StartsWith(LouverBladePrefix, StringComparison.Ordinal)).Count;
            AddCopies(parts, ApartmentVentWindowOpeningLayout.BladeName(0), existing, blades, ApartmentVentWindowOpeningLayout.BladeName, safeReference, profile);
            ApartmentVentWindowOpeningLayout.Build(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.ApartmentVentWindowType2))
        {
            ApartmentVentWindowType2OpeningLayout.Build(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.ApartmentVentWindowSplit))
        {
            int blades = ApartmentVentWindowSplitOpeningLayout.ResolveBladeCount(safeTarget);
            foreach (string prefix in new[] { ApartmentVentWindowSplitGeometry.UpperBladePrefix, ApartmentVentWindowSplitGeometry.LowerBladePrefix })
            {
                string bladePrefix = prefix;
                AddCopies(parts, ApartmentVentWindowSplitGeometry.BladeName(bladePrefix, 0), CountConsecutive(parts, bladePrefix), blades, index => ApartmentVentWindowSplitGeometry.BladeName(bladePrefix, index), safeReference, profile);
            }

            ApartmentVentWindowSplitOpeningLayout.Build(
                safeTarget,
                MinimumSize,
                CountConsecutive(parts, ApartmentVentWindowSplitGeometry.UpperBladePrefix),
                CountConsecutive(parts, ApartmentVentWindowSplitGeometry.LowerBladePrefix),
                placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.ElevationSplitWindow))
        {
            ElevationSplitWindowOpeningLayout.Build(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.PantryDoubleSwing))
        {
            PantryDoubleSwingOpeningLayout.Build(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.TripleSlidingPartition))
        {
            TripleSlidingPartitionOpeningLayout.Build(safeTarget, MinimumSize, placements);
        }
        else if (Is(profile, ParametricOpeningProfileKeys.IvoryEntranceKeypad))
        {
            IvoryEntranceOpeningLayout.Build(safeTarget, MinimumSize, placements);
        }
        else
        {
            ApplyGenericStretch(parts, safeReference, safeTarget, railingBarPitch);
            return Poses(parts);
        }

        ApplyPlacements(parts, placements);
        return Poses(parts);
    }

    private static Part NewPart(ParametricPartSource source, string name, Vector3 referenceSize, string profile, bool usesBlenderLocalAxes)
    {
        bool stretchX = ParametricOpeningPartTransformRules.ShouldStretchX(name, profile);
        bool stretchY = ParametricOpeningPartTransformRules.ShouldStretchY(name, profile, usesBlenderLocalAxes);
        bool stretchZ = ParametricOpeningPartTransformRules.ShouldStretchZ(name, profile, usesBlenderLocalAxes);
        bool isDoor = IsDoorProfile(profile);
        var snapshot = new ParametricPartSnapshot
        {
            name = name,
            localPosition = source.LocalPosition,
            localScale = source.LocalScale,
            size = AuthoredPartSize(source, name, referenceSize, profile),
            stretchX = stretchX,
            stretchY = stretchY,
            stretchZ = stretchZ,
            additiveStretchX = isDoor && stretchX,
            additiveStretchY = isDoor && stretchY,
            additiveStretchZ = isDoor && stretchZ,
            isRailingVerticalBar = name.Contains("Railing_Vertical_Bar"),
            anchorX = ParametricOpeningPartTransformRules.ResolveXAnchor(name, profile),
            anchorY = ParametricOpeningPartTransformRules.ResolveYAnchor(name, profile, usesBlenderLocalAxes),
            anchorZ = ParametricOpeningPartTransformRules.ResolveZAnchor(name, profile, usesBlenderLocalAxes),
        };
        return new Part
        {
            Source = source,
            SourceName = source.Name,
            Snapshot = snapshot,
            Pose = new ParametricPartPose
            {
                Name = name,
                Source = source.Name,
                Active = source.Active,
                Position = source.LocalPosition,
                Scale = source.LocalScale,
                Rotation = ParametricPartRotation.Original,
            },
        };
    }

    // ParametricOpeningModel.PartState.ResolveAuthoredPartSize: door and white window parts have tabled sizes,
    // other parts their mesh bounds times their scale.
    private static Vector3 AuthoredPartSize(ParametricPartSource source, string name, Vector3 referenceSize, string profile)
    {
        if (IsDoorProfile(profile))
        {
            if (IsSingleEntranceDoorProfile(profile))
            {
                return EntranceDoorOpeningPartSizes.ResolveSingleEntranceDoor(name, referenceSize, MinimumSize);
            }

            if (IsEntranceDoorSidePanelProfile(profile))
            {
                return EntranceDoorOpeningPartSizes.ResolveEntranceDoorSidePanel(name, referenceSize, MinimumSize);
            }

            if (Is(profile, ParametricOpeningProfileKeys.WhiteOneSlidingDoor))
            {
                return WhiteDoorOpeningPartSizes.ResolveOneSlidingDoor(name, referenceSize, MinimumSize);
            }

            if (Is(profile, ParametricOpeningProfileKeys.WhiteSwingDoor))
            {
                return WhiteDoorOpeningPartSizes.ResolveSwingDoor(name, referenceSize, MinimumSize);
            }

            if (Is(profile, ParametricOpeningProfileKeys.WhiteGlassFrameDoor))
            {
                return WhiteDoorOpeningPartSizes.ResolveGlassFrameDoor(name, referenceSize, MinimumSize);
            }

            return EntranceDoorOpeningPartSizes.ResolveEntranceDoorLockset(name, referenceSize, MinimumSize);
        }

        if (Is(profile, ParametricOpeningProfileKeys.WhiteTwoPanelWindow))
        {
            return WhiteWindowOpeningPartSizes.ResolveTwoPanelWindow(name, referenceSize, MinimumSize);
        }

        if (!source.HasMesh)
        {
            return Vector3.one * MinimumSize;
        }

        return new Vector3(
            Mathf.Abs(source.MeshSize.x * source.LocalScale.x),
            Mathf.Abs(source.MeshSize.y * source.LocalScale.y),
            Mathf.Abs(source.MeshSize.z * source.LocalScale.z));
    }

    // Copies of the first blade for the missing ones, switched on, as freshly placed copies of it.
    private static void AddCopies(List<Part> parts, string firstName, int existing, int required, Func<int, string> nameOf, Vector3 referenceSize, string profile)
    {
        if (existing >= required)
        {
            return;
        }

        Part first = Find(parts, firstName);
        if (first == null)
        {
            return;
        }

        for (int i = existing; i < required; i++)
        {
            ParametricPartSource copy = first.Source;
            copy.Active = true;
            Part part = NewPart(copy, nameOf(i), referenceSize, profile, false);
            part.SourceName = first.SourceName;
            part.Pose.Source = first.SourceName;
            parts.Add(part);
        }
    }

    private static int CountConsecutive(List<Part> parts, string prefix)
    {
        int count = 0;
        while (Find(parts, ApartmentVentWindowSplitGeometry.BladeName(prefix, count)) != null)
        {
            count++;
        }

        return count;
    }

    // ParametricOpeningModel.ApplyPlacements: in order, missing names skipped, a hidden part only switched off.
    private static void ApplyPlacements(List<Part> parts, List<ParametricPartPlacement> placements)
    {
        foreach (ParametricPartPlacement placement in placements)
        {
            Part part = Find(parts, placement.name);
            if (part == null)
            {
                continue;
            }

            if (ParametricPartVisibility.Keep != placement.visibility)
            {
                part.Pose.VisibilitySet = true;
                part.Pose.Active = ParametricPartVisibility.Show == placement.visibility;
                if (!part.Pose.Active)
                {
                    continue;
                }
            }

            part.Pose.TransformSet = true;
            part.Pose.Position = placement.position;
            part.Pose.Scale = ParametricPartStretch.ScaleForSize(part.Snapshot, placement.size, MinimumSize);
            part.Pose.Rotation = placement.rotation;
            part.Pose.EulerAngles = placement.eulerAngles;
        }
    }

    // Profiles without a layout: every part stretched by its rules, then the railing bars spread over the span.
    private static void ApplyGenericStretch(List<Part> parts, Vector3 reference, Vector3 target, float configuredPitch)
    {
        var ratio = new Vector3(target.x / reference.x, target.y / reference.y, target.z / reference.z);
        foreach (Part part in parts)
        {
            ParametricPartStretch.Resolve(part.Snapshot, reference, target, ratio, MinimumSize, out Vector3 position, out Vector3 scale);
            part.Pose.TransformSet = true;
            part.Pose.Position = position;
            part.Pose.Scale = scale;
            part.Pose.Rotation = ParametricPartRotation.Original;
        }

        List<Part> bars = parts.FindAll(part => part.Snapshot.isRailingVerticalBar);
        if (bars.Count == 0)
        {
            return;
        }

        bars.Sort((left, right) => left.Snapshot.localPosition.x.CompareTo(right.Snapshot.localPosition.x));
        float pitch = RailingBarLayout.ResolvePitch(configuredPitch, bars.ConvertAll(bar => bar.Snapshot), MinimumSize);
        if (pitch <= MinimumSize)
        {
            return;
        }

        RailingBarLayout.ResolveBounds(parts.ConvertAll(part => part.Snapshot), reference.x * 0.5f, target.x * 0.5f, out float left, out float right);
        float span = right - left;
        int barCount = RailingBarLayout.ResolveBarCount(span, pitch);
        float endGap = RailingBarLayout.ResolveEndGap(span, pitch, barCount);
        Part template = bars[0];
        Vector3 templatePosition = template.Pose.Position;
        var slots = new List<ParametricPartPose>();
        foreach (Part bar in bars)
        {
            slots.Add(bar.Pose);
        }

        int authored = slots.Count;
        for (int generated = 0; slots.Count < barCount; generated++)
        {
            var pose = new ParametricPartPose
            {
                Name = GeneratedRailingBarPrefix + (authored + generated + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture),
                Source = template.SourceName,
            };
            slots.Add(pose);
            parts.Add(new Part { Source = template.Source, SourceName = template.SourceName, Snapshot = template.Snapshot, Pose = pose });
        }

        for (int i = 0; i < slots.Count; i++)
        {
            ParametricPartPose bar = slots[i];
            bar.VisibilitySet = true;
            bar.Active = i < barCount;
            if (!bar.Active)
            {
                continue;
            }

            Vector3 position = templatePosition;
            position.x = RailingBarLayout.ResolveBarX(left, endGap, pitch, i);
            bar.TransformSet = true;
            bar.Position = position;
            bar.Rotation = ParametricPartRotation.Original;
            bar.Scale = template.Snapshot.localScale;
        }
    }

    private static List<ParametricPartPose> Poses(List<Part> parts)
    {
        return parts.ConvertAll(part => part.Pose);
    }

    private static Part Find(List<Part> parts, string name)
    {
        return parts.Find(part => string.Equals(part.Pose.Name, name, StringComparison.Ordinal));
    }

    private static bool Is(string profile, string key)
    {
        return string.Equals(profile, key, StringComparison.Ordinal);
    }

    private static Vector3 ToModelLocal(Vector3 openingSize, bool usesBlenderLocalAxes)
    {
        return usesBlenderLocalAxes ? new Vector3(openingSize.x, openingSize.z, openingSize.y) : openingSize;
    }

    private static Vector3 ToRootLocal(Vector3 size, Vector3 rootScale)
    {
        return new Vector3(
            size.x / Mathf.Max(MinimumSize, Mathf.Abs(rootScale.x)),
            size.y / Mathf.Max(MinimumSize, Mathf.Abs(rootScale.y)),
            size.z / Mathf.Max(MinimumSize, Mathf.Abs(rootScale.z)));
    }

    private static Vector3 Clamp(Vector3 value)
    {
        return new Vector3(
            Mathf.Max(MinimumSize, Mathf.Abs(value.x)),
            Mathf.Max(MinimumSize, Mathf.Abs(value.y)),
            Mathf.Max(MinimumSize, Mathf.Abs(value.z)));
    }
}
