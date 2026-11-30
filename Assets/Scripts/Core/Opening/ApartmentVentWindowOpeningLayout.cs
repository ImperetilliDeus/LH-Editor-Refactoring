using System.Collections.Generic;
using UnityEngine;

// Part placements for the A002 louvred vent window (target size: x width, y height, z depth). The number of
// blades grows with the height; the scene side clones blade parts up to ResolveBladeCount before applying.
public static class ApartmentVentWindowOpeningLayout
{
    public const int MaxBladeCount = 36;

    private const float Frame = 0.24f;
    private const float RearFrame = 0.10f;
    private const float FrameDepth = 0.34f;
    private const float BladeHeight = 0.18f;
    private const float BladeDepth = 0.26f;
    private const float BladePitch = 0.38f;
    private const float MeshDepth = 0.035f;
    private const float HandleWidth = 0.08f;
    private const float BladeTiltDegrees = -18f;

    public static string BladeName(int index)
    {
        return $"Stretch_LouverBlade_{index + 1:00}";
    }

    public static int ResolveBladeCount(Vector3 targetSize, float minimumSize)
    {
        float innerHeight = Mathf.Max(minimumSize, targetSize.y - Frame * 2f);
        float bladeAreaHeight = Mathf.Max(minimumSize, innerHeight - 0.16f);
        return Mathf.Clamp(Mathf.FloorToInt(bladeAreaHeight / BladePitch) + 1, 3, MaxBladeCount);
    }

    public static void Build(Vector3 targetSize, float minimumSize, List<ParametricPartPlacement> output)
    {
        float width = targetSize.x;
        float height = targetSize.y;
        float depth = targetSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = Mathf.Max(minimumSize, width - Frame * 2f);
        float innerHeight = Mathf.Max(minimumSize, height - Frame * 2f);
        float frontZ = -depth * 0.5f;
        float bladeWidth = Mathf.Max(minimumSize, innerWidth - 0.12f);
        float bladeAreaHeight = Mathf.Max(minimumSize, innerHeight - 0.16f);
        int activeBladeCount = ResolveBladeCount(targetSize, minimumSize);
        float bladeGap = activeBladeCount > 1
            ? Mathf.Min(BladePitch, (bladeAreaHeight - BladeHeight) / (activeBladeCount - 1))
            : 0f;
        float firstBladeY = -bladeAreaHeight * 0.5f + BladeHeight * 0.5f;

        ParametricPartPlacement.Add(output, "Fixed_Frame_Left", new Vector3(-halfWidth + Frame * 0.5f, 0f, 0f), new Vector3(Frame, height, FrameDepth));
        ParametricPartPlacement.Add(output, "Fixed_Frame_Right", new Vector3(halfWidth - Frame * 0.5f, 0f, 0f), new Vector3(Frame, height, FrameDepth));
        ParametricPartPlacement.Add(output, "Stretch_Frame_Top", new Vector3(0f, halfHeight - Frame * 0.5f, 0f), new Vector3(width, Frame, FrameDepth));
        ParametricPartPlacement.Add(output, "Stretch_Frame_Bottom", new Vector3(0f, -halfHeight + Frame * 0.5f, 0f), new Vector3(width, Frame, FrameDepth));

        ParametricPartPlacement.Add(output, "Stretch_InnerLip_Top", new Vector3(0f, halfHeight - Frame - RearFrame * 0.5f, frontZ - 0.02f), new Vector3(innerWidth, RearFrame, RearFrame));
        ParametricPartPlacement.Add(output, "Stretch_InnerLip_Bottom", new Vector3(0f, -halfHeight + Frame + RearFrame * 0.5f, frontZ - 0.02f), new Vector3(innerWidth, RearFrame, RearFrame));
        ParametricPartPlacement.Add(output, "Fixed_InnerLip_Left", new Vector3(-halfWidth + Frame + RearFrame * 0.5f, 0f, frontZ - 0.02f), new Vector3(RearFrame, innerHeight, RearFrame));
        ParametricPartPlacement.Add(output, "Fixed_InnerLip_Right", new Vector3(halfWidth - Frame - RearFrame * 0.5f, 0f, frontZ - 0.02f), new Vector3(RearFrame, innerHeight, RearFrame));
        ParametricPartPlacement.Add(output, "Stretch_Back_Mesh", new Vector3(0f, 0f, depth * 0.5f - MeshDepth * 0.5f), new Vector3(innerWidth, innerHeight, MeshDepth));

        Vector3 bladeSize = new Vector3(bladeWidth, BladeHeight, BladeDepth);
        Vector3 bladeTilt = new Vector3(BladeTiltDegrees, 0f, 0f);
        for (int i = 0; i < MaxBladeCount; i++)
        {
            float y = firstBladeY + bladeGap * i;
            ParametricPartPlacement.AddWithVisibility(
                output,
                BladeName(i),
                i < activeBladeCount,
                new Vector3(0f, y, frontZ + BladeDepth * 0.22f),
                bladeSize,
                ParametricPartRotation.Euler,
                bladeTilt);
        }

        ParametricPartPlacement.Add(output, "Fixed_RightSide_Handle", new Vector3(halfWidth + 0.05f, 0f, 0f), new Vector3(HandleWidth, height * 0.64f, 0.12f));
        ParametricPartPlacement.Add(output, "Fixed_Handle_Knob", new Vector3(halfWidth + 0.12f, 0f, frontZ - 0.02f), new Vector3(0.12f, 0.12f, 0.12f));
    }
}
