using UnityEngine;

// Shared by the runtime layout and the A004 prefab generator so authored and resized blades line up.
public static class ApartmentVentWindowSplitGeometry
{
    public const float Frame = 0.45f;
    public const float FrameDepth = 0.34f;
    public const float MidRail = 0.45f;
    public const float MidRailDepth = 0.30f;
    public const float GuideWidth = 0.12f;
    public const float GuideDepth = 0.20f;
    public const float BladeHeight = 0.60f;
    public const float BladeDepth = 0.14f;
    public const float BladeTiltDegrees = -15f;
    public const float BladePitch = 0.70f;
    public const float BladeFrontInset = 0.10f;
    public const float SectionMargin = 0.10f;
    public const float MeshDepth = 0.035f;
    public const float HingeInset = 2f;
    public const float HingeFrontOffset = 0.03f;
    public const int MinimumBladeCountPerSection = 3;
    public const string UpperBladePrefix = "Stretch_SplitUpperBlade_";
    public const string LowerBladePrefix = "Stretch_SplitLowerBlade_";

    public static readonly Vector3 HingeSize = new Vector3(0.20f, 0.80f, 0.08f);

    public static float BladeVerticalExtent
    {
        get
        {
            float radians = BladeTiltDegrees * Mathf.Deg2Rad;
            return Mathf.Abs(BladeHeight * Mathf.Cos(radians)) + Mathf.Abs(BladeDepth * Mathf.Sin(radians));
        }
    }

    public static float InnerHeight(float height)
    {
        return Mathf.Max(0f, height - Frame * 2f);
    }

    public static float SectionHeight(float height)
    {
        return Mathf.Max(0f, (InnerHeight(height) - MidRail) * 0.5f);
    }

    // Upper section center; the lower section mirrors it around the mid rail at y = 0.
    public static float SectionCenterY(float height)
    {
        return MidRail * 0.5f + SectionHeight(height) * 0.5f;
    }

    // Pitch stays fixed, so a taller section gets more blades instead of wider gaps.
    public static int ResolveBladeCount(float sectionHeight)
    {
        float usable = sectionHeight - SectionMargin * 2f - BladeVerticalExtent;
        if (usable <= 0f)
        {
            return MinimumBladeCountPerSection;
        }

        return Mathf.Max(MinimumBladeCountPerSection, Mathf.FloorToInt(usable / BladePitch + 0.0001f) + 1);
    }

    // Offset of the lowest blade from its section center; the blade stack is centered in the section.
    public static float FirstBladeOffset(int bladeCount)
    {
        return -(Mathf.Max(1, bladeCount) - 1) * BladePitch * 0.5f;
    }

    public static string BladeName(string prefix, int index)
    {
        return $"{prefix}{index + 1:00}";
    }
}
