using System.Collections.Generic;
using UnityEngine;

// Part placements for the A004 split louvred vent window (target size: x width, y height, z depth). Each
// section gets ResolveBladeCount active blades; the scene side clones blade parts first and passes how many
// consecutively named blades each section has.
public static class ApartmentVentWindowSplitOpeningLayout
{
    public static int ResolveBladeCount(Vector3 targetSize)
    {
        return ApartmentVentWindowSplitGeometry.ResolveBladeCount(ApartmentVentWindowSplitGeometry.SectionHeight(targetSize.y));
    }

    public static void Build(
        Vector3 targetSize,
        float minimumSize,
        int upperBladePartCount,
        int lowerBladePartCount,
        List<ParametricPartPlacement> output)
    {
        const float frame = ApartmentVentWindowSplitGeometry.Frame;
        const float frameDepth = ApartmentVentWindowSplitGeometry.FrameDepth;
        const float guideWidth = ApartmentVentWindowSplitGeometry.GuideWidth;
        const float meshDepth = ApartmentVentWindowSplitGeometry.MeshDepth;

        float width = targetSize.x;
        float height = targetSize.y;
        float depth = targetSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = Mathf.Max(minimumSize, width - frame * 2f);
        float innerHeight = Mathf.Max(minimumSize, ApartmentVentWindowSplitGeometry.InnerHeight(height));
        float frontZ = -depth * 0.5f;
        float bladeZ = frontZ + ApartmentVentWindowSplitGeometry.BladeFrontInset;
        float bladeWidth = Mathf.Max(minimumSize, innerWidth - guideWidth * 2f);
        float sectionCenterY = ApartmentVentWindowSplitGeometry.SectionCenterY(height);
        int bladeCount = ResolveBladeCount(targetSize);
        float hingeX = -halfWidth + frame * 0.5f;
        float hingeY = Mathf.Max(0f, halfHeight - ApartmentVentWindowSplitGeometry.HingeInset);
        float hingeZ = frontZ - ApartmentVentWindowSplitGeometry.HingeFrontOffset;

        ParametricPartPlacement.Add(output, "Fixed_SplitFrame_Left", new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), new Vector3(frame, height, frameDepth));
        ParametricPartPlacement.Add(output, "Fixed_SplitFrame_Right", new Vector3(halfWidth - frame * 0.5f, 0f, 0f), new Vector3(frame, height, frameDepth));
        ParametricPartPlacement.Add(output, "Stretch_SplitFrame_Top", new Vector3(0f, halfHeight - frame * 0.5f, 0f), new Vector3(width, frame, frameDepth));
        ParametricPartPlacement.Add(output, "Stretch_SplitFrame_Bottom", new Vector3(0f, -halfHeight + frame * 0.5f, 0f), new Vector3(width, frame, frameDepth));
        ParametricPartPlacement.Add(output, "Stretch_SplitFrame_MidRail", Vector3.zero, new Vector3(innerWidth, ApartmentVentWindowSplitGeometry.MidRail, ApartmentVentWindowSplitGeometry.MidRailDepth));

        Vector3 guideSize = new Vector3(guideWidth, innerHeight, ApartmentVentWindowSplitGeometry.GuideDepth);
        ParametricPartPlacement.Add(output, "Fixed_SplitGuide_Left", new Vector3(-innerWidth * 0.5f + guideWidth * 0.5f, 0f, bladeZ), guideSize);
        ParametricPartPlacement.Add(output, "Fixed_SplitGuide_Right", new Vector3(innerWidth * 0.5f - guideWidth * 0.5f, 0f, bladeZ), guideSize);
        ParametricPartPlacement.Add(output, "Stretch_SplitBackMesh", new Vector3(0f, 0f, depth * 0.5f - meshDepth * 0.5f), new Vector3(innerWidth, innerHeight, meshDepth));

        BuildBlades(output, ApartmentVentWindowSplitGeometry.UpperBladePrefix, upperBladePartCount, bladeCount, sectionCenterY, bladeWidth, bladeZ);
        BuildBlades(output, ApartmentVentWindowSplitGeometry.LowerBladePrefix, lowerBladePartCount, bladeCount, -sectionCenterY, bladeWidth, bladeZ);

        ParametricPartPlacement.Add(output, "Fixed_SplitHinge_Upper", new Vector3(hingeX, hingeY, hingeZ), ApartmentVentWindowSplitGeometry.HingeSize);
        ParametricPartPlacement.Add(output, "Fixed_SplitHinge_Lower", new Vector3(hingeX, -hingeY, hingeZ), ApartmentVentWindowSplitGeometry.HingeSize);
    }

    private static void BuildBlades(
        List<ParametricPartPlacement> output,
        string prefix,
        int bladePartCount,
        int activeCount,
        float sectionCenterY,
        float bladeWidth,
        float bladeZ)
    {
        Vector3 bladeSize = new Vector3(bladeWidth, ApartmentVentWindowSplitGeometry.BladeHeight, ApartmentVentWindowSplitGeometry.BladeDepth);
        Vector3 bladeTilt = new Vector3(ApartmentVentWindowSplitGeometry.BladeTiltDegrees, 0f, 0f);
        float firstY = sectionCenterY + ApartmentVentWindowSplitGeometry.FirstBladeOffset(activeCount);

        for (int i = 0; i < bladePartCount; i++)
        {
            ParametricPartPlacement.AddWithVisibility(
                output,
                ApartmentVentWindowSplitGeometry.BladeName(prefix, i),
                i < activeCount,
                new Vector3(0f, firstY + ApartmentVentWindowSplitGeometry.BladePitch * i, bladeZ),
                bladeSize,
                ParametricPartRotation.Euler,
                bladeTilt);
        }
    }
}
