using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyApartmentVentWindowSplitLayout(Vector3 targetSize)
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
        float innerWidth = Mathf.Max(MinimumSize, width - frame * 2f);
        float innerHeight = Mathf.Max(MinimumSize, ApartmentVentWindowSplitGeometry.InnerHeight(height));
        float frontZ = -depth * 0.5f;
        float bladeZ = frontZ + ApartmentVentWindowSplitGeometry.BladeFrontInset;
        float bladeWidth = Mathf.Max(MinimumSize, innerWidth - guideWidth * 2f);
        float sectionCenterY = ApartmentVentWindowSplitGeometry.SectionCenterY(height);
        int bladeCount = ApartmentVentWindowSplitGeometry.ResolveBladeCount(ApartmentVentWindowSplitGeometry.SectionHeight(height));
        float hingeX = -halfWidth + frame * 0.5f;
        float hingeY = Mathf.Max(0f, halfHeight - ApartmentVentWindowSplitGeometry.HingeInset);
        float hingeZ = frontZ - ApartmentVentWindowSplitGeometry.HingeFrontOffset;

        ApplyKnownPart("Fixed_SplitFrame_Left", new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), new Vector3(frame, height, frameDepth));
        ApplyKnownPart("Fixed_SplitFrame_Right", new Vector3(halfWidth - frame * 0.5f, 0f, 0f), new Vector3(frame, height, frameDepth));
        ApplyKnownPart("Stretch_SplitFrame_Top", new Vector3(0f, halfHeight - frame * 0.5f, 0f), new Vector3(width, frame, frameDepth));
        ApplyKnownPart("Stretch_SplitFrame_Bottom", new Vector3(0f, -halfHeight + frame * 0.5f, 0f), new Vector3(width, frame, frameDepth));
        ApplyKnownPart("Stretch_SplitFrame_MidRail", Vector3.zero, new Vector3(innerWidth, ApartmentVentWindowSplitGeometry.MidRail, ApartmentVentWindowSplitGeometry.MidRailDepth));

        Vector3 guideSize = new Vector3(guideWidth, innerHeight, ApartmentVentWindowSplitGeometry.GuideDepth);
        ApplyKnownPart("Fixed_SplitGuide_Left", new Vector3(-innerWidth * 0.5f + guideWidth * 0.5f, 0f, bladeZ), guideSize);
        ApplyKnownPart("Fixed_SplitGuide_Right", new Vector3(innerWidth * 0.5f - guideWidth * 0.5f, 0f, bladeZ), guideSize);
        ApplyKnownPart("Stretch_SplitBackMesh", new Vector3(0f, 0f, depth * 0.5f - meshDepth * 0.5f), new Vector3(innerWidth, innerHeight, meshDepth));

        ApplyApartmentVentWindowSplitBlades(ApartmentVentWindowSplitGeometry.UpperBladePrefix, bladeCount, sectionCenterY, bladeWidth, bladeZ);
        ApplyApartmentVentWindowSplitBlades(ApartmentVentWindowSplitGeometry.LowerBladePrefix, bladeCount, -sectionCenterY, bladeWidth, bladeZ);

        ApplyKnownPart("Fixed_SplitHinge_Upper", new Vector3(hingeX, hingeY, hingeZ), ApartmentVentWindowSplitGeometry.HingeSize);
        ApplyKnownPart("Fixed_SplitHinge_Lower", new Vector3(hingeX, -hingeY, hingeZ), ApartmentVentWindowSplitGeometry.HingeSize);
    }

    private void ApplyApartmentVentWindowSplitBlades(string prefix, int activeCount, float sectionCenterY, float bladeWidth, float bladeZ)
    {
        EnsureApartmentVentWindowSplitBladeParts(prefix, activeCount);

        Vector3 bladeSize = new Vector3(bladeWidth, ApartmentVentWindowSplitGeometry.BladeHeight, ApartmentVentWindowSplitGeometry.BladeDepth);
        Quaternion bladeRotation = Quaternion.Euler(ApartmentVentWindowSplitGeometry.BladeTiltDegrees, 0f, 0f);
        float firstY = sectionCenterY + ApartmentVentWindowSplitGeometry.FirstBladeOffset(activeCount);

        for (int i = 0; ; i++)
        {
            PartState part = FindPart(ApartmentVentWindowSplitGeometry.BladeName(prefix, i));
            if (part == null || part.Transform == null)
            {
                break;
            }

            bool active = i < activeCount;
            part.Transform.gameObject.SetActive(active);
            if (!active)
            {
                continue;
            }

            part.Transform.localPosition = new Vector3(0f, firstY + ApartmentVentWindowSplitGeometry.BladePitch * i, bladeZ);
            part.Transform.localScale = ResolveScaleForSize(part, bladeSize);
            part.Transform.localRotation = bladeRotation;
        }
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
